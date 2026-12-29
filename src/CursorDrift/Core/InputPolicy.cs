using static CursorDrift.Core.NativeMethods;

namespace CursorDrift.Core;

internal static class InputPolicy
{
    internal static bool IsHardwareMove(int code, nint message, uint flags) =>
        code == 0 && message == WM_MOUSEMOVE &&
        (flags & (LLMHF_INJECTED | LLMHF_LOWER_IL_INJECTED)) == 0;

    internal static bool IsBrake(int code, nint message, int key) =>
        code == 0 && (message == WM_KEYDOWN || message == WM_SYSKEYDOWN) && key == VK_F12;

    // Recognizes a plain hardware key press as a content-free pulse event.
    // Never stores, logs, or forwards vkCode.
    internal static bool IsTypePulseKey(int code, nint message, int vkCode, uint flags) =>
        code == 0 && message == WM_KEYDOWN &&
        (flags & (LLKHF_INJECTED | LLKHF_LOWER_IL_INJECTED)) == 0 &&
        vkCode != VK_F12 && vkCode != VK_ESCAPE &&
        !IsModifierKey(vkCode);

    private static bool IsModifierKey(int vkCode) => vkCode is
        VK_SHIFT or VK_LSHIFT or VK_RSHIFT or
        VK_CONTROL or VK_LCONTROL or VK_RCONTROL or
        VK_MENU or VK_LMENU or VK_RMENU or
        VK_LWIN or VK_RWIN;

    internal static bool IsRelativeMouse(in RawMousePacket packet) =>
        packet.Header.Type == RIM_TYPEMOUSE && packet.Header.Device != 0 &&
        (packet.Mouse.Flags & MOUSE_MOVE_ABSOLUTE) == 0 &&
        (packet.Mouse.LastX != 0 || packet.Mouse.LastY != 0);
}

// The hook and WM_INPUT both run on the same thread. If movement is being
// suppressed but the device produces no usable counts, release it automatically.
internal struct MouseStreamGuard
{
    private long _firstMove, _lastMove;
    private int _unmatched;

    internal bool AllowSuppression(long now)
    {
        if (now - _lastMove > 200) _unmatched = 0;
        _lastMove = now;
        if (_unmatched++ == 0) _firstMove = now;
        return !TimedOut(now);
    }

    internal readonly bool TimedOut(long now) => _unmatched >= 3 && now - _firstMove >= 200;
    internal void ReceivedDelta() => _unmatched = 0;
}
