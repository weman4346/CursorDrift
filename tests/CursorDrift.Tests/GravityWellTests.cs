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
        OrbitalDeflection();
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
    }
}
