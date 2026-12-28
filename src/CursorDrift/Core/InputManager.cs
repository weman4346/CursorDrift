using System.Collections.Concurrent;
using System.Windows.Interop;
using System.Windows.Threading;
using CursorDrift.Audio;
using CursorDrift.Physics;
using static CursorDrift.Core.NativeMethods;

namespace CursorDrift.Core;

internal readonly record struct AppStatusSnapshot(
    bool Active,
    ModeKind Kind,
    PresetKind? ActivePreset,
    bool WindowPinball,
    int WellCount,
    bool AudioMuted,
    PhysicsSettings CurrentSettings,
    PhysicsSettings TargetSettings,
    string? WindowPinballHotkey = null,
    string? GravityWellHotkey = null);

internal sealed class InputManager
{
    private const int FrameMessage = 0x8001, StopMessage = 0x8002, CommandMessage = 0x8003;
    private const int BrakeId = 1, ToggleId = 2, IceId = 3, SpringId = 4, GravityId = 5,
        WindowPinballId = 6, GravityWellId = 7;
    private const int StallLimitMs = 750;
    private static readonly (int Id, int Key)[] RequiredShortcuts =
    [
        (BrakeId, VK_ESCAPE),
        (ToggleId, '0'),
        (IceId, '1'),
        (SpringId, '2'),
        (GravityId, '3')
    ];
    private static readonly (int Id, int[] Keys)[] OptionalShortcuts =
    [
        (WindowPinballId, ['W', 'P']),
        (GravityWellId, ['G', 'B'])
    ];

    // LL hooks are delivered on the installing thread. Keep delegates rooted
    // for the process lifetime, including any callbacks in flight at shutdown.
    private static readonly HookProc MouseProc = OnMouse;
    private static readonly HookProc KeyboardProc = OnKeyboard;
    [ThreadStatic] private static InputManager? _owner;

    private readonly IInputDevices _devices;
    private readonly WindowColliderSource? _windows;
    private readonly ImpactAudioPlayer? _audio;
    private readonly PhysicsEngine _engine;
    private readonly ConcurrentQueue<Action> _commands = new();
    private volatile nint _window;
    private nint _mouseHook, _keyboardHook;
    private long _inputHeartbeat;
    private Exception? _failure;
    private volatile int _kindValue = (int)ModeKind.IceDrift;
    private volatile int _activePresetValue = -1;
    private volatile bool _windowPinball;
    private volatile string? _pinballHotkey;
    private volatile string? _wellHotkey;
    private MouseStreamGuard _stream;

    internal InputManager(
        IInputDevices devices,
        WindowColliderSource? windows = null,
        ImpactAudioPlayer? audio = null)
    {
        _devices = devices;
        _windows = windows;
        _audio = audio;
        _engine = new PhysicsEngine(
            NotifyFrame,
            audio is null ? null : audio.Enqueue,
            windows is null ? null : () => windows.Snapshot);
    }

    private ModeKind _kind
    {
        get => (ModeKind)_kindValue;
        set => _kindValue = (int)value;
    }

    private PresetKind? ActivePresetInternal
    {
        get
        {
            int raw = _activePresetValue;
            return raw < 0 ? null : (PresetKind)raw;
        }
        set => _activePresetValue = value is { } preset ? (int)preset : -1;
    }

    internal void Run()
    {
        var physics = new Thread(() => Guarded(_engine.Run)) { IsBackground = true, Name = "Physics" };
        var input = new Thread(() => Guarded(Pump)) { IsBackground = true, Name = "Win32 input" };
        input.SetApartmentState(ApartmentState.STA);
        try
        {
            physics.Start();
            int start = WaitHandle.WaitAny([_engine.Ready, _engine.StopSignal], 5000);
            if (start == WaitHandle.WaitTimeout) throw new TimeoutException("物理计时器启动超时。");
            if (!_engine.Stopped) input.Start();
            // Independent of the dispatcher and its hooks. Poll only emergency
            // keys as a fallback if Windows silently removes a low-level hook.
            while (!_engine.StopSignal.WaitOne(16))
            {
                if (_devices.BrakeHeld()) break;
                long now = Environment.TickCount64;
                long inputTick = Interlocked.Read(ref _inputHeartbeat);
                if (inputTick != 0 &&
                    (now - inputTick > StallLimitMs || now - _engine.Heartbeat > StallLimitMs))
                {
                    Fail(new TimeoutException("输入或物理线程超时，已停止接管光标。"));
                    break;
                }
            }
        }
        finally
        {
            Stop();
            nint hwnd = _window;
            if (hwnd != 0) PostMessage(hwnd, StopMessage, 0, 0);
            if (input.IsAlive) input.Join(500);
            if (physics.IsAlive) physics.Join(500);
        }
        if (_failure is { } error) throw new InvalidOperationException(error.Message, error);
    }

    private void Guarded(Action work)
    {
        try { work(); }
        catch (Exception ex) { Fail(ex); }
        finally { Stop(); }
    }

    internal MotionTrace? Trace => _engine.Trace;
    internal GravityWell[] Wells => _engine.Wells;
    internal bool WindowPinballEnabled => _windowPinball;
    internal PresetKind? ActivePreset => ActivePresetInternal;
    internal bool AudioMuted => _audio?.Muted ?? true;

    internal AppStatusSnapshot Snapshot() => new(
        _engine.Active,
        _kind,
        ActivePresetInternal,
        _windowPinball,
        _engine.Wells.Length,
        AudioMuted,
        _engine.CurrentSettings,
        _engine.TargetSettings,
        _pinballHotkey,
        _wellHotkey);

    internal void PostTogglePause() => PostCommand(() => Shortcut(ToggleId));
    internal void PostSetMode(ModeKind kind) => PostCommand(() => SetMode(kind));
    internal void PostApplyPreset(PresetKind preset) => PostCommand(() => ApplyPreset(preset));
    internal void PostSetSettings(PhysicsSettings settings) => PostCommand(() =>
    {
        ActivePresetInternal = null;
        _engine.SetTargetSettings(settings);
    });
    internal void PostToggleWindowPinball() => PostCommand(() => SetWindowPinball(!_windowPinball));
    internal void PostToggleGravityWell() => PostCommand(ToggleGravityWell);
    internal void PostClearGravityWells() => PostCommand(() => _engine.ClearWells());
    internal void ToggleMute()
    {
        if (_audio is not null) _audio.Muted = !_audio.Muted;
    }
    internal void RequestExit() => Stop();

    private void PostCommand(Action command)
    {
        if (_engine.Stopped) return;
        _commands.Enqueue(command);
        nint hwnd = _window;
        if (hwnd != 0) _ = PostMessage(hwnd, CommandMessage, 0, 0);
    }

    internal void Fail(Exception error)
    {
        Interlocked.CompareExchange(ref _failure, error, null);
        Stop();
    }

    // May be called by either worker, the watchdog, or runtime shutdown handlers.
    // Disable suppression and output before unhooking. Never wait for the UI here.
    internal void Stop()
    {
        _engine.RequestStop();
        Release(ref _mouseHook);
        Release(ref _keyboardHook);
    }

    private void Release(ref nint field)
    {
        nint hook = Interlocked.Exchange(ref field, 0);
        if (hook == 0 || _devices.ReleaseHook(hook)) return;
        // Never install a second hook if the old one couldn't be removed.
        Interlocked.CompareExchange(ref _failure, Error("无法卸载输入钩子，正在退出"), null);
        Interlocked.CompareExchange(ref field, hook, 0);
        _engine.RequestStop();
    }

    private void Pump()
    {
        _owner = this;
        // An invisible top-level HWND also receives WM_DISPLAYCHANGE broadcasts.
        using var source = new HwndSource(new HwndSourceParameters("CursorDrift.Input")
        {
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP without WS_VISIBLE
            Width = 0, Height = 0
        });
        source.AddHook(WindowProc);
        _window = source.Handle;
        var registeredIds = new List<int>(RequiredShortcuts.Length + OptionalShortcuts.Length);
        bool rawRegistered = false;
        var heartbeat = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(100) };
        heartbeat.Tick += (_, _) =>
        {
            long now = Environment.TickCount64;
            Interlocked.Exchange(ref _inputHeartbeat, now);
            if (_engine.Active && _stream.TimedOut(now)) Stop();
            if (_engine.Stopped) Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
        };
        try
        {
            if (_engine.Stopped || _devices.BrakeHeld()) return;
            foreach (var (id, key) in RequiredShortcuts)
            {
                if (!_devices.RegisterShortcut(_window, id, key))
                    throw Error($"无法注册 Ctrl+Alt+{(key == VK_ESCAPE ? "Esc" : ((char)key).ToString())}，请检查快捷键冲突");
                registeredIds.Add(id);
            }
            foreach (var (id, keys) in OptionalShortcuts)
            {
                string? bound = null;
                foreach (int key in keys)
                {
                    if (!_devices.RegisterShortcut(_window, id, key)) continue;
                    registeredIds.Add(id);
                    bound = $"Ctrl+Alt+{(char)key}";
                    break;
                }
                if (id == WindowPinballId) _pinballHotkey = bound;
                else if (id == GravityWellId) _wellHotkey = bound;
            }
            rawRegistered = _devices.RegisterMouse(_window);
            if (!rawRegistered) throw Error("无法注册 Raw Input 鼠标");

            // F12 is reserved by Windows for debuggers, so RegisterHotKey cannot
            // reliably own it. Observe only this key and never store keystrokes.
            Install(ref _keyboardHook, WH_KEYBOARD_LL, KeyboardProc);
            Interlocked.Exchange(ref _inputHeartbeat, Environment.TickCount64);
            heartbeat.Start();
            Activate();
            if (!_engine.Stopped) Dispatcher.Run();
        }
        finally
        {
            Stop();
            heartbeat.Stop();
            if (rawRegistered) _devices.RegisterMouse(0);
            foreach (int id in registeredIds) _devices.UnregisterShortcut(_window, id);
            _pinballHotkey = null;
            _wellHotkey = null;
            _window = 0;
            source.RemoveHook(WindowProc);
            _owner = null;
        }
    }

    private void Install(ref nint field, int kind, HookProc callback)
    {
        if (_engine.Stopped) return;
        nint handle = _devices.InstallHook(kind, callback);
        if (handle == 0) throw Error($"安装输入钩子失败 ({kind})");
        Interlocked.Exchange(ref field, handle);
        if (_engine.Stopped) Release(ref field);
    }

    private void Activate()
    {
        var bounds = _devices.GetBounds();
        if (_mouseHook == 0) Install(ref _mouseHook, WH_MOUSE_LL, MouseProc);
        _stream = default;
        _engine.Activate(_kind, bounds, _devices.GetPosition());
    }

    private void Shortcut(int id)
    {
        switch (id)
        {
            case BrakeId: Stop(); return;
            case ToggleId:
                if (_engine.Active)
                {
                    _engine.Pause();
                    Release(ref _mouseHook);
                }
                else Activate();
                return;
            case IceId: SetMode(ModeKind.IceDrift); return;
            case SpringId: SetMode(ModeKind.SpringCursor); return;
            case GravityId: SetMode(ModeKind.GravityBounce); return;
            case WindowPinballId: SetWindowPinball(!_windowPinball); return;
            case GravityWellId: ToggleGravityWell(); return;
        }
    }

    private void SetMode(ModeKind kind)
    {
        _kind = kind;
        ActivePresetInternal = null;
        if (_engine.Active) Activate();
    }

    private void ApplyPreset(PresetKind preset)
    {
        var def = PhysicsPreset.Get(preset);
        ActivePresetInternal = preset;
        _engine.SetTargetSettings(def.Settings);
        SetWindowPinball(def.WindowPinball);
        bool modeChanged = _kind != def.Mode;
        _kind = def.Mode;
        if (modeChanged && _engine.Active) Activate();
    }

    private void SetWindowPinball(bool enabled)
    {
        _windowPinball = enabled;
        _windows?.SetEnabled(enabled);
    }

    private void ToggleGravityWell()
    {
        var position = _engine.Latest?.Position ?? _devices.GetPosition();
        _engine.ToggleWell(position);
    }

    private void NotifyFrame()
    {
        nint hwnd = _window;
        if (hwnd != 0 && !PostMessage(hwnd, FrameMessage, 0, 0) && !_engine.Stopped)
            throw Error("无法通知光标更新");
    }

    private nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        try
        {
            if (_engine.Stopped)
            {
                if (message == StopMessage) Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
                return 0;
            }
            Interlocked.Exchange(ref _inputHeartbeat, Environment.TickCount64);
            switch (message)
            {
                case 0x0002: // WM_DESTROY
                    Stop();
                    break;
                case WM_INPUT:
                    if (_engine.Active) ReadInput(lParam);
                    // Leave unhandled so DefWindowProc performs WM_INPUT cleanup.
                    break;
                case WM_HOTKEY:
                    handled = true;
                    Shortcut((int)wParam);
                    break;
                case WM_DISPLAYCHANGE:
                    if (_engine.Active) Activate();
                    break;
                case CommandMessage:
                    handled = true;
                    while (_commands.TryDequeue(out var command) && !_engine.Stopped)
                        command();
                    break;
                case FrameMessage:
                    handled = true;
                    if (_engine.TryTakePosition(out var p) && !_devices.MoveTo(p.X, p.Y))
                        throw Error("无法设置光标位置");
                    break;
            }
        }
        catch (Exception ex) { Fail(ex); }
        return 0;
    }

    private void ReadInput(nint handle)
    {
        if (!_devices.ReadMouse(handle, out var packet) || !InputPolicy.IsRelativeMouse(packet)) return;
        _stream.ReceivedDelta();
        _engine.AddInput(packet.Mouse.LastX, packet.Mouse.LastY);
    }

    private static unsafe nint OnMouse(int code, nint message, nint data)
    {
        if (code == 0 && message == WM_MOUSEMOVE && _owner is { } owner && owner._engine.Active &&
            InputPolicy.IsHardwareMove(code, message, ((MouseHookData*)data)->Flags))
        {
            if (owner._stream.AllowSuppression(Environment.TickCount64)) return 1;
            owner._engine.RequestStop();
        }
        return CallNextHookEx(0, code, message, data);
    }

    private static unsafe nint OnKeyboard(int code, nint message, nint data)
    {
        if (code == 0 && _owner is { } owner && !owner._engine.Stopped &&
            InputPolicy.IsBrake(code, message, *(int*)data))
        {
            owner._engine.RequestStop();
            return 1;
        }
        return CallNextHookEx(0, code, message, data);
    }
}
