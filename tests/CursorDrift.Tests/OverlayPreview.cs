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

// Offline, reproducible visual review. --preview emits BGRA 1280x720 at 60 Hz
// on redirected stdout. The background, caption and pointer exist only here.
internal static class OverlayPreview
{
    private const int Width = 1280, Height = 720;
    private static readonly MonitorBounds Bounds = new(new MonitorRect(0, 0, Width, Height));
    private static readonly Geometry Arrow = Geometry.Parse("M0,0 L1,23 7,17 11,26 15,24 11,15 20,15Z");
    private static readonly Pen Outline = new(Brushes.Black, 2.5) { LineJoin = PenLineJoin.Round };

    internal static void Write(Stream output)
    {
        var buffer = new byte[Width * Height * 4];
        var frame = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        var engine = new PhysicsEngine(() => { });
        var scene = new EffectScene(2026);
        foreach (ModeKind kind in Enum.GetValues<ModeKind>())
        {
            Vector2 hand = kind switch
            {
                ModeKind.IceDrift => new(240, 512),
                ModeKind.SpringCursor => new(185, 380),
                _ => new(230, 220)
            };
            engine.Activate(kind, Bounds, hand);
            var backdrop = Backdrop(kind);
            for (int step = 0; step < 480; step++)
            {
                double t = step / 120d;
                var input = Gesture(kind, step, hand);
                hand += input;
                engine.AddInput((int)input.X, (int)input.Y);
                engine.Advance(1, t);
                if (step % 2 == 0) continue;
                scene.Update(engine.Trace, t);
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawDrawing(backdrop);
                    EffectPainter.Draw(dc, scene, t);
                    var position = engine.Latest!.Position;
                    dc.PushTransform(new TranslateTransform(position.X, position.Y));
                    dc.DrawGeometry(Brushes.White, Outline, Arrow);
                    dc.Pop();
                }
                frame.Render(visual);
                frame.CopyPixels(buffer, Width * 4, 0);
                output.Write(buffer);
            }
        }
        engine.RequestStop();
    }

    private static Vector2 Gesture(ModeKind kind, int step, Vector2 hand)
    {
        if (kind == ModeKind.IceDrift)
            return step switch
            {
                >= 12 and < 27 => new(64, -16),
                >= 92 and < 110 => new(-52, 23),
                >= 186 and < 202 => new(30, -48),
                >= 282 and < 305 => new(46, 19),
                >= 380 and < 397 => new(-38, -32),
                _ => default
            };
        if (kind == ModeKind.GravityBounce)
            return step switch
            {
                >= 12 and < 23 => new(25, -2),
                >= 170 and < 182 => new(-23, -10),
                >= 310 and < 323 => new(17, -6),
                _ => default
            };

        double phase = Math.Clamp((step - 10) / 210d, 0, 2) * 2 * Math.PI;
        return new Vector2((float)Math.Round(640 - 455 * Math.Cos(phase)),
            (float)Math.Round(380 - 182 * Math.Sin(2 * phase))) - hand;
    }

    private static DrawingGroup Backdrop(ModeKind kind)
    {
        var group = new DrawingGroup();
        using var dc = group.Open();
        var (title, color) = kind switch
        {
            ModeKind.IceDrift => ("冰面漂移", Color.FromRgb(84, 215, 255)),
            ModeKind.SpringCursor => ("橡皮筋牵引", Color.FromRgb(222, 140, 255)),
            _ => ("重力弹珠", Color.FromRgb(255, 163, 82))
        };
        var accent = new SolidColorBrush(color);
        var paper = new SolidColorBrush(Color.FromRgb(16, 21, 32));
        var muted = new SolidColorBrush(Color.FromRgb(152, 169, 193));
        var dots = new SolidColorBrush(Color.FromRgb(46, 56, 75));
        dc.DrawRectangle(paper, null, new Rect(0, 0, Width, Height));
        for (int y = 28; y < Height; y += 32)
        for (int x = 32; x < Width; x += 32)
            if (y > 115) dc.DrawEllipse(dots, null, new Point(x, y), 1, 1);

        void Text(string text, string family, double size, Brush brush, int x, int y) =>
            dc.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(family), size, brush, 1), new Point(x, y));
        Text("CursorDrift", "Segoe UI Semibold", 20, accent, 44, 28);
        Text(title, "Microsoft YaHei UI Bold", 33, Brushes.White, 42, 56);
        Text($"Ctrl + Alt + {(int)kind + 1}", "Consolas", 20, muted, 1086, 41);
        return group;
    }
}
