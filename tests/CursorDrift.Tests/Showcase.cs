using System.Globalization;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CursorDrift.Core;
using CursorDrift.Overlay;
using CursorDrift.Physics;

namespace CursorDrift.Tests;

// Offline README capture. stdout is raw BGRA, 960x500 at 24 fps.
// No desktop capture, hooks or input injection. The window props and captions
// belong to the preview. All movement and overlay effects come from the app.
internal static class Showcase
{
    private const int Width = 960, Height = 500, Frames = 96;
    private static readonly MonitorBounds Stage = new(new MonitorRect(16, 96, 944, 458));
    private static readonly Geometry Pointer = Geometry.Parse("M0,0 L1,26 7,20 12,30 17,27 12,17 23,17Z");
    private static readonly Pen Border = new(Brushes.Black, 2.6) { LineJoin = PenLineJoin.Round };
    private static readonly string[] Titles = ["Screen Portals", "Glass Crack", "Type Pulse"];
    private static readonly string[] Labels = ["屏幕传送门", "超速玻璃裂纹", "码字节奏推力"];
    private static readonly string[] Hints = ["Ctrl + Alt + T", "Window Pinball   /   0.2×", "Simulated pulses"];
    private static readonly int[] Colors = [0x59dfff, 0xffad65, 0x75efce];

    internal static void Write(Stream output)
    {
        var buffer = new byte[Width * Height * 4];
        var target = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        for (int chapter = 0; chapter < 3; chapter++)
        {
            WindowRect[] windows = chapter == 1 ? [new(46, 142, 210, 419), new(750, 142, 914, 419)] : [];
            var engine = new PhysicsEngine(() => { }, readObstacles: () => windows);
            var scene = new EffectScene(501);
            var backdrop = Background(chapter, windows);
            var accent = Ink(Colors[chapter]);
            Vector2 start = chapter switch { 0 => new(50, 190), 1 => new(300, 175), _ => new(84, 350) };
            engine.Activate(ModeKind.IceDrift, Stage, start);
            var settings = new PhysicsSettings(chapter == 2 ? 1.25f : 0.09f, 0.94f, 220);
            engine.SetTargetSettings(settings, true);
            PhysicsEngine? baseline = null;
            var control = new EffectScene(501);
            if (chapter == 0)
            {
                engine.CyclePortal(new(343, 190), -1, 64);
                engine.CyclePortal(new(617, 363), -1);
                engine.AddInput(110, 0);
            }
            else if (chapter == 1) engine.AddInput(510, 36);
            else
            {
                // Same throw and friction on both tracks. Only the bottom one receives pulses.
                baseline = new PhysicsEngine(() => { });
                baseline.Activate(ModeKind.IceDrift, Stage, new(start.X, 210));
                baseline.SetTargetSettings(settings, true);
                baseline.AddInput(55, 0);
                engine.SetTypePulseEnabled(true);
                engine.AddInput(55, 0);
            }

            // One physics tick per frame for slow-motion impacts, five for real time.
            int stride = chapter == 1 ? 1 : 5;
            int lastPulse = -100;
            for (int frame = 0; frame < Frames; frame++)
            {
                if (chapter == 2 && frame % 24 is 3 or 6 or 9 or 16 or 20)
                {
                    engine.RecordTypePulse();
                    lastPulse = frame;
                }
                double now = (frame + 1) * stride / 120d;
                engine.Advance(stride, now);
                scene.Update(engine.Trace, now, portals: engine.Portals, glassCrackEnabled: true,
                    typePulseEnabled: chapter == 2, typePulseSequence: engine.TypePulseSequence);
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawDrawing(backdrop);
                    DrawCursor(dc, scene, now);
                    if (baseline is not null)
                    {
                        baseline.Advance(stride, now);
                        control.Update(baseline.Trace, now);
                        DrawCursor(dc, control, now);
                        for (int i = -7; i <= 7; i++)
                        {
                            double height = 4 + 22 * Math.Exp(-Math.Pow((frame - lastPulse) * 1.7 - Math.Abs(i), 2) / 4);
                            dc.DrawRoundedRectangle(accent, null, new Rect(476 + 12 * i, 423 - height / 2, 6, height), 3, 3);
                        }
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        double fraction = i < chapter ? 1 : i == chapter ? (frame + 1d) / Frames : 0;
                        dc.DrawRoundedRectangle(Ink(Colors[i]), null, new Rect(32 + i * 302, 476, 292 * fraction, 4), 2, 2);
                    }
                }
                target.Render(visual);
                target.CopyPixels(buffer, Width * 4, 0);
                output.Write(buffer);
            }
            engine.RequestStop();
            baseline?.RequestStop();
        }
    }

    private static void DrawCursor(DrawingContext dc, EffectScene scene, double now)
    {
        EffectPainter.Draw(dc, scene, now);
        dc.PushTransform(new TranslateTransform(scene.Position.X, scene.Position.Y));
        dc.DrawGeometry(Brushes.White, Border, Pointer);
        dc.Pop();
    }

    private static SolidColorBrush Ink(int rgb) =>
        new(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

    private static DrawingGroup Background(int chapter, WindowRect[] windows)
    {
        var group = new DrawingGroup();
        using var dc = group.Open();
        var accent = Ink(Colors[chapter]);
        var muted = Ink(0xa9b9d4);
        var rule = Ink(0x29384d);
        dc.DrawRectangle(Ink(0x0a101d), null, new Rect(0, 0, Width, Height));
        dc.DrawRoundedRectangle(Ink(0x101c2f), new Pen(rule, 1), new Rect(16, 96, 928, 362), 14, 14);
        for (int x = 48; x <= 912; x += 24)
        for (int y = 120; y <= 432; y += 24)
            dc.DrawEllipse(rule, null, new Point(x, y), 1, 1);
        for (int i = 0; i < 3; i++)
            dc.DrawRoundedRectangle(rule, null, new Rect(32 + i * 302, 476, 292, 4), 2, 2);

        void Text(string label, string font, double size, Brush brush, double x, double y, bool right = false)
        {
            var line = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(font), size, brush, 1);
            dc.DrawText(line, new Point(right ? x - line.Width : x, y));
        }
        Text($"0{chapter + 1}   /   CURSORDRIFT", "Consolas", 16, accent, 32, 15);
        Text(Titles[chapter], "Segoe UI Semibold", 32, Brushes.White, 30, 36);
        Text(Labels[chapter], "Microsoft YaHei UI", 21, muted, new[] { 267, 225, 211 }[chapter], 49);
        Text(Hints[chapter], "Consolas", 19, accent, 926, 42, true);
        if (chapter == 2)
        {
            Text("OFF   /   关闭", "Microsoft YaHei UI", 18, muted, 76, 139);
            Text("ON    /   开启", "Microsoft YaHei UI", 18, accent, 76, 279);
            foreach (int y in new[] { 210, 350 })
            {
                dc.DrawLine(new Pen(rule, 1), new(84, y), new(876, y));
                for (int x = 84; x <= 876; x += 72)
                    dc.DrawLine(new Pen(Ink(0x415570), 1), new(x, y - 5), new(x, y + 5));
            }
        }

        foreach (var w in windows)
        {
            dc.DrawRoundedRectangle(Ink(0x1b2a41), new Pen(Ink(0x506788), 1),
                new Rect(w.Left, w.Top, w.Width, w.Height), 9, 9);
            dc.DrawLine(new Pen(Ink(0x354864), 1), new(w.Left, w.Top + 34), new(w.Right, w.Top + 34));
            for (int i = 0; i < 3; i++)
                dc.DrawEllipse(muted, null, new Point(w.Left + 17 + 14 * i, w.Top + 17), 3, 3);
            for (int i = 0; i < 8; i++)
            {
                int inset = i % 4 == 0 ? 17 : 32;
                dc.DrawRoundedRectangle(Ink(i % 4 == 0 ? 0x426286 : 0x30435f), null,
                    new Rect(w.Left + inset, w.Top + 59 + i * 24, 65 + (i * 37 % 48), 6), 3, 3);
            }
        }
        return group;
    }
}
