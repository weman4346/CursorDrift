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

    public void Teleport(Vector2 position, Vector2 velocity)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y)) return;
        Position = position;
        Velocity = float.IsFinite(velocity.X) && float.IsFinite(velocity.Y)
            ? Motion.LimitSpeed(velocity)
            : Vector2.Zero;
    }

    public void ApplyImpulse(Vector2 deltaVelocity)
    {
        if (!float.IsFinite(deltaVelocity.X) || !float.IsFinite(deltaVelocity.Y)) return;
        Velocity = Motion.LimitSpeed(Velocity + deltaVelocity);
    }

    public void Step(Vector2 input, float dt, PhysicsSettings settings, MonitorBounds bounds,
        Action<WallImpact>? onImpact = null,
        ReadOnlySpan<WindowRect> obstacles = default,
        ReadOnlySpan<GravityWell> wells = default)
    {
        Vector2 initial = Velocity + input * ImpulsePerCount;
        if (!wells.IsEmpty)
            initial += GravityWellField.ComputeAcceleration(Position, wells) * dt;
        initial = Motion.LimitSpeed(initial);
        float drag = MathF.Max(0f, settings.Friction);
        float decay = MathF.Exp(-drag * dt);
        // Integrate v(t) = v0 exp(-drag t) exactly, with a zero-friction limit.
        float travelTime = drag < 0.001f ? dt : (1f - decay) / drag;
        Vector2 velocity = initial * decay;
        Position = obstacles.IsEmpty
            ? bounds.Move(Position, initial * travelTime, ref velocity, settings.Elasticity, onImpact)
            : WindowCollider.Move(bounds, obstacles, Position, initial * travelTime, ref velocity, settings.Elasticity, onImpact);
        Velocity = velocity.LengthSquared() < 0.01f && wells.IsEmpty ? Vector2.Zero : velocity;
    }
}
