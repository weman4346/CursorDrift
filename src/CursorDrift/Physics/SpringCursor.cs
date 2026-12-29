using System;
using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Physics;

internal sealed class SpringCursor : IPhysicsMode
{
    private const float DampingRatio = 0.62f;
    private Vector2 _anchor;

    public Vector2 Position { get; private set; }
    public Vector2 Velocity { get; private set; }
    public Vector2? Anchor => _anchor;

    public void Reset(Vector2 position)
    {
        Position = _anchor = position;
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
        // Slide the hand along walls without letting one large packet skip a gap.
        Vector2 hand = input;
        _anchor = bounds.Move(_anchor, input, ref hand, 0f);
        float stiffness = Math.Clamp(settings.Stiffness, 0f, 1600f);
        // Keep the damping ratio constant when the spring is tuned live.
        float damping = 2f * DampingRatio * MathF.Sqrt(stiffness);
        Vector2 acceleration = (_anchor - Position) * stiffness - Velocity * damping;
        Vector2 wellAccel = wells.IsEmpty ? Vector2.Zero : GravityWellField.ComputeAcceleration(Position, wells);
        acceleration += wellAccel;
        Vector2 velocity = Motion.LimitSpeed(Velocity + acceleration * dt);
        Position = obstacles.IsEmpty
            ? bounds.Move(Position, velocity * dt, ref velocity, settings.Elasticity, onImpact)
            : WindowCollider.Move(bounds, obstacles, Position, velocity * dt, ref velocity, settings.Elasticity, onImpact);
        Velocity = velocity;

        // Single-precision positions can otherwise creep forever at sub-pixel offsets.
        if (wellAccel.LengthSquared() < 1f &&
            Vector2.DistanceSquared(Position, _anchor) < 0.001f && velocity.LengthSquared() < 0.25f)
        {
            Position = _anchor;
            Velocity = Vector2.Zero;
        }
    }
}
