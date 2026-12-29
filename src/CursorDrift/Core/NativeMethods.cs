using System.ComponentModel;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CursorDrift.Core;

internal static class NativeMethods
{
    internal const int WM_INPUT = 0x00FF, WM_HOTKEY = 0x0312, WM_DISPLAYCHANGE = 0x007E;
    internal const int WM_MOUSEMOVE = 0x0200, WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104;
    internal const int WH_MOUSE_LL = 14, WH_KEYBOARD_LL = 13;
    internal const int VK_F12 = 0x7B, VK_ESCAPE = 0x1B, VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12;
    internal const int VK_LSHIFT = 0xA0, VK_RSHIFT = 0xA1, VK_LCONTROL = 0xA2, VK_RCONTROL = 0xA3;
    internal const int VK_LMENU = 0xA4, VK_RMENU = 0xA5, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
    internal const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
    internal const uint LLMHF_INJECTED = 1, LLMHF_LOWER_IL_INJECTED = 2;
    internal const uint LLKHF_LOWER_IL_INJECTED = 0x02, LLKHF_INJECTED = 0x10;
    internal const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;
    internal const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    internal const int WS_EX_TRANSPARENT = 0x00000020, WS_CHILD = 0x40000000;
    internal const uint RID_INPUT = 0x10000003, RIDEV_INPUTSINK = 0x100, RIDEV_REMOVE = 1;
    internal const uint RIM_TYPEMOUSE = 0;
    internal const ushort MOUSE_MOVE_ABSOLUTE = 1;

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawInputDevice
    {
        internal ushort UsagePage, Usage;
        internal uint Flags;
        internal nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawInputHeader
    {
        internal uint Type, Size;
        internal nint Device, WParam;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct RawMouse
    {
        [FieldOffset(0)] internal ushort Flags;
        // Button union and raw button state occupy bytes 4..11.
        [FieldOffset(12)] internal int LastX;
        [FieldOffset(16)] internal int LastY;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawMousePacket
    {
        internal RawInputHeader Header;
        internal RawMouse Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseHookData
    {
        internal int X, Y;
        internal uint MouseData, Flags, Time;
        internal nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KbdHookData
    {
        internal uint VkCode, ScanCode, Flags, Time;
        internal nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { internal int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeRect { internal int Left, Top, Right, Bottom; }

    internal delegate nint HookProc(int code, nint wParam, nint lParam);
    internal delegate bool EnumWindowsProc(nint hwnd, nint lParam);
    private delegate bool MonitorProc(nint monitor, nint dc, ref NativeRect rect, nint data);

    [DllImport("user32.dll")]
    internal static extern nint GetThreadDpiAwarenessContext();

    [DllImport("user32.dll")]
    internal static extern bool AreDpiAwarenessContextsEqual(nint first, nint second);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool RegisterRawInputDevices(in RawInputDevice device, uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetRawInputData(nint handle, uint command, out RawMousePacket data,
        ref uint size, uint headerSize);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    internal static extern bool UnregisterHotKey(nint hwnd, int id);

    [DllImport("user32.dll")]
    internal static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    internal static extern bool PostMessage(nint hwnd, int message, nint wParam, nint lParam);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern nint GetModuleHandle(string? module);

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    internal static extern nint SetWindowsHookEx(int kind, HookProc procedure, nint module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    internal static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorProc callback, nint data);

    [DllImport("user32.dll")]
    internal static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("user32.dll")]
    internal static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    internal static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    internal static extern int GetWindowLongW(nint hwnd, int index);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
    internal static extern int GetClassNameW(nint hwnd, char[] buffer, int maxCount);

    [DllImport("user32.dll")]
    internal static extern bool GetWindowRect(nint hwnd, out NativeRect rect);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out NativeRect value, int size);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool DestroyIcon(nint handle);

    [DllImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", SetLastError = true)]
    internal static extern SafeWaitHandle CreateWaitableTimerEx(nint attributes, nint name,
        uint flags, uint access);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool SetWaitableTimer(SafeWaitHandle timer, in long dueTime, int period,
        nint callback, nint argument, bool resume);

    internal static Win32Exception Error(string action)
    {
        int code = Marshal.GetLastPInvokeError();
        return new Win32Exception(code, $"{action} (Win32 {code})");
    }

    internal static Vector2 CursorPosition()
    {
        if (!GetCursorPos(out Point p)) throw Error("无法获取光标位置");
        return new(p.X, p.Y);
    }

    internal static MonitorBounds ReadBounds()
    {
        var screens = new List<MonitorRect>();
        bool Collect(nint monitor, nint dc, ref NativeRect r, nint data)
        {
            screens.Add(new(r.Left, r.Top, r.Right, r.Bottom));
            return true;
        }

        if (!EnumDisplayMonitors(0, 0, Collect, 0)) throw Error("无法读取显示器布局");
        return new(screens.ToArray());
    }
}
