using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CursorDrift.Core;
using CursorDrift.Overlay;
using CursorDrift.Physics;

namespace CursorDrift.Tests;

// Opt-in test. The test thread creates windows only on a private, noninteractive
// desktop. No desktop switch, real hooks, simulated clicks or cursor writes.
internal static class OverlayWindowTests
{
    internal static void Run()
    {
        nint desktop = CreateDesktopW($"CursorDriftTest-{Guid.NewGuid():N}", 0, 0, 0, 0xC3, 0);
        if (desktop == 0) throw NativeMethods.Error("CreateDesktop");
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (!SetThreadDesktop(desktop)) throw NativeMethods.Error("SetThreadDesktop");
                HitTest();
                SharedSeam();
                MeasureRenderer();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception ex) { failure = ex; }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(15))) throw new TimeoutException("Private desktop test");
        CloseDesktop(desktop);
        if (failure is not null) throw new InvalidOperationException("Window integration failed", failure);
    }

    private static void HitTest()
    {
        const int popup = unchecked((int)0x80000000);
        using var target = new HwndSource(new HwndSourceParameters("CursorDrift.Target")
        {
            WindowStyle = popup, ExtendedWindowStyle = 0x08000080,
            PositionX = 32, PositionY = 32, Width = 320, Height = 240
        });
        Check.True(SetWindowPos(target.Handle, -1, 32, 32, 320, 240, 0x50), "Show test target");
        var point = new TestPoint(100, 100);
        Check.True(WindowFromPoint(point) == target.Handle, "Unobstructed test target");
        nint focus = GetForegroundWindow();
        var drawing = new DrawingGroup();
        nint handle;
        using (var surface = new OverlaySurface(new(32, 32, 352, 272), drawing))
        {
            handle = surface.Handle;
            Check.True(!IsWindowVisible(handle), "Overlay starts hidden");
            using (var dc = drawing.Open()) dc.DrawRectangle(Brushes.Gold, null, new Rect(75, 75, 50, 50));
            surface.Present(drawing.Bounds);
            Pump(160);
            Check.True(IsWindowVisible(handle), "Nonempty drawing shows the popup");
            Check.True((GetWindowLongW(handle, -20) & 0x080800A8) == 0x080800A8,
                "Layered, transparent, topmost, tool window and no activation");
            Check.True(GetWindowRect(handle, out var rect) && rect == new TestRect(32, 32, 352, 272),
                "Physical-pixel window placement");
            var pixels = ReadPixels(surface);
            Check.True(pixels[68 * 320 + 68] == unchecked((int)0xFFFFD700) && pixels[0] == 0,
                "The shared drawing lands on the tested pixel and remains transparent elsewhere");
            Check.True(SendMessageW(handle, 0x84, 0, 100 | (100 << 16)) == -1, "WM_NCHITTEST passes through");
            Check.True(SendMessageW(handle, 0x21, 0, 0) == 3, "WM_MOUSEACTIVATE refuses activation");
            Check.True(WindowFromPoint(point) == target.Handle, "Underlying window wins inside the painted rectangle");
            Check.True(GetForegroundWindow() == focus, "No foreground change");
            using (drawing.Open()) { }
            surface.Present(drawing.Bounds);
            Check.True(!IsWindowVisible(handle), "No visible popup after clearing the frame");
        }
        Check.True(!IsWindow(handle), "Disposal destroys the native overlay");
    }

    private static int[] ReadPixels(OverlaySurface surface)
    {
        var source = HwndSource.FromHwnd(surface.Handle);
        var device = source.CompositionTarget.TransformToDevice;
        var image = new RenderTargetBitmap(320, 240, 96 * device.M11, 96 * device.M22, PixelFormats.Pbgra32);
        image.Render(source.RootVisual);
        var pixels = new int[320 * 240];
        image.CopyPixels(pixels, 320 * 4, 0);
        return pixels;
    }

    private static void SharedSeam()
    {
        var drawing = new DrawingGroup();
        using var left = new OverlaySurface(new(32, 32, 352, 272), drawing);
        using var right = new OverlaySurface(new(352, 48, 672, 288), drawing);
        using (var dc = drawing.Open()) dc.DrawRectangle(Brushes.Cyan, null, new Rect(344, 80, 16, 8));
        left.Present(drawing.Bounds);
        right.Present(drawing.Bounds);
        Pump(80);
        int cyan = unchecked((int)0xFF00FFFF);
        var a = ReadPixels(left);
        var b = ReadPixels(right);
        Check.True(a[50 * 320 + 319] == cyan && b[34 * 320] == cyan,
            "Last and first pixels of offset screens meet at the seam");
        Check.True(a.Count(p => p == cyan) == 64 && b.Count(p => p == cyan) == 64,
            "Both viewports clip to their own half of the shared drawing");
        using (var dc = drawing.Open()) dc.DrawRectangle(Brushes.Cyan, null, new Rect(360, 80, 16, 8));
        left.Present(drawing.Bounds);
        right.Present(drawing.Bounds);
        Check.True(!IsWindowVisible(left.Handle) && IsWindowVisible(right.Handle),
            "The empty monitor releases its popup independently");
    }

    private static void MeasureRenderer()
    {
        var bounds = NativeMethods.ReadBounds();
        var screen = bounds.Screens[0];
        int changes = 0;
        var engine = new PhysicsEngine(() => Interlocked.Increment(ref changes));
        engine.OrbitalsEnabled = true;
        engine.Sandbox = new([new(SandboxTool.Spinner, screen.Left + 150, screen.Top + 150,
            screen.Left + 230, screen.Top + 150)]);
        engine.Activate(ModeKind.IceDrift, bounds, (screen.Min + screen.Max) / 2);
        var watch = Stopwatch.StartNew();
        int count = 0, firstChange = 0, lastChange = 0;
        double first = 0, last = 0;
        var intervals = new List<double>();
        MotionTrace? Read()
        {
            if (!engine.Active) return null;
            var seconds = watch.Elapsed.TotalSeconds;
            engine.AddInput((int)(100 * Math.Cos(seconds * 6)), (int)(100 * Math.Sin(seconds * 6)));
            if (seconds >= 0.5)
            {
                if (count++ == 0)
                {
                    first = seconds;
                    firstChange = Volatile.Read(ref changes);
                }
                else intervals.Add((seconds - last) * 1000);
                last = seconds;
                lastChange = Volatile.Read(ref changes);
            }
            return engine.Trace;
        }
        using var renderer = new OverlayRenderer(Read, readSandbox: () =>
            new SandboxView(engine.Sandbox, default, engine.SandboxSeconds));
        var worker = Task.Factory.StartNew(engine.Run, CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            Pump(3500);
            engine.Pause();
            Pump(100);
        }
        finally
        {
            engine.RequestStop();
            Check.True(worker.Wait(2000), "Concurrent physics loop joins promptly");
        }
        Check.True(count > 1 && last > first, "WPF draws successive motion frames");
        Check.True(lastChange - firstChange > count, "Physics runs independently at a higher cadence");
        Console.WriteLine($"Private desktop {screen.Right - screen.Left}x{screen.Bottom - screen.Top}, " +
            $"{count - 1} frame intervals in {last - first:F3}s, {(count - 1) / (last - first):F2} updates/s, " +
            $"{(lastChange - firstChange) / (last - first):F2} position changes/s");
        intervals.Sort();
        Console.WriteLine($"Frame intervals (ms) min={intervals[0]:F2}, median={intervals[intervals.Count/2]:F2}," +
            $" p95={intervals[(int)(intervals.Count*0.95)]:F2}, max={intervals[^1]:F2}");
    }

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Send)
            { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => frame.Continue = false;
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct TestPoint(int X, int Y);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct TestRect(int L, int T, int R, int B);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateDesktopW(string name, nint device, nint mode, uint flags, uint access, nint security);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetThreadDesktop(nint desktop);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(TestPoint point);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out TestRect rect);
    [DllImport("user32.dll")] private static extern nint SendMessageW(nint hwnd, int message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, int flags);
}
