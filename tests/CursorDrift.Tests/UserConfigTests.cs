using System.IO;
using System.Numerics;
using CursorDrift.Core;
using CursorDrift.Physics;
using static CursorDrift.Core.NativeMethods;

namespace CursorDrift.Tests;

internal static class UserConfigTests
{
    public static void Run()
    {
        RoundTripAndAtomicCleanup();
        MissingAndCorruptFallback();
        LegacyV040JsonCompatibility();
        SanitizationOfOutOfRangeAndNaN();
        InputManagerRestoresAndResetsConfig();
    }

    private static string TempFile(string dir, string name) => Path.Combine(dir, name);

    private static void RoundTripAndAtomicCleanup()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"CursorDriftCfg-{Guid.NewGuid():N}");
        try
        {
            string path = TempFile(dir, "settings.json");
            using var store = new UserConfigStore(path);
            var original = new UserConfig
            {
                ActiveMode = ModeKind.SpringCursor,
                ActivePreset = PresetKind.ZeroG,
                WindowPinball = true,
                AudioMuted = true,
                WellPolarity = WellPolarity.WhiteHole,
                HudFeedbackEnabled = false,
                GlassCrackEnabled = false,
                SandboxPieces = [new(SandboxTool.Spinner, -60, 100, 40, 100)],
                SandboxEnabled = false,
                OrbitalsEnabled = true,
                TypePulseEnabled = true,
                ModeSettings = new Dictionary<ModeKind, ModeSettingsRecord>
                {
                    [ModeKind.IceDrift] = new(1.2f, 0.88f, 200f),
                    [ModeKind.SpringCursor] = new(3.1f, 0.65f, 480f),
                    [ModeKind.GravityBounce] = new(0.9f, 0.95f, 260f)
                }
            };

            store.SaveAtomic(original);
            Check.True(File.Exists(path), "settings.json created atomically");
            Check.True(Directory.GetFiles(dir, "*.tmp").Length == 0, "No leftover temp files");

            var loaded = store.Load();
            Check.True(!loaded.SandboxEnabled && loaded.SandboxPieces.SequenceEqual(original.SandboxPieces),
                "Sandbox layout and visibility round trip");
            Check.True(loaded.OrbitalsEnabled, "Orbitals preference round trips");
            Check.True(loaded.ActiveMode == ModeKind.SpringCursor, "ActiveMode round-trips");
            Check.True(loaded.ActivePreset == PresetKind.ZeroG, "ActivePreset round-trips");
            Check.True(loaded.WindowPinball, "WindowPinball round-trips");
            Check.True(loaded.AudioMuted, "AudioMuted round-trips");
            Check.True(loaded.WellPolarity == WellPolarity.WhiteHole, "WellPolarity round-trips");
            Check.True(!loaded.HudFeedbackEnabled, "HudFeedbackEnabled round-trips");
            Check.True(!loaded.GlassCrackEnabled, "GlassCrackEnabled round-trips");
            Check.True(loaded.TypePulseEnabled, "TypePulseEnabled round-trips");
            Check.Near(1.2f, loaded.GetModeSettings(ModeKind.IceDrift).Friction, 0.001f, "IceDrift settings round-trip");
            Check.Near(480f, loaded.GetModeSettings(ModeKind.SpringCursor).Stiffness, 0.001f, "SpringCursor settings round-trip");
            Check.Near(0.95f, loaded.GetModeSettings(ModeKind.GravityBounce).Elasticity, 0.001f, "GravityBounce settings round-trip");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void MissingAndCorruptFallback()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"CursorDriftCfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string missing = TempFile(dir, "missing.json");
            using var missingStore = new UserConfigStore(missing);
            var def = missingStore.Load();
            Check.True(def.ActiveMode == ModeKind.IceDrift && !def.WindowPinball && !def.AudioMuted &&
                def.WellPolarity == WellPolarity.BlackHole && def.HudFeedbackEnabled,
                "Missing file falls back to defaults");

            string corrupt = TempFile(dir, "corrupt.json");
            File.WriteAllText(corrupt, "{ invalid json :::");
            using var corruptStore = new UserConfigStore(corrupt);
            var safe = corruptStore.Load();
            Check.True(safe.ActiveMode == ModeKind.IceDrift &&
                safe.GetModeSettings(ModeKind.IceDrift) == PhysicsSettings.Default,
                "Corrupt JSON falls back safely without throwing");

            File.WriteAllText(corrupt, """
                {"ActiveMode":"SpringCursor","audiomuted":true,"GlassCrackEnabled":null,
                 "SandboxPieces":[null,{"Tool":"Bad"},{"Tool":"Slow","X":0,"Y":0,"EndX":100,"EndY":50}],
                 "OrbitalsEnabled":"oops","TypePulseEnabled":"true","WellPolarity":"invalid",
                 "ModeSettings":{"IceDrift":{"Friction":3,"Elasticity":"bad"},"unknown":42}}
                """);
            var repaired = corruptStore.Load();
            Check.True(!repaired.OrbitalsEnabled && repaired.SandboxPieces is [{ Tool: SandboxTool.Slow }],
                "Malformed parts are ignored without losing the rest of the board");
            var ice = repaired.GetModeSettings(ModeKind.IceDrift);
            Check.True(repaired.ActiveMode == ModeKind.SpringCursor && repaired.AudioMuted &&
                repaired.GlassCrackEnabled && !repaired.TypePulseEnabled &&
                repaired.WellPolarity == WellPolarity.BlackHole && ice.Friction == 3 &&
                ice.Elasticity == PhysicsSettings.Default.Elasticity &&
                ice.Stiffness == PhysicsSettings.Default.Stiffness, "Only invalid fields fall back");

            string empty = TempFile(dir, "empty.json");
            File.WriteAllText(empty, "null");
            using var emptyStore = new UserConfigStore(empty);
            Check.True(emptyStore.Load().ActiveMode == ModeKind.IceDrift,
                "Null JSON falls back safely");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void LegacyV040JsonCompatibility()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"CursorDriftCfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string legacy = TempFile(dir, "v040.json");
            File.WriteAllText(legacy, """
                {
                  "SchemaVersion": 1,
                  "ActiveMode": "GravityBounce",
                  "WindowPinball": true,
                  "AudioMuted": false,
                  "WellPolarity": "WhiteHole",
                  "HudFeedbackEnabled": false
                }
                """);
            using var store = new UserConfigStore(legacy);
            var loaded = store.Load();
            Check.True(loaded.ActiveMode == ModeKind.GravityBounce && loaded.WindowPinball &&
                loaded.WellPolarity == WellPolarity.WhiteHole && !loaded.HudFeedbackEnabled,
                "Legacy v0.4.0 fields preserved");
            Check.True(loaded.GlassCrackEnabled, "Missing GlassCrackEnabled defaults to true");
            Check.True(!loaded.TypePulseEnabled, "Missing TypePulseEnabled defaults to false");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void SanitizationOfOutOfRangeAndNaN()
    {
        var dirty = new UserConfig
        {
            ActiveMode = (ModeKind)999,
            ActivePreset = (PresetKind)777,
            WellPolarity = (WellPolarity)42,
            ModeSettings = new Dictionary<ModeKind, ModeSettingsRecord>
            {
                [ModeKind.IceDrift] = new(-5f, 9f, 99999f),
                [ModeKind.SpringCursor] = new(float.NaN, float.PositiveInfinity, float.NegativeInfinity)
            }
        };
        var clean = dirty.Normalize();
        Check.True(clean.ActiveMode == ModeKind.IceDrift, "Invalid ActiveMode normalized");
        Check.True(clean.ActivePreset is null, "Invalid ActivePreset cleared");
        Check.True(clean.WellPolarity == WellPolarity.BlackHole, "Invalid WellPolarity normalized");
        var ice = clean.GetModeSettings(ModeKind.IceDrift);
        Check.Near(0f, ice.Friction, 0.001f, "Negative friction clamped to 0");
        Check.Near(1f, ice.Elasticity, 0.001f, "Elasticity clamped to 1");
        Check.Near(1600f, ice.Stiffness, 0.001f, "Stiffness clamped to 1600");
        Check.True(clean.GetModeSettings(ModeKind.SpringCursor) == PhysicsSettings.Default,
            "Non-finite values revert to defaults");
        Check.True(clean.GetModeSettings(ModeKind.GravityBounce) == PhysicsSettings.Default,
            "Missing mode entry populated with defaults");
    }

    private static void InputManagerRestoresAndResetsConfig()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"CursorDriftCfg-{Guid.NewGuid():N}");
        try
        {
            string path = TempFile(dir, "settings.json");
            using var store = new UserConfigStore(path);
            store.SaveAtomic(new UserConfig
            {
                ActiveMode = ModeKind.GravityBounce,
                ActivePreset = PresetKind.Pinball,
                WindowPinball = true,
                AudioMuted = true,
                WellPolarity = WellPolarity.WhiteHole,
                HudFeedbackEnabled = false,
                GlassCrackEnabled = false,
                TypePulseEnabled = true,
                ModeSettings = new Dictionary<ModeKind, ModeSettingsRecord>
                {
                    [ModeKind.IceDrift] = new(2.5f, 0.8f, 200f),
                    [ModeKind.SpringCursor] = new(4.0f, 0.76f, 500f),
                    [ModeKind.GravityBounce] = new(1.4f, 0.92f, 280f)
                }
            });

            var fake = new NoopDevices();
            var manager = new InputManager(fake, configStore: store);
            var snap = manager.Snapshot();
            Check.True(snap.Kind == ModeKind.GravityBounce && snap.ActivePreset == PresetKind.Pinball,
                "InputManager restores persisted mode and preset");
            Check.True(snap.WindowPinball && snap.AudioMuted &&
                snap.WellPolarity == WellPolarity.WhiteHole && !snap.HudFeedbackEnabled &&
                !snap.GlassCrackEnabled && snap.TypePulseEnabled,
                "InputManager restores toggles, polarity, crack, and type pulse");
            Check.Near(0.92f, snap.CurrentSettings.Elasticity, 0.001f,
                "InputManager initializes physics settings from config");

            fake.OnFirstActivate = manager.PostResetDefaults;
            manager.Run();
            store.Flush();
            var resetSnap = manager.Snapshot();
            Check.True(!resetSnap.WindowPinball && !resetSnap.AudioMuted &&
                resetSnap.WellPolarity == WellPolarity.BlackHole && resetSnap.HudFeedbackEnabled &&
                resetSnap.GlassCrackEnabled && !resetSnap.TypePulseEnabled &&
                resetSnap.ActivePreset is null, "ResetDefaults clears flags and polarity");
            Check.True(resetSnap.TargetSettings == PhysicsSettings.Default,
                "ResetDefaults targets default physics settings");
            var reloaded = store.Load();
            Check.True(!reloaded.WindowPinball && !reloaded.AudioMuted &&
                reloaded.WellPolarity == WellPolarity.BlackHole && reloaded.HudFeedbackEnabled &&
                reloaded.GlassCrackEnabled && !reloaded.TypePulseEnabled,
                "ResetDefaults persists to settings.json");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private sealed class NoopDevices : IInputDevices
    {
        private nint _hwnd;
        private int _activated;
        public Action? OnFirstActivate { get; set; }
        public bool BrakeHeld() => false;
        public bool RegisterShortcut(nint hwnd, int id, int key, uint extraModifiers = 0)
        {
            _hwnd = hwnd;
            return true;
        }
        public void UnregisterShortcut(nint hwnd, int id) { }
        public bool RegisterMouse(nint target) => true;
        public nint InstallHook(int kind, HookProc callback) => kind;
        public bool ReleaseHook(nint hook) => true;
        public bool ReadMouse(nint handle, out RawMousePacket packet) { packet = default; return false; }
        public MonitorBounds GetBounds() => new(new MonitorRect(0, 0, 800, 600));
        public Vector2 GetPosition()
        {
            // Enqueue ResetDefaults first, then exit right after CommandMessage is processed.
            if (_activated++ == 0 && _hwnd != 0)
            {
                OnFirstActivate?.Invoke();
                PostMessage(_hwnd, WM_HOTKEY, 1, 0);
            }
            return new(100, 100);
        }
        public bool MoveTo(int x, int y) => true;
    }
}
