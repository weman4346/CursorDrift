using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Physics;

internal readonly record struct Satellite(Vector2 Position, Vector2 Velocity);
internal sealed record OrbitalFrame(Satellite Cyan, Satellite Violet, Satellite Gold);

// Simulation-only followers. The cursor is the attractor and never receives reaction forces.
internal sealed class Orbitals
{
    private readonly Satellite[] _bodies = new Satellite[3];
    private readonly int[] _delay = new int[3];
    private Vector2 _entry, _exit;
    private float _phase;
    private bool _started;

    internal OrbitalFrame Step(Vector2 center, MonitorBounds bounds, ReadOnlySpan<WindowRect> obstacles,
        ReadOnlySpan<GravityWell> wells, PortalTransitResult? transit)
    {
        const float dt = (float)FixedStepClock.Step;
        if (transit is { } hop)
        {
            _entry = hop.EntryContact;
            _exit = hop.ExitPosition;
            for (int i = 0; i < 3; i++) _delay[i] = 2 + 4 * i;
        }
        _phase = (_phase + 3.25f * dt) % MathF.Tau;
        for (int i = 0; i < 3; i++)
        {
            float a = _phase + i * MathF.Tau / 3f;
            Vector2 offset = new(MathF.Cos(a) * 46, MathF.Sin(a) * 32);
            Vector2 target = center + offset;
            var (position, velocity) = _bodies[i];
            if (!_started) position = bounds.Clamp(target);
            if (_delay[i] > 0)
            {
                if (--_delay[i] == 0)
                {
                    position = _exit;
                    velocity = Vector2.Zero;
                }
                else target = _entry;
            }

            Vector2 acceleration = (target - position) * 440f - velocity * 24f;
            acceleration += GravityWellField.ComputeAcceleration(position, wells);
            velocity = Motion.LimitSpeed(velocity + acceleration * dt);
            position = WindowCollider.Move(bounds, obstacles, position, velocity * dt, ref velocity, 0.78f);

            // Recover if a wall separates a follower from the cursor for too long.
            if (_delay[i] == 0 && Vector2.DistanceSquared(position, center) > 430 * 430)
            {
                position = center;
                velocity = Vector2.Zero;
            }
            _bodies[i] = new(position, velocity);
        }
        _started = true;
        return new(_bodies[0], _bodies[1], _bodies[2]);
    }
}
