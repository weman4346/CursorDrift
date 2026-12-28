using System.Diagnostics;
using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Physics;

internal struct FixedStepClock
{
    internal const double Step = 1.0 / 120;
    private double _remainder;

    internal double UntilNext => Step - _remainder;

    internal int Advance(double elapsed)
    {
        _remainder += Math.Clamp(elapsed, 0, 0.05);
        int steps = (int)(_remainder / Step);
        _remainder -= steps * Step;
        return steps;
    }
}

// A complete (dx,dy) pair is drained once, even if a packet arrives mid-step.
internal sealed class MouseDelta
{
    private long _counts;

    internal void Add(int dx, int dy)
    {
        long before, after;
        do
        {
            before = Interlocked.Read(ref _counts);
            int x = unchecked((int)before + dx);
            int y = unchecked((int)(before >> 32) + dy);
            after = ((long)y << 32) | (uint)x;
        } while (Interlocked.CompareExchange(ref _counts, after, before) != before);
    }

    internal Vector2 Drain()
    {
        long counts = Interlocked.Exchange(ref _counts, 0);
        return new((int)counts, (int)(counts >> 32));
    }
}

internal sealed record PhysicsFrame(Vector2 Position, Vector2 Velocity, Vector2? Anchor);

internal sealed class PhysicsEngine(Action frameReady)
{
    // Replacing a session also discards its pending deltas, velocity and output.
    // Only the physics thread touches Mode after the initial publication.
    private sealed class Session(ModeKind kind, MonitorBounds bounds, Vector2 position)
    {
        internal readonly MonitorBounds Bounds = bounds;
        internal readonly MouseDelta Input = new();
        internal readonly IPhysicsMode Mode = CreateMode(kind, position);
        internal readonly MotionTrace Trace = new(kind, bounds, position);
        internal volatile PhysicsFrame? Latest;

        private static IPhysicsMode CreateMode(ModeKind kind, Vector2 position)
        {
            IPhysicsMode mode = kind switch
            {
                ModeKind.IceDrift => new IceDrift(),
                ModeKind.SpringCursor => new SpringCursor(),
                ModeKind.GravityBounce => new GravityBounce(),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            mode.Reset(position);
            return mode;
        }
    }

    private volatile Session? _session;
    private volatile bool _stopped;
    private long _heartbeat;
    private (int X, int Y) _lastOutput;

    internal readonly ManualResetEvent StopSignal = new(false);
    internal readonly ManualResetEvent Ready = new(false);
    internal bool Stopped => _stopped;
    internal bool Active => !_stopped && _session is not null;
    internal long Heartbeat => Interlocked.Read(ref _heartbeat);
    internal PhysicsFrame? Latest => _stopped ? null : _session?.Latest;
    internal MotionTrace? Trace => _stopped ? null : _session?.Trace;

    internal void Activate(ModeKind kind, MonitorBounds bounds, Vector2 position)
    {
        if (_stopped) return;
        position = bounds.Clamp(position);
        _lastOutput = Pixels(position);
        _session = new Session(kind, bounds, position);
    }

    internal void AddInput(int x, int y) => _session?.Input.Add(x, y);
    internal void Pause() => _session = null;

    internal void RequestStop()
    {
        _stopped = true;
        StopSignal.Set();
    }

    // Runs on the input thread, serialized with pause, resume and mode changes.
    // Even delayed notifications can only output the current session's last frame.
    internal bool TryTakePosition(out (int X, int Y) pixels)
    {
        var frame = Latest;
        pixels = frame is null ? default : Pixels(frame.Position);
        if (frame is null || _lastOutput == pixels) return false;
        _lastOutput = pixels;
        return !_stopped;
    }

    private static (int, int) Pixels(Vector2 p) => ((int)MathF.Round(p.X), (int)MathF.Round(p.Y));

    internal void Advance(int steps) => Advance(steps, MotionTrace.Now);

    internal void Advance(int steps, double now)
    {
        var session = _session;
        if (session is null || steps <= 0 || _stopped) return;

        var mode = session.Mode;
        Vector2 before = mode.Position;
        Vector2 input = session.Input.Drain() / steps;
        for (int i = 0; i < steps; i++)
        {
            if (_stopped || _session != session) return;
            session.Trace.BeginStep(now - (steps - 1 - i) * FixedStepClock.Step);
            mode.Step(input, (float)FixedStepClock.Step, PhysicsSettings.Default, session.Bounds,
                session.Trace.OnImpact);
            session.Trace.FinishStep(mode);
        }
        if (session.Latest is { } previous && before == mode.Position &&
            previous.Velocity == mode.Velocity && previous.Anchor == mode.Anchor) return;

        session.Latest = new PhysicsFrame(mode.Position, mode.Velocity, mode.Anchor);
        if (!_stopped && _session == session && Pixels(before) != Pixels(mode.Position))
            frameReady();
    }

    internal void Run()
    {
        using var timer = new HighResolutionTimer();
        WaitHandle[] handles = [StopSignal, timer];
        var clock = new FixedStepClock();
        long last = Stopwatch.GetTimestamp();
        Interlocked.Exchange(ref _heartbeat, Environment.TickCount64);
        Ready.Set();
        while (!_stopped)
        {
            long now = Stopwatch.GetTimestamp();
            Interlocked.Exchange(ref _heartbeat, Environment.TickCount64);
            int steps = clock.Advance(Stopwatch.GetElapsedTime(last, now).TotalSeconds);
            last = now;
            Advance(steps);
            double remaining = clock.UntilNext - Stopwatch.GetElapsedTime(now).TotalSeconds;
            if (remaining <= 0) continue;
            timer.Arm(remaining);
            if (WaitHandle.WaitAny(handles) == 0) break;
        }
    }
}
