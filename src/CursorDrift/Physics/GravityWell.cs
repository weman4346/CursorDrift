using System.Numerics;

namespace CursorDrift.Physics;

internal readonly record struct GravityWell(Vector2 Position, double BirthTime);

// Plummer-softened inverse-square attraction with smooth outer taper and strict
// acceleration clamping so r -> 0 never explodes numerically.
internal static class GravityWellField
{
    internal const int MaxWells = 3;
    internal const float MergeRadius = 48f;
    internal const float Softening = 55f;
    internal const float Strength = 90_000_000f;
    internal const float InfluenceRadius = 900f;
    internal const float MaxAcceleration = 12_000f;

    internal static Vector2 ComputeAcceleration(Vector2 position, ReadOnlySpan<GravityWell> wells)
    {
        if (wells.IsEmpty) return Vector2.Zero;

        const float softeningSq = Softening * Softening;
        const float outerSq = InfluenceRadius * InfluenceRadius;
        const float taperStart = InfluenceRadius * 0.75f;
        const float taperSpan = InfluenceRadius - taperStart;

        Vector2 total = Vector2.Zero;
        foreach (ref readonly var well in wells)
        {
            Vector2 toWell = well.Position - position;
            float rSq = toWell.LengthSquared();
            if (rSq <= 1e-12f || rSq >= outerSq) continue;

            float taper = 1f;
            if (rSq > taperStart * taperStart)
            {
                float r = MathF.Sqrt(rSq);
                float s = Math.Clamp((InfluenceRadius - r) / taperSpan, 0f, 1f);
                taper = s * s * (3f - 2f * s);
            }

            float denom = MathF.Pow(rSq + softeningSq, 1.5f);
            if (denom <= 0f || !float.IsFinite(denom)) continue;

            total += toWell * (Strength * taper / denom);
        }

        if (!float.IsFinite(total.X) || !float.IsFinite(total.Y))
            return Vector2.Zero;

        float magSq = total.LengthSquared();
        if (magSq > MaxAcceleration * MaxAcceleration)
            total *= MaxAcceleration / MathF.Sqrt(magSq);

        return total;
    }
}
