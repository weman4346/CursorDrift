using System;
using System.Numerics;
using CursorDrift.Core;
using CursorDrift.Physics;

namespace CursorDrift.Tests;

internal static class ModeTests
{
    private const float Dt = 1f / 120f;
    private static readonly MonitorBounds Bounds = new(new MonitorRect(0, 0, 1920, 1080));
    private static readonly PhysicsSettings Settings = PhysicsSettings.Default;

    public static void Run()
    {
        IceDecaysWithElapsedTime();
        IceBouncesOnAllEdges();
        SpringChasesIndependentAnchor();
        GravityBouncesSettlesAndRelaunches();
        ExtremeInputAndReset();
    }

    private static void IceDecaysWithElapsedTime()
    {
        foreach (int rate in new[] { 60, 120, 240 })
        {
            var ice = new IceDrift();
            ice.Reset(new Vector2(200f, 200f));
            ice.Step(new Vector2(16f, 0f), 1f / rate, Settings, Bounds);
            for (int i = 1; i < rate; i++)
                ice.Step(Vector2.Zero, 1f / rate, Settings, Bounds);

            float decay = MathF.Exp(-Settings.Friction);
            Check.Near(128f * decay, ice.Velocity.X, 0.001f, "Ice exponential drag");
            Check.Near(200f + 128f * (1f - decay) / Settings.Friction,
                ice.Position.X, 0.002f, "Ice integrated travel");
            Check.Near(200f, ice.Position.Y, 0f, "Ice orthogonal axis");
        }
    }

    private static void IceBouncesOnAllEdges()
    {
        var ice = new IceDrift();
        var settings = Settings with { Friction = 0f, Elasticity = 0.5f };
        foreach (var (position, outward) in new[]
        {
            (new Vector2(1, 200), -Vector2.UnitX),
            (new Vector2(1918, 200), Vector2.UnitX),
            (new Vector2(200, 1), -Vector2.UnitY),
            (new Vector2(200, 1078), Vector2.UnitY)
        })
        {
            ice.Reset(position);
            ice.Step(outward * 45f, Dt, settings, Bounds);
            Check.Near(-180f, Vector2.Dot(ice.Velocity, outward), 0.001f,
                "Ice reflects with restitution at every wall");
            Check.True(Bounds.Clamp(ice.Position) == ice.Position, "Ice stays on screen");
        }
    }

    private static void SpringChasesIndependentAnchor()
    {
        var spring = new SpringCursor();
        var origin = new Vector2(300, 300);
        var pull = new Vector2(240, -80);
        spring.Reset(origin);
        spring.Step(pull, Dt, Settings, Bounds);
        Check.True(spring.Anchor == origin + pull, "Raw movement shifts the spring anchor");
        float firstX = spring.Position.X;
        Check.True(firstX > origin.X && firstX < origin.X + pull.X, "Cursor lags the anchor");

        bool overshot = false;
        for (int i = 0; i < 240; i++)
        {
            spring.Step(Vector2.Zero, Dt, Settings, Bounds);
            overshot |= spring.Position.X > origin.X + pull.X;
        }
        Check.True(overshot, "Underdamped spring overshoots");
        Check.True(spring.Position == origin + pull && spring.Velocity == Vector2.Zero,
            "Spring settles at its original target without feedback");

        spring.Reset(origin);
        spring.Step(pull, Dt, Settings with { Stiffness = 800f }, Bounds);
        Check.True(spring.Position.X > firstX, "Higher stiffness speeds up response");
        spring.Step(new Vector2(5000f, 0f), Dt, Settings, Bounds);
        Check.True(spring.Anchor == new Vector2(1919, 220), "Anchor stays on screen");

        var separated = new MonitorBounds(new MonitorRect(0, 0, 500, 500),
            new MonitorRect(510, 0, 1010, 500));
        spring.Reset(origin);
        spring.Step(pull, Dt, Settings, separated);
        Check.True(spring.Anchor is { } hand && Vector2.Distance(hand, new Vector2(499, 220)) < 0.001f,
            "Anchor slides along a gap");
    }

    private static void GravityBouncesSettlesAndRelaunches()
    {
        var ball = new GravityBounce();
        ball.Reset(new Vector2(800, 400));
        ball.Step(Vector2.Zero, Dt, Settings, Bounds);
        Check.True(ball.Position.Y > 400f && ball.Velocity.Y > 0f, "Ball falls from rest");

        bool bounced = false;
        for (int i = 0; i < 1200; i++)
        {
            ball.Step(Vector2.Zero, Dt, Settings, Bounds);
            bounced |= ball.Velocity.Y < 0f;
        }
        Check.True(bounced, "Ball bounces off the floor");
        for (int i = 0; i < 120; i++)
        {
            ball.Step(Vector2.Zero, Dt, Settings, Bounds);
            Check.True(ball.Position == new Vector2(800, 1079) && ball.Velocity == Vector2.Zero,
                "Ball remains at rest without floor jitter");
        }
        ball.Step(new Vector2(10, -65), Dt, Settings, Bounds);
        Check.True(ball.Position.X > 800f && ball.Position.Y < 1079f &&
            ball.Velocity.Y < 0f, "A flick relaunches the ball");
    }

    private static void ExtremeInputAndReset()
    {
        foreach (var mode in new IPhysicsMode[] { new IceDrift(), new SpringCursor(), new GravityBounce() })
        {
            var origin = new Vector2(960, 540);
            mode.Reset(origin);
            mode.Step(new Vector2(int.MaxValue, int.MinValue), Dt, Settings, Bounds);
            Check.True(mode.Velocity.Length() <= 7200.01f, "Speed is bounded after extreme input");
            Check.True(Vector2.Distance(origin, mode.Position) <= 60.01f, "Step is bounded");
            mode.Reset(origin);
            Check.True(mode.Position == origin && mode.Velocity == Vector2.Zero,
                "Reset clears momentum");
            Check.True(mode.Anchor == (mode is SpringCursor ? origin : (Vector2?)null),
                "Only the spring retains an anchor and reset synchronizes it");
        }
    }
}
