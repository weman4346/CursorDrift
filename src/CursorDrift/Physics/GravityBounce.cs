using System;
using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Physics;

internal sealed class GravityBounce : IPhysicsMode
{
    private const float Gravity = 2100f;
    private const float FloorProbe = 0.125f;
    private static readonly Vector2 ThrowPerCount = new(11f, 22f);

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
        float drag = MathF.Max(0f, settings.Friction);
        Vector2 velocity = Velocity + input * ThrowPerCount;
        velocity.X *= MathF.Exp(-0.55f * drag * dt);
        velocity.Y *= MathF.Exp(-0.13f * drag * dt);

        Vector2 wellAccel = wells.IsEmpty ? Vector2.Zero : GravityWellField.ComputeAcceleration(Position, wells);
        if (wellAccel != Vector2.Zero)
            velocity += wellAccel * dt;

        // A resting ball stays put until a throw, a gravity well pull, or a move past a ledge.
        if (velocity.Y != 0f || !WindowCollider.HasFloorSupport(bounds, obstacles, Position, FloorProbe))
            velocity.Y += Gravity * dt;

        velocity = Motion.LimitSpeed(velocity);
        float incomingY = velocity.Y;
        Position = obstacles.IsEmpty
            ? bounds.Move(Position, velocity * dt, ref velocity, settings.Elasticity, onImpact)
            : WindowCollider.Move(bounds, obstacles, Position, velocity * dt, ref velocity, settings.Elasticity, onImpact);

        // Cancel tiny rebounds and close any gap left by the reflected part of the step.
        if (wellAccel.Y >= -100f && incomingY > 0f && incomingY < 40f + Gravity * dt && velocity.Y <= 0f)
        {
            if (obstacles.IsEmpty)
            {
                Vector2 below = Position + Vector2.UnitY * (incomingY * dt + FloorProbe);
                Vector2 floor = bounds.Clamp(below);
                if (floor.X == Position.X && floor.Y < below.Y)
                {
                    Position = floor;
                    velocity.Y = 0f;
                }
            }
            else if (WindowCollider.TryGetFloorY(bounds, obstacles, Position, incomingY * dt + FloorProbe, out float floorY))
            {
                Position = new Vector2(Position.X, floorY);
                velocity.Y = 0f;
            }
        }

        if (MathF.Abs(velocity.X) < 0.1f && MathF.Abs(wellAccel.X) < 1f)
            velocity.X = 0f;

        Velocity = velocity;
    }
}
