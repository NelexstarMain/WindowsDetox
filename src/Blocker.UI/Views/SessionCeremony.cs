using Avalonia;
using Blocker.UI.Controls;

namespace Blocker.UI.Views;

/// <summary>What the session card is doing.</summary>
internal enum SessionAct
{
    /// <summary>At rest without a session.</summary>
    Idle,

    /// <summary>At rest while a session runs.</summary>
    Running,

    /// <summary>A session starts: the mist rolls in, the ticks light up one after another and the arc sweeps in.</summary>
    Start,

    /// <summary>The page opens while a session already runs: only the arc sweeps in, quickly.</summary>
    Open,

    /// <summary>A session ends: the mist parts and lifts, the arc runs home.</summary>
    End,

    /// <summary>An emergency pass begins: the mist thins for a moment and the arc swells once.</summary>
    Pause,

    /// <summary>Blocking resumes: a veil of mist closes and the arc draws together once.</summary>
    Resume,
}

/// <summary>Everything that moves on the session card at one moment.</summary>
/// <param name="Sweep">Share of the arc that is drawn.</param>
/// <param name="Bead">Size of the bead at the arc's end; one at rest.</param>
/// <param name="Wave">How far round the dial the ticks are lit, in turns; a little over one when all are.</param>
/// <param name="Lit">How much the lit ticks look like those of a running session.</param>
/// <param name="Glow">Brightness of the light at the front of the wave.</param>
/// <param name="Ripple">How far the ring that leaves the bead has spread; nothing shows at zero and one.</param>
/// <param name="Swell">Extra width of the arc: positive swells, negative draws together.</param>
/// <param name="Haze">Haze over the middle of the landscape; one at rest.</param>
/// <param name="Bank">Opacity of the two banks of mist.</param>
/// <param name="Wisps">Opacity of the wisps in front of them.</param>
/// <param name="Spread">How far the banks are apart: zero covers the card, one leaves it free.</param>
/// <param name="Lift">How far the mist has risen.</param>
internal readonly record struct SessionPose(
    double Sweep,
    double Bead,
    double Wave,
    double Lit,
    double Glow,
    double Ripple,
    double Swell,
    double Haze,
    double Bank,
    double Wisps,
    double Spread,
    double Lift)
{
    /// <summary>The wave that has passed every tick.</summary>
    public const double FullWave = 1.04;

    /// <summary>The card at rest without a session.</summary>
    public static readonly SessionPose Idle = new() { Haze = 1 };

    /// <summary>The card at rest while a session runs.</summary>
    public static readonly SessionPose Running = new() { Sweep = 1, Bead = 1, Wave = FullWave, Lit = 1, Haze = 1 };

    /// <summary>Mixes two poses.</summary>
    /// <param name="from">The pose at zero.</param>
    /// <param name="to">The pose at one.</param>
    /// <param name="share">Share of <paramref name="to"/>.</param>
    /// <returns>The pose between them.</returns>
    public static SessionPose Mix(in SessionPose from, in SessionPose to, double share) => new(
        double.Lerp(from.Sweep, to.Sweep, share),
        double.Lerp(from.Bead, to.Bead, share),
        double.Lerp(from.Wave, to.Wave, share),
        double.Lerp(from.Lit, to.Lit, share),
        double.Lerp(from.Glow, to.Glow, share),
        double.Lerp(from.Ripple, to.Ripple, share),
        double.Lerp(from.Swell, to.Swell, share),
        double.Lerp(from.Haze, to.Haze, share),
        double.Lerp(from.Bank, to.Bank, share),
        double.Lerp(from.Wisps, to.Wisps, share),
        double.Lerp(from.Spread, to.Spread, share),
        double.Lerp(from.Lift, to.Lift, share));

    /// <summary>The pose of an act after some time; every act ends exactly in a pose of rest.</summary>
    /// <param name="act">The act.</param>
    /// <param name="time">Seconds since it began.</param>
    /// <returns>The pose.</returns>
    public static SessionPose At(SessionAct act, double time)
    {
        if (time >= SessionCeremony.Length(act).TotalSeconds)
        {
            return act is SessionAct.Idle or SessionAct.End ? Idle : Running;
        }

        return act switch
        {
            SessionAct.Start => new SessionPose(
                Sweep: Smooth(0.14, 1.12, time),
                Bead: (1.25 * Smooth(0.08, 0.3, time)) - (0.37 * Smooth(1.02, 1.2, time)) + (0.12 * Smooth(1.2, 1.42, time)),
                Wave: FullWave * Smooth(0, 1.04, time),
                Lit: 1,
                Glow: Smooth(0, 0.16, time) * Smooth(1.02, 0.84, time),
                Ripple: Smooth(1.1, 1.85, time),
                Swell: 0,
                Haze: Smooth(0.24, 0, time) + Smooth(0.55, 1.05, time),
                Bank: Smooth(1.55, 0.8, time),
                Wisps: Smooth(1.6, 0.85, time),
                Spread: 0.92 * Math.Pow(1 - Math.Clamp(time / 1.2, 0, 1), 1.7),
                Lift: 0.55 * Smooth(0.5, 1.7, time)),
            SessionAct.Open => Running with { Sweep = Motion.EaseOut(time / 0.48), Bead = Smooth(0, 0.2, time) },
            SessionAct.End => new SessionPose(
                Sweep: Smooth(0.78, 0, time),
                Bead: Smooth(0.92, 0.7, time),
                Wave: FullWave,
                Lit: Smooth(1.05, 0.2, time),
                Glow: 0,
                Ripple: Smooth(0.72, 1.4, time),
                Swell: 0,
                Haze: Smooth(0.5, 0.12, time) + Smooth(0.95, 1.5, time),
                Bank: 0.9 * Smooth(0, 0.24, time) * Smooth(1.3, 0.55, time),
                Wisps: Smooth(0, 0.3, time) * Smooth(1.4, 0.7, time),
                Spread: 0.95 * Smooth(0.08, 1.25, time),
                Lift: Smooth(0.05, 1.5, time)),
            SessionAct.Pause => Running with
            {
                Swell = Pulse(0, 0.9, time),
                Haze = 1 - Pulse(0, 1, time),
                Wisps = 0.75 * Pulse(0, 1, time),
                Spread = 0.5 * Smooth(0, 1, time),
                Lift = Smooth(0, 1, time),
            },
            SessionAct.Resume => Running with
            {
                Swell = -Pulse(0.1, 0.75, time),
                Bank = 0.7 * Pulse(0, 0.9, time),
                Wisps = 0.6 * Pulse(0, 0.9, time),
                Spread = 0.55 * Smooth(0.6, 0, time),
            },
            SessionAct.Idle => Idle,
            _ => Running,
        };
    }

    /// <summary>A soft step from zero to one between two moments; with the later one first it steps down.</summary>
    /// <param name="from">Where it is zero.</param>
    /// <param name="to">Where it is one.</param>
    /// <param name="value">The moment.</param>
    /// <returns>Zero to one.</returns>
    public static double Smooth(double from, double to, double value)
    {
        double share = Math.Clamp((value - from) / (to - from), 0, 1);
        return share * share * (3 - (2 * share));
    }

    private static double Pulse(double from, double to, double value)
    {
        double wave = Math.Sin(Math.PI * Math.Pow(Math.Clamp((value - from) / (to - from), 0, 1), 0.8));
        return wave * wave;
    }
}

/// <summary>
/// Plays the acts of the session card. An act that begins while another still runs takes over within a quarter of a second, during which
/// the older one keeps moving underneath, so nothing jumps and nothing stops dead.
/// </summary>
internal sealed class SessionCeremony : AvaloniaObject
{
    private const double Takeover = 0.28;

    private static readonly StyledProperty<double> ClockProperty = AvaloniaProperty.Register<SessionCeremony, double>("Clock");

    private readonly List<(SessionAct Act, double Since)> _acts = [(SessionAct.Idle, 0)];

    static SessionCeremony() => ClockProperty.Changed.AddClassHandler<SessionCeremony>((ceremony, _) => ceremony.Step());

    /// <summary>Raised whenever <see cref="Pose"/> changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the act that plays or played last.</summary>
    public SessionAct Act => _acts[^1].Act;

    /// <summary>Gets what to draw now.</summary>
    public SessionPose Pose { get; private set; } = SessionPose.Idle;

    /// <summary>Gets how long an act takes.</summary>
    /// <param name="act">The act.</param>
    /// <returns>Its duration.</returns>
    public static TimeSpan Length(SessionAct act) => TimeSpan.FromSeconds(act switch
    {
        SessionAct.Start => 1.6,
        SessionAct.Open => 0.48,
        SessionAct.End => 1.5,
        SessionAct.Pause => 1,
        SessionAct.Resume => 0.9,
        _ => 0,
    });

    /// <summary>Begins an act now.</summary>
    /// <param name="act">The act; one of rest is shown at once.</param>
    public void Play(SessionAct act)
    {
        Motion.Stop(this, ClockProperty);
        double now = GetValue(ClockProperty);
        TimeSpan length = Length(act);
        if (length == TimeSpan.Zero || Pose == SessionPose.Idle || Pose == SessionPose.Running)
        {
            _acts.Clear();
        }

        _acts.Add((act, now));
        _ = Motion.Tween(this, ClockProperty, now, now + length.TotalSeconds, length, static share => share, hold: true);
        Step();
    }

    private void Step()
    {
        double now = GetValue(ClockProperty);
        int covered = _acts.FindLastIndex(act => now - act.Since >= Takeover);
        if (covered > 0)
        {
            _acts.RemoveRange(0, covered);
        }

        SessionPose pose = SessionPose.At(_acts[0].Act, now - _acts[0].Since);
        foreach ((SessionAct act, double since) in _acts.Skip(1))
        {
            pose = SessionPose.Mix(pose, SessionPose.At(act, now - since), SessionPose.Smooth(0, Takeover, now - since));
        }

        Pose = pose;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
