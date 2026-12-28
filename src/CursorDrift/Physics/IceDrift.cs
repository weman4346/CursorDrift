using System;
using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Physics;

internal sealed class IceDrift : IPhysicsMode
{
    private const float ImpulsePerCount = 8f;

    public Vector2 Position { get; private set; }
    public Vector2 Velocity { get; private set; }
    public Vector2? Anchor => null;

    public void Reset(Vector2 position)
    {
        Position = position;
        Velocity = Vector2.Zero;
    }

    public void Step(Vector2 input, float dt, PhysicsSettings settings, MonitorBounds bounds,
        Action<WallImpact>? onImpact = null)
    {
        Vector2 initial = Motion.LimitSpeed(Velocity + input * ImpulsePerCount);
        float drag = MathF.Max(0f, settings.Friction);
        float decay = MathF.Exp(-drag * dt);
        // Integrate v(t) = v0 exp(-drag t) exactly, with a zero-friction limit.
        float travelTime = drag < 0.001f ? dt : (1f - decay) / drag;
        Vector2 velocity = initial * decay;
        Position = bounds.Move(Position, initial * travelTime, ref velocity, settings.Elasticity, onImpact);
        Velocity = velocity.LengthSquared() < 0.01f ? Vector2.Zero : velocity;
    }
}
