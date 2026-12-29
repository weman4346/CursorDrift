using System.Runtime.InteropServices;
using CursorDrift.Core;
using static CursorDrift.Core.NativeMethods;

namespace CursorDrift.Tests;

internal static class InputPolicyTests
{
    public static void Run()
    {
        NativeLayout();
        MouseMessages();
        EmergencyKey();
        RawPackets();
        StreamTimeout();
    }

    private static void NativeLayout()
    {
        int pointer = IntPtr.Size;
        int header = 8 + 2 * pointer;
        Size<RawInputDevice>(8 + pointer);
        Offset<RawInputDevice>(nameof(RawInputDevice.UsagePage), 0);
        Offset<RawInputDevice>(nameof(RawInputDevice.Usage), 2);
        Offset<RawInputDevice>(nameof(RawInputDevice.Flags), 4);
        Offset<RawInputDevice>(nameof(RawInputDevice.Target), 8);
        Size<RawInputHeader>(header);
        Offset<RawInputHeader>(nameof(RawInputHeader.Type), 0);
        Offset<RawInputHeader>(nameof(RawInputHeader.Size), 4);
        Offset<RawInputHeader>(nameof(RawInputHeader.Device), 8);
        Offset<RawInputHeader>(nameof(RawInputHeader.WParam), 8 + pointer);
        Size<RawMouse>(24);
        Offset<RawMouse>(nameof(RawMouse.Flags), 0);
        Offset<RawMouse>(nameof(RawMouse.LastX), 12);
        Offset<RawMouse>(nameof(RawMouse.LastY), 16);
        Size<RawMousePacket>(header + 24);
        Offset<RawMousePacket>(nameof(RawMousePacket.Header), 0);
        Offset<RawMousePacket>(nameof(RawMousePacket.Mouse), header);
        Size<MouseHookData>(pointer == 8 ? 32 : 24);
        Offset<MouseHookData>(nameof(MouseHookData.X), 0);
        Offset<MouseHookData>(nameof(MouseHookData.Y), 4);
        Offset<MouseHookData>(nameof(MouseHookData.MouseData), 8);
        Offset<MouseHookData>(nameof(MouseHookData.Flags), 12);
        Offset<MouseHookData>(nameof(MouseHookData.Time), 16);
        Offset<MouseHookData>(nameof(MouseHookData.ExtraInfo), pointer == 8 ? 24 : 20);
        Size<KbdHookData>(16 + pointer);
        Offset<KbdHookData>(nameof(KbdHookData.VkCode), 0);
        Offset<KbdHookData>(nameof(KbdHookData.ScanCode), 4);
        Offset<KbdHookData>(nameof(KbdHookData.Flags), 8);
        Offset<KbdHookData>(nameof(KbdHookData.Time), 12);
        Offset<KbdHookData>(nameof(KbdHookData.ExtraInfo), 16);
    }

    private static void Size<T>(int expected) where T : struct =>
        Check.True(Marshal.SizeOf<T>() == expected, $"Win32 size of {typeof(T).Name}");

    private static void Offset<T>(string field, int expected) where T : struct =>
        Check.True(Marshal.OffsetOf<T>(field) == expected, $"Win32 offset of {typeof(T).Name}.{field}");

    private static void MouseMessages()
    {
        Check.True(InputPolicy.IsHardwareMove(0, 0x0200, 0), "hardware WM_MOUSEMOVE");
        Check.True(!InputPolicy.IsHardwareMove(-1, WM_MOUSEMOVE, 0), "negative hook code passes through");
        foreach (uint flags in new uint[] { 1, 2, 3 })
            Check.True(!InputPolicy.IsHardwareMove(0, WM_MOUSEMOVE, flags), "injected movement passes through");
        foreach (int message in new[] { 0x0201, 0x0202, 0x0204, 0x0205, 0x020A, 0x020E })
            Check.True(!InputPolicy.IsHardwareMove(0, message, 0), "buttons and wheels pass through");
    }

    private static void EmergencyKey()
    {
        Check.True(InputPolicy.IsBrake(0, 0x0100, 0x7B), "F12 down brakes");
        Check.True(InputPolicy.IsBrake(0, 0x0104, 0x7B), "Alt+F12 down brakes");
        Check.True(!InputPolicy.IsBrake(-1, WM_KEYDOWN, VK_F12), "negative keyboard hook code");
        Check.True(!InputPolicy.IsBrake(0, 0x0101, VK_F12), "F12 up passes through");
        Check.True(!InputPolicy.IsBrake(0, 0x0105, VK_F12), "Alt+F12 up passes through");
        Check.True(!InputPolicy.IsBrake(0, WM_KEYDOWN, VK_ESCAPE), "Esc alone passes through");
        Check.True(!InputPolicy.IsBrake(0, WM_SYSKEYDOWN, 'A'), "unrelated key passes through");
    }

    private static void RawPackets()
    {
        var packet = new RawMousePacket
        {
            Header = new() { Device = 1, Type = 0, Size = (uint)Marshal.SizeOf<RawMousePacket>() }
        };
        Check.True(!InputPolicy.IsRelativeMouse(packet), "button-only packet is not a delta");
        packet.Mouse.LastX = -35;
        Check.True(InputPolicy.IsRelativeMouse(packet), "negative horizontal counts");
        packet.Mouse = new() { LastY = 16, Flags = 8 }; // MOUSE_MOVE_NOCOALESCE
        Check.True(InputPolicy.IsRelativeMouse(packet), "relative vertical counts with extra flags");
        packet.Mouse.Flags |= 1;
        Check.True(!InputPolicy.IsRelativeMouse(packet), "absolute packets are not relative counts");
        packet.Mouse.Flags = 0;
        packet.Header.Device = 0;
        Check.True(!InputPolicy.IsRelativeMouse(packet), "device-less packet rejected");
        packet.Header.Device = 1;
        foreach (uint type in new uint[] { 1, 2 })
        {
            packet.Header.Type = type;
            Check.True(!InputPolicy.IsRelativeMouse(packet), "keyboard and HID packets rejected");
        }
    }

    private static void StreamTimeout()
    {
        var guard = new MouseStreamGuard();
        const long start = int.MaxValue - 50L;
        Check.True(!guard.TimedOut(start), "idle input is healthy");
        Check.True(guard.AllowSuppression(start), "first move");
        Check.True(guard.AllowSuppression(start + 10), "second move");
        Check.True(!guard.TimedOut(start + 200), "two movements alone do not trip the guard");
        Check.True(!guard.AllowSuppression(start + 200), "third unmatched move at deadline passes through");

        guard.ReceivedDelta();
        Check.True(!guard.TimedOut(start + 201), "raw input clears unmatched motion");
        for (int i = 0; i < 3; i++)
            Check.True(guard.AllowSuppression(start + 300 + i), "short burst awaits raw counts");
        Check.True(!guard.TimedOut(start + 499), "199 ms is inside grace period");
        Check.True(guard.TimedOut(start + 500), "timer detects loss without another hook callback");

        guard = default;
        foreach (long now in new long[] { 0, 10, 211, 212, 213 })
            Check.True(guard.AllowSuppression(now), "a gap over 200 ms starts a new burst");
        Check.True(!guard.TimedOut(410), "new burst gets a full grace period");
        guard.ReceivedDelta();
        Check.True(!guard.TimedOut(411), "recovery before deadline prevents a false stop");
    }
}
