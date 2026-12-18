// Sky of the Focus Forest: daylight phase, daily weather, a colour shift for the whole scene, and the sun, moon and clouds as floating models. Pure: time is passed in.

using Blocker.UI.Sdk;
using static FocusForest.ForestMeshes;

namespace FocusForest;

/// <summary>Part of the day, following the season.</summary>
public enum ForestDaylight { Night, Dawn, Day, Dusk }

/// <summary>Weather of one local date.</summary>
public enum ForestWeather { Clear, Cloudy, Rain, Snow }

/// <summary>
/// A quantised colour shift: grey and brightness in percent, then a blend towards <paramref name="Colour"/> by <paramref name="Amount"/> percent.
/// Equal tints are equal records, so tinted models can be cached by <see cref="Key"/>.
/// </summary>
public sealed record ForestTint(string Colour, int Amount, int Grey, int Brightness)
{
    /// <summary>The tint that changes nothing.</summary>
    public static ForestTint None { get; } = new("#FFFFFF", 0, 0, 100);

    /// <summary>Whether <see cref="Apply"/> returns its input.</summary>
    public bool IsNone => Amount == 0 && Grey == 0 && Brightness == 100;

    /// <summary>Cache key.</summary>
    public string Key => $"{Colour}.{Amount}.{Grey}.{Brightness}";

    /// <summary>The shifted colour of "#RRGGBB".</summary>
    public string Apply(string hex)
    {
        if (IsNone)
        {
            return hex;
        }

        Rgb c = hex;
        double luma = (0.299 * c.R) + (0.587 * c.G) + (0.114 * c.B);
        return c.Mix(new Rgb(luma, luma, luma), Grey / 100.0).Shade(Brightness / 100.0).Mix(Colour, Amount / 100.0).Hex;
    }
}

/// <summary>One thing in the sky wanted near a fractional tile position.</summary>
/// <param name="Name">Short id part such as "sun" or "cloud-2".</param>
/// <param name="ModelKey">Key in <see cref="ForestSky.Model"/>.</param>
/// <param name="Column">Wanted tile column, 0 to size - 1.</param>
/// <param name="Row">Wanted tile row, 0 to size - 1.</param>
/// <param name="Tinted">Whether the scene tint applies (clouds), as opposed to sun and moon that glow.</param>
/// <param name="Scale">Drawing scale of the model; clouds are drawn large.</param>
/// <param name="Glides">Whether the body is drawn at its exact fractional position (see <see cref="ForestSky.Glided"/>) instead of the centre of a tile.</param>
public sealed record ForestSkyObject(string Name, string ModelKey, double Column, double Row, bool Tinted, double Scale = 1, bool Glides = false);

/// <summary>The sky at one moment.</summary>
/// <param name="Light">Where the shadows of the scene come from at every hour: the sun by day (high and soft when it is hidden), a high moon by night.</param>
/// <param name="Sun">Where the sun shines from while it is out in clear weather.</param>
public sealed record ForestSkyState(ForestDaylight Phase, ForestWeather Weather, ForestTint Tint, IReadOnlyList<ForestSkyObject> Objects, UiSceneSun Light, UiSceneSun? Sun = null)
{
    /// <summary>Ground colour for the scene: snow covers the grass, then the tint applies.</summary>
    public string Ground(string baseHex) => Tint.Apply(Weather == ForestWeather.Snow ? ((Rgb)baseHex).Mix("#E3EBF3", 0.65).Hex : baseHex);
}

/// <summary>Computes the <see cref="ForestSkyState"/> and builds the sky models.</summary>
public static class ForestSky
{
    private const int DawnBefore = 30, DawnAfter = 60, DuskBefore = 60, DuskAfter = 30;
    private const double LowestSun = 12, HighestSun = 62;
    private const int CloudShapes = 64;
    private const double HiddenSunElevation = 78, MoonElevation = 80;
    private const double GlideStepsPerTile = 20;

    /// <summary>Drawing scale of a glided body: its model is built this much smaller so that it can be shifted inside the model limits.</summary>
    public const double GlideScale = 2;

    private const double DrawnTile = 0.85;
    private const int MaxGlided = 256;

    private static readonly (string Colour, int Amount, int Brightness) NightLook = ("#16275F", 50, 78);
    private static readonly (string Colour, int Amount, int Brightness) DawnLook = ("#FFC8E0", 38, 100);
    private static readonly (string Colour, int Amount, int Brightness) DuskLook = ("#7A58C0", 40, 86);
    private static readonly (string Colour, int Amount, int Brightness) DayLook = ("#FFFFFF", 0, 100);

    private static readonly object Gate = new();
    private static readonly Dictionary<string, UiSceneModel> Models = [];
    private static readonly Dictionary<string, UiSceneModel> GlidedModels = [];

    /// <summary>Every sky model key.</summary>
    public static IReadOnlyList<string> Keys { get; } =
        ["sky-sun-high", "sky-sun-mid", "sky-sun-low", "sky-moon", "sky-cloud-1", "sky-cloud-2", "sky-rain-1", "sky-rain-2", "sky-snow-1", "sky-snow-2"];

    /// <summary>Sunrise and sunset in local minutes after midnight on a day of the year (1-366).</summary>
    public static (int Sunrise, int Sunset) SunTimes(int dayOfYear)
    {
        double season = Math.Cos(2 * Math.PI * (dayOfYear - 172) / 365.0);
        return ((int)Math.Round(367.5 - (97.5 * season)), (int)Math.Round(1110 + (150 * season)));
    }

    /// <summary>The weather of a local date: deterministic, snow replaces rain in December to February.</summary>
    public static ForestWeather WeatherOn(DateOnly date)
    {
        double roll = Noise((date.DayNumber * 31) + 7);
        if (roll < 0.52)
        {
            return ForestWeather.Clear;
        }

        if (roll < 0.78)
        {
            return ForestWeather.Cloudy;
        }

        return date.Month is 12 or 1 or 2 ? ForestWeather.Snow : ForestWeather.Rain;
    }

    /// <summary>The sky at <paramref name="now"/> in <paramref name="zone"/> over a field of <paramref name="size"/> tiles.</summary>
    public static ForestSkyState At(DateTimeOffset now, TimeZoneInfo zone, int size)
    {
        DateTime local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        double minute = (local.Hour * 60) + local.Minute + (local.Second / 60.0);
        (int sunrise, int sunset) = SunTimes(local.DayOfYear);
        ForestWeather weather = WeatherOn(DateOnly.FromDateTime(local));
        (ForestDaylight phase, (string, int, int) look) = Look(minute, sunrise, sunset);
        ForestTint tint = Combine(look, weather);

        List<ForestSkyObject> objects = [];
        UiSceneSun? sun = null;
        UiSceneSun light;
        bool precipitation = weather is ForestWeather.Rain or ForestWeather.Snow;
        if (minute >= sunrise && minute <= sunset)
        {
            double u = (minute - sunrise) / (sunset - sunrise);
            double height = Math.Sin(Math.PI * u);
            UiSceneSun overhead = SunOf(u, height);
            light = weather == ForestWeather.Clear ? overhead : overhead with { Elevation = Math.Max(overhead.Elevation, HiddenSunElevation) };
            if (!precipitation)
            {
                objects.Add(Arc("sun", height < 0.22 ? "sky-sun-low" : height < 0.6 ? "sky-sun-mid" : "sky-sun-high", u, height, size) with { Glides = true });
            }

            if (weather == ForestWeather.Clear)
            {
                sun = overhead;
            }
        }
        else
        {
            int nightLength = sunrise + 1440 - sunset;
            double sinceSunset = ((minute - sunset) + 1440) % 1440;
            double u = Math.Clamp(sinceSunset / nightLength, 0, 1);
            double dusk = SunOf(1, 0).Azimuth, dawn = SunOf(0, 0).Azimuth;
            light = new UiSceneSun((dusk + (u * (360 - (dusk - dawn)))) % 360, MoonElevation);
            if (phase == ForestDaylight.Night && !precipitation)
            {
                objects.Add(Arc("moon", "sky-moon", u, Math.Max(0.35, Math.Sin(Math.PI * u)), size));
            }
        }

        if (weather != ForestWeather.Clear)
        {
            objects.AddRange(Clouds(DateOnly.FromDateTime(local).DayNumber, weather, now, size));
        }

        return new ForestSkyState(phase, weather, tint, objects, light, sun);
    }

    /// <summary>The model of a sky key (the <see cref="Keys"/>, and <c>sky-cloud-N</c>, <c>sky-rain-N</c>, <c>sky-snow-N</c> for N 1-64); unknown keys throw.</summary>
    public static UiSceneModel Model(string key)
    {
        lock (Gate)
        {
            if (!Models.TryGetValue(key, out UiSceneModel? model))
            {
                model = CloudOf(key) is { } cloud ? ForestClouds.Model(key, cloud.Kind, cloud.Shape) : Build(key).ToModel(key);
                Models[key] = model;
            }

            return model;
        }
    }

    /// <summary>
    /// The sky model <paramref name="key"/> shrunk by <see cref="GlideScale"/> and shifted <paramref name="dx"/>, <paramref name="dz"/> tiles (as drawn, snapped to 1/20 tile) from its tile centre;
    /// draw it at <see cref="GlideScale"/> times its item scale. The shift is pulled in as far as needed to stay inside the model limits.
    /// </summary>
    public static UiSceneModel Glided(string key, double dx, double dz)
    {
        UiSceneModel model = Model(key);
        double radius = model.Faces.SelectMany(f => f.Points.Where((_, i) => i % 3 != 1)).Max(p => Math.Abs(p)) / GlideScale;
        double reach = Math.Max(0, 1 - radius) * GlideScale * DrawnTile;
        int x = (int)Math.Truncate(Math.Clamp(dx, -reach, reach) * GlideStepsPerTile);
        int z = (int)Math.Truncate(Math.Clamp(dz, -reach, reach) * GlideStepsPerTile);
        string glidedKey = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{key}_g{x}_{z}");
        lock (Gate)
        {
            if (!GlidedModels.TryGetValue(glidedKey, out UiSceneModel? glided))
            {
                if (GlidedModels.Count >= MaxGlided)
                {
                    GlidedModels.Clear();
                }

                double shiftX = x / GlideStepsPerTile / (GlideScale * DrawnTile), shiftZ = z / GlideStepsPerTile / (GlideScale * DrawnTile);
                glided = new UiSceneModel(glidedKey, [.. model.Faces.Select(face => face with
                {
                    Points = [.. face.Points.Select((p, i) => Math.Round((p / GlideScale) + (i % 3 == 0 ? shiftX : i % 3 == 2 ? shiftZ : 0), 4))],
                })]);
                GlidedModels[glidedKey] = glided;
            }

            return glided;
        }
    }

    /// <summary>A copy of <paramref name="model"/> with every colour shifted by <paramref name="tint"/>; same key, same faces. Cached per tint.</summary>
    public static UiSceneModel Tint(UiSceneModel model, ForestTint tint) => ForestDress.Dress(model, tint);

    private static (ForestDaylight, (string, int, int)) Look(double minute, int sunrise, int sunset)
    {
        double dawnStart = sunrise - DawnBefore, dawnEnd = sunrise + DawnAfter, duskStart = sunset - DuskBefore, duskEnd = sunset + DuskAfter;
        if (minute >= dawnStart && minute < dawnEnd)
        {
            double p = (minute - dawnStart) / (dawnEnd - dawnStart);
            double peak = DawnBefore / (double)(DawnBefore + DawnAfter);
            return (ForestDaylight.Dawn, p < peak ? Between(NightLook, DawnLook, p / peak) : Between(DawnLook, DayLook, (p - peak) / (1 - peak)));
        }

        if (minute >= duskStart && minute < duskEnd)
        {
            double p = (minute - duskStart) / (duskEnd - duskStart);
            double peak = DuskBefore / (double)(DuskBefore + DuskAfter);
            return (ForestDaylight.Dusk, p < peak ? Between(DayLook, DuskLook, p / peak) : Between(DuskLook, NightLook, (p - peak) / (1 - peak)));
        }

        return minute >= dawnEnd && minute < duskStart ? (ForestDaylight.Day, DayLook) : (ForestDaylight.Night, NightLook);
    }

    private static (string, int, int) Between((string Colour, int Amount, int Brightness) from, (string Colour, int Amount, int Brightness) to, double t)
    {
        t = Math.Floor(Math.Clamp(t, 0, 1) * 5) / 5;
        int amount = (int)Math.Round((from.Amount + ((to.Amount - from.Amount) * t)) / 5) * 5;
        Rgb colour = from.Amount == 0 ? to.Colour : to.Amount == 0 ? from.Colour : ((Rgb)from.Colour).Mix(to.Colour, t);
        return (colour.Hex, amount, (int)Math.Round(from.Brightness + ((to.Brightness - from.Brightness) * t)));
    }

    private static ForestTint Combine((string Colour, int Amount, int Brightness) look, ForestWeather weather)
    {
        (int grey, double shade) = weather switch
        {
            ForestWeather.Cloudy => (30, 0.92),
            ForestWeather.Rain => (50, 0.80),
            ForestWeather.Snow => (20, 0.96),
            _ => (0, 1.0),
        };
        int brightness = (int)Math.Round(look.Brightness * shade);
        return look.Amount == 0 && grey == 0 && brightness == 100 ? ForestTint.None : new ForestTint(look.Amount == 0 ? "#FFFFFF" : look.Colour, look.Amount, grey, brightness);
    }

    // East (screen left) to west (screen right) along the field; the higher the body, the further back it sits.
    private static ForestSkyObject Arc(string name, string model, double u, double height, int size)
    {
        double span = size - 1, back = height * span * 0.3;
        return new ForestSkyObject(name, model, Math.Clamp((u * span) - back, 0, span), Math.Clamp(((1 - u) * span) - back, 0, span), false);
    }

    // The sun sits behind the field and sweeps from its left corner to its right one, as drawn by Arc.
    private static UiSceneSun SunOf(double u, double height)
    {
        double along = (2 * u) - 1, back = 0.6;
        double azimuth = Math.Atan2(-along - back, along - back) * 180 / Math.PI;
        return new UiSceneSun((azimuth + 360) % 360, LowestSun + ((HighestSun - LowestSun) * height));
    }

    private static IEnumerable<ForestSkyObject> Clouds(int day, ForestWeather weather, DateTimeOffset now, int size)
    {
        int count = 1 + (int)(Noise((day * 13) + 3) * 4);
        string kind = weather switch { ForestWeather.Rain => "rain", ForestWeather.Snow => "snow", _ => "cloud" };
        double span = size - 1, minutes = now.ToUnixTimeSeconds() / 60.0;
        for (int i = 0; i < count; i++)
        {
            int seed = (day * 101) + (i * 17);
            double period = 150 + (Noise(seed + 1) * 150);
            double u = ((((Noise(seed + 2) + (minutes / period)) % 1) + 1) % 1);
            double depth = (Noise(seed + 3) - 0.5) * span * 0.5;
            int shape = 1 + (((day * 37) + (i * 23)) % CloudShapes);
            yield return new ForestSkyObject($"cloud-{i + 1}", $"sky-{kind}-{shape}", Math.Clamp((u * span) + depth, 0, span), Math.Clamp(((1 - u) * span) + depth, 0, span), true, 1.6 + (0.4 * Noise(seed + 5)));
        }
    }

    private static Mesh Build(string key) => key switch
    {
        "sky-sun-high" => Sun("#FFF3A6", "#FFE680", 3.8, 0.55, true),
        "sky-sun-mid" => Sun("#FFE27A", "#FFDE6E", 3.4, 0.55, true),
        "sky-sun-low" => Sun("#F0728E", "#F7A0B8", 3.0, 0.62, false),
        "sky-moon" => Moon(),
        _ => throw new ArgumentException($"Unknown sky model '{key}'.", nameof(key)),
    };

    private static Mesh Sun(Rgb body, Rgb ray, double y, double radius, bool rays)
    {
        Mesh mesh = Blob(0, y, 0, radius, radius, radius, body, 1, 0, 11, 0.03, false, ray, "#FFFFFF");
        var centre = new Vec(0, y, 0);
        for (int i = 0; rays && i < 8; i++)
        {
            double a = Math.PI * i / 4;
            var direction = new Vec(Math.Cos(a), 0, Math.Sin(a));
            mesh.Add(Limb(centre + (direction * 0.65), centre + (direction * 0.97), 0.08, 0, 3, ray));
        }

        for (int i = 0; rays && i < 4; i++)
        {
            double a = (Math.PI * i / 2) + (Math.PI / 4);
            var direction = new Vec(Math.Cos(a) * 0.7, 0.7, Math.Sin(a) * 0.7);
            mesh.Add(Limb(centre + (direction * 0.65), centre + (direction * 0.95), 0.07, 0, 3, ray));
        }

        return mesh;
    }

    private static Mesh Moon()
    {
        Mesh mesh = Blob(0, 3.9, 0, 0.52, 0.52, 0.52, "#E8EEF8", 1, 0, 21, 0.03, false, "#9FB1D0", "#FFFFFF");
        mesh.Add(Blob(0.22, 4.0, 0.4, 0.13, 0.13, 0.06, "#C9D3E6", -1, 0, 5, 0.02, true));
        (double X, double Y, double Z)[] stars = [(-0.85, 4.5, -0.3), (0.8, 4.6, 0.4), (0.85, 3.6, -0.6), (-0.8, 3.3, 0.5)];
        foreach ((double x, double y, double z) in stars)
        {
            mesh.Add(Blob(x, y, z, 0.07, 0.07, 0.07, "#FFFBE0", -1, 0, 3, 0, true, null, "#FFFFFF"));
        }

        return mesh;
    }

    private static (string Kind, int Shape)? CloudOf(string key)
    {
        string[] parts = key.Split('-');
        return parts.Length == 3 && parts[0] == "sky" && parts[1] is "cloud" or "rain" or "snow"
            && int.TryParse(parts[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int shape) && shape is >= 1 and <= CloudShapes
            ? (parts[1], shape)
            : null;
    }
}
