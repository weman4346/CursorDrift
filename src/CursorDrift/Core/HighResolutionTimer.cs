namespace CursorDrift.Core;

// One-shot waits avoid changing the system timer resolution or busy spinning.
// Physics and drawing each own an independent timer and absolute deadline.
internal sealed class HighResolutionTimer : WaitHandle
{
    internal HighResolutionTimer()
    {
        const uint highResolution = 2, access = 0x00100002; // SYNCHRONIZE | TIMER_MODIFY_STATE
        var handle = NativeMethods.CreateWaitableTimerEx(0, 0, highResolution, access);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            handle = NativeMethods.CreateWaitableTimerEx(0, 0, 0, access);
            if (handle.IsInvalid) throw NativeMethods.Error("无法创建高精度计时器");
        }
        SafeWaitHandle = handle;
    }

    internal void Arm(double seconds)
    {
        long due = -Math.Max(1L, (long)Math.Ceiling(seconds * TimeSpan.TicksPerSecond));
        if (!NativeMethods.SetWaitableTimer(SafeWaitHandle, due, 0, 0, 0, false))
            throw NativeMethods.Error("无法设置高精度计时器");
    }
}
