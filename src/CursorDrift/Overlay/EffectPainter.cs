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

    internal static void Draw(DrawingContext dc, EffectScene scene, double now)
    {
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
