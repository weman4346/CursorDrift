using System.Numerics;

namespace CursorDrift.Overlay;

internal readonly record struct CrackSegment(
    Vector2 Start,
    Vector2 End,
    float NormalizedStart,
    float NormalizedEnd,
    bool IsPrimary);

internal sealed class GlassCrack(
    double birth,
    Vector2 origin,
    Vector2 inward,
    float radius,
    float lifetime,
    int branchCount,
    CrackSegment[] segments)
{
    internal double Birth { get; } = birth;
    internal Vector2 Origin { get; } = origin;
    internal Vector2 Inward { get; } = inward;
    internal float Radius { get; } = radius;
    internal float Lifetime { get; } = lifetime;
    internal int BranchCount { get; } = branchCount;
    internal ReadOnlySpan<CrackSegment> Segments => segments;

    internal float VisibleReach(double now)
    {
        float progress = Math.Clamp((float)((now - Birth) / Lifetime), 0f, 1f);
        return Math.Clamp(1f - progress * progress, 0f, 1f);
    }

    internal float Opacity(double now)
    {
        float progress = Math.Clamp((float)((now - Birth) / Lifetime), 0f, 1f);
        return MathF.Pow(1f - progress, 1.15f);
    }
}

// Procedurally generates restrained geometric polyline cracks for high-speed impacts.
internal static class GlassCrackGenerator
{
    internal const float TriggerSpeed = 1800f;
    internal const float MaxMappedSpeed = 5600f;
    internal const int MaxCracks = 8;
    internal const int MinBranches = 5;
    internal const int MaxBranches = 8;
    internal const float MinLifetime = 1.8f;
    internal const float MaxLifetime = 2.5f;

    internal static bool ShouldTrigger(float impactSpeed) =>
        float.IsFinite(impactSpeed) && impactSpeed >= TriggerSpeed;

    internal static GlassCrack Create(Vector2 origin, Vector2 inward, float impactSpeed, double birth, Random random)
    {
        float speed = float.IsFinite(impactSpeed) ? impactSpeed : TriggerSpeed;
        float intensity = Math.Clamp((speed - TriggerSpeed) / (MaxMappedSpeed - TriggerSpeed), 0f, 1f);
        float radius = 38f + 74f * MathF.Sqrt(intensity);
        float lifetime = MinLifetime + (MaxLifetime - MinLifetime) * intensity;

        int primaryCount = 4 + (int)MathF.Round(2f * intensity);
        int secondaryCount = Math.Min(MaxBranches - primaryCount, intensity >= 0.35f ? 2 : 1);

        Vector2 axis = inward.LengthSquared() > 1e-6f ? Vector2.Normalize(inward) : Vector2.UnitY;
        var tangent = new Vector2(-axis.Y, axis.X);
        bool corner = MathF.Abs(axis.X) > 0.1f && MathF.Abs(axis.Y) > 0.1f;
        float spread = corner ? 0.72f : 1.36f;

        // At most three segments and two possible forks per primary branch.
        Span<CrackSegment> segments = stackalloc CrackSegment[MaxBranches * 3];
        Span<(Vector2 Point, Vector2 Direction, float NormT)> forkAnchors =
            stackalloc (Vector2, Vector2, float)[MaxBranches * 2];
        int segmentCount = 0, anchorCount = 0;

        for (int b = 0; b < primaryCount; b++)
        {
            float slot = (b + 0.25f + random.NextSingle() * 0.5f) / primaryCount;
            float baseAngle = (slot * 2f - 1f) * spread;
            float branchReach = 0.68f + random.NextSingle() * 0.32f;
            int steps = random.Next(2, 4);

            Vector2 prev = origin;
            float prevNorm = 0f;
            float curAngle = baseAngle;
            for (int s = 1; s <= steps; s++)
            {
                float targetNorm = Math.Clamp(branchReach * s / steps, prevNorm + 0.05f, 1f);
                curAngle += (random.NextSingle() * 2f - 1f) * 0.24f;
                Vector2 dir = axis * MathF.Cos(curAngle) + tangent * MathF.Sin(curAngle);
                float segLen = radius * (targetNorm - prevNorm);
                Vector2 next = prev + dir * segLen;
                segments[segmentCount++] = new CrackSegment(prev, next, prevNorm, targetNorm, IsPrimary: true);
                if (s == 1 || (s == 2 && steps == 3))
                    forkAnchors[anchorCount++] = (next, dir, targetNorm);
                prev = next;
                prevNorm = targetNorm;
            }
        }

        int spawnedSecondary = 0;
        for (int f = 0; f < secondaryCount && anchorCount > 0; f++)
        {
            int anchorIdx = random.Next(anchorCount);
            var (point, baseDir, normStart) = forkAnchors[anchorIdx];
            forkAnchors[anchorIdx] = forkAnchors[--anchorCount];

            float side = random.Next(2) == 0 ? 1f : -1f;
            float turn = side * (0.48f + random.NextSingle() * 0.44f);
            float cos = MathF.Cos(turn);
            float sin = MathF.Sin(turn);
            var forkDir = new Vector2(baseDir.X * cos - baseDir.Y * sin, baseDir.X * sin + baseDir.Y * cos);
            float forkLen = radius * (0.20f + random.NextSingle() * 0.16f);
            float normEnd = Math.Clamp(normStart + forkLen / radius, normStart + 0.05f, 1f);
            Vector2 mid = point + forkDir * (forkLen * 0.55f);
            float normMid = normStart + (normEnd - normStart) * 0.55f;
            Vector2 end = mid + forkDir * (forkLen * 0.45f) + new Vector2(-forkDir.Y, forkDir.X) * (side * 3.5f);

            segments[segmentCount++] = new CrackSegment(point, mid, normStart, normMid, IsPrimary: false);
            segments[segmentCount++] = new CrackSegment(mid, end, normMid, normEnd, IsPrimary: false);
            spawnedSecondary++;
        }

        return new GlassCrack(birth, origin, axis, radius, lifetime,
            Math.Min(MaxBranches, primaryCount + spawnedSecondary), segments[..segmentCount].ToArray());
    }
}
