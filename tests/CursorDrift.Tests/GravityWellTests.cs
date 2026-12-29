using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CursorDrift.Core;
using CursorDrift.Overlay;
using CursorDrift.Physics;

namespace CursorDrift.Tests;

internal static class GravityWellTests
{
    private static readonly MonitorBounds Box = new(new MonitorRect(0, 0, 1920, 1080));

    public static void Run()
    {
        DirectionAndClamping();
        StackedWellsAndFalloff();
        WhiteHoleRepulsionAndClamping();
        OrbitalDeflection();
        OrbitCueTrackerTests();
        ToggleLifecycle();
        OverlayDrawsWell();
    }

    private static void DirectionAndClamping()
    {
        var center = new Vector2(500, 500);
        ReadOnlySpan<GravityWell> well = [new(center, 0)];

        // Exact r = 0 produces zero vector (no NaN / Inf).
        var atCenter = GravityWellField.ComputeAcceleration(center, well);
        Check.True(atCenter == Vector2.Zero, "Exact well center returns zero acceleration");

        // Mid-range pulls strictly toward the well.
        var mid = GravityWellField.ComputeAcceleration(new(700, 500), well);
        Check.True(mid.X < 0f && MathF.Abs(mid.Y) < 0.001f, "Gravity pulls strictly inward");

        var far = GravityWellField.ComputeAcceleration(new(950, 500), well);
        Check.True(far.Length() < mid.Length(), "Acceleration decreases with distance");

        // Near r -> 0 sweep stays finite and strictly clamped.
        foreach (float dist in new[] { 1e-6f, 1e-3f, 0.1f, 1f, 10f, 38.89f, 55f })
        {
            var accel = GravityWellField.ComputeAcceleration(center + new Vector2(dist, 0f), well);
            Check.True(float.IsFinite(accel.X) && float.IsFinite(accel.Y), $"Finite at r={dist}");
            Check.True(accel.Length() <= GravityWellField.MaxAcceleration + 0.01f,
                $"Clamped at r={dist}: {accel.Length()}");
        }
    }

    private static void StackedWellsAndFalloff()
    {
        var center = new Vector2(500, 500);
        ReadOnlySpan<GravityWell> stacked =
        [
            new(center, 0),
            new(center + new Vector2(0.5f, 0f), 0),
            new(center + new Vector2(0f, 0.5f), 0)
        ];

        var peak = GravityWellField.ComputeAcceleration(center + new Vector2(30, 0), stacked);
        Check.True(float.IsFinite(peak.X) && float.IsFinite(peak.Y), "Stacked wells stay finite");
        Check.True(peak.Length() <= GravityWellField.MaxAcceleration + 0.01f,
            "Stacked wells respect total MaxAcceleration clamp");

        var outside = GravityWellField.ComputeAcceleration(
            center + new Vector2(GravityWellField.InfluenceRadius + 10f, 0f), stacked[..1]);
        Check.True(outside == Vector2.Zero, "Zero acceleration outside InfluenceRadius");
    }

    private static void WhiteHoleRepulsionAndClamping()
    {
        var center = new Vector2(500, 500);
        ReadOnlySpan<GravityWell> black = [new(center, 0, WellPolarity.BlackHole, 1)];
        ReadOnlySpan<GravityWell> white = [new(center, 0, WellPolarity.WhiteHole, 2)];

        // Exact r = 0 produces zero vector (no NaN / Inf).
        Check.True(GravityWellField.ComputeAcceleration(center, white) == Vector2.Zero,
            "White hole exact center returns zero acceleration");

        // Strictly opposite vector with equal magnitude to black hole.
        var pos = new Vector2(700, 500);
        var attract = GravityWellField.ComputeAcceleration(pos, black);
        var repel = GravityWellField.ComputeAcceleration(pos, white);
        Check.True(repel.X > 0f && MathF.Abs(repel.Y) < 0.001f, "White hole pushes strictly outward");
        Check.Near(-attract.X, repel.X, 0.01f, "White hole mirrors black hole magnitude");

        // Near r -> 0 sweep stays finite and clamped.
        foreach (float dist in new[] { 1e-6f, 1e-3f, 1f, 10f, 55f })
        {
            var accel = GravityWellField.ComputeAcceleration(center + new Vector2(dist, 0f), white);
            Check.True(float.IsFinite(accel.X) && float.IsFinite(accel.Y), $"White finite at r={dist}");
            Check.True(accel.Length() <= GravityWellField.MaxAcceleration + 0.01f,
                $"White clamped at r={dist}: {accel.Length()}");
        }

        // Three stacked white holes still clamp cleanly.
        ReadOnlySpan<GravityWell> stacked =
        [
            new(center, 0, WellPolarity.WhiteHole, 1),
            new(center + new Vector2(0.5f, 0f), 0, WellPolarity.WhiteHole, 2),
            new(center + new Vector2(0f, 0.5f), 0, WellPolarity.WhiteHole, 3)
        ];
        var peak = GravityWellField.ComputeAcceleration(center + new Vector2(30, 0), stacked);
        Check.True(peak.Length() <= GravityWellField.MaxAcceleration + 0.01f,
            "Stacked white holes respect MaxAcceleration clamp");

        // Symmetric black + white cancellation.
        ReadOnlySpan<GravityWell> pair =
        [
            new(center, 0, WellPolarity.BlackHole, 1),
            new(center, 0, WellPolarity.WhiteHole, 2)
        ];
        Check.True(GravityWellField.ComputeAcceleration(pos, pair).Length() < 0.01f,
            "Co-located black and white holes cancel");
    }

    private static void OrbitCueTrackerTests()
    {
        var tracker = new OrbitTracker();
        var center = new Vector2(400, 300);
        ReadOnlySpan<GravityWell> black = [new(center, 0, WellPolarity.BlackHole, 1)];
        ReadOnlySpan<GravityWell> white = [new(center, 0, WellPolarity.WhiteHole, 2)];

        // Full orbit around a Black Hole triggers ORBIT cue around ~285 deg.
        bool triggered = false;
        OrbitCue cue = default;
        for (int i = 0; i <= 36; i++)
        {
            double angle = i * (10.0 * Math.PI / 180.0);
            var pos = center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 140f;
            if (tracker.Update(pos, i * 0.02, black, out var emitted))
            {
                triggered = true;
                cue = emitted;
                break;
            }
        }
        Check.True(triggered && cue.WellPosition == center, "Full orbit around Black Hole triggers ORBIT cue");

        // Back-and-forth oscillation does NOT trigger ORBIT.
        tracker.Reset();
        bool falseTrigger = false;
        for (int i = 0; i < 60; i++)
        {
            double angle = Math.Sin(i * 0.3) * 1.2; // oscillates +-69 deg
            var pos = center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 140f;
            falseTrigger |= tracker.Update(pos, i * 0.02, black, out _);
        }
        Check.True(!falseTrigger, "Oscillation without full sweep does not trigger ORBIT");

        // White Hole does NOT trigger ORBIT even on full circle.
        tracker.Reset();
        bool whiteTrigger = false;
        for (int i = 0; i <= 40; i++)
        {
            double angle = i * (10.0 * Math.PI / 180.0);
            var pos = center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 140f;
            whiteTrigger |= tracker.Update(pos, i * 0.02, white, out _);
        }
        Check.True(!whiteTrigger, "White Hole does not trigger ORBIT cue");

        // Out-of-range clears accumulated angle.
        tracker.Reset();
        for (int i = 0; i <= 20; i++)
        {
            double angle = i * (10.0 * Math.PI / 180.0);
            var pos = center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 140f;
            tracker.Update(pos, i * 0.02, black, out _);
        }
        tracker.Update(center + new Vector2(800, 0), 0.5, black, out _);
        bool triggeredAfterEscape = false;
        for (int i = 0; i <= 15; i++)
        {
            double angle = i * (10.0 * Math.PI / 180.0);
            var pos = center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 140f;
            triggeredAfterEscape |= tracker.Update(pos, 0.55 + i * 0.02, black, out _);
        }
        Check.True(!triggeredAfterEscape, "Leaving orbit radius resets accumulated sweep");
    }

    private static void OrbitalDeflection()
    {
        var wellPos = new Vector2(960, 540);
        ReadOnlySpan<GravityWell> wells = [new(wellPos, 0)];
        var ice = new IceDrift();
        var zeroDrag = new PhysicsSettings(Friction: 0f, Elasticity: 1f, Stiffness: 220f);
        var start = wellPos + new Vector2(180f, 0f);
        ice.Reset(start);

        // Give a tangential velocity near circular orbit speed: sqrt(mu * r^2 / (r^2 + eps^2)^1.5)
        float r = 180f;
        float eps = GravityWellField.Softening;
        float accelMag = GravityWellField.Strength * r / MathF.Pow(r * r + eps * eps, 1.5f);
        float vOrbit = MathF.Sqrt(accelMag * r);
        ice.Step(new Vector2(0f, vOrbit / 8f), 1f / 120f, zeroDrag, Box, wells: wells);

        double totalAngle = 0.0;
        double prevAngle = Math.Atan2(ice.Position.Y - wellPos.Y, ice.Position.X - wellPos.X);
        for (int i = 0; i < 240; i++)
        {
            ice.Step(Vector2.Zero, 1f / 120f, zeroDrag, Box, wells: wells);
            double cur = Math.Atan2(ice.Position.Y - wellPos.Y, ice.Position.X - wellPos.X);
            double delta = cur - prevAngle;
            while (delta > Math.PI) delta -= 2 * Math.PI;
            while (delta < -Math.PI) delta += 2 * Math.PI;
            totalAngle += Math.Abs(delta);
            prevAngle = cur;
            Check.True(float.IsFinite(ice.Position.X) && float.IsFinite(ice.Position.Y), "Orbit stays finite");
        }
        Check.True(totalAngle > Math.PI, $"Cursor orbits past 180 deg (got {totalAngle:F2} rad)");
    }

    private static void ToggleLifecycle()
    {
        var engine = new PhysicsEngine(() => { });
        Check.True(engine.ToggleWell(new(100, 100), 1.0) == 1, "Add well 1");
        Check.True(engine.ToggleWell(new(300, 100), 1.0) == 2, "Add well 2");
        Check.True(engine.ToggleWell(new(500, 100), 1.0) == 3, "Add well 3");
        Check.True(engine.Wells.Length == GravityWellField.MaxWells, "Max 3 wells stored");

        // Nearby toggle removes just that well.
        Check.True(engine.ToggleWell(new(310, 105), 1.0) == 2, "Nearby toggle removes specific well");
        Check.True(engine.ToggleWell(new(700, 100), 1.0) == 3, "Re-add well 3");

        // Toggling a 4th distinct position clears all wells.
        Check.True(engine.ToggleWell(new(900, 100), 1.0) == 0 && engine.Wells.Length == 0,
            "4th well toggle clears all wells");

        engine.ToggleWell(new(100, 100), 1.0);
        engine.ClearWells();
        Check.True(engine.Wells.Length == 0, "ClearWells removes all wells");
    }

    private static void OverlayDrawsWell()
    {
        var engine = new PhysicsEngine(() => { });
        engine.Activate(ModeKind.IceDrift, Box, new(200, 200));
        engine.ToggleWell(new(160, 120), 1.0);

        var scene = new EffectScene(99);
        scene.Update(engine.Trace, 1.3, engine.Wells);
        Check.True(scene.Visible && scene.Wells.Length == 1, "Active well makes scene visible");

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) EffectPainter.Draw(dc, scene, 1.3);
        var bmp = new RenderTargetBitmap(320, 240, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var pixels = new int[320 * 240];
        bmp.CopyPixels(pixels, 320 * 4, 0);
        int lit = pixels.Count(p => p != 0);
        Check.True(lit > 500 && pixels[0] == 0, $"Gravity well draws accretion halo ({lit} px)");

        // Pausing (null trace) hides wells immediately.
        scene.Update(null, 1.4, engine.Wells);
        Check.True(!scene.Visible && scene.Wells.IsEmpty, "Pause hides wells");

        // White hole renders warm visible glow and expanding wave.
        engine.ClearWells();
        engine.Activate(ModeKind.IceDrift, Box, new(200, 200));
        engine.ToggleWell(new(160, 120), 2.0, WellPolarity.WhiteHole);
        Check.True(engine.Wells.Length == 1 && engine.Wells[0].IsRepulsive, "White hole placed cleanly");
        scene.Update(engine.Trace, 2.35, engine.Wells);
        var whiteVisual = new DrawingVisual();
        using (var dc = whiteVisual.RenderOpen()) EffectPainter.Draw(dc, scene, 2.35);
        var whiteBmp = new RenderTargetBitmap(320, 240, 96, 96, PixelFormats.Pbgra32);
        whiteBmp.Render(whiteVisual);
        var whitePixels = new int[320 * 240];
        whiteBmp.CopyPixels(whitePixels, 320 * 4, 0);
        Check.True(whitePixels.Count(p => p != 0) > 500, "White hole draws repulsive halo and rings");
    }
}
