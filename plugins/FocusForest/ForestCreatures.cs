// Low-poly models of the living creatures of the Focus Forest: the keeper (one parametric rig, every activity is a pose) and the animals.
// Every creature faces +x, stands on y = 0 and stays within +-0.45; each activity has six animation frames, "a" to "f": "a" and "b" are the two key poses and the others lie between them.
// The keeper's hut ("hut-day-a", "hut-night-a") is a single-frame model with its door towards +x.

using System.Globalization;
using Blocker.UI.Sdk;
using static FocusForest.ForestMeshes;

namespace FocusForest;

/// <summary>Scene models of the keeper and the forest animals, keyed "&lt;kind&gt;-&lt;activity&gt;-&lt;frame&gt;".</summary>
public static class ForestCreatures
{
    private const double HeadingStep = 5;
    private const int TurnSteps = 72;
    private const int OffsetSteps = 20;
    private const int MaxPlaced = 2048;

    internal const string PlacedKeyMarker = "_h";
    private const double Reach = 0.45;

    private static readonly (char Frame, double Blend)[] FrameBlend = [('a', 0), ('b', 1), ('c', 0.25), ('d', 0.65), ('e', 0.85), ('f', 0.4)];

    private static readonly object Gate = new();
    private static readonly Dictionary<string, UiSceneModel> PlacedCache = [];
    private static readonly Dictionary<string, UiSceneModel> Cache = [];
    private static readonly Dictionary<string, Func<Mesh>> Builders = Catalogue();

    /// <summary>Every model key.</summary>
    public static IReadOnlyList<string> Keys { get; } = [.. Builders.Keys];

    /// <summary>The model of a key; unknown keys throw.</summary>
    public static UiSceneModel For(string key)
    {
        lock (Gate)
        {
            if (!Cache.TryGetValue(key, out UiSceneModel? model))
            {
                model = (Builders.TryGetValue(key, out Func<Mesh>? build) ? build() : throw new ArgumentException($"Unknown creature model '{key}'.", nameof(key))).ToModel(key);
                Cache[key] = model;
            }

            return model;
        }
    }

    /// <summary>
    /// The model of <paramref name="key"/> standing <paramref name="dx"/>, <paramref name="dz"/> tiles from its tile centre and facing
    /// <paramref name="heading"/> degrees (the direction (cos h, sin h) in x, z). Offsets snap to 1/20 tile and headings to 5 degrees; the
    /// offset is pulled in as far as needed to keep the turned model inside the model limits. No offset and no turn give <see cref="For"/>.
    /// </summary>
    public static UiSceneModel Placed(string key, double dx, double dz, double heading)
    {
        UiSceneModel model = For(key);
        int turn = (((int)Math.Round(heading / HeadingStep) % TurnSteps) + TurnSteps) % TurnSteps;
        double reach = 1 - RadiusOf(model);
        int x = (int)Math.Round(Math.Clamp(dx, -reach, reach) * OffsetSteps);
        int z = (int)Math.Round(Math.Clamp(dz, -reach, reach) * OffsetSteps);
        if (turn == 0 && x == 0 && z == 0)
        {
            return model;
        }

        string placedKey = string.Create(CultureInfo.InvariantCulture, $"{key}{PlacedKeyMarker}{turn}_x{x}_z{z}");
        lock (Gate)
        {
            if (!PlacedCache.TryGetValue(placedKey, out UiSceneModel? placed))
            {
                if (PlacedCache.Count >= MaxPlaced)
                {
                    PlacedCache.Clear();
                }

                placed = Transform(model, placedKey, turn * HeadingStep * Math.PI / 180, (double)x / OffsetSteps, (double)z / OffsetSteps);
                PlacedCache[placedKey] = placed;
            }

            return placed;
        }
    }

    private static double RadiusOf(UiSceneModel model)
    {
        double radius = 0;
        foreach (UiSceneFace face in model.Faces)
        {
            for (int i = 0; i < face.Points.Count; i += 3)
            {
                radius = Math.Max(radius, Math.Sqrt((face.Points[i] * face.Points[i]) + (face.Points[i + 2] * face.Points[i + 2])));
            }
        }

        return Math.Min(radius, 1);
    }

    private static UiSceneModel Transform(UiSceneModel model, string key, double angle, double dx, double dz)
    {
        double cos = Math.Cos(angle);
        double sin = Math.Sin(angle);
        return new UiSceneModel(key, [.. model.Faces.Select(face =>
        {
            double[] points = [.. face.Points];
            for (int i = 0; i < points.Length; i += 3)
            {
                double x = face.Points[i];
                double z = face.Points[i + 2];
                points[i] = Math.Round((x * cos) - (z * sin) + dx, 4);
                points[i + 2] = Math.Round((x * sin) + (z * cos) + dz, 4);
            }

            return face with { Points = points };
        })]);
    }

    private static Mesh Fit(Mesh mesh)
    {
        double max = mesh.Faces.SelectMany(f => f.Points).Max(p => p.X);
        double min = mesh.Faces.SelectMany(f => f.Points).Min(p => p.X);
        double shift = max > Reach ? Reach - max : min < -Reach ? -Reach - min : 0;
        return shift == 0 ? mesh : mesh.Moved(shift, 0, 0);
    }

    private static Dictionary<string, Func<Mesh>> Catalogue()
    {
        Dictionary<string, Func<Mesh>> all = [];
        void Frames<T>(string kind, string activity, T a, T b, Func<T, T, double, T> blend, Func<T, Mesh> build)
        {
            foreach ((char frame, double t) in FrameBlend)
            {
                all[$"{kind}-{activity}-{frame}"] = () => t == 0 ? build(a) : t == 1 ? build(b) : Fit(build(blend(a, b, t)));
            }
        }

        foreach ((string activity, KeeperPose a, KeeperPose b) in KeeperRig.Poses)
        {
            Frames("keeper", activity, a, b, PoseBlend.Keeper, KeeperRig.Build);
        }

        foreach ((string kind, string activity, QuadrupedPose a, QuadrupedPose b) in QuadrupedRig.Poses)
        {
            Frames(kind, activity, a, b, PoseBlend.Quadruped, pose => QuadrupedRig.Build(QuadrupedRig.Anatomies[kind], pose));
        }

        foreach ((string activity, HedgehogPose a, HedgehogPose b) in HedgehogRig.Poses)
        {
            Frames("hedgehog", activity, a, b, PoseBlend.Hedgehog, HedgehogRig.Build);
        }

        all["hut-day-a"] = () => HutRig.Build(false);
        all["hut-night-a"] = () => HutRig.Build(true);
        return all;
    }
}

internal static class HutRig
{
    private static readonly Rgb Stone = "#8E9094";
    private static readonly Rgb DoorWood = "#5E3F28";
    private static readonly Rgb Frame = "#4A3322";
    private static readonly Rgb Lamp = "#FFF0A8";

    public static Mesh Build(bool night)
    {
        var mesh = new Mesh();
        Rgb[] logs = ["#9A6B45", "#85593A"];
        (double R, double Y)[] wall = [(0.35, 0), (0.35, 0.08), (0.32, 0.08), (0.335, 0.19), (0.32, 0.31), (0.335, 0.43), (0.32, 0.56)];
        mesh.Add(Lathe(8, wall, band => band < 2 ? Stone : logs[band % 2], rotation: -22.5, top: "#6F4E34"));

        Rgb[] thatch = ["#B7A06A", "#A28C58", "#8F9A5A"];
        (double R, double Y)[] roof = [(0.42, 0.53), (0.27, 0.76), (0.12, 0.93), (0, 1.04)];
        mesh.Add(Lathe(8, roof, band => thatch[band], rotation: -22.5));

        mesh.Add(Box(0.315, 0.08, 0, 0.03, 0.38, 0.17, DoorWood, DoorWood.Shade(1.1)));
        mesh.Add(Box(0.32, 0.46, 0, 0.04, 0.03, 0.22, Frame));
        mesh.Add(Box(0.34, 0, 0, 0.1, 0.04, 0.22, Stone, "#A1A3A7"));
        mesh.Add(Box(0.33, 0.25, 0.06, 0.035, 0.035, 0.025, "#C9B27A"));

        mesh.Add(Box(0, 0.26, 0.315, 0.17, 0.18, 0.025, Frame));
        mesh.Add(Box(0, 0.28, 0.33, 0.13, 0.14, 0.02, night ? Lamp : "#33414C", night ? "#FFF6C4" : "#3D4C58"));
        mesh.Add(Box(0, 0.24, 0.34, 0.2, 0.025, 0.05, Frame.Shade(1.15)));

        mesh.Add(Box(-0.2, 0.05, -0.2, 0.13, 0.5, 0.13, Stone, "#A1A3A7"));
        mesh.Add(Box(-0.2, 0.55, -0.2, 0.12, 0.5, 0.12, Stone.Shade(0.88), "#9A9CA0"));
        mesh.Add(Box(-0.2, 1.05, -0.2, 0.16, 0.05, 0.16, Stone.Shade(0.75), "#7C7E82"));

        mesh.Add(Prism(6, 0.36, 0, 0.22, 0.055, 0.05, 0.1, "#B58A5C", "#D2AC7C"));
        mesh.Add(Box(0.36, 0.1, 0.22, 0.012, 0.03, 0.09, "#9AA3AB"));

        mesh.Add(Box(0.37, 0, -0.2, 0.03, 0.22, 0.03, Frame));
        mesh.Add(Box(0.37, 0.22, -0.2, 0.07, 0.08, 0.07, night ? Lamp : "#7E8A78", night ? "#FFF6C4" : "#8E9A88"));
        mesh.Add(Cone(4, 0.37, 0.3, -0.2, 0.05, 0.05, Frame, 45));

        if (night)
        {
            mesh.Add(Blob(-0.19, 1.17, -0.2, 0.07, 0.06, 0.07, "#C9CDD2", -1, 0, 41));
            mesh.Add(Blob(-0.15, 1.25, -0.2, 0.08, 0.065, 0.08, "#B6BBC1", -1, 0, 42));
            mesh.Add(Blob(-0.09, 1.32, -0.19, 0.07, 0.06, 0.07, "#A4AAB1", -1, 0, 43));
        }

        return mesh;
    }
}

internal static class PoseBlend
{
    public static KeeperPose Keeper(KeeperPose a, KeeperPose b, double t)
    {
        KeeperPose discrete = t < 0.5 ? a : b;
        return discrete with
        {
            HipX = Mix(a.HipX, b.HipX, t),
            HipY = Mix(a.HipY, b.HipY, t),
            Lean = Mix(a.Lean, b.Lean, t),
            HeadTilt = Mix(a.HeadTilt, b.HeadTilt, t),
            LegL = Mix(a.LegL, b.LegL, t),
            LegR = Mix(a.LegR, b.LegR, t),
            ArmL = Mix(a.ArmL, b.ArmL, t),
            ArmR = Mix(a.ArmR, b.ArmR, t),
            Together = Mix(a.Together, b.Together, t),
            PropAngle = Mix(a.PropAngle, b.PropAngle, t),
        };
    }

    public static QuadrupedPose Quadruped(QuadrupedPose a, QuadrupedPose b, double t) => (t < 0.5 ? a : b) with
    {
        BodyY = Mix(a.BodyY, b.BodyY, t),
        Pitch = Mix(a.Pitch, b.Pitch, t),
        Head = Mix(a.Head, b.Head, t),
        HeadPitch = Mix(a.HeadPitch, b.HeadPitch, t),
        EarTilt = Mix(a.EarTilt, b.EarTilt, t),
        TailAngle = Mix(a.TailAngle, b.TailAngle, t),
        FrontLeft = Mix(a.FrontLeft, b.FrontLeft, t),
        FrontRight = Mix(a.FrontRight, b.FrontRight, t),
        HindLeft = Mix(a.HindLeft, b.HindLeft, t),
        HindRight = Mix(a.HindRight, b.HindRight, t),
        Puff = Mix(a.Puff, b.Puff, t),
    };

    public static HedgehogPose Hedgehog(HedgehogPose a, HedgehogPose b, double t) => (t < 0.5 ? a : b) with
    {
        BodyY = Mix(a.BodyY, b.BodyY, t),
        Head = Mix(a.Head, b.Head, t),
        HeadPitch = Mix(a.HeadPitch, b.HeadPitch, t),
        FrontLeft = Mix(a.FrontLeft, b.FrontLeft, t),
        FrontRight = Mix(a.FrontRight, b.FrontRight, t),
        HindLeft = Mix(a.HindLeft, b.HindLeft, t),
        HindRight = Mix(a.HindRight, b.HindRight, t),
        SpikeLength = Mix(a.SpikeLength, b.SpikeLength, t),
    };

    private static double Mix(double a, double b, double t) => a + ((b - a) * t);

    private static Arm Mix(Arm a, Arm b, double t) => new(Mix(a.Upper, b.Upper, t), Mix(a.Lower, b.Lower, t));

    private static Foot Mix(Foot a, Foot b, double t) => new(Mix(a.Dx, b.Dx, t), Mix(a.Lift, b.Lift, t));

    private static Vec Mix(Vec a, Vec b, double t) => new(Mix(a.X, b.X, t), Mix(a.Y, b.Y, t), Mix(a.Z, b.Z, t));
}

internal readonly record struct Arm(double Upper, double Lower);

internal enum KeeperProp { None, Axe, Can, Spade, Logs, Book, Bread, Rod, Broom, Seeds }

internal sealed record KeeperPose
{
    public double HipX { get; init; }

    public double HipY { get; init; } = 0.30;

    public double Lean { get; init; }

    public double HeadTilt { get; init; }

    public Arm LegL { get; init; }

    public Arm LegR { get; init; }

    public Arm ArmL { get; init; } = new(0, 8);

    public Arm ArmR { get; init; } = new(0, 8);

    public double Together { get; init; }

    public KeeperProp Prop { get; init; }

    public double PropAngle { get; init; }

    public int Extras { get; init; }

    public bool Stump { get; init; }

    public bool Bedroll { get; init; }

    public bool HatOn { get; init; } = true;
}

internal static class KeeperRig
{
    private const double TorsoLength = 0.21;
    private const double ThighLength = 0.14;
    private const double ShinLength = 0.14;
    private const double UpperArmLength = 0.12;
    private const double ForearmLength = 0.12;
    private const double ShoulderWidth = 0.115;

    private static readonly Rgb Tunic = "#4E7F43";
    private static readonly Rgb Trousers = "#6B4A2F";
    private static readonly Rgb Boots = "#3E2D20";
    private static readonly Rgb Skin = "#E2B7A0";
    private static readonly Rgb Beard = "#CFCAC0";
    private static readonly Rgb HatColour = "#7B5B3A";
    private static readonly Rgb Wood = "#8A6446";
    private static readonly Rgb Steel = "#9AA3AB";

    private static readonly KeeperPose Stand = new();
    private static readonly KeeperPose Seated = new() { HipX = -0.05, HipY = 0.17, Stump = true, LegL = new(90, -5), LegR = new(90, -5), ArmL = new(20, 60), ArmR = new(20, 60) };
    private static readonly KeeperPose Crouched = new() { HipX = -0.1, HipY = 0.19, Lean = 28, LegL = new(75, -12), LegR = new(65, -20) };
    private static readonly KeeperPose Lying = new()
    {
        HipX = -0.12, HipY = 0.12, Lean = 90, Bedroll = true, HatOn = false,
        LegL = new(-90, -90), LegR = new(-88, -92), ArmL = new(-90, -92), ArmR = new(-90, -92),
    };

    private static readonly KeeperPose WalkA = Stand with { HipY = 0.295, Lean = 4, LegL = new(28, 8), LegR = new(-22, -38), ArmL = new(-30, -12), ArmR = new(28, 48) };
    private static readonly KeeperPose WalkB = WalkA with { HipY = 0.30, LegL = new(-22, -38), LegR = new(28, 8), ArmL = new(28, 48), ArmR = new(-30, -12) };

    public static IReadOnlyList<(string Activity, KeeperPose A, KeeperPose B)> Poses { get; } =
    [
        ("walk", WalkA, WalkB),
        ("idle", Stand, Stand with { Lean = 3, HeadTilt = 12, ArmR = new(20, 70) }),
        ("chop",
            Stand with { HipX = -0.04, Lean = -6, LegL = new(18, 5), LegR = new(-12, -12), ArmL = new(150, 172), ArmR = new(150, 172), Together = 1, Prop = KeeperProp.Axe },
            Stand with { HipX = -0.1, Lean = 25, LegL = new(35, 5), LegR = new(-15, -25), ArmL = new(60, 40), ArmR = new(60, 40), Together = 1, Prop = KeeperProp.Axe }),
        ("water",
            Stand with { HipX = -0.08, Lean = 3, ArmR = new(50, 80), Prop = KeeperProp.Can, PropAngle = 8 },
            Stand with { HipX = -0.08, Lean = 3, ArmR = new(60, 95), Prop = KeeperProp.Can, PropAngle = -40, Extras = 3 }),
        ("plant",
            Crouched with { Lean = 20, LegR = new(30, -95), ArmL = new(55, 60), ArmR = new(55, 60), Together = 0.9, Prop = KeeperProp.Spade },
            Crouched with { Lean = 32, LegR = new(30, -95), ArmL = new(55, 20), ArmR = new(55, 20), Together = 0.9, Prop = KeeperProp.Spade, Extras = 1 }),
        ("carry",
            WalkA with { Lean = -6, ArmL = new(70, 80), ArmR = new(70, 80), Together = 0.9, Prop = KeeperProp.Logs },
            WalkB with { Lean = -6, ArmL = new(70, 80), ArmR = new(70, 80), Together = 0.9, Prop = KeeperProp.Logs }),
        ("sit", Seated, Seated with { LegR = new(90, 10), HeadTilt = 10, Lean = 3 }),
        ("read",
            Seated with { Lean = 8, HeadTilt = 15, ArmL = new(45, 120), ArmR = new(45, 120), Together = 0.9, Prop = KeeperProp.Book, PropAngle = 20 },
            Seated with { Lean = 8, HeadTilt = 28, ArmL = new(45, 120), ArmR = new(45, 105), Together = 0.9, Prop = KeeperProp.Book, PropAngle = 10 }),
        ("eat",
            Seated with { ArmR = new(55, 95), Together = 0.3, Prop = KeeperProp.Bread },
            Seated with { HeadTilt = 6, ArmR = new(70, 170), Together = 0.3, Prop = KeeperProp.Bread }),
        ("sleep",
            Lying with { Extras = 1 },
            Lying with { HipY = 0.125, HeadTilt = -6, ArmL = new(-80, -110), Extras = 2 }),
        ("stretch",
            Stand with { HipY = 0.305, Lean = -6, HeadTilt = -12, ArmL = new(150, 165), ArmR = new(150, 165), Together = -0.6 },
            Stand with { HipY = 0.315, Lean = -12, HeadTilt = -20, ArmL = new(175, 178), ArmR = new(175, 178), Together = 0.6 }),
        ("wave",
            Stand with { HeadTilt = 5, ArmR = new(140, 150), Together = -0.4 },
            Stand with { HeadTilt = 5, ArmR = new(140, 200), Together = -0.4 }),
        ("fish",
            Stand with { HipX = -0.14, Lean = -4, ArmL = new(40, 60), ArmR = new(55, 70), Together = 0.5, Prop = KeeperProp.Rod, PropAngle = 45 },
            Stand with { HipX = -0.14, Lean = -8, ArmL = new(40, 60), ArmR = new(55, 70), Together = 0.5, Prop = KeeperProp.Rod, PropAngle = 62, Extras = 1 }),
        ("sweep",
            Stand with { HipX = -0.08, Lean = 12, ArmL = new(22, 40), ArmR = new(22, 40), Together = 0.9, Prop = KeeperProp.Broom, PropAngle = 40 },
            Stand with { HipX = -0.08, Lean = 16, ArmL = new(10, 18), ArmR = new(10, 18), Together = 0.9, Prop = KeeperProp.Broom, PropAngle = 12 }),
        ("feed",
            Crouched with { ArmL = new(40, 60), ArmR = new(65, 60), Prop = KeeperProp.Seeds },
            Crouched with { ArmL = new(40, 60), ArmR = new(80, 100), Prop = KeeperProp.Seeds, Extras = 1 }),
        ("inspect",
            Stand with { HipX = -0.03, Lean = 6, HeadTilt = 14, ArmR = new(55, 125) },
            Stand with { HipX = -0.03, Lean = 10, HeadTilt = 26, ArmR = new(65, 140) }),
        ("gather",
            Crouched with { Lean = 24, LegR = new(30, -95), ArmL = new(60, 50), ArmR = new(60, 35), Together = 0.8 },
            Crouched with { Lean = 30, LegR = new(30, -95), ArmL = new(80, 25), ArmR = new(75, 15), Together = 0.8 }),
    ];

    public static Mesh Build(KeeperPose p)
    {
        var mesh = new Mesh();
        var hip = new Vec(p.HipX, p.HipY, 0);
        Vec torsoUp = Up(p.Lean);
        Vec shoulder = hip + (torsoUp * TorsoLength);
        mesh.Add(Limb(hip - (torsoUp * 0.02), shoulder, 0.085, 0.1, 6, Tunic, Tunic.Shade(1.08)));

        foreach ((Arm leg, double z) in new[] { (p.LegL, 0.05), (p.LegR, -0.05) })
        {
            Vec top = hip + new Vec(0, 0, z);
            Vec knee = top + (Down(leg.Upper) * ThighLength);
            Vec ankle = knee + (Down(leg.Lower) * ShinLength);
            mesh.Add(Segment(top, knee, 0.048, 0.042, Trousers), Segment(knee, ankle, 0.042, 0.036, Trousers.Shade(0.95)));
            mesh.Add(Box(ankle.X + 0.03, Math.Max(0, ankle.Y - 0.025), z, 0.11, 0.05, 0.06, Boots, Boots.Shade(1.15)));
        }

        Vec[] hands = [Hand(mesh, p, shoulder, p.ArmL, ShoulderWidth), Hand(mesh, p, shoulder, p.ArmR, -ShoulderWidth)];

        double tilt = p.Lean + p.HeadTilt;
        Vec head = shoulder + (Up(tilt) * 0.1);
        mesh.Add(Head(p.HatOn).RotatedZ(-tilt).Moved(head.X, head.Y, head.Z));
        if (!p.HatOn)
        {
            mesh.Add(Hat().Moved(0.05, 0, 0.3));
        }

        if (p.Stump)
        {
            mesh.Add(Prism(6, p.HipX, 0, 0, 0.15, 0.13, 0.12, "#7A5A3A", "#C4A06E"));
        }

        if (p.Bedroll)
        {
            mesh.Add(Box(0, 0, 0, 0.84, 0.04, 0.3, "#5E7F8C", "#6E93A1"), Box(0.3, 0.04, 0, 0.14, 0.03, 0.2, "#E8E0D0"));
            for (int i = 0; i < p.Extras; i++)
            {
                mesh.Add(Box(0.2 + (0.07 * i), 0.24 + (0.08 * i), 0, 0.035, 0.035, 0.035, "#BFD7EA"));
            }
        }

        mesh.Add(Prop(p, hands));
        return mesh;
    }

    private static Vec Up(double degrees) => new(Math.Sin(degrees * Math.PI / 180), Math.Cos(degrees * Math.PI / 180), 0);

    private static Vec Down(double degrees) => new(Math.Sin(degrees * Math.PI / 180), -Math.Cos(degrees * Math.PI / 180), 0);

    private static Mesh Segment(Vec from, Vec to, double ra, double rb, Rgb colour)
    {
        Vec overlap = (to - from).Normalized() * 0.015;
        return Limb(from - overlap, to + overlap, ra, rb, 4, colour, null, 45);
    }

    private static Vec Hand(Mesh mesh, KeeperPose p, Vec shoulder, Arm arm, double side)
    {
        Vec start = shoulder + new Vec(0, 0, side);
        Vec elbow = (start + (Down(arm.Upper) * UpperArmLength)) with { Z = side * (1 - (0.4 * p.Together)) };
        Vec hand = (elbow + (Down(arm.Lower) * ForearmLength)) with { Z = side * (1 - (0.85 * p.Together)) };
        mesh.Add(Segment(start, elbow, 0.04, 0.036, Tunic.Shade(0.92)), Segment(elbow, hand, 0.036, 0.032, Tunic.Shade(0.88)));
        mesh.Add(Box(hand.X, hand.Y - 0.025, hand.Z, 0.05, 0.05, 0.05, Skin));
        return hand;
    }

    private static Mesh Hat() =>
        new Mesh().Add(Prism(6, 0, 0, 0, 0.12, 0.11, 0.02, HatColour.Shade(0.9), HatColour.Shade(1.05)), Prism(6, 0, 0.02, 0, 0.07, 0.04, 0.09, HatColour, HatColour.Shade(1.1)));

    private static Mesh Head(bool hatOn)
    {
        var mesh = new Mesh();
        mesh.Add(Blob(0, 0, 0, 0.08, 0.08, 0.075, Skin, 0, 0, 3, 0.04, false, "#7A5A55", "#FFFFFF"));
        mesh.Add(Blob(0.045, -0.065, 0, 0.05, 0.06, 0.065, Beard, -1, 0, 5, 0.05, true, "#7A7A80", "#FFFFFF"));
        mesh.Add(Limb(new Vec(0.07, -0.005, 0), new Vec(0.115, -0.02, 0), 0.02, 0, 3, Skin.Shade(0.95)));
        if (hatOn)
        {
            mesh.Add(Hat().Moved(0, 0.045, 0));
        }

        return mesh;
    }

    private static Mesh Prop(KeeperPose p, Vec[] hands)
    {
        Vec left = hands[0], right = hands[1];
        var mesh = new Mesh();
        switch (p.Prop)
        {
            case KeeperProp.Axe:
            {
                Vec d = Down(p.ArmR.Lower);
                Vec end = right + (d * 0.2);
                mesh.Add(Limb(right - (d * 0.07), end, 0.015, 0.015, 4, Wood, null, 45));
                mesh.Add(Box(end.X + 0.035, end.Y - 0.03, 0, 0.07, 0.06, 0.02, Steel, Steel.Shade(1.1)));
                break;
            }

            case KeeperProp.Spade:
            {
                Vec d = Down(p.ArmR.Lower);
                Vec end = right + (d * 0.17);
                mesh.Add(Limb(right - (d * 0.06), end, 0.015, 0.015, 4, Wood, null, 45));
                mesh.Add(Box(end.X + (d.X * 0.03), end.Y + (d.Y * 0.03) - 0.035, 0, 0.06, 0.07, 0.02, Steel, Steel.Shade(1.1)));
                if (p.Extras > 0)
                {
                    mesh.Add(Blob(end.X + 0.1, 0.02, 0, 0.07, 0.04, 0.07, "#6B4A2F", -1, 0, 9, 0.05));
                    mesh.Add(Cone(4, end.X + 0.1, 0.03, 0, 0.03, 0.1, "#4E9A47"));
                }

                break;
            }

            case KeeperProp.Can:
            {
                Mesh can = new Mesh()
                    .Add(Prism(6, 0, -0.04, 0, 0.05, 0.05, 0.08, "#7C9AA8", "#9BB5C1"))
                    .Add(Limb(new Vec(0.04, 0, 0), new Vec(0.12, 0.06, 0), 0.012, 0.01, 4, "#7C9AA8"))
                    .Add(Box(-0.05, -0.04, 0, 0.015, 0.08, 0.015, "#5F7885"))
                    .RotatedZ(p.PropAngle);
                mesh.Add(can.Moved(right.X + 0.03, right.Y, right.Z));
                var spout = new Vec((0.12 * Math.Cos(p.PropAngle * Math.PI / 180)) - (0.06 * Math.Sin(p.PropAngle * Math.PI / 180)), (0.12 * Math.Sin(p.PropAngle * Math.PI / 180)) + (0.06 * Math.Cos(p.PropAngle * Math.PI / 180)), 0);
                for (int i = 0; i < p.Extras; i++)
                {
                    mesh.Add(Box(right.X + 0.03 + spout.X + (0.02 * i), Math.Max(0, right.Y + spout.Y - (0.045 * (i + 1))), right.Z, 0.02, 0.03, 0.02, "#8CC8EA"));
                }

                break;
            }

            case KeeperProp.Logs:
            {
                var c = new Vec(left.X + 0.03, left.Y + 0.05, 0);
                foreach ((double x, double y) in new[] { (-0.05, 0.0), (0.05, 0.0), (0.0, 0.085) })
                {
                    mesh.Add(Limb(new Vec(c.X + x, c.Y + y, -0.1), new Vec(c.X + x, c.Y + y, 0.1), 0.048, 0.048, 5, Wood.Shade(1 + (x * 1.5)), "#CBB08A"));
                }

                break;
            }

            case KeeperProp.Book:
            {
                Vec mid = (left + right) * 0.5;
                mesh.Add(Box(0, -0.07, 0, 0.025, 0.14, 0.12, "#8A3A3A", "#E8E0D0").RotatedZ(p.PropAngle).Moved(mid.X + 0.03, mid.Y + 0.05, 0));
                break;
            }

            case KeeperProp.Bread:
                mesh.Add(Blob(right.X, right.Y + 0.04, right.Z, 0.055, 0.035, 0.04, "#C9A36B", -1, 0, 4, 0.05, true, "#7A5A3A", "#F2E6C8"));
                break;

            case KeeperProp.Rod:
            {
                double a = p.PropAngle * Math.PI / 180;
                var along = new Vec(Math.Cos(a), Math.Sin(a), 0);
                Vec tip = right + (along * 0.36);
                mesh.Add(Limb(right - (along * 0.08), tip, 0.015, 0.006, 3, Wood));
                mesh.Add(Limb(tip, new Vec(tip.X + 0.01, 0.03, 0), 0.004, 0.004, 3, "#E8E8E8"));
                mesh.Add(Flat(0.33, 0.012, 0, 0.11, 8, "#4FA9D2"), Box(tip.X + 0.01, 0.01, 0, 0.03, 0.03, 0.03, "#D8412F"));
                if (p.Extras > 0)
                {
                    mesh.Add(Flat(0.33, 0.016, 0, 0.06, 8, "#8AD6F0"));
                }

                break;
            }

            case KeeperProp.Broom:
            {
                double b = p.PropAngle * Math.PI / 180;
                var d = new Vec(Math.Sin(b), -Math.Cos(b), 0);
                Vec end = right + (d * ((right.Y - 0.03) / Math.Cos(b)));
                mesh.Add(Limb(right - (d * 0.1), end, 0.014, 0.014, 4, Wood, null, 45));
                mesh.Add(Box(end.X + 0.01, 0, 0, 0.09, 0.07, 0.12, "#C2B280", "#D4C592"));
                break;
            }

            case KeeperProp.Seeds:
                for (int i = 0; i < 3; i++)
                {
                    Vec at = p.Extras > 0
                        ? new Vec(right.X + 0.05 + (0.035 * i), 0, (i - 1) * 0.035)
                        : new Vec(right.X + (0.02 * (i - 1)), right.Y + 0.03, right.Z + (0.015 * (i - 1)));
                    mesh.Add(Box(at.X, at.Y, at.Z, 0.02, 0.02, 0.02, "#5B4636"));
                }

                break;
        }

        return mesh;
    }
}

internal readonly record struct Foot(double Dx, double Lift);

internal sealed record QuadrupedPose
{
    public double BodyY { get; init; }

    public double Pitch { get; init; }

    public Vec Head { get; init; }

    public double HeadPitch { get; init; }

    public double EarTilt { get; init; }

    public double TailAngle { get; init; }

    public Foot FrontLeft { get; init; }

    public Foot FrontRight { get; init; }

    public Foot HindLeft { get; init; }

    public Foot HindRight { get; init; }

    public double Puff { get; init; } = 1;

    public Vec? Held { get; init; }
}

internal sealed record QuadrupedAnatomy
{
    public required Rgb Coat { get; init; }

    public required Rgb Light { get; init; }

    public required Rgb Dark { get; init; }

    public required Vec Body { get; init; }

    public required Vec HeadSize { get; init; }

    public required Vec Neck { get; init; }

    public required double LegRadius { get; init; }

    public required double ShoulderX { get; init; }

    public required double HipX { get; init; }

    public required double EarLength { get; init; }

    public required Vec TailBase { get; init; }

    public required Vec TailSize { get; init; }

    public required Rgb TailColour { get; init; }

    public int TailDetail { get; init; } = -1;

    public Vec? Haunch { get; init; }

    public bool Antlers { get; init; }
}

internal static class QuadrupedRig
{
    private static readonly QuadrupedPose Hare = new()
    {
        BodyY = 0.125, Pitch = 8, Head = new(0.15, 0.06, 0), HeadPitch = 10, EarTilt = 10, TailAngle = 20,
        FrontLeft = new(0.02, 0), FrontRight = new(0.02, 0), HindLeft = new(0.05, 0), HindRight = new(0.05, 0),
    };

    private static readonly QuadrupedPose Squirrel = new()
    {
        BodyY = 0.115, Pitch = 58, Head = new(0.115, 0, 0), HeadPitch = -10, EarTilt = 5, TailAngle = -45,
        FrontLeft = new(0.04, 0.09), FrontRight = new(0.04, 0.09), HindLeft = new(0.03, 0), HindRight = new(0.03, 0),
    };

    private static readonly QuadrupedPose Deer = new()
    {
        BodyY = 0.40, Head = new(0.28, 0.2, 0), EarTilt = 15, TailAngle = 20,
        FrontLeft = new(0, 0), FrontRight = new(0, 0), HindLeft = new(0, 0), HindRight = new(0, 0),
    };

    public static IReadOnlyDictionary<string, QuadrupedAnatomy> Anatomies { get; } = new Dictionary<string, QuadrupedAnatomy>
    {
        ["hare"] = new()
        {
            Coat = "#B09A82", Light = "#D2C6B4", Dark = "#4A3F36", Body = new(0.13, 0.085, 0.07), HeadSize = new(0.065, 0.055, 0.05), Neck = new(0.1, 0.03, 0),
            LegRadius = 0.028, ShoulderX = 0.08, HipX = -0.08, EarLength = 0.14, TailBase = new(-0.115, 0.01, 0), TailSize = new(0.035, 0.035, 0.035), TailColour = "#E8E2D6",
            Haunch = new(0.075, 0.07, 0.035),
        },
        ["squirrel"] = new()
        {
            Coat = "#8B4A32", Light = "#D9C7A8", Dark = "#3E2A22", Body = new(0.09, 0.07, 0.055), HeadSize = new(0.05, 0.045, 0.04), Neck = new(0.07, 0.02, 0),
            LegRadius = 0.022, ShoulderX = 0.05, HipX = -0.054, EarLength = 0.05, TailBase = new(-0.085, 0.02, 0), TailSize = new(0.05, 0.12, 0.065), TailColour = "#A5603F",
            TailDetail = 0,
        },
        ["deer"] = new()
        {
            Coat = "#C4A57C", Light = "#E3D8C3", Dark = "#3A2E27", Body = new(0.22, 0.105, 0.085), HeadSize = new(0.075, 0.055, 0.045), Neck = new(0.19, 0.05, 0),
            LegRadius = 0.024, ShoulderX = 0.15, HipX = -0.15, EarLength = 0.11, TailBase = new(-0.19, 0.03, 0), TailSize = new(0.03, 0.04, 0.03), TailColour = "#E8E2D6",
            Antlers = true,
        },
    };

    public static IReadOnlyList<(string Kind, string Activity, QuadrupedPose A, QuadrupedPose B)> Poses { get; } =
    [
        ("hare", "idle", Hare, Hare with { Head = new(0.15, 0.04, 0), HeadPitch = -5, EarTilt = 35 }),
        ("hare", "hop",
            Hare with { BodyY = 0.105, Pitch = 0, Head = new(0.15, 0.05, 0), HeadPitch = 5, EarTilt = 40, TailAngle = 10, FrontLeft = new(0.04, 0), FrontRight = new(0.04, 0), HindLeft = new(0.1, 0), HindRight = new(0.1, 0) },
            Hare with { BodyY = 0.25, Pitch = 18, Head = new(0.15, 0.07, 0), HeadPitch = 5, EarTilt = 60, FrontLeft = new(0.08, 0.06), FrontRight = new(0.08, 0.06), HindLeft = new(-0.15, 0.12), HindRight = new(-0.15, 0.12) }),
        ("hare", "eat",
            Hare with { BodyY = 0.115, Pitch = -8, Head = new(0.17, -0.02, 0), HeadPitch = -50, EarTilt = 20 },
            Hare with { BodyY = 0.115, Pitch = -8, Head = new(0.18, -0.04, 0), HeadPitch = -60, EarTilt = 5 }),
        ("hare", "alert",
            Hare with { BodyY = 0.16, Pitch = 30, Head = new(0.13, 0.08, 0), HeadPitch = 10, EarTilt = 0, FrontLeft = new(0.04, 0.05), FrontRight = new(0.04, 0.05), HindLeft = new(0, 0), HindRight = new(0, 0) },
            Hare with { BodyY = 0.16, Pitch = 30, Head = new(0.13, 0.08, 0), HeadPitch = 20, EarTilt = -12, FrontLeft = new(0.04, 0.05), FrontRight = new(0.04, 0.05), HindLeft = new(0, 0), HindRight = new(0, 0) }),
        ("hare", "sleep",
            Hare with { BodyY = 0.075, Pitch = 0, Head = new(0.13, 0, 0), HeadPitch = -15, EarTilt = 80, FrontLeft = new(0.03, 0), FrontRight = new(0.03, 0), HindLeft = new(0, 0), HindRight = new(0, 0) },
            Hare with { BodyY = 0.075, Pitch = 0, Head = new(0.13, 0, 0), HeadPitch = -15, EarTilt = 80, FrontLeft = new(0.03, 0), FrontRight = new(0.03, 0), HindLeft = new(0, 0), HindRight = new(0, 0), Puff = 1.12 }),

        ("squirrel", "idle", Squirrel, Squirrel with { TailAngle = -28, EarTilt = 20, HeadPitch = 5 }),
        ("squirrel", "run",
            Squirrel with { BodyY = 0.085, Pitch = 0, Head = new(0.12, 0.03, 0), HeadPitch = 0, TailAngle = 78, FrontLeft = new(0.07, 0.03), FrontRight = new(0.05, 0.03), HindLeft = new(0.07, 0), HindRight = new(0.06, 0) },
            Squirrel with { BodyY = 0.09, Pitch = 0, Head = new(0.12, 0.03, 0), HeadPitch = 0, TailAngle = 70, FrontLeft = new(-0.01, 0), FrontRight = new(-0.02, 0), HindLeft = new(-0.12, 0.03), HindRight = new(-0.1, 0.03) }),
        ("squirrel", "eat",
            Squirrel with { Head = new(0.11, 0, 0), HeadPitch = -15, Held = new(0.14, -0.02, 0) },
            Squirrel with { Head = new(0.11, -0.03, 0), HeadPitch = -25, TailAngle = -30, Held = new(0.13, -0.035, 0) }),
        ("squirrel", "sleep",
            Squirrel with { BodyY = 0.065, Pitch = 0, Head = new(0.08, 0.01, 0), HeadPitch = -20, EarTilt = 40, TailAngle = -80, FrontLeft = new(0.03, 0), FrontRight = new(0.03, 0), HindLeft = new(0, 0), HindRight = new(0, 0) },
            Squirrel with { BodyY = 0.065, Pitch = 0, Head = new(0.08, 0.01, 0), HeadPitch = -20, EarTilt = 40, TailAngle = -70, FrontLeft = new(0.03, 0), FrontRight = new(0.03, 0), HindLeft = new(0, 0), HindRight = new(0, 0), Puff = 1.12 }),

        ("deer", "walk",
            Deer with { Head = new(0.28, 0.19, 0), HeadPitch = -5, FrontLeft = new(0.1, 0.03), FrontRight = new(-0.08, 0), HindLeft = new(-0.08, 0), HindRight = new(0.1, 0.03) },
            Deer with { BodyY = 0.405, Head = new(0.28, 0.21, 0), HeadPitch = 5, FrontLeft = new(-0.08, 0), FrontRight = new(0.1, 0.03), HindLeft = new(0.1, 0.03), HindRight = new(-0.08, 0) }),
        ("deer", "graze",
            Deer with { Head = new(0.27, -0.27, 0), HeadPitch = -55, EarTilt = 30, FrontLeft = new(0.06, 0), FrontRight = new(-0.04, 0) },
            Deer with { Head = new(0.26, -0.28, 0), HeadPitch = -60, EarTilt = 5, FrontLeft = new(0.06, 0), FrontRight = new(-0.04, 0) }),
        ("deer", "alert",
            Deer with { Head = new(0.28, 0.24, 0), HeadPitch = 10, EarTilt = 0 },
            Deer with { Head = new(0.29, 0.25, 0), HeadPitch = 15, EarTilt = -25 }),
        ("deer", "rest",
            Deer with { BodyY = 0.115, Head = new(0.27, 0.17, 0), HeadPitch = 5, EarTilt = 20, FrontLeft = new(0.15, 0), FrontRight = new(0.15, 0), HindLeft = new(-0.05, 0), HindRight = new(-0.05, 0) },
            Deer with { BodyY = 0.115, Head = new(0.25, 0.07, 0), HeadPitch = -15, EarTilt = 70, FrontLeft = new(0.15, 0), FrontRight = new(0.15, 0), HindLeft = new(-0.05, 0), HindRight = new(-0.05, 0), Puff = 1.06 }),
    ];

    public static Mesh Build(QuadrupedAnatomy a, QuadrupedPose p)
    {
        (double sin, double cos) = Math.SinCos(p.Pitch * Math.PI / 180);
        Vec World(Vec v) => new((v.X * cos) - (v.Y * sin), (v.X * sin) + (v.Y * cos) + p.BodyY, v.Z);
        Mesh Place(Mesh m) => m.RotatedZ(p.Pitch).Moved(0, p.BodyY, 0);

        var mesh = new Mesh();
        Rgb shadow = a.Dark.Mix("#3A2A2A", 0.5);
        mesh.Add(Place(Blob(0, 0, 0, a.Body.X * p.Puff, a.Body.Y * p.Puff, a.Body.Z * p.Puff, a.Coat, 0, 0, 3, 0.05, false, shadow, "#F2E6DC")));

        double legZ = a.Body.Z * 0.65;
        foreach ((double x, double z, Foot foot) in new[] { (a.ShoulderX, legZ, p.FrontLeft), (a.ShoulderX, -legZ, p.FrontRight), (a.HipX, legZ, p.HindLeft), (a.HipX, -legZ, p.HindRight) })
        {
            Vec top = World(new Vec(x, -a.Body.Y * 0.45, z));
            mesh.Add(Limb(top, new Vec(top.X + foot.Dx, foot.Lift, z), a.LegRadius, a.LegRadius * 0.75, 3, a.Coat.Shade(0.9), a.Dark));
        }

        if (a.Haunch is Vec haunch)
        {
            foreach (double z in new[] { legZ * 1.1, -legZ * 1.1 })
            {
                mesh.Add(Place(Blob(a.HipX, -a.Body.Y * 0.05, z, haunch.X, haunch.Y, haunch.Z, a.Coat.Shade(0.95), -1, 0, 11, 0.05, false, shadow, "#F2E6DC")));
            }
        }

        mesh.Add(Place(Limb(a.Neck, p.Head, a.HeadSize.Y * 0.9, a.HeadSize.Y * 0.7, 4, a.Coat.Shade(0.95))));
        mesh.Add(Place(HeadMesh(a, p).RotatedZ(p.HeadPitch).Moved(p.Head.X, p.Head.Y, p.Head.Z)));

        Mesh tail = Blob(0, a.TailSize.Y, 0, a.TailSize.X, a.TailSize.Y, a.TailSize.Z, a.TailColour, a.TailDetail, 0, 13, 0.05, true, shadow, "#F2E6DC");
        mesh.Add(Place(tail.RotatedZ(p.TailAngle).Moved(a.TailBase.X, a.TailBase.Y, a.TailBase.Z)));

        if (p.Held is Vec held)
        {
            mesh.Add(Place(Blob(held.X, held.Y, held.Z, 0.028, 0.028, 0.028, "#6B4A2F", -1, 0, 17, 0.05, true)));
        }

        return mesh;
    }

    private static Mesh HeadMesh(QuadrupedAnatomy a, QuadrupedPose p)
    {
        Vec h = a.HeadSize;
        var mesh = new Mesh();
        mesh.Add(Blob(0, 0, 0, h.X, h.Y, h.Z, a.Coat, -1, 0, 7, 0.05, true, a.Dark, "#F2E6DC"));
        mesh.Add(Limb(new Vec(h.X * 0.6, -h.Y * 0.15, 0), new Vec(h.X * 1.35, -h.Y * 0.35, 0), h.Y * 0.6, h.Y * 0.35, 4, a.Light, a.Dark, 45));
        double tilt = p.EarTilt * Math.PI / 180;
        foreach (double side in new[] { 1.0, -1.0 })
        {
            var baseAt = new Vec(-h.X * 0.2, h.Y * 0.7, side * h.Z * 0.6);
            Vec along = new Vec(-Math.Sin(tilt), Math.Cos(tilt), side * 0.25).Normalized();
            mesh.Add(Limb(baseAt, baseAt + (along * a.EarLength), h.Y * 0.6, h.Y * 0.2, 3, a.Coat.Shade(0.95)));
            if (a.Antlers)
            {
                var root = new Vec(-h.X * 0.1, h.Y * 0.8, side * h.Z * 0.5);
                var tip = new Vec(root.X - 0.04, root.Y + 0.14, root.Z + (side * 0.05));
                Vec fork = root + ((tip - root) * 0.5);
                mesh.Add(Limb(root, tip, 0.012, 0, 3, "#D9CDB4"), Limb(fork, new Vec(fork.X + 0.06, fork.Y + 0.07, fork.Z + (side * 0.02)), 0.009, 0, 3, "#D9CDB4"));
            }
        }

        return mesh;
    }
}

internal sealed record HedgehogPose
{
    public double BodyY { get; init; } = 0.065;

    public Vec Head { get; init; } = new(0.12, 0.04, 0);

    public double HeadPitch { get; init; }

    public Foot FrontLeft { get; init; }

    public Foot FrontRight { get; init; }

    public Foot HindLeft { get; init; }

    public Foot HindRight { get; init; }

    public bool Curled { get; init; }

    public double SpikeLength { get; init; } = 0.045;
}

internal static class HedgehogRig
{
    private static readonly Rgb Coat = "#5A4636";
    private static readonly Rgb Tip = "#8A7461";
    private static readonly Rgb Face = "#B79B86";

    private static readonly HedgehogPose Walk = new() { FrontLeft = new(0.04, 0.012), FrontRight = new(-0.03, 0), HindLeft = new(-0.03, 0), HindRight = new(0.04, 0.012) };
    private static readonly HedgehogPose Ball = new() { BodyY = 0.07, Curled = true, Head = new(0.1, 0.035, 0), HeadPitch = -20 };

    public static IReadOnlyList<(string Activity, HedgehogPose A, HedgehogPose B)> Poses { get; } =
    [
        ("walk", Walk, Walk with { BodyY = 0.06, FrontLeft = new(-0.03, 0), FrontRight = new(0.04, 0.012), HindLeft = new(0.04, 0.012), HindRight = new(-0.03, 0) }),
        ("sniff",
            Walk with { Head = new(0.12, 0.07, 0), HeadPitch = 20, FrontLeft = new(0.02, 0), FrontRight = new(0.02, 0), HindLeft = new(0, 0), HindRight = new(0, 0) },
            Walk with { Head = new(0.115, 0.09, 0), HeadPitch = 35, FrontLeft = new(0.02, 0), FrontRight = new(0.02, 0), HindLeft = new(0, 0), HindRight = new(0, 0) }),
        ("curl", Ball, Ball with { SpikeLength = 0.055, Head = new(0.095, 0.03, 0), HeadPitch = -30 }),
    ];

    public static Mesh Build(HedgehogPose p)
    {
        var mesh = new Mesh();
        Vec radii = p.Curled ? new Vec(0.085, 0.07, 0.085) : new Vec(0.1, 0.06, 0.07);
        var centre = new Vec(0, p.BodyY + (p.Curled ? 0 : 0.0), 0);
        mesh.Add(Blob(centre, radii, Coat, 0, 0, 5, 0.05, false, "#2B2018", "#B8A58F"));

        (double Elevation, double Step, double From)[] rings = p.Curled
            ? [(10, 45, 0), (45, 60, 30), (75, 120, 0), (90, 360, 0)]
            : [(30, 40, 60), (65, 60, 60), (90, 360, 0)];
        int index = 0;
        foreach ((double elevation, double step, double from) in rings)
        {
            double el = elevation * Math.PI / 180;
            double range = p.Curled ? 360 : 240;
            for (double az = from; az < from + range - 0.01; az += step)
            {
                double t = az * Math.PI / 180;
                var direction = new Vec(Math.Cos(el) * Math.Cos(t) / radii.X, Math.Sin(el) / radii.Y, Math.Cos(el) * Math.Sin(t) / radii.Z).Normalized();
                var surface = new Vec(centre.X + (radii.X * Math.Cos(el) * Math.Cos(t)), centre.Y + (radii.Y * Math.Sin(el)), centre.Z + (radii.Z * Math.Cos(el) * Math.Sin(t)));
                mesh.Add(Limb(surface - (direction * 0.01), surface + (direction * p.SpikeLength), 0.02, 0, 3, index++ % 2 == 0 ? Coat.Shade(1.05) : Tip));
                if (step >= 360)
                {
                    break;
                }
            }
        }

        Mesh head = new Mesh()
            .Add(Blob(0, 0, 0, 0.055, 0.04, 0.04, Face, -1, 0, 3, 0.04, true, "#6B5A4E", "#F2E6DC"))
            .Add(Limb(new Vec(0.05, -0.005, 0), new Vec(0.09, -0.015, 0), 0.015, 0.008, 3, "#2B2420"));
        mesh.Add(head.RotatedZ(p.HeadPitch).Moved(p.Head.X, p.Head.Y, p.Head.Z));

        if (!p.Curled)
        {
            foreach ((double x, double z, Foot foot) in new[] { (0.06, 0.045, p.FrontLeft), (0.06, -0.045, p.FrontRight), (-0.06, 0.045, p.HindLeft), (-0.06, -0.045, p.HindRight) })
            {
                mesh.Add(Limb(new Vec(x, p.BodyY - 0.025, z), new Vec(x + foot.Dx, foot.Lift, z), 0.02, 0.016, 3, Face.Shade(0.9)));
            }
        }

        return mesh;
    }
}
