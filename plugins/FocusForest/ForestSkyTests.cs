// Tests of the Focus Forest sky: phases per season, deterministic weather, sun and moon positions, tints and the sky models.

using Blocker.UI.Sdk;
using Xunit;

namespace FocusForest.Tests;

/// <summary>Tests of <see cref="ForestSky"/>.</summary>
public sealed class ForestSkyTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    private static DateTimeOffset At(DateOnly date, int hour, int minute = 0) => new(date.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.Zero);

    private static DateOnly FirstDay(ForestWeather weather, int month)
    {
        for (DateOnly day = new(2026, month, 1); ; day = day.AddDays(1))
        {
            if (ForestSky.WeatherOn(day) == weather)
            {
                return day;
            }
        }
    }

    private static bool IsOrange(string hex)
    {
        double r = Convert.ToInt32(hex.Substring(1, 2), 16) / 255.0, g = Convert.ToInt32(hex.Substring(3, 2), 16) / 255.0, b = Convert.ToInt32(hex.Substring(5, 2), 16) / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), delta = max - min;
        if (delta < 1e-9 || max < 1e-9)
        {
            return false;
        }

        double hue = 60 * (max == r ? ((((g - b) / delta) % 6) + 6) % 6 : max == g ? ((b - r) / delta) + 2 : ((r - g) / delta) + 4);
        return hue is >= 15 and <= 45 && delta / max >= 0.6 && max >= 0.7;
    }

    [Theory]
    [InlineData(2026, 12, 21, 465, 960)]
    [InlineData(2026, 6, 21, 270, 1260)]
    public void Sunrise_and_sunset_follow_the_season(int year, int month, int day, int sunrise, int sunset)
    {
        (int rise, int set) = ForestSky.SunTimes(new DateOnly(year, month, day).DayOfYear);

        Assert.Equal((sunrise, sunset), (rise, set));
    }

    [Theory]
    [InlineData(2026, 12, 21, 3, 0, ForestDaylight.Night)]
    [InlineData(2026, 12, 21, 7, 45, ForestDaylight.Dawn)]
    [InlineData(2026, 12, 21, 12, 0, ForestDaylight.Day)]
    [InlineData(2026, 12, 21, 16, 15, ForestDaylight.Dusk)]
    [InlineData(2026, 12, 21, 18, 0, ForestDaylight.Night)]
    [InlineData(2026, 6, 21, 4, 30, ForestDaylight.Dawn)]
    [InlineData(2026, 6, 21, 8, 0, ForestDaylight.Day)]
    [InlineData(2026, 6, 21, 16, 15, ForestDaylight.Day)]
    [InlineData(2026, 6, 21, 21, 0, ForestDaylight.Dusk)]
    [InlineData(2026, 6, 21, 23, 0, ForestDaylight.Night)]
    public void Phase_depends_on_clock_and_season(int year, int month, int day, int hour, int minute, ForestDaylight expected)
    {
        ForestSkyState sky = ForestSky.At(At(new DateOnly(year, month, day), hour, minute), Utc, 10);

        Assert.Equal(expected, sky.Phase);
    }

    [Fact]
    public void The_weather_of_a_date_never_changes_and_a_year_holds_every_kind_with_snow_only_in_winter()
    {
        DateOnly[] year = [.. Enumerable.Range(0, 365).Select(i => new DateOnly(2026, 1, 1).AddDays(i))];

        ForestWeather[] first = [.. year.Select(ForestSky.WeatherOn)];
        ForestWeather[] again = [.. year.Select(ForestSky.WeatherOn)];

        Assert.Equal(first, again);
        Assert.Equal(4, first.Distinct().Count());
        Assert.All(year.Where(d => ForestSky.WeatherOn(d) == ForestWeather.Snow), d => Assert.Contains(d.Month, new[] { 12, 1, 2 }));
        Assert.All(year.Where(d => d.Month is 12 or 1 or 2), d => Assert.NotEqual(ForestWeather.Rain, ForestSky.WeatherOn(d)));
        Assert.All(year.Where(d => d.Month is >= 3 and <= 11), d => Assert.NotEqual(ForestWeather.Snow, ForestSky.WeatherOn(d)));
        Assert.InRange(first.Count(w => w == ForestWeather.Clear), 150, 230);
    }

    [Fact]
    public void The_sun_travels_from_east_to_west_and_is_lowest_at_dusk()
    {
        DateOnly day = FirstDay(ForestWeather.Clear, 4);

        ForestSkyObject Sun(int hour, int minute = 0) => Assert.Single(ForestSky.At(At(day, hour, minute), Utc, 12).Objects, o => o.Name == "sun");
        ForestSkyObject morning = Sun(8), noon = Sun(13), evening = Sun(18);

        Assert.True(morning.Column < noon.Column && noon.Column < evening.Column);
        Assert.True(morning.Row > noon.Row && noon.Row > evening.Row);
        Assert.Equal("sky-sun-high", noon.ModelKey);
        Assert.Equal("sky-sun-mid", morning.ModelKey);
        Assert.Equal("sky-sun-low", Sun(18, 50).ModelKey);
    }

    [Fact]
    public void There_is_no_sun_at_night_or_in_rain_and_snow_and_a_moon_shows_on_clear_nights()
    {
        DateOnly clear = FirstDay(ForestWeather.Clear, 4);
        DateOnly rain = FirstDay(ForestWeather.Rain, 4);
        DateOnly snow = FirstDay(ForestWeather.Snow, 1);

        ForestSkyState night = ForestSky.At(At(clear, 1), Utc, 10);

        Assert.DoesNotContain(night.Objects, o => o.Name == "sun");
        Assert.Contains(night.Objects, o => o.ModelKey == "sky-moon");
        Assert.DoesNotContain(ForestSky.At(At(rain, 12), Utc, 10).Objects, o => o.Name == "sun");
        Assert.DoesNotContain(ForestSky.At(At(snow, 12), Utc, 10).Objects, o => o.Name == "sun");
        Assert.DoesNotContain(ForestSky.At(At(clear, 12), Utc, 10).Objects, o => o.Name.StartsWith("cloud", StringComparison.Ordinal));
    }

    [Fact]
    public void Clouds_drift_with_time_and_carry_the_weather()
    {
        DateOnly rain = FirstDay(ForestWeather.Rain, 4);
        ForestSkyObject[] before = [.. ForestSky.At(At(rain, 10), Utc, 12).Objects];
        ForestSkyObject[] after = [.. ForestSky.At(At(rain, 11), Utc, 12).Objects];

        Assert.InRange(before.Length, 1, 4);
        Assert.Equal(before.Length, after.Length);
        Assert.All(before, o => Assert.StartsWith("sky-rain-", o.ModelKey, StringComparison.Ordinal));
        Assert.Contains(before.Zip(after), pair => pair.First.Column != pair.Second.Column);
        Assert.All(before.Concat(after), o => Assert.InRange(o.Column, 0, 11));
    }

    [Fact]
    public void Noon_of_a_clear_day_has_no_tint_and_night_is_dark_blue()
    {
        DateOnly clear = FirstDay(ForestWeather.Clear, 4);

        ForestTint noon = ForestSky.At(At(clear, 13), Utc, 10).Tint;
        ForestTint night = ForestSky.At(At(clear, 1), Utc, 10).Tint;

        Assert.True(noon.IsNone);
        Assert.Equal("#8BC34A", noon.Apply("#8BC34A"));
        string ground = night.Apply("#8BC34A");
        Assert.True(Convert.ToInt32(ground.Substring(5, 2), 16) > Convert.ToInt32(ground.Substring(1, 2), 16));
        Assert.True(Convert.ToInt32(ground.Substring(3, 2), 16) < 0x80);
    }

    [Fact]
    public void Rain_and_clouds_desaturate_towards_grey()
    {
        DateOnly rain = FirstDay(ForestWeather.Rain, 4);

        string ground = ForestSky.At(At(rain, 13), Utc, 10).Tint.Apply("#8BC34A");

        int[] channels = [Convert.ToInt32(ground.Substring(1, 2), 16), Convert.ToInt32(ground.Substring(3, 2), 16), Convert.ToInt32(ground.Substring(5, 2), 16)];
        Assert.True(channels.Max() - channels.Min() < 0xC3 - 0x4A);
    }

    [Fact]
    public void Tints_are_quantised_to_a_few_steps_over_a_day_and_never_orange()
    {
        DateOnly clear = FirstDay(ForestWeather.Clear, 4);
        List<ForestTint> tints = [.. Enumerable.Range(0, 24 * 60 / 5).Select(i => ForestSky.At(At(clear, 0).AddMinutes(i * 5), Utc, 10).Tint)];

        Assert.InRange(tints.Distinct().Count(), 3, 30);
        Assert.All(tints.Distinct(), t => Assert.All(new[] { "#8BC34A", "#2E7D32", "#FFFFFF", "#9E9E9E" }, c => Assert.False(IsOrange(t.Apply(c)))));
    }

    [Fact]
    public void Tinted_models_keep_key_and_face_counts_and_are_cached()
    {
        UiSceneModel model = ForestSky.Model("sky-cloud-a");
        ForestTint tint = new("#16275F", 55, 0, 72);

        UiSceneModel shifted = ForestSky.Tint(model, tint);

        Assert.Equal(model.Key, shifted.Key);
        Assert.Equal(model.Faces.Count, shifted.Faces.Count);
        Assert.NotEqual(model.Faces[0].Color, shifted.Faces[0].Color);
        Assert.Same(shifted, ForestSky.Tint(model, tint));
        Assert.Same(model, ForestSky.Tint(model, ForestTint.None));
    }

    [Fact]
    public void A_lit_window_keeps_its_glow_in_the_tint()
    {
        UiSceneModel lit = new("lit", [new UiSceneFace([0, 0, 0, 0, 1, 0, 1, 1, 0], "#FFF0A8")]);

        UiSceneModel shifted = ForestSky.Tint(lit, new ForestTint("#16275F", 55, 0, 72));

        Assert.Equal("#FFF0A8", shifted.Faces[0].Color);
    }

    [Fact]
    public void Every_sky_model_floats_stays_inside_one_tile_footprint_and_is_small()
    {
        Assert.Equal(10, ForestSky.Keys.Count);
        foreach (string key in ForestSky.Keys)
        {
            UiSceneModel model = ForestSky.Model(key);
            double[] points = [.. model.Faces.SelectMany(f => f.Points)];
            double[] xs = [.. points.Where((_, i) => i % 3 == 0)], ys = [.. points.Where((_, i) => i % 3 == 1)], zs = [.. points.Where((_, i) => i % 3 == 2)];

            Assert.InRange(model.Faces.Count, 1, 120);
            Assert.All(xs.Concat(zs), v => Assert.InRange(v, -1, 1));
            Assert.InRange(ys.Min(), 2.0, 5);
            Assert.InRange(ys.Max(), 3, 5);
            Assert.All(model.Faces, f => Assert.False(IsOrange(f.Color), $"{key} {f.Color}"));
        }

        Assert.Throws<ArgumentException>(() => ForestSky.Model("sky-unknown"));
    }

    [Fact]
    public void Sky_models_are_valid_in_a_scene()
    {
        UiScene scene = new("s", 4, 3, [.. ForestSky.Keys.Select(ForestSky.Model)], [.. ForestSky.Keys.Select((k, i) => new UiSceneItem($"forest-sky-{i}", k, i % 4, i / 4))]);

        Assert.Empty(UiTreeValidator.Validate(Ui.Page("Test", scene)).Errors);
    }
}
