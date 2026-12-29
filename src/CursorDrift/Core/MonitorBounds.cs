using System;
using System.Collections.Generic;
using System.Numerics;

namespace CursorDrift.Core;

// Like Win32 RECT, Right and Bottom are exclusive. Cursor positions are pixel centers.
internal readonly record struct MonitorRect(int Left, int Top, int Right, int Bottom)
{
    internal Vector2 Min => new(Left, Top);
    internal Vector2 Max => new(Right - 1, Bottom - 1);
}

internal readonly record struct WallImpact(
    Vector2 Position,
    Vector2 Inward,
    Vector2 Incoming,
    Vector2 EdgeStart = default,
    Vector2 EdgeEnd = default,
    long WindowId = 0)
{
    internal bool HasWindowEdge => EdgeStart != EdgeEnd;
}

internal sealed class MonitorBounds
{
    private readonly MonitorRect[] _areas;
    private readonly MonitorRect[] _screens;
    internal ReadOnlySpan<MonitorRect> Screens => _screens;

    public MonitorBounds(params MonitorRect[] monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        if (monitors.Length == 0 || Array.Exists(monitors, r => r.Right <= r.Left || r.Bottom <= r.Top))
            throw new ArgumentException("Expected at least one nonempty display.", nameof(monitors));

        // Connect adjacent pixel centers across a seam, only over its shared span.
        // Including the horizontal joins in the vertical pass fills four-way junctions.
        _screens = (MonitorRect[])monitors.Clone();
        var areas = new List<MonitorRect>(monitors);
        foreach (var a in monitors)
        foreach (var b in monitors)
        {
            if (a.Right != b.Left) continue;
            int top = Math.Max(a.Top, b.Top), bottom = Math.Min(a.Bottom, b.Bottom);
            if (top < bottom)
                areas.Add(new(a.Right - 1, top, b.Left + 1, bottom));
        }

        int count = areas.Count;
        for (int i = 0; i < count; i++)
        for (int j = 0; j < count; j++)
        {
            var a = areas[i];
            var b = areas[j];
            if (a.Bottom != b.Top) continue;
            int left = Math.Max(a.Left, b.Left), right = Math.Min(a.Right, b.Right);
            if (left < right)
                areas.Add(new(left, a.Bottom - 1, right, b.Top + 1));
        }
        _areas = areas.ToArray();
    }

    public Vector2 Clamp(Vector2 point)
    {
        var closest = _areas[0].Min;
        float best = float.PositiveInfinity;
        foreach (var area in _areas)
        {
            var candidate = Vector2.Clamp(point, area.Min, area.Max);
            if (candidate == point) return point;
            float distance = Vector2.DistanceSquared(candidate, point);
            if (distance < best)
                (closest, best) = (candidate, distance);
        }
        return closest;
    }

    public Vector2 Move(Vector2 start, Vector2 displacement, ref Vector2 velocity, float elasticity,
        Action<WallImpact>? onImpact = null)
    {
        var position = Clamp(start);
        if (!IsFinite(start) || !IsFinite(displacement) || !IsFinite(velocity) || !float.IsFinite(elasticity))
        {
            velocity = Vector2.Zero;
            return position;
        }

        float rebound = -Math.Clamp(elasticity, 0f, 1f);
        var target = position + displacement;
        bool atEnd = false;
        // Sweep the entire segment so even a high-speed throw can't skip a desktop gap.
        // Bound the work for degenerate layouts (e.g. a single-pixel display).
        for (int budget = 16 * (_areas.Length + 1); budget > 0; budget--)
        {
            float advance = 0;
            var next = position;
            bool blockedX = true, blockedY = true;
            foreach (var area in _areas)
            {
                var min = area.Min;
                var max = area.Max;
                if (Vector2.Clamp(position, min, max) != position) continue;

                float tx = ExitTime(position.X, displacement.X, min.X, max.X);
                float ty = ExitTime(position.Y, displacement.Y, min.Y, max.Y);
                blockedX &= tx <= 0;
                blockedY &= ty <= 0;
                float exit = MathF.Min(tx, ty);
                if (exit > 1 || (atEnd && exit > 0))
                    return Vector2.Clamp(target, min, max);
                if (exit <= advance) continue;

                // Snap exactly to the exiting face, avoiding float error at a seam.
                advance = exit;
                next = Vector2.Clamp(position + displacement * exit, min, max);
                if (tx == exit) next.X = displacement.X > 0 ? max.X : min.X;
                if (ty == exit) next.Y = displacement.Y > 0 ? max.Y : min.Y;
            }

            if (advance > 0)
            {
                position = next;
                // Preserve the endpoint through joins. Repeated time subtraction
                // can otherwise miss an exact hit on the far screen by one ULP.
                atEnd = advance == 1;
                if (!atEnd) displacement = target - position;
                continue;
            }

            // No containing area accepts this direction. At a reentrant corner
            // each axis may be open separately while the diagonal is blocked.
            if (!blockedX && !blockedY) blockedX = blockedY = true;
            if (onImpact is not null)
            {
                // Only the incoming velocity perpendicular to the wall drives a hit.
                // A shared display seam never enters this branch.
                var inward = new Vector2(blockedX ? -velocity.X : 0, blockedY ? -velocity.Y : 0);
                float speed = inward.Length();
                if (speed > 0) onImpact(new(position, inward / speed, velocity));
            }
            var scale = new Vector2(blockedX ? rebound : 1, blockedY ? rebound : 1);
            velocity *= scale;
            if (atEnd) return position;
            displacement *= scale;
            target = position + displacement;
        }

        velocity = Vector2.Zero;
        return position;
    }

    internal bool TryFirstWallHit(Vector2 start, Vector2 displacement,
        out float tHit, out Vector2 hitPosition, out bool blockedX, out bool blockedY)
    {
        tHit = 1f;
        hitPosition = Clamp(start);
        blockedX = blockedY = false;
        if (!IsFinite(start) || !IsFinite(displacement) || displacement == Vector2.Zero)
            return false;

        var position = hitPosition;
        var target = position + displacement;
        var remaining = displacement;
        float covered = 0f;
        bool atEnd = false;
        for (int budget = 16 * (_areas.Length + 1); budget > 0; budget--)
        {
            float advance = 0f;
            var next = position;
            bool bX = true, bY = true;
            foreach (var area in _areas)
            {
                var min = area.Min;
                var max = area.Max;
                if (Vector2.Clamp(position, min, max) != position) continue;

                float tx = ExitTime(position.X, remaining.X, min.X, max.X);
                float ty = ExitTime(position.Y, remaining.Y, min.Y, max.Y);
                bX &= tx <= 0;
                bY &= ty <= 0;
                float exit = MathF.Min(tx, ty);
                if (exit > 1 || (atEnd && exit > 0))
                    return false;
                if (exit <= advance) continue;

                advance = exit;
                next = Vector2.Clamp(position + remaining * exit, min, max);
                if (tx == exit) next.X = remaining.X > 0 ? max.X : min.X;
                if (ty == exit) next.Y = remaining.Y > 0 ? max.Y : min.Y;
            }

            if (advance > 0)
            {
                covered += (1f - covered) * advance;
                position = next;
                atEnd = advance == 1;
                if (!atEnd) remaining = target - position;
                continue;
            }

            if (!bX && !bY) bX = bY = true;
            tHit = Math.Clamp(covered, 0f, 1f);
            hitPosition = position;
            blockedX = bX;
            blockedY = bY;
            return true;
        }
        return false;
    }

    private static float ExitTime(float p, float d, float min, float max) =>
        d == 0 ? float.PositiveInfinity : ((d > 0 ? max : min) - p) / d;

    private static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}
