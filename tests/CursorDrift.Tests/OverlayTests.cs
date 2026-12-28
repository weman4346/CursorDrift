using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CursorDrift.Core;
using CursorDrift.Overlay;
using CursorDrift.Physics;

namespace CursorDrift.Tests;

internal static class OverlayTests
{
    private static readonly MonitorBounds Box = new(new MonitorRect(0, 0, 400, 240));

    internal static void Run()
    {
        Contacts();
        CatchUpAndReset();
        ParticleLifetime();
        PacingAndDpi();
        RenderPixels();
        HostLifetime();
    }

    private static void Contacts()
    {
        var joined = new MonitorBounds(new(-400, -120, 0, 240), new(0, 0, 400, 240));
        Check.True(joined.Screens.Length == 2, "Seams are never overlay windows");
        var hits = new List<WallImpact>();
        var velocity = new Vector2(1200, 350);
        joined.Move(new(-10, 100), new(20, 6), ref velocity, 0.6f, hits.Add);
        Check.True(hits.Count == 0, "Crossing a shared seam does not spark");
        joined.Move(new(-10, -100), new(20, 6), ref velocity, 0.6f, hits.Add);
        Check.True(hits is [{ Position.X: -1, Incoming.X: 1200 }] && hits[0].Inward == -Vector2.UnitX,
            "Exposed edge reports the contact and incoming perpendicular speed");
        Check.Near(-97.3f, hits[0].Position.Y, 0.001f, "Interpolated contact point");

        hits.Clear();
        velocity = new(-300, -300);
        Box.Move(new(5, 5), new(-7, -7), ref velocity, 0.5f, hits.Add);
        Check.True(hits is [{ Position.X: 0, Position.Y: 0, Inward.X: > 0, Inward.Y: > 0 }],
            "One corner impact with a diagonal normal");
        hits.Clear();
        var spring = new SpringCursor();
        spring.Reset(new(150, 100));
        spring.Step(new(2500, 0), 1f / 120, PhysicsSettings.Default, Box, hits.Add);
        Check.True(hits.Count == 0, "Only the cursor collides, not its virtual hand");
    }

    private static void CatchUpAndReset()
    {
        var engine = new PhysicsEngine(() => { });
        engine.Activate(ModeKind.IceDrift, Box, new(383, 100));
        engine.AddInput(1100, 50);
        engine.Advance(3, 1);
        var scene = new EffectScene(42);
        scene.Update(engine.Trace, 1);
        // A sustained push supplies new momentum in each substep. All three
        // collide, so three incoming and three outgoing segments must survive.
        Check.True(scene.Sparks.ToArray().Count(p => p.Flash) == 3 && scene.Trail.Length == 6,
            "Every substep's distinct wall vertex and impact reach the renderer");
        for (int i = 0; i < 6; i += 2)
            Check.True(scene.Trail[i].To.X == 399 && scene.Trail[i + 1].From == scene.Trail[i].To &&
                scene.Trail[i + 1].To.X < 399, "Path touches the edge before reversing");
        Check.Near(1f / 120, (float)(scene.Trail[2].Time - scene.Trail[1].Time), 0.00001f,
            "Catch-up preserves substep times");
        int count = scene.Sparks.Length;
        scene.Update(engine.Trace, 1.001);
        Check.True(scene.Sparks.Length == count, "A drawn collision is never replayed");
        engine.Activate(ModeKind.SpringCursor, Box, new(120, 80));
        engine.AddInput(200, 10);
        engine.Advance(2, 1.02);
        scene.Update(engine.Trace, 1.02);
        Check.True(scene.Anchor == new Vector2(320, 90) && scene.Sparks.IsEmpty,
            "Mode switch uses the hand position and drops old particles");
        engine.Pause();
        scene.Update(engine.Trace, 1.03);
        Check.True(!scene.Visible, "Pause clears every effect without a fade");
        engine.Activate(ModeKind.SpringCursor, Box, new(200, 80));
        engine.AddInput(90, -30);
        engine.Advance(1, 1.04);
        scene.Update(engine.Trace, 1.04);
        Check.True(scene.Visible, "Resume has a new live scene");
        engine.RequestStop();
        scene.Update(engine.Trace, 1.05);
        Check.True(!scene.Visible, "Emergency stop invalidates pending frames");
    }

    private static void ParticleLifetime()
    {
        var hit = new WallImpact(new(399, 100), -Vector2.UnitX, new(80, 0));
        var trace = new MotionTrace(ModeKind.GravityBounce, Box, hit.Position);
        var scene = new EffectScene(12);
        trace.BeginStep(0);
        trace.OnImpact(hit);
        scene.Update(trace, 0);
        Check.True(!scene.Visible, "Tiny rebounds cannot shower sparks");
        trace.OnImpact(hit with { Incoming = new(300, 0) });
        scene.Update(trace, 0);
        int weak = scene.Sparks.Length;
        scene.Update(trace, 0.6);
        Check.True(!scene.Visible, "Old effects expire even if rendering was suspended");
        trace.BeginStep(1);
        trace.OnImpact(hit with { Incoming = new(6300, 0) });
        scene.Update(trace, 1);
        Check.True(weak > 0 && scene.Sparks.Length > weak, "Impact speed drives particle count");
        foreach (ref readonly var spark in scene.Sparks)
            Check.True(spark.Flash || spark.At(0.05f).X < hit.Position.X, "Sparks face inward");
        for (int i = 0; i < 1000; i++)
        {
            trace.BeginStep(i + 2);
            trace.OnImpact(hit with { Incoming = new(6800, 0) });
        }
        int samples = 0;
        while (trace.TryRead(out _)) samples++;
        Check.True(samples == MotionTrace.Capacity, "A stalled renderer cannot grow the queue");
        for (int i = 0; i < 100; i++)
        {
            trace.BeginStep(1002);
            trace.OnImpact(hit with { Incoming = new(5500, 0) });
        }
        scene.Update(trace, 1002);
        Check.True(scene.Sparks.Length == EffectScene.SparkCapacity, "Particle pool is bounded");

        var corner = new MotionTrace(ModeKind.IceDrift, Box, Vector2.Zero);
        corner.BeginStep(1003);
        corner.OnImpact(new(Vector2.Zero, Vector2.Normalize(new(100, 1)), new(-4000, -40)));
        scene.Update(corner, 1003);
        Check.True(scene.Sparks.ToArray().All(s => s.Flash || s.Velocity.X > 0 && s.Velocity.Y > 0),
            "An oblique corner strike keeps the entire fan inside both edges");

        var glance = new MotionTrace(ModeKind.IceDrift, Box, new(398.5f, 60));
        glance.BeginStep(1004);
        glance.OnImpact(hit with { Incoming = new(60, 4800) });
        scene.Update(glance, 1004);
        Check.True(scene.Trail.Length == 1 && scene.Sparks.IsEmpty,
            "Grazing a wall at speed keeps the trail continuous without a false blast");
    }

    private static void PacingAndDpi()
    {
        foreach (int hz in new[] { 30, 60, 75, 90, 120, 144, 165, 240 })
        {
            var clock = new FramePacer();
            int frames = 0;
            for (int i = 0; i < 10 * hz; i++)
                if (clock.Due(100 + (double)i / hz)) frames++;
            Check.True(frames == 10 * Math.Min(hz, 60), $"60 Hz scheduling on a {hz} Hz display");
            Check.True(clock.Due(300) && !clock.Due(300.00001), "Stalls never replay stale frames");
        }
        var screen = new MonitorRect(-1920, -320, 0, 760);
        foreach (double scale in new[] { 1, 1.25, 1.5, 1.75, 2, 2.5 })
        {
            Matrix map = OverlaySurface.DesktopTransform(screen, new(1 / scale, 0, 0, 1 / scale, 0, 0));
            var dip = map.Transform(new Point(-1, 379));
            Check.Near(1919, (float)(dip.X * scale), 0.001f, "Horizontal device-pixel alignment");
            Check.Near(699, (float)(dip.Y * scale), 0.001f, "Vertical device-pixel alignment");
        }
    }

    private static void RenderPixels()
    {
        var engine = new PhysicsEngine(() => { });
        var scene = new EffectScene(31);
        foreach (ModeKind kind in Enum.GetValues<ModeKind>())
        {
            engine.Activate(kind, Box, new(100, 120));
            engine.AddInput(280, 0);
            engine.Advance(1, 1);
            for (int i = 1; i < 7; i++) engine.Advance(1, 1 + i / 120d);
            scene.Update(engine.Trace, 1.05);
            var pixels = Rasterize(scene, 1.05);
            Check.True(pixels.Count(p => p != 0) > 100 && pixels[0] == 0 && pixels[^1] == 0,
                $"{kind} draws over a transparent background");
            if (kind == ModeKind.SpringCursor)
                Check.True(pixels[120 * 400 + 380] != 0 && pixels[120 * 400 + 375] != 0,
                    "The spring ends at the raw hand marker");
        }
        engine.Activate(ModeKind.IceDrift, Box, new(393, 120));
        engine.AddInput(600, 0);
        engine.Advance(1, 4);
        scene.Update(engine.Trace, 4.04);
        var impact = Rasterize(scene, 4.04);
        Check.True(impact[120 * 400 + 399] != 0 && impact.Take(110 * 400).Any(p => p != 0),
            "A flash touches the edge and sparks leave the trajectory");
        scene.Update(engine.Trace, 5);
        Check.True(Rasterize(scene, 5).All(p => p == 0), "Idle overlay contains no pixels");
    }

    private static int[] Rasterize(EffectScene scene, double now)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) EffectPainter.Draw(dc, scene, now);
        var image = new RenderTargetBitmap(400, 240, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        var pixels = new int[400 * 240];
        image.CopyPixels(pixels, 400 * 4, 0);
        return pixels;
    }

    private static void HostLifetime()
    {
        // Empty streams exercise the real STA thread without showing a window.
        using var tick = new ManualResetEventSlim();
        Exception? error = null;
        using (var host = new OverlayHost(() => { tick.Set(); return null; }, ex => error = ex))
        {
            host.Start();
            Check.True(tick.Wait(3000), "Rendering timer starts independently from input");
        }
        Check.True(error is null, $"Normal overlay shutdown: {error}");

        using var fault = new ManualResetEventSlim();
        var injected = new InvalidOperationException("test renderer failure");
        using var failed = new OverlayHost(() => throw injected, ex => { error = ex; fault.Set(); });
        failed.Start();
        Check.True(fault.Wait(3000) && error == injected, "Renderer failures reach the emergency stop path");
    }
}
