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

    public void Step(Vector2 input, float dt, PhysicsSettings settings, MonitorBounds bounds,
        Action<WallImpact>? onImpact = null)
    {
        float drag = MathF.Max(0f, settings.Friction);
        Vector2 velocity = Velocity + input * ThrowPerCount;
        velocity.X *= MathF.Exp(-0.55f * drag * dt);
        velocity.Y *= MathF.Exp(-0.13f * drag * dt);

        // A resting ball stays put until a throw or a move past a ledge.
        if (velocity.Y != 0f || bounds.Clamp(Position + Vector2.UnitY * FloorProbe) != Position)
            velocity.Y += Gravity * dt;

        velocity = Motion.LimitSpeed(velocity);
        float incomingY = velocity.Y;
        Position = bounds.Move(Position, velocity * dt, ref velocity, settings.Elasticity, onImpact);

        // Cancel tiny rebounds and close any gap left by the reflected part of the step.
        if (incomingY > 0f && incomingY < 40f + Gravity * dt && velocity.Y <= 0f)
        {
            Vector2 below = Position + Vector2.UnitY * (incomingY * dt + FloorProbe);
            Vector2 floor = bounds.Clamp(below);
            if (floor.X == Position.X && floor.Y < below.Y)
            {
                Position = floor;
                velocity.Y = 0f;
            }
        }

        if (MathF.Abs(velocity.X) < 0.1f)
            velocity.X = 0f;

        Velocity = velocity;
    }
}
