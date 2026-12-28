using System;
using System.Numerics;
using CursorDrift.Core;

namespace CursorDrift.Tests;

internal static class BoundsTests
{
    public static void Run()
    {
        var box = new MonitorBounds(new MonitorRect(0, 0, 101, 101));
        Expect(box, new(90, 30), new(30, 20), 0.5f, new(90, 50), new(-15, 20), "normal restitution");
        Expect(box, new(50, 50), new(50, 50), 1, new(100, 100), new(-50, -50), "exact corner");
        Expect(box, new(10, 100), new(-2, 0.1f), 0, new(8, 100), new(-2, 0), "slide on floor");
        Expect(box, new(50, 50), new(370, 0), 1, new(20, 50), new(370, 0), "four rebounds");
        Expect(box, new(0, 0), new(-10, -10), 0.5f, new(5, 5), new(5, 5), "outward at origin");

        var offset = new MonitorBounds(new(-150, -80, 0, 120), new(0, 0, 100, 100));
        Check.True(offset.Clamp(new(30, -8)) == new Vector2(30, 0), "nearest edge in desktop void");
        Check.True(offset.Clamp(new(-200, -90)) == new Vector2(-150, -80), "negative desktop origin");
        Expect(offset, new(-20, -10), new(40, 0), 1, new(-22, -10), new(-40, 0), "exposed seam");
        Expect(offset, new(-5, 0), new(10, 0), 1, new(5, 0), new(10, 0), "tangent at seam");
        Expect(offset, new(-1.25f, 40), new(0.75f, 0), 1, new(-0.5f, 40), new(0.75f, 0), "half seam");
        Expect(offset, new(-0.5f, 40), new(0.75f, 0), 1, new(0.25f, 40), new(0.75f, 0), "leave seam");
        Expect(offset, new(25, 40), new(-50, -30), 1, new(-25, 10), new(-50, -30), "reverse seam");

        var gap = new MonitorBounds(new(0, 0, 100, 100), new(101, 0, 201, 100));
        Expect(gap, new(80, 50), new(60, 0), 1, new(58, 50), new(-60, 0), "no tunneling over gap");
        var grid = new MonitorBounds(new(0, 0, 100, 100), new(100, 0, 200, 100),
            new(0, 100, 100, 200), new(100, 100, 200, 200));
        Expect(grid, new(96, 96), new(8, 8), 1, new(104, 104), new(8, 8), "four-way junction");
        Expect(grid, new(50, 120), new(0, -40), 1, new(50, 80), new(0, -40), "vertical seam");
        Expect(grid, new(115, 183), new(84, -88), 1, new(199, 95), new(-84, -88), "exact hit after seam");

        var bad = new Vector2(float.NaN, 20);
        var safe = box.Move(new(10, 10), bad, ref bad, 1);
        Check.True(safe == new Vector2(10, 10) && bad == Vector2.Zero, "invalid state resets velocity");

        var random = new Random(42);
        Vector2 point = Vector2.Zero;
        for (int i = 0; i < 10_000; i++)
        {
            var delta = new Vector2(random.Next(-500, 501), random.Next(-500, 501));
            var velocity = delta;
            point = offset.Move(point, delta, ref velocity, 0.8f);
            int x = (int)MathF.Round(point.X), y = (int)MathF.Round(point.Y);
            Check.True((x >= -150 && x < 0 && y >= -80 && y < 120) ||
                       (x >= 0 && x < 100 && y >= 0 && y < 100), "motion stays on a real display");
            Check.True(velocity.LengthSquared() <= delta.LengthSquared(), "no collision energy gain");
        }
    }

    private static void Expect(MonitorBounds bounds, Vector2 start, Vector2 delta, float elasticity,
        Vector2 expected, Vector2 expectedVelocity, string message)
    {
        var velocity = delta;
        var result = bounds.Move(start, delta, ref velocity, elasticity);
        Check.Near(expected.X, result.X, 0.001f, message + " X");
        Check.Near(expected.Y, result.Y, 0.001f, message + " Y");
        Check.Near(expectedVelocity.X, velocity.X, 0.001f, message + " VX");
        Check.Near(expectedVelocity.Y, velocity.Y, 0.001f, message + " VY");
    }
}
