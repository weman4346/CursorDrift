using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Physics;

internal enum PortalKind
{
    Blue = 0,
    Orange = 1
}

internal readonly record struct PortalNode(Vector2 Position, PortalKind Kind, double BirthTime);

internal readonly record struct PortalState(
    PortalNode? Blue,
    PortalNode? Orange,
    float Radius = PortalTransit.DefaultRadius)
{
    internal int Count => (Blue.HasValue ? 1 : 0) + (Orange.HasValue ? 1 : 0);
    internal bool IsPairActive => Blue.HasValue && Orange.HasValue;
}

internal readonly record struct PortalEvent(
    double Time,
    Vector2 EntryPosition,
    Vector2 ExitPosition,
    PortalKind EntryKind,
    float Speed);

internal readonly record struct PortalTransitResult(
    Vector2 EntryContact,
    Vector2 ExitPosition,
    Vector2 ExitVelocity,
    PortalKind EntryKind);

// Paired screen portals with continuous segment-vs-disk intersection, exit clearance,
// slight exit speed capping, and a 100 ms cooldown to prevent infinite teleport loops.
internal static class PortalTransit
{
    internal const float DefaultRadius = 44f;
    internal const float MinRadius = 24f;
    internal const float MaxRadius = 80f;
    internal const double CooldownSeconds = 0.100;
    internal const float ExitClearance = 4f;
    internal const float MinTriggerSpeed = 35f;
    internal const float MaxExitSpeed = 6200f;

    internal static bool SegmentIntersectsCircle(
        Vector2 from,
        Vector2 to,
        Vector2 center,
        float radius,
        out float tHit)
    {
        tHit = 0f;
        if (!IsFinite(from) || !IsFinite(to) || !IsFinite(center) || !float.IsFinite(radius) || radius <= 0f)
            return false;

        float rSq = radius * radius;
        Vector2 f = from - center;
        if (f.LengthSquared() <= rSq)
        {
            tHit = 0f;
            return true;
        }

        Vector2 d = to - from;
        float a = d.LengthSquared();
        if (a <= 1e-8f) return false;

        float b = 2f * Vector2.Dot(f, d);
        float c = f.LengthSquared() - rSq;
        float disc = b * b - 4f * a * c;
        if (disc < 0f) return false;

        float sqrtDisc = MathF.Sqrt(disc);
        float inv2a = 0.5f / a;
        float t0 = (-b - sqrtDisc) * inv2a;
        float t1 = (-b + sqrtDisc) * inv2a;
        if (t1 < 0f || t0 > 1f) return false;

        tHit = Math.Clamp(t0, 0f, 1f);
        return true;
    }

    internal static bool TryTeleport(
        Vector2 from,
        Vector2 to,
        Vector2 velocity,
        PortalState portals,
        MonitorBounds bounds,
        double now,
        ref double lastTeleportTime,
        out PortalTransitResult result)
    {
        result = default;
        if (!portals.IsPairActive || !IsFinite(from) || !IsFinite(to) || !IsFinite(velocity) || !double.IsFinite(now))
            return false;
        if (now >= lastTeleportTime && now - lastTeleportTime < CooldownSeconds)
            return false;

        float radius = float.IsFinite(portals.Radius)
            ? Math.Clamp(portals.Radius, MinRadius, MaxRadius)
            : DefaultRadius;

        var blue = portals.Blue!.Value;
        var orange = portals.Orange!.Value;
        float speedSq = velocity.LengthSquared();
        bool slow = speedSq < MinTriggerSpeed * MinTriggerSpeed;

        bool hitBlue = SegmentIntersectsCircle(from, to, blue.Position, radius, out float tBlue) &&
            !(tBlue == 0f && slow);
        bool hitOrange = SegmentIntersectsCircle(from, to, orange.Position, radius, out float tOrange) &&
            !(tOrange == 0f && slow);

        if (!hitBlue && !hitOrange) return false;

        bool useBlue;
        float bestT;
        if (hitBlue && hitOrange)
        {
            useBlue = tBlue <= tOrange;
            bestT = useBlue ? tBlue : tOrange;
        }
        else if (hitBlue)
        {
            useBlue = true;
            bestT = tBlue;
        }
        else
        {
            useBlue = false;
            bestT = tOrange;
        }

        PortalNode entryNode = useBlue ? blue : orange;
        PortalNode exitNode = useBlue ? orange : blue;

        Vector2 dir;
        if (speedSq > 1e-4f)
            dir = velocity / MathF.Sqrt(speedSq);
        else if (Vector2.DistanceSquared(from, to) > 1e-6f)
            dir = Vector2.Normalize(to - from);
        else
            dir = Vector2.UnitY;

        float exitSpeed = MathF.Min(MathF.Sqrt(speedSq), MaxExitSpeed);
        Vector2 exitVelocity = dir * exitSpeed;
        Vector2 rawExit = exitNode.Position + dir * (radius + ExitClearance);
        Vector2 exitPosition = bounds.Clamp(rawExit);
        Vector2 entryContact = Vector2.Lerp(from, to, bestT);

        lastTeleportTime = now;
        result = new PortalTransitResult(entryContact, exitPosition, exitVelocity, entryNode.Kind);
        return true;
    }

    private static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}
