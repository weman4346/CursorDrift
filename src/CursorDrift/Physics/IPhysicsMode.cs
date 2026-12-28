using System;
using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Physics;

internal enum ModeKind
{
    IceDrift,
    SpringCursor,
    GravityBounce
}

// Friction is a decay rate (1/s), Elasticity is a coefficient of restitution,
// and Stiffness is the spring constant for unit mass (1/s²).
internal readonly record struct PhysicsSettings(float Friction, float Elasticity, float Stiffness)
{
    public static PhysicsSettings Default => new(4f, 0.76f, 220f);
}

internal interface IPhysicsMode
{
    Vector2 Position { get; }
    Vector2 Velocity { get; }
    Vector2? Anchor { get; }

    void Reset(Vector2 position);

    // Input is the sum of relative mouse counts for this step, not counts per second.
    void Step(Vector2 input, float dt, PhysicsSettings settings, MonitorBounds bounds,
        Action<WallImpact>? onImpact = null);
}

internal static class Motion
{
    // Limit the total vector to 60 physical pixels per 120 Hz step, even diagonally.
    private const float MaxSpeed = 7200f;

    public static Vector2 LimitSpeed(Vector2 velocity)
    {
        float speedSquared = velocity.LengthSquared();
        return speedSquared > MaxSpeed * MaxSpeed
            ? velocity * (MaxSpeed / MathF.Sqrt(speedSquared))
            : velocity;
    }
}
