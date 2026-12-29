using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CursorDrift.Audio;
using CursorDrift.Core;
using CursorDrift.Overlay;
using CursorDrift.Physics;

namespace CursorDrift.Tests;

internal static class PortalTests
{
    private static readonly MonitorBounds Box = new(new MonitorRect(0, 0, 1280, 900));

    public static void Run()
    {
        HighSpeedSegmentIntersection();
        EdgeAndWindowExits();
        ReflectedPathAndSessionCooldown();
        BidirectionalEnergyAndClamping();
        CooldownAndStationaryGuard();
        GravityBounceInfiniteFallLoop();
        CycleLifecycleAndAudio();
        OverlayDrawsPortalsWithoutCrossScreenTrail();
    }

    private static void HighSpeedSegmentIntersection()
    {
        var center = new Vector2(250, 300);
        bool hit = PortalTransit.SegmentIntersectsCircle(
            new(100, 300), new(400, 300), center, PortalTransit.DefaultRadius, out float tHit);
        Check.True(hit && tHit > 0.30f && tHit < 0.40f,
            $"High-speed 300 px jump intersects 44 px portal (t={tHit:F3})");

        bool miss = PortalTransit.SegmentIntersectsCircle(
            new(100, 240), new(400, 240), center, PortalTransit.DefaultRadius, out _);
        Check.True(!miss, "Near-miss segment does not intersect portal");

        bool inside = PortalTransit.SegmentIntersectsCircle(
            new(255, 305), new(280, 305), center, PortalTransit.DefaultRadius, out float tInside);
        Check.True(inside && tInside == 0f, "Segment starting inside portal hits at t=0");
    }

    private static void EdgeAndWindowExits()
    {
        Check.True(!PortalTransit.SegmentIntersectsCircle(new(-1e6f, 45), new(1e6f, 45),
            Vector2.Zero, 44, out _), "Long near miss is not a tangent");
        Check.True(PortalTransit.SegmentIntersectsCircle(new(-1e6f, 44), new(1e6f, 44),
            Vector2.Zero, 44, out _), "Long tangent still hits");

        var bounds = new MonitorBounds(new MonitorRect(-800, -600, 0, 0), new MonitorRect(0, 0, 800, 600));
        var pair = new PortalState(new PortalNode(new(200, 300), PortalKind.Blue, 0),
            new PortalNode(new(-1, -600), PortalKind.Orange, 0));
        double last = double.NegativeInfinity;
        Check.True(PortalTransit.TryTeleport(new(120, 300), new(260, 300), new(float.MaxValue, 0),
            pair, bounds, 1, ref last, out var hit) && hit.ExitPosition == bounds.Clamp(hit.ExitPosition) &&
            Vector2.Distance(hit.ExitPosition, new(-1, -600)) > 44 && float.IsFinite(hit.ExitVelocity.Length()),
            "Upper-left corner clears the exit at extreme speed");
        Check.True(!PortalTransit.TryTeleport(new(120, 300), new(260, 300), new(900, 0),
            pair, bounds, 0.99, ref last, out _), "Out-of-order step cannot bypass cooldown");
        pair = pair with { Orange = new PortalNode(new(500, 300), PortalKind.Orange, 0) };
        var wall = new WindowRect(490, 200, 700, 400);
        Check.True(PortalTransit.TryTeleport(new(120, 300), new(260, 300), new(900, 0),
            pair, bounds, 1.1, ref last, out hit, [wall]) && !wall.ContainsInterior(hit.ExitPosition),
            "Partially buried exit uses an open side at 100 ms");
        Check.True(!PortalTransit.TryTeleport(new(120, 300), new(260, 300), new(900, 0),
            pair, bounds, 2, ref last, out _, [new(400, 200, 700, 400)]) && last == 1.1,
            "Fully buried exit cancels without arming cooldown");
        int events = 0;
        var engine = new PhysicsEngine(() => { }, readObstacles: () => [new(400, 200, 700, 400)],
            onPortal: _ => events++);
        engine.Activate(ModeKind.IceDrift, Box, new(140, 300));
        engine.CyclePortal(new(200, 300));
        engine.CyclePortal(new(500, 300));
        engine.AddInput(600, 0);
        engine.Advance(1, 2);
        Check.True(events == 0 && engine.Latest!.Position.X is > 156 and < 200,
            "Pinball snapshot reaches the portal solver and preserves normal travel");
    }

    private static void ReflectedPathAndSessionCooldown()
    {
        int impacts = 0, events = 0;
        var engine = new PhysicsEngine(() => { }, _ => impacts++, onPortal: _ => events++);
        engine.SetTargetSettings(new PhysicsSettings(0, 1, 220), true);
        engine.CyclePortal(new(1279, 300), 0, 24);
        engine.CyclePortal(new(500, 300), 0);
        foreach (double time in new[] { 1.0, 1.099, 1.101 })
        {
            engine.Activate(ModeKind.IceDrift, Box, new(1249, 300));
            engine.AddInput(900, 0);
            engine.Advance(1, time);
            if (time == 1) Check.True(events == 1 && impacts == 0 && engine.Latest!.Velocity.X > 0,
                "Crossing before rebound replaces the later impact");
            if (time == 1.099) Check.True(events == 1 && impacts == 1, "Resume respects cooldown");
            engine.Pause();
        }
        Check.True(events == 2, "Transit resumes after cooldown");
    }

    private static void BidirectionalEnergyAndClamping()
    {
        var portals = new PortalState(
            new PortalNode(new(200, 300), PortalKind.Blue, 0),
            new PortalNode(new(700, 300), PortalKind.Orange, 0),
            PortalTransit.DefaultRadius);
        double last = double.NegativeInfinity;

        // Blue -> Orange preserves speed and places cursor outside exit rim.
        bool blueToOrange = PortalTransit.TryTeleport(
            new(120, 300), new(210, 300), new(1500, 0), portals, Box, 1.0, ref last, out var forward);
        Check.True(blueToOrange && forward.EntryKind == PortalKind.Blue, "Blue -> Orange transit fires");
        Check.Near(700f + PortalTransit.DefaultRadius + PortalTransit.ExitClearance, forward.ExitPosition.X, 0.01f,
            "Exit clears Orange rim");
        Check.Near(1500f, forward.ExitVelocity.Length(), 0.01f, "Speed magnitude preserved");

        // Orange -> Blue after cooldown succeeds and caps extreme speed.
        bool orangeToBlue = PortalTransit.TryTeleport(
            new(780, 300), new(690, 300), new(-9000, 0), portals, Box, 1.2, ref last, out var backward);
        Check.True(orangeToBlue && backward.EntryKind == PortalKind.Orange, "Orange -> Blue transit fires");
        Check.True(backward.ExitPosition.X < 200f - PortalTransit.DefaultRadius, "Exit clears Blue rim");
        Check.Near(PortalTransit.MaxExitSpeed, backward.ExitVelocity.Length(), 0.01f,
            "Exit speed capped cleanly");

        // Multi-monitor negative coordinates clamp properly.
        var multi = new MonitorBounds(new MonitorRect(-1000, 0, 0, 600), new MonitorRect(0, 0, 800, 600));
        var edgePortals = new PortalState(
            new PortalNode(new(-500, 300), PortalKind.Blue, 0),
            new PortalNode(new(-990, 300), PortalKind.Orange, 0),
            PortalTransit.DefaultRadius);
        last = double.NegativeInfinity;
        bool clamped = PortalTransit.TryTeleport(
            new(-420, 300), new(-520, 300), new(-800, 0), edgePortals, multi, 2.0, ref last, out var edgeHit);
        Check.True(clamped && edgeHit.ExitPosition.X >= -1000f && edgeHit.ExitPosition.X <= -999f,
            "Multi-monitor negative exit clamps to desktop edge");
    }

    private static void CooldownAndStationaryGuard()
    {
        var portals = new PortalState(
            new PortalNode(new(200, 300), PortalKind.Blue, 0),
            new PortalNode(new(500, 300), PortalKind.Orange, 0),
            PortalTransit.DefaultRadius);
        double last = double.NegativeInfinity;

        // Stationary cursor inside portal does not yank immediately.
        bool stationary = PortalTransit.TryTeleport(
            new(200, 300), new(201, 300), new(20, 0), portals, Box, 0.5, ref last, out _);
        Check.True(!stationary, "Stationary cursor inside portal is ignored");

        // Valid transit arms 100 ms cooldown.
        bool first = PortalTransit.TryTeleport(
            new(120, 300), new(210, 300), new(1200, 0), portals, Box, 1.0, ref last, out _);
        Check.True(first, "First transit succeeds");

        bool tooSoon = PortalTransit.TryTeleport(
            new(580, 300), new(490, 300), new(-1200, 0), portals, Box, 1.05, ref last, out _);
        Check.True(!tooSoon, "50 ms cooldown blocks bounce-back loop");

        bool afterCooldown = PortalTransit.TryTeleport(
            new(580, 300), new(490, 300), new(-1200, 0), portals, Box, 1.11, ref last, out _);
        Check.True(afterCooldown, "110 ms allows next transit");
    }

    private static void GravityBounceInfiniteFallLoop()
    {
        int events = 0;
        var engine = new PhysicsEngine(() => { }, onPortal: _ => events++);
        engine.Activate(ModeKind.GravityBounce, Box, new(400, 300));
        engine.SetTargetSettings(new PhysicsSettings(0f, 0.9f, 220f), immediate: true);
        engine.CyclePortal(new(400, 200), 0.0); // Blue (top)
        engine.CyclePortal(new(400, 760), 0.0); // Orange (bottom)

        for (int i = 0; i < 480; i++)
        {
            engine.Advance(1, 1.0 + i * FixedStepClock.Step);
            var latest = engine.Latest;
            if (latest is not null)
            {
                Check.True(float.IsFinite(latest.Position.X) && float.IsFinite(latest.Position.Y) &&
                    float.IsFinite(latest.Velocity.X) && float.IsFinite(latest.Velocity.Y),
                    "Gravity loop stays finite");
                Check.True(latest.Position.Y >= 0f && latest.Position.Y <= 899f,
                    "Gravity loop stays in bounds");
            }
        }
        Check.True(events >= 4, $"GravityBounce infinite fall looped {events} times");
    }

    private static void CycleLifecycleAndAudio()
    {
        var engine = new PhysicsEngine(() => { });
        Check.True(engine.CyclePortal(new(100, 100), 1.0) == 1 &&
            engine.Portals.Blue.HasValue && !engine.Portals.Orange.HasValue, "1st press places Blue portal");
        Check.True(engine.CyclePortal(new(400, 100), 1.1) == 2 &&
            engine.Portals.IsPairActive, "2nd press places Orange portal");
        Check.True(engine.CyclePortal(new(600, 100), 1.2) == 0 &&
            engine.Portals.Count == 0, "3rd press clears portal pair");

        engine.CyclePortal(new(100, 100), 1.3);
        engine.ClearPortals();
        Check.True(engine.Portals.Count == 0, "ClearPortals clears immediately");

        short[] pcm = ImpactSynthesizer.SynthesizePortalPcm(1800f);
        Check.True(pcm.Length > 4000 && pcm.Length < 10000, $"Valid portal PCM length ({pcm.Length})");
        double sumSq = 0;
        foreach (short s in pcm) sumSq += (double)s * s;
        double rms = Math.Sqrt(sumSq / pcm.Length);
        Check.True(rms > 500, $"Portal audio is audible (RMS {rms:F0})");
    }

    private static void OverlayDrawsPortalsWithoutCrossScreenTrail()
    {
        var smallBox = new MonitorBounds(new MonitorRect(0, 0, 400, 240));
        var engine = new PhysicsEngine(() => { });
        engine.Activate(ModeKind.IceDrift, smallBox, new(10, 120));
        engine.SetTargetSettings(new PhysicsSettings(0f, 1f, 220f), immediate: true);
        engine.CyclePortal(new(80, 120), 1.0, 32f);
        engine.CyclePortal(new(320, 120), 1.0, 32f);
        engine.AddInput(300, 0);
        engine.Advance(4, 1.05);

        var scene = new EffectScene(77);
        scene.Update(engine.Trace, 1.05, portals: engine.Portals);
        Check.True(scene.Visible && scene.Portals.IsPairActive && scene.PortalRipples.Length >= 1,
            "Teleport populates portal ripple");

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) EffectPainter.Draw(dc, scene, 1.05);
        var bmp = new RenderTargetBitmap(400, 240, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var pixels = new int[400 * 240];
        bmp.CopyPixels(pixels, 400 * 4, 0);
        Check.True(pixels.Count(p => p != 0) > 1000, "Portals and ripples draw visible pixels");
        Check.True(pixels[120 * 400 + 200] == 0, "No cross-screen trail line between Blue and Orange portals");
    }
}
