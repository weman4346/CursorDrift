using System.Numerics;
using CursorDrift.Physics;

namespace CursorDrift.Overlay;

// Particles are evaluated at their actual age, so skipped render frames do not
// slow down a burst or give it a longer lifetime.
internal readonly record struct Spark(double Birth, Vector2 Origin, Vector2 Velocity,
    float Lifetime, float Size, bool Flash)
{
    internal Vector2 At(float age)
    {
        const float drag = 3.4f;
        return Origin + Velocity * ((1 - MathF.Exp(-drag * age)) / drag)
            + new Vector2(0, 280 * age * age);
    }
}

internal readonly record struct EdgeFlash(double Birth, Vector2 Start, Vector2 End,
    Vector2 Contact, float Strength, float Lifetime);

internal sealed class EffectScene
{
    internal const float TrailLifetime = 0.115f;
    internal const int SparkCapacity = 192;
    internal const int EdgeFlashCapacity = 16;
    internal const float EdgeFlashLifetime = 0.22f;
    private const int OrbitCueCapacity = 4;
    private const float MinHitSpeed = 160;
    private readonly MotionSample[] _trail = new MotionSample[32];
    private readonly Spark[] _sparks = new Spark[SparkCapacity];
    private readonly EdgeFlash[] _edgeFlashes = new EdgeFlash[EdgeFlashCapacity];
    private readonly OrbitCue[] _orbitCues = new OrbitCue[OrbitCueCapacity];
    private readonly PinballComboTracker _combo = new();
    private readonly OrbitTracker _orbit = new();
    private readonly Random _random;
    private MotionTrace? _source;
    private GravityWell[] _wells = [];
    private int _segments, _particles, _edgeCount, _orbitCueCount;
    private bool _hudEnabled = true;
    private bool _hasActiveCombo;

    internal EffectScene(int? seed = null) => _random = seed is int n ? new Random(n) : new Random();

    internal ModeKind Kind => _source?.Kind ?? ModeKind.IceDrift;
    internal ReadOnlySpan<MotionSample> Trail => _trail.AsSpan(0, _segments);
    internal ReadOnlySpan<Spark> Sparks => _sparks.AsSpan(0, _particles);
    internal ReadOnlySpan<EdgeFlash> EdgeFlashes => _edgeFlashes.AsSpan(0, _edgeCount);
    internal ReadOnlySpan<GravityWell> Wells => _wells;
    internal ReadOnlySpan<OrbitCue> OrbitCues => _hudEnabled ? _orbitCues.AsSpan(0, _orbitCueCount) : ReadOnlySpan<OrbitCue>.Empty;
    internal bool HudEnabled => _hudEnabled;
    internal Vector2 Position { get; private set; }
    internal Vector2? Anchor { get; private set; }
    internal bool Visible => _segments != 0 || _particles != 0 || _edgeCount != 0 || _wells.Length != 0 ||
        (_hudEnabled && (_hasActiveCombo || _orbitCueCount != 0)) || Anchor.HasValue;

    internal bool TryGetCombo(double now, out ComboBadge badge)
    {
        if (!_hudEnabled)
        {
            badge = default;
            return false;
        }
        return _combo.TryGetBadge(now, out badge);
    }

    internal void Update(MotionTrace? source, double now, GravityWell[]? wells = null, bool hudEnabled = true)
    {
        _hudEnabled = hudEnabled;
        if (source != _source)
        {
            _source = source;
            _segments = _particles = _edgeCount = _orbitCueCount = 0;
            _hasActiveCombo = false;
            _combo.Reset();
            _orbit.Reset();
            Anchor = null;
        }
        if (source is null)
        {
            _wells = [];
            _hasActiveCombo = false;
            _orbitCueCount = 0;
            _combo.Reset();
            _orbit.Reset();
            return;
        }
        _wells = wells ?? [];
        if (_wells.Length == 0) _orbit.Reset();

        int alive = 0;
        foreach (ref readonly var segment in Trail)
            if (now - segment.Time < TrailLifetime) _trail[alive++] = segment;
        _segments = alive;
        alive = 0;
        foreach (ref readonly var spark in Sparks)
            if (now - spark.Birth < spark.Lifetime) _sparks[alive++] = spark;
        _particles = alive;
        alive = 0;
        foreach (ref readonly var flash in EdgeFlashes)
            if (now - flash.Birth < flash.Lifetime) _edgeFlashes[alive++] = flash;
        _edgeCount = alive;
        alive = 0;
        foreach (ref readonly var cue in _orbitCues.AsSpan(0, _orbitCueCount))
            if (now - cue.Birth < cue.Lifetime) _orbitCues[alive++] = cue;
        _orbitCueCount = alive;

        for (int i = 0; i < MotionTrace.Capacity && source.TryRead(out var sample); i++)
        {
            Position = sample.To;
            Anchor = sample.Anchor is { } hand && Vector2.DistanceSquared(hand, Position) > 64
                ? hand : null;
            double age = now - sample.Time;
            if (sample.Speed >= 170 && sample.From != sample.To && age < TrailLifetime)
            {
                MakeRoom(_trail, ref _segments, 1);
                _trail[_segments++] = sample;
            }
            if (sample.ImpactSpeed >= MinHitSpeed && age < 0.45)
            {
                Burst(sample, age);
                if (sample.HasWindowEdge)
                {
                    _combo.RecordWindowHit(sample.WindowId, sample.To, sample.Time);
                    if (age < EdgeFlashLifetime)
                    {
                        float strength = MathF.Sqrt(Math.Clamp((sample.ImpactSpeed - MinHitSpeed) / 4200, 0, 1));
                        MakeRoom(_edgeFlashes, ref _edgeCount, 1);
                        _edgeFlashes[_edgeCount++] = new EdgeFlash(
                            sample.Time, sample.EdgeStart, sample.EdgeEnd, sample.To, strength, EdgeFlashLifetime);
                    }
                }
            }
            if (_wells.Length > 0 && _orbit.Update(sample.To, sample.Time, _wells, out var orbitCue) &&
                now - orbitCue.Birth < orbitCue.Lifetime)
            {
                MakeRoom(_orbitCues, ref _orbitCueCount, 1);
                _orbitCues[_orbitCueCount++] = orbitCue;
            }
        }
        _hasActiveCombo = _hudEnabled && _combo.TryGetBadge(now, out _);
    }

    private void Burst(in MotionSample hit, double age)
    {
        float strength = MathF.Sqrt(Math.Clamp((hit.ImpactSpeed - MinHitSpeed) / 4200, 0, 1));
        int count = 5 + (int)(23 * strength);
        MakeRoom(_sparks, ref _particles, count + 1);
        if (age < 0.085f)
            _sparks[_particles++] = new(hit.Time, hit.To, default, 0.085f, 13 + 27 * strength, true);

        bool corner = hit.Inward.X != 0 && hit.Inward.Y != 0;
        var axis = corner
            ? Vector2.Normalize(new Vector2(MathF.Sign(hit.Inward.X), MathF.Sign(hit.Inward.Y)))
            : hit.Inward;
        var tangent = new Vector2(-axis.Y, axis.X);
        float spread = corner ? 0.74f : 1.36f;
        for (int i = 0; i < count; i++)
        {
            // Stratify angles across the inward half-plane, with a narrower
            // cone at a corner so both components point back into the screen.
            float angle = ((i + _random.NextSingle()) / count * 2 - 1) * spread;
            Vector2 direction = axis * MathF.Cos(angle) + tangent * MathF.Sin(angle);
            float speed = (230 + 730 * strength) * (0.23f + _random.NextSingle() * 0.77f);
            float lifetime = 0.14f + (0.12f + 0.18f * strength) * _random.NextSingle();
            if (age < lifetime)
                _sparks[_particles++] = new(hit.Time, hit.To, direction * speed,
                    lifetime, 0.45f + _random.NextSingle() * 0.55f, false);
        }
    }

    private static void MakeRoom<T>(T[] items, ref int length, int count)
    {
        int discard = length + count - items.Length;
        if (discard <= 0) return;
        length -= discard;
        Array.Copy(items, discard, items, 0, length);
    }
}
