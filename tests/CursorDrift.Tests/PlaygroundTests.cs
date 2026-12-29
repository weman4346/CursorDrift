using System.Numerics;
using System.Windows.Media;
using CursorDrift.Core;
using CursorDrift.Overlay;
using CursorDrift.Physics;

namespace CursorDrift.Tests;

internal static class PlaygroundTests
{
    private static readonly MonitorBounds Box = new(new MonitorRect(-800, -200, 800, 600));

    internal static void Run()
    {
        OrbitAndTransit();
        SandboxEditing();
        SweepSurfaces();
        FieldsAndPortals();
        PlaygroundStress();
    }

    private static void SandboxEditing()
    {
        var blade = new SandboxBoard([], SandboxTool.Spinner).Place(new(0, 0)).Place(new(120, 0), 22);
        Check.Near(0, blade.Pieces[0].Shape(22).Angle, 0.0001f, "New blade matches preview even on an old board");
        var board = SandboxBoard.Empty;
        var scene = new EffectScene();
        foreach (var type in Enum.GetValues<SandboxTool>())
        {
            var start = (board with { Tool = type }).Place(new(-120, 100));
            Check.True(start.Undo().Start is null && start.Pieces.Length == board.Pieces.Length,
                "Undo cancels draft before touching completed pieces");
            scene.Update(null, 0, sandbox: new(start, new(-40, 160), 0));
            Check.True(scene.Visible, "Placement preview remains visible while paused");
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) EffectPainter.Draw(dc, scene, 0);
            Check.True(!visual.ContentBounds.IsEmpty, "Draft draws on a negative-coordinate screen");
            board = start.Place(new(-40, 160));
            Check.True(board.Start is null && board.Pieces[^1].Tool == type, "Second mark commits selected tool");
        }
        Check.True(board.RemoveAt(new(-120, 100), 0).Pieces.Length == board.Pieces.Length - 1,
            "Remove only topmost covering piece");
        var copy = board;
        for (int i = 0; i < 40; i++) board = board.Place(new(0, 0)).Place(new(100, 100));
        Check.True(board.Pieces.Length == SandboxBoard.Limit && copy.Pieces.Length == 7,
            "Placement stays bounded and leaves earlier snapshots alone");
        Check.True(board.Undo().Pieces.Length == SandboxBoard.Limit - 1, "Undo works at capacity");
    }

    private static void SweepSurfaces()
    {
        static Vector2 Move(SandboxTool tool, Vector2 p, Vector2 d, out Vector2 v)
        {
            var shape = new SandboxPiece(tool, 0, 0, 100, 0).Shape(0);
            v = d * 120;
            return WindowCollider.Move(Box, [shape], p, d, ref v, 0.6f);
        }
        var down = new Vector2(0, 50);
        var start = new Vector2(50, -25);
        Check.True(Move(SandboxTool.Wall, start, down, out var v).Y < -6 && v.Y < 0,
            "Thin wall stops a high-speed throw");
        Move(SandboxTool.Spring, start, down, out v);
        Check.True(v.Y < -6000 && v.Length() <= 7200, "Superelastic rebound remains capped");
        Check.True(Move(SandboxTool.Platform, start, down, out v).Y < 0 && v.Y < 0 &&
            Move(SandboxTool.Platform, start + down, -down, out v).Y < 0 && v.Y == -6000,
            "One-way ledge only blocks downward movement");
        Check.True(Move(SandboxTool.Wall, new(50, 0), down, out v).Y == 50,
            "Starting inside a barrier never traps the pointer");
        Move(SandboxTool.Bumper, new(-120, 30), new(50, 0), out v);
        Check.True(v.X < 0 && v.Y > 0, "Disk reflects radially");
        Move(SandboxTool.Spinner, new(90, 10), default, out v);
        Check.True(v.Y > 0, "Moving paddle launches a stationary cursor");
        var block = new SandboxPiece(SandboxTool.Wall, 750, 0, 760, 200).Shape(0);
        v = new(7200, 0);
        int hits = 0;
        var after = WindowCollider.Move(Box, [block], new(790, 100), new(60, 0), ref v, 1, _ => hits++);
        Check.True(hits == 2 && after.X > 760 && v.X > 0, "A desktop rebound cannot skip a second obstacle");
    }

    private static void FieldsAndPortals()
    {
        static float Travel(SandboxTool type, bool enabled)
        {
            var sim = new PhysicsEngine(() => { })
            {
                Sandbox = new([new(type, -100, 0, 100, 0)], Enabled: enabled)
            };
            sim.Activate(ModeKind.IceDrift, Box, Vector2.Zero);
            sim.AddInput(80, 0);
            sim.Advance(1, 1);
            sim.Advance(4, 1.04);
            return sim.Latest!.Velocity.X;
        }
        float baseline = Travel(SandboxTool.Slow, false);
        Check.True(Travel(SandboxTool.Slow, true) < baseline && Travel(SandboxTool.Boost, true) > baseline,
            "Active fields change velocity and disabled layouts do not");
        var v = new Vector2(7200, 0);
        var strip = new SandboxPiece(SandboxTool.Slow, 0, 0, 0, 100).Shape(0);
        WindowCollider.Move(Box, [strip], new(-30, 30), new(60, 0), ref v, 0.9f);
        Check.Near(7200 * MathF.Exp(-10f / 600), v.X, 0.01f,
            "Travel through a 12 px strip in a 60 px step applies exactly 1/5 step of damping");
        var pair = new PortalState(new PortalNode(new(-300, 100), PortalKind.Blue, 0),
            new PortalNode(new(300, 100), PortalKind.Orange, 0));
        double last = double.NegativeInfinity;
        var disk = new SandboxPiece(SandboxTool.Bumper, 300, 100, 420, 100).Shape(0);
        Check.True(!PortalTransit.TryTeleport(new(-400, 100), new(-300, 100), new(1000, 0),
            pair, Box, 1, ref last, out _, [disk]), "Blocked portal cannot eject into a bumper");
        Check.True(PortalTransit.TryTeleport(new(-400, 100), new(-300, 100), new(1000, 0),
            pair, Box, 1, ref last, out _, [disk with { Tool = SandboxTool.Slow }]),
            "Passable fields do not block exits");
    }

    private static void PlaygroundStress()
    {
        var board = new SandboxBoard(Enum.GetValues<SandboxTool>().Select((tool, i) =>
            new SandboxPiece(tool, -550 + 155 * i, 180, -460 + 155 * i, 220)).ToArray());
        var sim = new PhysicsEngine(() => { }, readObstacles: () => [new(-120, 100, 0, 180)])
        { OrbitalsEnabled = true, Sandbox = board };
        var random = new Random(511);
        foreach (var mode in Enum.GetValues<ModeKind>())
        {
            sim.Activate(mode, Box, new(-500, 90));
            for (int i = 0; i < 1200; i++)
            {
                if (i % 12 == 0) sim.AddInput(random.Next(-550, 551), random.Next(-550, 551));
                sim.Advance(1);
                var frame = sim.Latest!;
                Check.True(Box.Clamp(frame.Position) == frame.Position && frame.Velocity.Length() <= 7200.01f,
                    "Mixed sandbox stays on desktop and within speed limit");
            }
        }
    }

    private static void OrbitAndTransit()
    {
        var engine = new PhysicsEngine(() => { }) { OrbitalsEnabled = true };
        var reference = new PhysicsEngine(() => { });
        foreach (var sim in new[] { engine, reference })
        {
            sim.Activate(ModeKind.IceDrift, Box, new(-420, 200));
            sim.CyclePortal(new(-300, 200));
            sim.CyclePortal(new(450, 200));
            sim.ToggleWell(new(300, 80));
        }
        var scene = new EffectScene(12);
        for (int i = 0; i < 600; i++)
        {
            foreach (var sim in new[] { engine, reference })
            {
                if (i == 20) sim.AddInput(400, 0);
                sim.Advance(1, i / 120d);
            }
            Check.True(engine.Latest == reference.Latest, "Followers never steer the system pointer");
            var frame = engine.Trace!.Satellites!;
            foreach (var moon in new[] { frame.Cyan, frame.Gold, frame.Violet })
                Check.True(Box.Clamp(moon.Position) == moon.Position && float.IsFinite(moon.Velocity.Length()),
                    "Satellite stays finite on a negative-coordinate desktop");
            if (i == 26) Check.True(frame.Cyan.Position.X > 0 && frame.Gold.Position.X < 0,
                "Followers cross portals in sequence");
        }
        scene.Update(engine.Trace, 5);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) EffectPainter.Draw(dc, scene, 5);
        Check.True(scene.Satellites is not null && !visual.ContentBounds.IsEmpty, "Orbitals render after settling");
        engine.OrbitalsEnabled = false;
        engine.Advance(1, 5.01);
        Check.True(engine.Trace!.Satellites is null, "Disable clears published frame");
        engine.Pause();
        scene.Update(engine.Trace, 5.02);
        Check.True(!scene.Visible, "Pause clears followers");
    }
}
