using System.Numerics;
using CursorDrift.Physics;
using System.Runtime.InteropServices;
using static CursorDrift.Core.NativeMethods;

namespace CursorDrift.Core;

internal readonly record struct WindowRect(int Left, int Top, int Right, int Bottom, nint Handle = 0,
    SandboxTool? Tool = null, float Angle = 0)
{
    internal int Width => Right - Left;
    internal int Height => Bottom - Top;
    internal bool IsEmpty => Right <= Left || Bottom <= Top;
    internal long Identity => Handle != 0 ? (long)Handle : HashCode.Combine(Left, Top, Right, Bottom);
    internal Vector2 Center => new(Left + Width * 0.5f, Top + Height * 0.5f);
    internal Vector2 Axis => new(MathF.Cos(Angle), MathF.Sin(Angle));
    internal bool IsField => Tool is SandboxTool.Slow or SandboxTool.Boost;
    internal bool Covers(Vector2 p, float margin = 0)
    {
        if (Tool == SandboxTool.Bumper)
            return Vector2.Distance(p, Center) < Width * 0.5f + margin;
        if (Tool == SandboxTool.Spinner)
        {
            var v = p - Center;
            var axis = Axis;
            return MathF.Abs(Vector2.Dot(v, axis)) < Width * 0.5f + margin &&
                MathF.Abs(Vector2.Dot(v, new Vector2(-axis.Y, axis.X))) < SandboxPiece.HalfThickness + margin;
        }
        return p.X > Left - margin && p.X < Right + margin && p.Y > Top - margin && p.Y < Bottom + margin;
    }
    internal bool ContainsInterior(Vector2 p) =>
        p.X > Left && p.X < Right && p.Y > Top && p.Y < Bottom;
}

internal readonly record struct WindowCandidate(
    uint ProcessId,
    bool Visible,
    bool Minimized,
    int Style,
    int ExStyle,
    int Cloaked,
    string ClassName,
    WindowRect Bounds);

internal static class WindowFilter
{
    internal const int MinExtent = 24;

    private static readonly HashSet<string> ExcludedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "NotifyIconOverflowWindow",
        "TaskListThumbnailWnd"
    };

    internal static bool ShouldInclude(in WindowCandidate info, uint selfPid)
    {
        if (info.ProcessId == 0 || info.ProcessId == selfPid) return false;
        if (!info.Visible || info.Minimized) return false;
        if ((info.Style & WS_CHILD) != 0) return false;
        if ((info.ExStyle & WS_EX_TRANSPARENT) != 0) return false;
        if (info.Cloaked != 0) return false;
        if (info.Bounds.Width < MinExtent || info.Bounds.Height < MinExtent) return false;
        if (ExcludedClasses.Contains(info.ClassName)) return false;
        return true;
    }
}

// Polls visible top-level windows on a dedicated background thread (~16.7 Hz)
// so Win32/DWM queries never block the low-level input hook or physics loop.
internal sealed class WindowColliderSource : IDisposable
{
    private const int PollIntervalMs = 60;
    private const int MaxWindows = 32;

    private readonly uint _selfPid = (uint)Environment.ProcessId;
    private readonly ManualResetEvent _stop = new(false);
    private readonly Thread _thread;
    private volatile bool _enabled;
    private volatile bool _disposed;
    private volatile WindowRect[] _snapshot = [];

    internal WindowColliderSource()
    {
        _thread = new Thread(PollLoop) { IsBackground = true, Name = "Window poller" };
        _thread.Start();
    }

    internal bool Enabled => _enabled;
    internal WindowRect[] Snapshot => _snapshot;

    internal void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        if (!enabled) _snapshot = [];
    }

    private void PollLoop()
    {
        var list = new List<WindowRect>(MaxWindows);
        var classBuffer = new char[128];
        int rectSize = Marshal.SizeOf<NativeRect>();

        while (!_disposed && !_stop.WaitOne(PollIntervalMs))
        {
            if (!_enabled)
            {
                if (_snapshot.Length != 0) _snapshot = [];
                continue;
            }

            try
            {
                list.Clear();
                EnumWindows((hwnd, _) =>
                {
                    if (list.Count >= MaxWindows) return false;
                    if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;

                    GetWindowThreadProcessId(hwnd, out uint pid);
                    if (pid == 0 || pid == _selfPid) return true;

                    int style = GetWindowLongW(hwnd, GWL_STYLE);
                    int exStyle = GetWindowLongW(hwnd, GWL_EXSTYLE);
                    if ((style & WS_CHILD) != 0 || (exStyle & WS_EX_TRANSPARENT) != 0) return true;

                    int cloaked = 0;
                    _ = DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out cloaked, sizeof(int));
                    if (cloaked != 0) return true;

                    int len = GetClassNameW(hwnd, classBuffer, classBuffer.Length);
                    string className = len > 0 ? new string(classBuffer, 0, len) : string.Empty;

                    NativeRect rect;
                    if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, rectSize) != 0 &&
                        !GetWindowRect(hwnd, out rect))
                    {
                        return true;
                    }

                    var candidate = new WindowCandidate(
                        pid,
                        Visible: true,
                        Minimized: false,
                        style,
                        exStyle,
                        cloaked,
                        className,
                        new WindowRect(rect.Left, rect.Top, rect.Right, rect.Bottom, hwnd));

                    if (WindowFilter.ShouldInclude(candidate, _selfPid))
                        list.Add(candidate.Bounds);

                    return true;
                }, 0);

                if (_enabled)
                    _snapshot = list.Count == 0 ? [] : list.ToArray();
            }
            catch
            {
                // Transient Win32/DWM failures should never crash the app or stall hooks.
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _enabled = false;
        _snapshot = [];
        _stop.Set();
        bool exited = !_thread.IsAlive || _thread.Join(500);
        if (exited) _stop.Dispose();
    }
}
