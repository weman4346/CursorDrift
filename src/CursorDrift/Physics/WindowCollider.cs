using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Physics;

// Swept point-vs-exterior-AABB collision composed with MonitorBounds.
// Cursors that start strictly inside a window pass through freely until they exit.
internal static class WindowCollider
{
    private const float Eps = 1e-5f;
    private const float MinAdvanceEps = 1e-6f;
    private const int MaxBounces = 16;
    private const int MaxZeroAdvanceHits = 3;

    private readonly record struct ObstacleHit(
        float T,
        Vector2 Position,
        Vector2 Normal,
        bool HitX,
        bool HitY,
        Vector2 EdgeStart,
        Vector2 EdgeEnd,
        long WindowId);

    internal static Vector2 Move(
        MonitorBounds bounds,
        ReadOnlySpan<WindowRect> obstacles,
        Vector2 start,
        Vector2 displacement,
        ref Vector2 velocity,
        float elasticity,
        Action<WallImpact>? onImpact = null)
    {
        if (obstacles.IsEmpty)
            return bounds.Move(start, displacement, ref velocity, elasticity, onImpact);

        var position = bounds.Clamp(start);
        if (!IsFinite(start) || !IsFinite(displacement) || !IsFinite(velocity) || !float.IsFinite(elasticity))
        {
            velocity = Vector2.Zero;
            return position;
        }

        float rebound = -Math.Clamp(elasticity, 0f, 1f);
        int zeroAdvanceHits = 0;

        for (int bounce = 0; bounce < MaxBounces; bounce++)
        {
            if (displacement == Vector2.Zero)
                return position;

            bool hasObs = TryFindEarliestObstacleHit(obstacles, position, displacement, velocity, out var bestHit);
            bool hasWall = bounds.TryFirstWallHit(position, displacement,
                out float tWall, out Vector2 wallPos, out bool wallX, out bool wallY);

            if (!hasObs)
                return bounds.Move(position, displacement, ref velocity, elasticity, onImpact);

            if (hasWall && tWall < bestHit.T)
            {
                position = wallPos;
                if (onImpact is not null)
                {
                    var inward = new Vector2(wallX ? -velocity.X : 0f, wallY ? -velocity.Y : 0f);
                    float speed = inward.Length();
                    if (speed > 0f)
                        onImpact(new WallImpact(position, inward / speed, velocity));
                }

                var wallScale = new Vector2(wallX ? rebound : 1f, wallY ? rebound : 1f);
                velocity *= wallScale;
                float rem = 1f - tWall;
                zeroAdvanceHits = tWall <= MinAdvanceEps ? zeroAdvanceHits + 1 : 0;
                if (zeroAdvanceHits >= MaxZeroAdvanceHits)
                {
                    velocity = Vector2.Zero;
                    return position;
                }
                if (rem <= MinAdvanceEps)
                    return position;
                displacement = (displacement * rem) * wallScale;
                continue;
            }

            position = bounds.Clamp(bestHit.Position);
            onImpact?.Invoke(new WallImpact(position, bestHit.Normal, velocity, bestHit.EdgeStart, bestHit.EdgeEnd, bestHit.WindowId));

            var obsScale = new Vector2(bestHit.HitX ? rebound : 1f, bestHit.HitY ? rebound : 1f);
            velocity *= obsScale;
            float remaining = 1f - bestHit.T;
            zeroAdvanceHits = bestHit.T <= MinAdvanceEps ? zeroAdvanceHits + 1 : 0;
            if (zeroAdvanceHits >= MaxZeroAdvanceHits)
            {
                velocity = Vector2.Zero;
                return position;
            }
            if (remaining <= MinAdvanceEps)
                return position;
            displacement = (displacement * remaining) * obsScale;
        }

        velocity = Vector2.Zero;
        return bounds.Clamp(position);
    }

    internal static bool HasFloorSupport(
        MonitorBounds bounds,
        ReadOnlySpan<WindowRect> obstacles,
        Vector2 position,
        float probe) =>
        TryGetFloorY(bounds, obstacles, position, probe, out _);

    internal static bool TryGetFloorY(
        MonitorBounds bounds,
        ReadOnlySpan<WindowRect> obstacles,
        Vector2 position,
        float probe,
        out float floorY)
    {
        bool found = false;
        floorY = float.PositiveInfinity;

        Vector2 below = position + Vector2.UnitY * probe;
        Vector2 clamped = bounds.Clamp(below);
        if (clamped.X == position.X && clamped.Y < below.Y)
        {
            found = true;
            floorY = clamped.Y;
        }

        foreach (ref readonly var obs in obstacles)
        {
            if (obs.IsEmpty) continue;
            if (position.X > obs.Left && position.X < obs.Right &&
                position.Y <= obs.Top && obs.Top - position.Y <= probe &&
                obs.Top < floorY)
            {
                found = true;
                floorY = obs.Top;
            }
        }
        return found;
    }

    private static bool TryFindEarliestObstacleHit(
        ReadOnlySpan<WindowRect> obstacles,
        Vector2 position,
        Vector2 displacement,
        Vector2 velocity,
        out ObstacleHit bestHit)
    {
        bool found = false;
        bestHit = default;

        foreach (ref readonly var obs in obstacles)
        {
            if (obs.IsEmpty) continue;
            // Cursor starting inside this window passes through freely to prevent getting stuck.
            if (obs.ContainsInterior(position)) continue;

            float txEnter, txExit;
            if (displacement.X == 0f)
            {
                if (position.X <= obs.Left || position.X >= obs.Right) continue;
                txEnter = float.NegativeInfinity;
                txExit = float.PositiveInfinity;
            }
            else if (displacement.X > 0f)
            {
                txEnter = (obs.Left - position.X) / displacement.X;
                txExit = (obs.Right - position.X) / displacement.X;
            }
            else
            {
                txEnter = (obs.Right - position.X) / displacement.X;
                txExit = (obs.Left - position.X) / displacement.X;
            }

            float tyEnter, tyExit;
            if (displacement.Y == 0f)
            {
                if (position.Y <= obs.Top || position.Y >= obs.Bottom) continue;
                tyEnter = float.NegativeInfinity;
                tyExit = float.PositiveInfinity;
            }
            else if (displacement.Y > 0f)
            {
                tyEnter = (obs.Top - position.Y) / displacement.Y;
                tyExit = (obs.Bottom - position.Y) / displacement.Y;
            }
            else
            {
                tyEnter = (obs.Bottom - position.Y) / displacement.Y;
                tyExit = (obs.Top - position.Y) / displacement.Y;
            }

            float tEnter = MathF.Max(txEnter, tyEnter);
            float tExit = MathF.Min(txExit, tyExit);
            if (!(tEnter < tExit && tExit > 0f && tEnter >= -Eps && tEnter <= 1f))
                continue;

            float t = MathF.Max(0f, tEnter);
            if (found && t >= bestHit.T) continue;

            bool hitX = displacement.X != 0f && txEnter >= tyEnter - Eps && txEnter >= -Eps;
            bool hitY = displacement.Y != 0f && tyEnter >= txEnter - Eps && tyEnter >= -Eps;
            if (!hitX && !hitY)
            {
                if (txEnter >= tyEnter) hitX = displacement.X != 0f;
                else hitY = displacement.Y != 0f;
            }
            if (!hitX && !hitY) continue;

            // Ignore sliding/departing contact already sitting on the boundary when moving away.
            if (t == 0f)
            {
                bool enteringX = hitX &&
                    ((MathF.Abs(position.X - obs.Left) <= Eps && displacement.X > 0f) ||
                     (MathF.Abs(position.X - obs.Right) <= Eps && displacement.X < 0f));
                bool enteringY = hitY &&
                    ((MathF.Abs(position.Y - obs.Top) <= Eps && displacement.Y > 0f) ||
                     (MathF.Abs(position.Y - obs.Bottom) <= Eps && displacement.Y < 0f));
                if (!enteringX && !enteringY) continue;
                hitX = enteringX;
                hitY = enteringY;
            }

            var hitPos = position + displacement * t;
            if (hitX) hitPos.X = displacement.X > 0f ? obs.Left : obs.Right;
            if (hitY) hitPos.Y = displacement.Y > 0f ? obs.Top : obs.Bottom;

            var normal = new Vector2(
                hitX ? -MathF.Sign(displacement.X) : 0f,
                hitY ? -MathF.Sign(displacement.Y) : 0f);
            float normalLen = normal.Length();
            if (normalLen <= 0f) continue;
            normal /= normalLen;

            Vector2 edgeStart, edgeEnd;
            if (hitX && (!hitY || MathF.Abs(velocity.X) >= MathF.Abs(velocity.Y)))
            {
                edgeStart = new Vector2(hitPos.X, obs.Top);
                edgeEnd = new Vector2(hitPos.X, obs.Bottom);
            }
            else
            {
                edgeStart = new Vector2(obs.Left, hitPos.Y);
                edgeEnd = new Vector2(obs.Right, hitPos.Y);
            }

            found = true;
            bestHit = new ObstacleHit(t, hitPos, normal, hitX, hitY, edgeStart, edgeEnd, obs.Identity);
        }

        return found;
    }

    private static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}
