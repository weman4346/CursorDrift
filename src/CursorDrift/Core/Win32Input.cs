using System.Numerics;
using System.Runtime.InteropServices;
using static CursorDrift.Core.NativeMethods;

namespace CursorDrift.Core;

// The test implementation never registers desktop shortcuts, installs system
// hooks, queries keyboard state or moves the actual pointer.
internal interface IInputDevices
{
    bool BrakeHeld();
    bool RegisterShortcut(nint hwnd, int id, int key, uint extraModifiers = 0);
    void UnregisterShortcut(nint hwnd, int id);
    bool RegisterMouse(nint target);
    nint InstallHook(int kind, HookProc callback);
    bool ReleaseHook(nint hook);
    bool ReadMouse(nint handle, out RawMousePacket packet);
    MonitorBounds GetBounds();
    Vector2 GetPosition();
    bool MoveTo(int x, int y);
}

internal sealed class Win32Input : IInputDevices
{
    private static readonly uint PacketSize = (uint)Marshal.SizeOf<RawMousePacket>();
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<RawInputHeader>();

    public bool BrakeHeld() => GetAsyncKeyState(VK_F12) < 0 ||
        (GetAsyncKeyState(VK_ESCAPE) < 0 && GetAsyncKeyState(VK_CONTROL) < 0 &&
         GetAsyncKeyState(VK_MENU) < 0);

    public bool RegisterShortcut(nint hwnd, int id, int key, uint extraModifiers = 0) =>
        RegisterHotKey(hwnd, id, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT | extraModifiers, (uint)key);

    public void UnregisterShortcut(nint hwnd, int id) => UnregisterHotKey(hwnd, id);

    public bool RegisterMouse(nint target)
    {
        var device = new RawInputDevice
        {
            UsagePage = 1, Usage = 2, Target = target,
            Flags = target == 0 ? RIDEV_REMOVE : RIDEV_INPUTSINK
        };
        return RegisterRawInputDevices(device, 1, (uint)Marshal.SizeOf<RawInputDevice>());
    }

    public nint InstallHook(int kind, HookProc callback) =>
        SetWindowsHookEx(kind, callback, GetModuleHandle(null), 0);

    public bool ReleaseHook(nint hook) => UnhookWindowsHookEx(hook);

    public bool ReadMouse(nint handle, out RawMousePacket packet)
    {
        uint size = PacketSize;
        uint read = GetRawInputData(handle, RID_INPUT, out packet, ref size, HeaderSize);
        if (read == uint.MaxValue) throw Error("读取 Raw Input 失败");
        return read >= PacketSize;
    }

    public MonitorBounds GetBounds() => ReadBounds();
    public Vector2 GetPosition() => CursorPosition();
    public bool MoveTo(int x, int y) => SetCursorPos(x, y);
}
