using System.Numerics;

namespace CursorDrift.Physics;

// Tracks content-free typing cadence (pulse counts and decay only; never stores keys).
internal struct TypePulseCadence
{
    internal const float DecayRate = 1.6f;
    internal const float MaxRate = 12f;
    internal const float MinMovingSpeed = 45f;
    internal const float MaxNudgeImpulse = 42f;

    internal float Rate { get; private set; }
    internal readonly float Intensity => Math.Clamp(Rate / MaxRate, 0f, 1f);

    internal void Reset() => Rate = 0f;

    internal float Step(int pulses, float dt)
    {
        if (dt > 0f && float.IsFinite(dt))
            Rate *= MathF.Exp(-DecayRate * Math.Clamp(dt, 0f, 1f));
        if (pulses > 0)
            Rate = MathF.Min(MaxRate * 1.5f, Rate + Math.Min(pulses, 16) * DecayRate);
        if (Rate < 0.01f && pulses == 0)
            Rate = 0f;
        return Intensity;
    }

    internal static Vector2 ComputeNudge(Vector2 velocity, int pulses, float intensity)
    {
        float speedSq = velocity.LengthSquared();
        if (pulses <= 0 || !float.IsFinite(speedSq) || speedSq < MinMovingSpeed * MinMovingSpeed)
            return Vector2.Zero;

        float boost = MathF.Min(MaxNudgeImpulse,
            Math.Min(pulses, 3) * (12f + 22f * Math.Clamp(intensity, 0f, 1f)));
        return (velocity / MathF.Sqrt(speedSq)) * boost;
    }
}
