using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using CursorDrift.Physics;

namespace CursorDrift.Overlay;

// All geometry is expressed in desktop pixels. Pens, including the opacity
// ramps, are immutable and shared by every display.
internal static class EffectPainter
{
    private const int Levels = 48;
    private static readonly Pen[][] Ice = Ribbon(0x2463ff, 0x41e7ff);
    private static readonly Pen[][] Spring = Ribbon(0x7234e8, 0xf09aff);
    private static readonly Pen[][] Gravity = Ribbon(0xff3658, 0xffac46);
    private static readonly Pen[] Wire =
    [
        Stroke(0x442469, 0.42, 4.6), Stroke(0xc57aff, 0.9, 2.5),
        Stroke(0xfffaff, 1, 1.05)
    ];
    private static readonly Pen[] Fire = Ramp(t => Stroke(Mix(0xff531e, 0xffed97, t), t, 0.8 + 1.6 * t));
    private static readonly Pen[] FireGlow = Ramp(t => Stroke(0xff7718, t * 0.32, 1.8 + 3 * t));
    private static readonly Brush Flash = Halo(0xfffaac, 0xff6c00);
    private static readonly Brush Target = Halo(0xffddff, 0x8100ff);
    private static readonly Brush WellHalo = Halo(0x8864ff, 0x261a5e);
    private static readonly Brush WellCore = Solid(0x080b14, 0.90);
    private static readonly Brush WellMote = Solid(0xdcf6ff, 0.85);
    private static readonly Pen WellPhotonRing = Stroke(0xf2e6ff, 0.86, 1.1);
    private static readonly Pen WellArcOuter = Stroke(0xa88cff, 0.60, 1.5);
    private static readonly Pen WellArcInner = Stroke(0x5be0ff, 0.40, 1.1);
    private static readonly Brush WhiteHalo = Halo(0xffd27d, 0xff7b29);
    private static readonly Brush WhiteCore = Solid(0xfff8e8, 0.92);
    private static readonly Pen WhiteRim = Stroke(0xffd68a, 0.90, 1.4);
    private static readonly Pen WhiteWave = Stroke(0xffca7a, 0.56, 1.2);
    private static readonly Pen OrbitRing = Stroke(0x7beeff, 0.72, 1.3);
    private static readonly Brush OrbitLabel = Solid(0xe6f8ff, 0.90);
    private static readonly Brush ComboText = Solid(0xdcf8ff, 0.95);
    private static readonly Brush ComboPill = Solid(0x111728, 0.58);
    private static readonly Pen ComboBorder = Stroke(0x41e7ff, 0.52, 0.9);
    private static readonly Typeface HudTypeface = new("Consolas");
    private static readonly Pen[] EdgeRim = Ramp(t => Stroke(0x5de8ff, t * 0.24, 1.6));
    private static readonly Pen[] EdgeGlow = Ramp(t => Stroke(0x41e7ff, t * 0.46, 5.5 + 3.5 * t));
    private static readonly Pen[] EdgeCore = Ramp(t => Stroke(0xfff4cf, t * 0.95, 1.4 + 1.2 * t));

    internal static void Draw(DrawingContext dc, EffectScene scene, double now)
    {
        foreach (ref readonly GravityWell well in scene.Wells)
            DrawGravityWell(dc, well, now);
        foreach (ref readonly EdgeFlash flash in scene.EdgeFlashes)
            DrawEdgeFlash(dc, flash, now);
        if (!scene.Trail.IsEmpty)
        {
            var palette = scene.Kind switch
            {
                ModeKind.SpringCursor => Spring,
                ModeKind.GravityBounce => Gravity,
                _ => Ice
            };
            DrawTrail(dc, scene.Trail, palette, now);
        }
        if (scene.Anchor is { } hand) DrawWire(dc, scene.Position, hand);
        foreach (ref readonly Spark spark in scene.Sparks) DrawSpark(dc, spark, now);
        foreach (ref readonly OrbitCue cue in scene.OrbitCues) DrawOrbitCue(dc, cue, now);
        if (scene.TryGetCombo(now, out var combo)) DrawComboBadge(dc, combo);
    }

    private static void DrawGravityWell(DrawingContext dc, in GravityWell well, double now)
    {
        double age = Math.Max(0.0, now - well.BirthTime);
        double birth = Math.Clamp(age / 0.25, 0.0, 1.0);
        double scale = 0.25 + 0.75 * (1.0 - Math.Pow(1.0 - birth, 3.0));
        double angle = age * 46.0;
        Point center = PointAt(well.Position);

        if (well.IsRepulsive)
        {
            dc.PushOpacity(0.28 + 0.72 * birth);
            dc.DrawEllipse(WhiteHalo, null, center, 44 * scale, 44 * scale);
            for (int k = 0; k < 2; k++)
            {
                double phase = (age * 0.85 + k * 0.5) % 1.0;
                double r = (10.0 + 30.0 * phase) * scale;
                dc.PushOpacity((1.0 - phase) * 0.65);
                dc.DrawEllipse(null, WhiteWave, center, r, r);
                dc.Pop();
            }
            dc.DrawEllipse(WhiteCore, WhiteRim, center, 9.0 * scale, 9.0 * scale);
            dc.Pop();
            return;
        }

        dc.PushOpacity(0.30 + 0.70 * birth);
        dc.DrawEllipse(WellHalo, null, center, 44 * scale, 44 * scale);

        dc.PushTransform(new RotateTransform(angle * 0.65, center.X, center.Y));
        dc.DrawEllipse(null, WellArcOuter, center, 25 * scale, 10.5 * scale);
        dc.Pop();

        dc.PushTransform(new RotateTransform(-angle * 1.1 + 52.0, center.X, center.Y));
        dc.DrawEllipse(null, WellArcInner, center, 21 * scale, 8.5 * scale);
        dc.Pop();

        for (int i = 0; i < 3; i++)
        {
            double theta = age * 2.4 + i * (Math.PI * 2.0 / 3.0);
            double mx = center.X + Math.Cos(theta) * 28.0 * scale;
            double my = center.Y + Math.Sin(theta) * 14.0 * scale;
            dc.DrawEllipse(WellMote, null, new Point(mx, my), 1.4, 1.4);
        }

        dc.DrawEllipse(WellCore, WellPhotonRing, center, 9.5 * scale, 9.5 * scale);
        dc.Pop();
    }

    private static void DrawOrbitCue(DrawingContext dc, in OrbitCue cue, double now)
    {
        double t = Math.Clamp((now - cue.Birth) / cue.Lifetime, 0.0, 1.0);
        double fade = (1.0 - t) * (1.0 - t);
        if (fade <= 0.01) return;

        Point center = PointAt(cue.Position);
        double radius = 14.0 + 22.0 * (1.0 - (1.0 - t) * (1.0 - t));
        dc.PushOpacity(0.72 * fade);
        dc.DrawEllipse(null, OrbitRing, center, radius, radius);
        var label = new FormattedText("ORBIT", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            HudTypeface, 10, OrbitLabel, 1);
        dc.DrawText(label, new Point(center.X - label.Width * 0.5, center.Y - radius - label.Height - 2));
        dc.Pop();
    }

    private static void DrawComboBadge(DrawingContext dc, in ComboBadge badge)
    {
        var text = new FormattedText($"x{badge.Count}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            HudTypeface, 13 * badge.Scale, ComboText, 1);
        double x = badge.Anchor.X + 12;
        double y = badge.Anchor.Y - 26;
        var rect = new Rect(x - 6, y - 2, text.Width + 12, text.Height + 4);
        dc.PushOpacity(badge.Opacity);
        dc.DrawRoundedRectangle(ComboPill, ComboBorder, rect, 6, 6);
        dc.DrawText(text, new Point(x, y));
        dc.Pop();
    }

    private static void DrawEdgeFlash(DrawingContext dc, in EdgeFlash flash, double now)
    {
        float age = MathF.Max(0f, (float)(now - flash.Birth));
        float left = Math.Clamp(1f - age / flash.Lifetime, 0f, 1f);
        float fade = left * left;
        if (fade <= 0f) return;

        Vector2 delta = flash.End - flash.Start;
        float edgeLen = delta.Length();
        if (edgeLen < 1f) return;

        int rimLevel = Index(fade * (0.45f + 0.55f * flash.Strength));
        dc.DrawLine(EdgeRim[rimLevel], PointAt(flash.Start), PointAt(flash.End));

        Vector2 dir = delta / edgeLen;
        float contactDist = Math.Clamp(Vector2.Dot(flash.Contact - flash.Start, dir), 0f, edgeLen);
        float halfSpan = MathF.Min(edgeLen * 0.5f, (110f + 220f * flash.Strength) * 0.5f);
        float segStart = MathF.Max(0f, contactDist - halfSpan);
        float segEnd = MathF.Min(edgeLen, contactDist + halfSpan);
        Point p0 = PointAt(flash.Start + dir * segStart);
        Point p1 = PointAt(flash.Start + dir * segEnd);

        int level = Index(fade * (0.6f + 0.4f * flash.Strength));
        dc.DrawLine(EdgeGlow[level], p0, p1);
        dc.DrawLine(EdgeCore[level], p0, p1);
    }

    private static void DrawTrail(DrawingContext dc, ReadOnlySpan<MotionSample> trail,
        Pen[][] palette, double now)
    {
        const float maxLength = 360;
        foreach (var layer in palette)
        {
            float distance = 0;
            for (int i = trail.Length - 1; i >= 0 && distance < maxLength; i--)
            {
                ref readonly var segment = ref trail[i];
                float length = Vector2.Distance(segment.From, segment.To);
                float energy = Math.Clamp((segment.Speed - 160) / 2400, 0, 1);
                float age = (float)(now - segment.Time);
                int slices = Math.Clamp((int)MathF.Ceiling(length / 9), 1, 8);
                Vector2 from = segment.To;
                for (int k = 1; k <= slices && distance < maxLength; k++)
                {
                    float u = (float)k / slices;
                    Vector2 to = Vector2.Lerp(segment.To, segment.From, u);
                    float fade = 1 - (age + u * (float)FixedStepClock.Step) / EffectScene.TrailLifetime;
                    float strength = MathF.Min(fade, 1 - distance / maxLength) * MathF.Sqrt(energy);
                    if (strength > 0)
                        dc.DrawLine(layer[Index(strength)], PointAt(from), PointAt(to));
                    distance += length / slices;
                    from = to;
                }
            }
        }
    }

    private static void DrawWire(DrawingContext dc, Vector2 cursor, Vector2 hand)
    {
        float length = Vector2.Distance(cursor, hand);
        var along = (hand - cursor) / length;
        var across = new Vector2(-along.Y, along.X);
        float lead = MathF.Min(length * 0.28f, 11);
        const int turns = 9;
        float pitch = (length - 2 * lead) / turns;
        float amplitude = Math.Clamp((length - 58) * 0.067f, 0, 6);
        var path = new StreamGeometry();
        using (var g = path.Open())
        {
            g.BeginFigure(PointAt(cursor), false, false);
            Vector2 start = cursor + along * lead;
            g.LineTo(PointAt(start), true, true);
            if (amplitude > 0)
            {
                for (int i = 0; i < turns * 2; i++)
                {
                    Vector2 end = start + along * (pitch * 0.5f);
                    Vector2 lift = across * (amplitude * (i % 2 == 0 ? 1.33f : -1.33f));
                    g.BezierTo(PointAt(start + lift + along * (pitch * 0.14f)),
                        PointAt(end + lift - along * (pitch * 0.14f)), PointAt(end), true, true);
                    start = end;
                }
            }
            g.LineTo(PointAt(hand), true, true);
        }
        path.Freeze();
        dc.PushOpacity(Math.Clamp((length - 8) / 20, 0, 1));
        foreach (Pen pen in Wire) dc.DrawGeometry(null, pen, path);
        Point center = PointAt(hand);
        dc.DrawEllipse(Target, null, center, 15, 15);
        foreach (Pen pen in Wire) dc.DrawEllipse(null, pen, center, 5.5, 5.5);
        dc.DrawEllipse(Brushes.White, null, center, 1.8, 1.8);
        dc.Pop();
    }

    private static void DrawSpark(DrawingContext dc, in Spark spark, double now)
    {
        float age = MathF.Max(0, (float)(now - spark.Birth));
        float left = Math.Clamp(1 - age / spark.Lifetime, 0, 1);
        if (spark.Flash)
        {
            double r = spark.Size * (1.3 - left * 0.5);
            dc.PushOpacity(left);
            dc.DrawEllipse(Flash, null, PointAt(spark.Origin), r, r);
            dc.Pop();
            return;
        }
        Point head = PointAt(spark.At(age));
        Point tail = PointAt(spark.At(MathF.Max(0, age - 0.026f * spark.Size)));
        int level = Index(spark.Size * MathF.Sqrt(left));
        dc.DrawLine(FireGlow[level], tail, head);
        dc.DrawLine(Fire[level], tail, head);
        if (level > 26) dc.DrawEllipse(Brushes.LightYellow, null, head, 0.9, 0.9);
    }

    private static Point PointAt(Vector2 p) => new(p.X, p.Y);
    private static int Index(float t) => Math.Clamp((int)(t * Levels), 0, Levels - 1);
    private static Pen[] Ramp(Func<double, Pen> create) =>
        Enumerable.Range(1, Levels).Select(i => create((double)i / Levels)).ToArray();

    private static Pen[][] Ribbon(int tail, int head) =>
    [
        Ramp(t => Stroke(tail, t * 0.14, 2 + 14 * t, false)),
        Ramp(t => Stroke(Mix(tail, head, t), t * 0.8, 1 + 6.5 * t, false)),
        Ramp(t => Stroke(0xffffff, t * t, 0.6 + 1.9 * t))
    ];

    private static int Mix(int first, int last, double t)
    {
        int Channel(int shift) => (int)Math.Round(((first >> shift) & 255) * (1 - t)
            + ((last >> shift) & 255) * t);
        return (Channel(16) << 16) | (Channel(8) << 8) | Channel(0);
    }

    private static Color ColorOf(int rgb, double alpha) =>
        Color.FromArgb((byte)(alpha * 255), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static SolidColorBrush Solid(int rgb, double opacity)
    {
        var brush = new SolidColorBrush(ColorOf(rgb, opacity));
        brush.Freeze();
        return brush;
    }

    private static Pen Stroke(int rgb, double opacity, double width, bool round = true)
    {
        var pen = new Pen(new SolidColorBrush(ColorOf(rgb, opacity)), width);
        if (round) pen.StartLineCap = pen.EndLineCap = PenLineCap.Round;
        pen.Freeze();
        return pen;
    }

    private static RadialGradientBrush Halo(int center, int edge)
    {
        var brush = new RadialGradientBrush();
        brush.GradientStops.Add(new(ColorOf(center, 1), 0));
        brush.GradientStops.Add(new(ColorOf(edge, 0.58), 0.29));
        brush.GradientStops.Add(new(ColorOf(edge, 0), 1));
        brush.Freeze();
        return brush;
    }
}
