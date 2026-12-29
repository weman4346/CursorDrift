using System.Numerics;
using CursorDrift.Physics;

namespace CursorDrift.Overlay;

internal readonly record struct ComboBadge(
    int Count,
    Vector2 Anchor,
    double LastHitTime,
    float Opacity,
    float Scale);

internal readonly record struct OrbitCue(
    double Birth,
    Vector2 Position,
    Vector2 WellPosition,
    float Lifetime);

// Counts consecutive bounces across distinct windows in Window Pinball mode.
// Same-window hits do not advance the counter; pauses over 2s fade out cleanly.
internal sealed class PinballComboTracker
{
    internal const double HoldSeconds = 2.0;
    internal const double FadeSeconds = 0.45;
    internal const float MaxOpacity = 0.72f;

    private int _count;
    private long _lastWindowId;
    private double _lastHitTime;
    private Vector2 _anchor;

    internal void Reset()
    {
        _count = 0;
        _lastWindowId = 0;
        _lastHitTime = 0;
        _anchor = default;
    }

    internal void RecordWindowHit(long windowId, Vector2 contact, double time)
    {
        if (windowId == 0) return;
        if (_count == 0 || time - _lastHitTime > HoldSeconds)
        {
            _count = 1;
            _lastWindowId = windowId;
            _lastHitTime = time;
            _anchor = contact;
            return;
        }
        if (windowId == _lastWindowId) return;

        _count++;
        _lastWindowId = windowId;
        _lastHitTime = time;
        _anchor = contact;
    }

    internal bool TryGetBadge(double now, out ComboBadge badge)
    {
        double age = Math.Max(0.0, now - _lastHitTime);
        if (_count < 2 || age >= HoldSeconds + FadeSeconds)
        {
            badge = default;
            return false;
        }

        float fade = age <= HoldSeconds
            ? 1f
            : Math.Clamp(1f - (float)((age - HoldSeconds) / FadeSeconds), 0f, 1f);
        float pop = age < 0.16 ? 1f + 0.18f * (1f - (float)(age / 0.16)) : 1f;
        badge = new ComboBadge(_count, _anchor, _lastHitTime, MaxOpacity * fade, pop);
        return true;
    }
}

// Detects sustained orbital motion (~285 deg signed sweep) around an attractive Black Hole.
// Pure signed angle accumulation cancels back-and-forth oscillation on one side of a well.
internal sealed class OrbitTracker
{
    internal const double TriggerAngleRadians = 285.0 * Math.PI / 180.0;
    internal const float MinOrbitRadius = 24f;
    internal const float MaxOrbitRadius = 420f;
    internal const double CooldownSeconds = 1.6;
    internal const float CueLifetime = 0.85f;
    private const double MaxSampleGapSeconds = 0.5;
    private const double MaxSingleStepRadians = Math.PI * 0.75;

    private struct WellTrack
    {
        internal int WellId;
        internal bool HasAngle;
        internal double LastAngle;
        internal double SignedSweep;
        internal double LastTime;
        internal double LastTriggerTime;
    }

    private readonly List<WellTrack> _tracks = new(GravityWellField.MaxWells);

    internal void Reset() => _tracks.Clear();

    internal bool Update(Vector2 position, double time, ReadOnlySpan<GravityWell> wells, out OrbitCue cue)
    {
        cue = default;
        if (wells.IsEmpty)
        {
            _tracks.Clear();
            return false;
        }

        // Remove entries whose well vanished or turned repulsive.
        for (int i = _tracks.Count - 1; i >= 0; i--)
        {
            bool active = false;
            foreach (ref readonly var w in wells)
            {
                if (!w.IsRepulsive && w.Id == _tracks[i].WellId)
                {
                    active = true;
                    break;
                }
            }
            if (!active) _tracks.RemoveAt(i);
        }

        bool triggered = false;
        foreach (ref readonly var well in wells)
        {
            if (well.IsRepulsive) continue;
            int idx = FindOrAdd(well.Id);
            var state = _tracks[idx];

            Vector2 rel = position - well.Position;
            float r = rel.Length();
            if (r < MinOrbitRadius || r > MaxOrbitRadius)
            {
                state.HasAngle = false;
                state.SignedSweep = 0.0;
                state.LastTime = time;
                _tracks[idx] = state;
                continue;
            }

            double angle = Math.Atan2(rel.Y, rel.X);
            if (!state.HasAngle || time - state.LastTime > MaxSampleGapSeconds || time < state.LastTime)
            {
                state.HasAngle = true;
                state.LastAngle = angle;
                state.SignedSweep = 0.0;
                state.LastTime = time;
                _tracks[idx] = state;
                continue;
            }

            double delta = angle - state.LastAngle;
            while (delta > Math.PI) delta -= 2.0 * Math.PI;
            while (delta <= -Math.PI) delta += 2.0 * Math.PI;
            state.LastAngle = angle;
            state.LastTime = time;

            if (Math.Abs(delta) <= MaxSingleStepRadians)
                state.SignedSweep += delta;

            if (!triggered &&
                Math.Abs(state.SignedSweep) >= TriggerAngleRadians &&
                time - state.LastTriggerTime >= CooldownSeconds)
            {
                cue = new OrbitCue(time, position, well.Position, CueLifetime);
                state.SignedSweep = 0.0;
                state.LastTriggerTime = time;
                triggered = true;
            }

            _tracks[idx] = state;
        }

        return triggered;
    }

    private int FindOrAdd(int wellId)
    {
        for (int i = 0; i < _tracks.Count; i++)
        {
            if (_tracks[i].WellId == wellId) return i;
        }
        _tracks.Add(new WellTrack { WellId = wellId, LastTriggerTime = double.NegativeInfinity });
        return _tracks.Count - 1;
    }
}
