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

        // Compute perpendicular distance first, avoiding cancellation in b² - 4ac.
        double x = (double)center.X - from.X, y = (double)center.Y - from.Y;
        double dx = (double)to.X - from.X, dy = (double)to.Y - from.Y;
        double r2 = (double)radius * radius;
        if (x * x + y * y <= r2) return true;
        double length2 = dx * dx + dy * dy;
        if (length2 == 0) return false;
        double cross = x * dy - y * dx;
        double chord2 = r2 - cross * cross / length2;
        if (chord2 < 0) return false;
        double t = (x * dx + y * dy - Math.Sqrt(chord2 * length2)) / length2;
        if (t < 0 || t > 1) return false;
        tHit = (float)t;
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
        out PortalTransitResult result,
        ReadOnlySpan<WindowRect> obstacles = default)
    {
        result = default;
        if (!portals.IsPairActive || !IsFinite(from) || !IsFinite(to) || !IsFinite(velocity) || !double.IsFinite(now))
            return false;
        if (now < lastTeleportTime + CooldownSeconds)
            return false;

        float radius = float.IsFinite(portals.Radius)
            ? Math.Clamp(portals.Radius, MinRadius, MaxRadius)
            : DefaultRadius;

        var blue = portals.Blue!.Value;
        var orange = portals.Orange!.Value;
        if (!IsFinite(blue.Position) || !IsFinite(orange.Position) ||
            bounds.Clamp(blue.Position) != blue.Position || bounds.Clamp(orange.Position) != orange.Position)
            return false;
        double speedSq = (double)velocity.X * velocity.X + (double)velocity.Y * velocity.Y;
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
            dir = velocity * (float)(1 / Math.Sqrt(speedSq));
        else if (Vector2.DistanceSquared(from, to) > 1e-6f)
            dir = Vector2.Normalize(to - from);
        else
            dir = Vector2.UnitY;

        float exitSpeed = (float)Math.Min(Math.Sqrt(speedSq), MaxExitSpeed);
        float clearance = radius + ExitClearance;
        Vector2 preferred = exitNode.Position + dir * clearance;
        Vector2 exitPosition = bounds.Clamp(preferred);
        if (!Clear(exitPosition, entryNode.Position, exitNode.Position, radius, obstacles))
        {
            // Slide along a clipped edge, then sample a bounded set of alternative
            // directions. A completely buried portal must not jump through a window.
            Vector2 tangent = new(-dir.Y, dir.X);
            bool found = false;
            int first = exitPosition == preferred ? 2 : 0;
            for (int i = first; i < 18; i++)
            {
                float angle = (i - 2) * MathF.Tau / 16;
                Vector2 candidate = i < 2
                    ? exitPosition + tangent * (i == 0 ? clearance : -clearance)
                    : exitNode.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * clearance;
                candidate = bounds.Clamp(candidate);
                if (!Clear(candidate, entryNode.Position, exitNode.Position, radius, obstacles)) continue;
                dir = i < 2 ? (i == 0 ? tangent : -tangent) : Vector2.Normalize(candidate - exitNode.Position);
                exitPosition = candidate;
                found = true;
                break;
            }
            if (!found) return false;
        }
        Vector2 exitVelocity = dir * exitSpeed;
        Vector2 entryContact = Vector2.Lerp(from, to, bestT);

        lastTeleportTime = now;
        result = new PortalTransitResult(entryContact, exitPosition, exitVelocity, entryNode.Kind);
        return true;
    }

    private static bool Clear(Vector2 point, Vector2 entry, Vector2 exit, float radius,
        ReadOnlySpan<WindowRect> obstacles)
    {
        Vector2 pixel = new(MathF.Round(point.X), MathF.Round(point.Y));
        if (Vector2.DistanceSquared(point, exit) <= radius * radius ||
            Vector2.DistanceSquared(point, entry) <= radius * radius ||
            Vector2.DistanceSquared(pixel, exit) <= radius * radius ||
            Vector2.DistanceSquared(pixel, entry) <= radius * radius) return false;
        foreach (var window in obstacles)
            if (!window.IsField && (window.Covers(point) || window.Covers(pixel))) return false;
        return true;
    }

    private static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}
