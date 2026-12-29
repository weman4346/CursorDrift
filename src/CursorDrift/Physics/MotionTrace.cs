using System.Diagnostics;
using System.Numerics;
using System.Threading.Channels;
using CursorDrift.Core;

namespace CursorDrift.Physics;

// A reflection splits a step into two segments at the actual point of contact.
// Glancing blows need both the full velocity for the trail and its normal
// component for the burst.
internal readonly record struct MotionSample(double Time, Vector2 From, Vector2 To,
    Vector2 Velocity, Vector2? Anchor, Vector2 Inward,
    Vector2 EdgeStart = default, Vector2 EdgeEnd = default, long WindowId = 0,
    bool IsTeleport = false, PortalKind PortalEntry = default)
{
    internal float Speed => Velocity.Length();
    internal float ImpactSpeed => -Vector2.Dot(Velocity, Inward);
    internal bool HasWindowEdge => EdgeStart != EdgeEnd;
}

internal sealed class MotionTrace
{
    internal const int Capacity = 64;
    private readonly Channel<MotionSample> _path = Channel.CreateBounded<MotionSample>(
        new BoundedChannelOptions(Capacity)
        {
            SingleReader = true, SingleWriter = true, FullMode = BoundedChannelFullMode.DropOldest
        });
    private Vector2 _last;
    private Vector2? _lastAnchor;
    private double _time;

    internal MotionTrace(ModeKind kind, MonitorBounds bounds, Vector2 start)
    {
        Kind = kind;
        Bounds = bounds;
        StartPosition = start;
        _last = start;
        OnImpact = hit => Write(hit.Position, hit.Incoming, null, hit.Inward, hit.EdgeStart, hit.EdgeEnd, hit.WindowId);
    }

    internal static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    internal volatile OrbitalFrame? Satellites;
    internal ModeKind Kind { get; }
    internal MonitorBounds Bounds { get; }
    internal Vector2 StartPosition { get; }
    internal Action<WallImpact> OnImpact { get; }
    internal bool TryRead(out MotionSample sample) => _path.Reader.TryRead(out sample);

    internal void BeginStep(double time) => _time = time;
    internal void FinishStep(IPhysicsMode mode)
    {
        if (mode.Position != _last || mode.Anchor != _lastAnchor)
            Write(mode.Position, mode.Velocity, mode.Anchor, default);
    }

    internal void OnTeleport(Vector2 entryContact, Vector2 exitPosition, PortalKind entryKind,
        Vector2 incomingVelocity, Vector2 exitVelocity, Vector2? anchor)
    {
        if (entryContact != _last)
            Write(entryContact, incomingVelocity, anchor, default);
        _path.Writer.TryWrite(new(_time, entryContact, exitPosition, exitVelocity, anchor,
            default, default, default, 0, IsTeleport: true, PortalEntry: entryKind));
        _last = exitPosition;
        _lastAnchor = anchor;
    }

    private void Write(Vector2 to, Vector2 velocity, Vector2? anchor, Vector2 inward,
        Vector2 edgeStart = default, Vector2 edgeEnd = default, long windowId = 0)
    {
        _path.Writer.TryWrite(new(_time, _last, to, velocity, anchor, inward, edgeStart, edgeEnd, windowId));
        _last = to;
        _lastAnchor = anchor;
    }
}
