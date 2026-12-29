using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using CursorDrift.Core;
using CursorDrift.Physics;
using static CursorDrift.Core.NativeMethods;

namespace CursorDrift.Tests;

// Uses the real STA dispatcher, private HWND, watchdog and physics loop. Only
// messages to our own hidden window are posted. All desktop input APIs are fakes.
internal static class InputManagerTests
{
    private enum Scenario
    {
        ShortcutConflict, RawFailure, MouseHookFailure, ReleaseFailure, OutputFailure,
        F12, Backup, PauseResume, RelativeInput, StalledPump,
        WindowPinballToggle, GravityWellToggle, PinballFallback, OptionalShortcutsAllConflict,
        GravityWellAltPolarity, PortalToggle, PortalFallback, SandboxFallback
    }

    public static void Run()
    {
        foreach (var scenario in Enum.GetValues<Scenario>())
        {
            using var devices = new FakeDevices(scenario);
            using var store = scenario is Scenario.F12 or Scenario.Backup
                ? new UserConfigStore(System.IO.Path.GetTempFileName()) : null;
            store?.SaveAtomic(new UserConfig { TypePulseEnabled = true, OrbitalsEnabled = true,
                SandboxPieces = [new(SandboxTool.Wall, 100, 100, 300, 150)] });
            var app = new InputManager(devices, configStore: store);
            if (store is not null) Check.True(app.TypePulseEnabled, "Brake tested with pulse enabled");
            Exception? failure = null;
            try { app.Run(); }
            catch (Exception error) { failure = error; }
            finally
            {
                app.Stop();
                if (store is not null)
                {
                    store.Dispose();
                    System.IO.File.Delete(store.FilePath);
                }
            }

            string? expected = scenario switch
            {
                Scenario.ShortcutConflict => "Ctrl+Alt+2",
                Scenario.RawFailure => "Raw Input",
                Scenario.MouseHookFailure => "安装输入钩子",
                Scenario.ReleaseFailure => "卸载输入钩子",
                Scenario.OutputFailure => "设置光标位置",
                Scenario.StalledPump => "线程超时",
                _ => null
            };
            Check.True(expected is null ? failure is null : failure?.Message.Contains(expected) == true,
                $"{scenario}: expected {expected ?? "success"}, got {failure}");
            devices.Verify();
            if (scenario == Scenario.SandboxFallback)
                Check.True(app.Snapshot() is { OrbitalsEnabled: true, Board.Pieces.Length: 1, Board.Start: null },
                    "Fallback shortcuts can edit a paused board and toggle orbitals");
            if (scenario == Scenario.F12)
                Check.True(app.TypePulseSequence == FakeDevices.PulseCount,
                    "Only synthetic ordinary presses counted before F12");
        }
    }

    private sealed class FakeDevices(Scenario scenario) : IInputDevices, IDisposable
    {
        internal const int PulseCount = 4096;
        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private readonly ConcurrentDictionary<nint, HookProc> _hooks = new();
        private readonly Dictionary<(int Key, uint Mods), int> _shortcuts = new();
        private readonly ManualResetEventSlim _released = new();
        private nint _target;
        private int _activations, _installed, _releaseAttempts, _writes;
        private bool _timedOut, _braked, _blockedMove, _droppedMouse;
        private (int X, int Y) _last;

        public bool BrakeHeld() => _timedOut = _watch.Elapsed.TotalSeconds > 5;

        public bool RegisterShortcut(nint hwnd, int id, int key, uint extraModifiers = 0)
        {
            if (scenario == Scenario.ShortcutConflict && key == '2') return false;
            if (scenario == Scenario.PinballFallback && key == 'W') return false;
            if (scenario == Scenario.SandboxFallback && key is 'O' or 'D') return false;
            if (scenario == Scenario.PortalFallback && key == 'T') return false;
            if (scenario == Scenario.OptionalShortcutsAllConflict && key is 'W' or 'P' or 'G' or 'B' or 'T' or 'Y' or 'O' or 'I' or 'D' or 'K') return false;
            _shortcuts.Add((key, extraModifiers), id);
            return true;
        }

        public void UnregisterShortcut(nint hwnd, int id) =>
            _shortcuts.Remove(_shortcuts.Single(pair => pair.Value == id).Key);

        public bool RegisterMouse(nint target)
        {
            if (scenario == Scenario.RawFailure) return false;
            _target = target;
            return true;
        }

        public nint InstallHook(int kind, HookProc callback)
        {
            if (kind == WH_MOUSE_LL && scenario == Scenario.MouseHookFailure) return 0;
            if (kind == WH_MOUSE_LL && !_hooks.ContainsKey(WH_KEYBOARD_LL))
                throw new InvalidOperationException("Missing emergency hook before activation");
            if (_target == 0 || _shortcuts.Count < 5 || !_hooks.TryAdd(kind, callback))
                throw new InvalidOperationException("Unsafe activation order or duplicate hook");
            _installed++;
            return kind;
        }

        public bool ReleaseHook(nint hook)
        {
            if (hook == WH_MOUSE_LL)
            {
                if (scenario == Scenario.ReleaseFailure && Interlocked.Increment(ref _releaseAttempts) == 1)
                    return false;
                _droppedMouse = true;
                _released.Set();
            }
            return _hooks.TryRemove(hook, out _);
        }

        public MonitorBounds GetBounds() => new(new MonitorRect(-400, 0, 900, 700));

        public Vector2 GetPosition()
        {
            if (++_activations == 1)
            {
                switch (scenario)
                {
                    case Scenario.Backup: PostShortcut(VK_ESCAPE); break;
                    case Scenario.ReleaseFailure: PostShortcut('0'); break;
                    case Scenario.PauseResume:
                        PostShortcut('0');
                        PostShortcut('3');
                        PostShortcut('0');
                        break;
                    case Scenario.StalledPump: _released.Wait(TimeSpan.FromSeconds(3)); break;
                    case Scenario.WindowPinballToggle:
                        PostShortcut('W');
                        PostShortcut(VK_ESCAPE);
                        break;
                    case Scenario.GravityWellToggle:
                        PostShortcut('G');
                        PostShortcut(VK_ESCAPE);
                        break;
                    case Scenario.PinballFallback:
                        Check.True(!_shortcuts.ContainsKey(('W', 0)) && _shortcuts.ContainsKey(('P', 0)),
                            "Pinball hotkey falls back from W to P");
                        PostShortcut('P');
                        PostShortcut(VK_ESCAPE);
                        break;
                    case Scenario.OptionalShortcutsAllConflict:
                        Check.True(!_shortcuts.ContainsKey(('W', 0)) && !_shortcuts.ContainsKey(('P', 0)) &&
                            !_shortcuts.ContainsKey(('G', 0)) && !_shortcuts.ContainsKey(('B', 0)) &&
                            !_shortcuts.ContainsKey(('G', MOD_SHIFT)) && !_shortcuts.ContainsKey(('B', MOD_SHIFT)) &&
                            !_shortcuts.ContainsKey(('T', 0)) && !_shortcuts.ContainsKey(('Y', 0)),
                            "All optional shortcuts skipped cleanly on conflict");
                        PostShortcut(VK_ESCAPE);
                        break;
                    case Scenario.GravityWellAltPolarity:
                        Check.True(_shortcuts.ContainsKey(('G', MOD_SHIFT)),
                            "Shift inverted gravity well shortcut registered");
                        PostShortcut('G', MOD_SHIFT);
                        PostShortcut(VK_ESCAPE);
                        break;
                    case Scenario.SandboxFallback:
                        PostShortcut('0');
                        PostShortcut('I');
                        PostShortcut('K');
                        PostShortcut('K', MOD_SHIFT);
                        PostShortcut('K');
                        PostShortcut('K');
                        PostShortcut(VK_ESCAPE);
                        break;
                    case Scenario.PortalToggle:
                        PostShortcut('T');
                        PostShortcut(VK_ESCAPE);
                        break;
                    case Scenario.PortalFallback:
                        Check.True(!_shortcuts.ContainsKey(('T', 0)) && _shortcuts.ContainsKey(('Y', 0)),
                            "Portal hotkey falls back from T to Y");
                        PostShortcut('Y');
                        PostShortcut(VK_ESCAPE);
                        break;
                    default: PostMessage(_target, WM_INPUT, 1, 0); break;
                }
            }
            if (scenario == Scenario.SandboxFallback) return new(_activations * 40, 300);
            return new(-100, 300);
        }

        private void PostShortcut(int key, uint mods = 0) => PostMessage(_target, WM_HOTKEY, _shortcuts[(key, mods)], 0);

        public bool ReadMouse(nint handle, out RawMousePacket packet)
        {
            packet = default;
            nint data = Marshal.AllocHGlobal(Marshal.SizeOf<MouseHookData>());
            try
            {
                Marshal.StructureToPtr(new MouseHookData(), data, false);
                _blockedMove = _hooks[WH_MOUSE_LL](0, WM_MOUSEMOVE, data) == 1;
                if (scenario == Scenario.F12)
                {
                    var keyboard = _hooks[WH_KEYBOARD_LL];
                    Marshal.StructureToPtr(new KbdHookData { VkCode = 'A' }, data, false);
                    var durations = new long[PulseCount];
                    for (int i = 0; i < durations.Length; i++)
                    {
                        long start = Stopwatch.GetTimestamp();
                        keyboard(0, WM_KEYDOWN, data);
                        durations[i] = Stopwatch.GetTimestamp() - start;
                    }
                    Array.Sort(durations);
                    double us = 1e6 / Stopwatch.Frequency;
                    Console.WriteLine($"Synthetic keyboard callback: p99 {durations[PulseCount * 99 / 100] * us:F2} us, max {durations[^1] * us:F2} us");
                    Marshal.WriteInt32(data, VK_F12);
                    _braked = keyboard(0, WM_KEYDOWN, data) == 1;
                    return false;
                }
                packet.Header.Device = 1;
                packet.Mouse.LastX = 80;
                return true;
            }
            finally { Marshal.FreeHGlobal(data); }
        }

        public bool MoveTo(int x, int y)
        {
            _writes++;
            _last = (x, y);
            if (scenario == Scenario.OutputFailure) return false;
            PostShortcut(VK_ESCAPE);
            return true;
        }

        internal void Verify()
        {
            Check.True(!_timedOut && _shortcuts.Count == 0 && _hooks.IsEmpty && _target == 0,
                $"{scenario}: cleanup and shutdown");
            Check.True(scenario switch
            {
                Scenario.ShortcutConflict or Scenario.RawFailure => _installed == 0,
                Scenario.MouseHookFailure => _installed == 1 && _activations == 0,
                Scenario.ReleaseFailure => _releaseAttempts >= 2 && _installed == 2,
                Scenario.F12 => _braked && _blockedMove && _writes == 0,
                Scenario.Backup => _droppedMouse && _writes == 0,
                Scenario.PauseResume => _installed == 3 && _activations == 2 && _last.Y > 300,
                Scenario.RelativeInput => _blockedMove && _last.X > -100 && _last.Y == 300,
                Scenario.OutputFailure => _writes == 1,
                Scenario.StalledPump => _droppedMouse,
                Scenario.WindowPinballToggle => _droppedMouse && _writes == 0,
                Scenario.GravityWellToggle => _droppedMouse && _writes == 0,
                Scenario.PinballFallback => _droppedMouse && _writes == 0,
                Scenario.OptionalShortcutsAllConflict => _droppedMouse && _writes == 0,
                Scenario.GravityWellAltPolarity => _droppedMouse && _writes == 0,
                Scenario.SandboxFallback or Scenario.PortalToggle or Scenario.PortalFallback => _droppedMouse && _writes == 0,
                _ => false
            }, $"{scenario}: expected safety or movement behavior");
        }

        public void Dispose() => _released.Dispose();
    }
}
