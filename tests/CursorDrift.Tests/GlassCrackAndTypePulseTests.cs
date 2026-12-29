using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CursorDrift.Core;
using CursorDrift.Overlay;
using CursorDrift.Physics;
using static CursorDrift.Core.NativeMethods;

namespace CursorDrift.Tests;

internal static class GlassCrackAndTypePulseTests
{
    private static readonly MonitorBounds Box = new(new MonitorRect(0, 0, 400, 240));

    public static void Run()
    {
        GlassCrackThresholdAndGeometry();
        GlassCrackEvictionAndRender();
        CrackStressAndRelease();
        PulseHotPath();
        TypePulseCadenceAndNudge();
        TypePulseOverlayAndKeyFilter();
    }

    private static void GlassCrackThresholdAndGeometry()
    {
        Check.True(!GlassCrackGenerator.ShouldTrigger(1799f), "Below 1800 px/s does not crack");
        Check.True(!GlassCrackGenerator.ShouldTrigger(float.NaN), "NaN speed does not crack");
        Check.True(GlassCrackGenerator.ShouldTrigger(1800f), "1800 px/s triggers crack");

        var rng = new Random(123);
        var low = GlassCrackGenerator.Create(new(399, 120), -Vector2.UnitX, 1800f, 1.0, rng);
        var mid = GlassCrackGenerator.Create(new(399, 120), -Vector2.UnitX, 3200f, 1.0, rng);
        var high = GlassCrackGenerator.Create(new(399, 120), -Vector2.UnitX, 5600f, 1.0, rng);

        foreach (var crack in new[] { low, mid, high })
        {
            Check.True(crack.BranchCount >= GlassCrackGenerator.MinBranches &&
                crack.BranchCount <= GlassCrackGenerator.MaxBranches,
                $"Branch count in [5,8]: {crack.BranchCount}");
            Check.True(crack.Lifetime >= GlassCrackGenerator.MinLifetime &&
                crack.Lifetime <= GlassCrackGenerator.MaxLifetime,
                $"Lifetime in [1.8,2.5]: {crack.Lifetime:F2}");
            Check.True(!crack.Segments.IsEmpty, "Crack contains polyline segments");
        }
        Check.True(mid.Radius > low.Radius && high.Radius > mid.Radius,
            "Higher impact speed scales crack radius");

        // Outside-in healing shrinks reach smoothly from 1 to 0.
        Check.Near(1f, low.VisibleReach(1.0), 0.001f, "Full reach at birth");
        float halfway = low.VisibleReach(1.0 + low.Lifetime * 0.5);
        Check.True(halfway > 0.5f && halfway < 0.9f, $"Partial inward heal halfway ({halfway:F2})");
        Check.Near(0f, low.VisibleReach(1.0 + low.Lifetime), 0.001f, "Zero reach at expiration");
    }

    private static void GlassCrackEvictionAndRender()
    {
        var trace = new MotionTrace(ModeKind.IceDrift, Box, new(399, 120));
        var scene = new EffectScene(19);
        var hit = new WallImpact(new(399, 120), -Vector2.UnitX, new(2800, 0));

        // Disabled flag prevents cracks.
        trace.BeginStep(1.0);
        trace.OnImpact(hit);
        scene.Update(trace, 1.0, glassCrackEnabled: false);
        Check.True(scene.GlassCracks.IsEmpty, "Disabled flag suppresses glass cracks");

        // Spawning 12 cracks keeps max 8 and evicts oldest 4.
        for (int i = 0; i < 12; i++)
        {
            double t = 2.0 + i * 0.01;
            trace.BeginStep(t);
            trace.OnImpact(hit with { Incoming = new(2400 + i * 150, 0) });
            scene.Update(trace, t, glassCrackEnabled: true);
        }
        Check.True(scene.GlassCracks.Length == GlassCrackGenerator.MaxCracks,
            "Glass crack pool capped at 8");
        Check.Near(2.04f, (float)scene.GlassCracks[0].Birth, 0.001f,
            "Oldest 4 cracks evicted cleanly");

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) EffectPainter.Draw(dc, scene, 2.15);
        var bmp = new RenderTargetBitmap(400, 240, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var pixels = new int[400 * 240];
        bmp.CopyPixels(pixels, 400 * 4, 0);
        Check.True(pixels.Count(p => p != 0) > 100, "Glass cracks render visible pixels");

        // Expire after max lifetime.
        scene.Update(trace, 2.2 + GlassCrackGenerator.MaxLifetime + 0.1, glassCrackEnabled: true);
        Check.True(scene.GlassCracks.IsEmpty, "All glass cracks heal and disappear after MaxLifetime");
    }

    private static void CrackStressAndRelease()
    {
        var scene = new EffectScene(5);
        var trace = new MotionTrace(ModeKind.IceDrift, Box, new(399, 120));
        var visual = new DrawingVisual();
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        for (int pass = 0; pass < 3; pass++)
        {
            int gen0 = GC.CollectionCount(0);
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            var weak = Burst(scene, trace, visual, pass * 10);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            int collections = GC.CollectionCount(0) - gen0;
            scene.Update(pass == 2 ? null : trace, pass * 10 + (pass == 0 ? 6 : 3), glassCrackEnabled: pass != 1);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Check.True(scene.GlassCracks.IsEmpty && weak.All(w => !w.IsAlive),
                "Expired, disabled and detached cracks become collectible");
            process.Refresh();
            Console.WriteLine($"Crack batch {pass + 1}: {process.HandleCount} handles, {allocated} bytes, {collections} Gen0 collections during burst");
        }
        GC.KeepAlive(scene);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference[] Burst(EffectScene scene, MotionTrace trace, DrawingVisual visual, double start)
    {
        var hit = new WallImpact(new(399, 120), -Vector2.UnitX, new(5600, 0));
        for (int frame = 0; frame < 180; frame++)
        {
            double time = start + frame / 60.0;
            trace.BeginStep(time);
            for (int i = 0; i < 12; i++) trace.OnImpact(hit);
            scene.Update(trace, time, glassCrackEnabled: true);
            Check.True(scene.GlassCracks.Length == 8, "Burst pool remains bounded");
            using var dc = visual.RenderOpen();
            EffectPainter.Draw(dc, scene, time);
        }
        return scene.GlassCracks.ToArray().Select(c => new WeakReference(c)).ToArray();
    }

    private static void PulseHotPath()
    {
        Check.True(!InputPolicy.IsTypePulseKey(0, WM_KEYDOWN, VK_ESCAPE, 0), "Escape excluded");
        var engine = new PhysicsEngine(() => { });
        engine.SetTypePulseEnabled(true);
        engine.Activate(ModeKind.IceDrift, Box, new(200, 120));
        engine.RecordTypePulse();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        const int count = 100000;
        for (int i = 0; i < count; i++)
            if (InputPolicy.IsTypePulseKey(0, WM_KEYDOWN, 'A', 0)) engine.RecordTypePulse();
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start);
        Check.True(GC.GetAllocatedBytesForCurrentThread() == bytes, "Pulse path allocates nothing");
        Console.WriteLine($"Synthetic pulse filter + increment: {elapsed.TotalNanoseconds / count:F1} ns average");
        engine.Pause();
        engine.RecordTypePulse();
        Check.True(engine.TypePulseSequence == count + 1, "Paused keydowns are discarded");
    }

    private static void TypePulseCadenceAndNudge()
    {
        var cadence = new TypePulseCadence();
        Check.True(cadence.Intensity == 0f, "Cadence starts at zero");
        float active = cadence.Step(3, 1f / 60f);
        Check.True(active > 0.2f, $"Typing burst lifts cadence intensity ({active:F2})");

        float decayed = active;
        for (int i = 0; i < 180; i++)
            decayed = cadence.Step(0, 1f / 60f);
        Check.True(decayed < 0.02f, $"Cadence decays smoothly when idle ({decayed:F4})");

        // Stationary / very slow cursor gets zero nudge.
        Check.True(TypePulseCadence.ComputeNudge(Vector2.Zero, 1, 0.5f) == Vector2.Zero,
            "Stationary cursor receives no nudge");
        Check.True(TypePulseCadence.ComputeNudge(new(20, 0), 2, 0.8f) == Vector2.Zero,
            "Slow cursor receives no nudge");

        // Moving cursor receives gentle forward-aligned bounded nudge.
        Vector2 nudge = TypePulseCadence.ComputeNudge(new(300, 0), 5, 1f);
        Check.True(nudge.X > 0f && MathF.Abs(nudge.Y) < 0.001f &&
            nudge.Length() <= TypePulseCadence.MaxNudgeImpulse + 0.01f,
            $"Moving cursor nudge aligned and bounded ({nudge.X:F2})");
    }

    private static void TypePulseOverlayAndKeyFilter()
    {
        // Privacy filter: accepts ordinary keydowns only; rejects modifiers, F12, keyup, syskey, injected.
        Check.True(InputPolicy.IsTypePulseKey(0, WM_KEYDOWN, 'A', 0), "Plain keydown accepted as pulse");
        Check.True(InputPolicy.IsTypePulseKey(0, WM_KEYDOWN, 0x20, 0), "Space keydown accepted as pulse");
        Check.True(!InputPolicy.IsTypePulseKey(-1, WM_KEYDOWN, 'A', 0), "Negative hook code rejected");
        Check.True(!InputPolicy.IsTypePulseKey(0, 0x0101, 'A', 0), "Keyup rejected");
        Check.True(!InputPolicy.IsTypePulseKey(0, WM_SYSKEYDOWN, 'A', 0), "Syskeydown rejected");
        Check.True(!InputPolicy.IsTypePulseKey(0, WM_KEYDOWN, VK_F12, 0), "F12 excluded from pulse");
        foreach (int mod in new[] { VK_SHIFT, VK_LSHIFT, VK_RSHIFT, VK_CONTROL, VK_LCONTROL, VK_RCONTROL, VK_MENU, VK_LMENU, VK_RMENU, VK_LWIN, VK_RWIN })
            Check.True(!InputPolicy.IsTypePulseKey(0, WM_KEYDOWN, mod, 0), $"Modifier {mod:X} excluded");
        Check.True(!InputPolicy.IsTypePulseKey(0, WM_KEYDOWN, 'A', LLKHF_INJECTED), "Injected key rejected");
        Check.True(!InputPolicy.IsTypePulseKey(0, WM_KEYDOWN, 'A', LLKHF_LOWER_IL_INJECTED), "Lower-IL injected key rejected");

        // EffectScene rings cap at 6 and boost trail brightness.
        var trace = new MotionTrace(ModeKind.IceDrift, Box, new(200, 120));
        var scene = new EffectScene(5);
        long seq = 0;
        for (int i = 0; i < 10; i++)
        {
            seq++;
            scene.Update(trace, 1.0 + i * 0.08, typePulseEnabled: true, typePulseSequence: seq);
        }
        Check.True(scene.TypePulseRings.Length <= EffectScene.TypePulseRingCapacity &&
            scene.TypePulseRings.Length >= 4,
            $"Type pulse rings bounded ({scene.TypePulseRings.Length})");
        Check.True(scene.TrailBoost > 0.2f, $"Trail boost reflects typing cadence ({scene.TrailBoost:F2})");

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) EffectPainter.Draw(dc, scene, 1.75);
        var bmp = new RenderTargetBitmap(400, 240, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var pixels = new int[400 * 240];
        bmp.CopyPixels(pixels, 400 * 4, 0);
        Check.True(pixels.Count(p => p != 0) > 100, "Type pulse rings render visible pixels");

        scene.Update(trace, 1.8, typePulseEnabled: false, typePulseSequence: seq);
        Check.True(scene.TypePulseRings.IsEmpty && scene.TrailBoost == 0f,
            "Disabling Type Pulse clears rings and boost");
    }
}
