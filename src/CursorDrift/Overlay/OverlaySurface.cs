using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using CursorDrift.Core;

namespace CursorDrift.Overlay;

// One transparent popup per physical monitor. The root visual consumes the
// same desktop-pixel drawing on every screen, including mixed-DPI layouts.
internal sealed class OverlaySurface : IDisposable
{
    private const int WS_POPUP = unchecked((int)0x80000000);
    private const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOPMOST = 0x8;
    private const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    private const int Styles = WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST |
        WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
    private const int SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_HIDEWINDOW = 0x80;
    private const int WM_NCHITTEST = 0x0084, WM_MOUSEACTIVATE = 0x0021, WM_DPICHANGED = 0x02E0;

    private readonly HwndSource _source;
    private readonly DrawingVisual _root = new();
    private readonly Rect _area;
    private bool _dirty = true;
    private bool _visible;

    internal OverlaySurface(MonitorRect screen, DrawingGroup drawing)
    {
        Screen = screen;
        _area = new Rect(screen.Left, screen.Top, screen.Right - screen.Left, screen.Bottom - screen.Top);
        _source = new HwndSource(new HwndSourceParameters("CursorDrift.Overlay")
        {
            WindowStyle = WS_POPUP,
            ExtendedWindowStyle = Styles,
            UsesPerPixelTransparency = true,
            PositionX = screen.Left, PositionY = screen.Top,
            Width = (int)_area.Width, Height = (int)_area.Height
        });
        try
        {
            _source.AddHook(WindowProc);
            _source.SizeToContent = SizeToContent.Manual;
            _source.CompositionTarget.BackgroundColor = Colors.Transparent;
            using (var dc = _root.RenderOpen()) dc.DrawDrawing(drawing);
            _source.RootVisual = _root;
            Present(Rect.Empty);
            if ((GetWindowLongW(Handle, -20) & Styles) != Styles)
                throw new InvalidOperationException("覆盖层未能启用透明穿透样式。");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal nint Handle => _source.Handle;
    internal MonitorRect Screen { get; }

    internal static Matrix DesktopTransform(MonitorRect screen, Matrix fromDevice)
    {
        var transform = Matrix.Identity;
        transform.Translate(-screen.Left, -screen.Top);
        transform.Append(fromDevice);
        return transform;
    }

    internal void Present(Rect content)
    {
        bool show = _area.IntersectsWith(content);
        if (!_dirty && _visible == show) return;
        _dirty = false;
        if (!SetWindowPos(Handle, -1, Screen.Left, Screen.Top, (int)_area.Width, (int)_area.Height,
            SWP_NOACTIVATE | (show ? SWP_SHOWWINDOW : SWP_HIDEWINDOW)))
            throw NativeMethods.Error("无法设置覆盖层位置");
        _visible = show;
        _root.Transform = new MatrixTransform(DesktopTransform(Screen,
            _source.CompositionTarget.TransformFromDevice));
    }

    private nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        switch (message)
        {
            case WM_NCHITTEST:
                handled = true;
                return -1; // HTTRANSPARENT
            case WM_MOUSEACTIVATE:
                handled = true;
                return 3; // MA_NOACTIVATE
            case WM_DPICHANGED:
            case NativeMethods.WM_DISPLAYCHANGE:
                _dirty = true;
                break;
        }
        return 0;
    }

    public void Dispose()
    {
        _source.RemoveHook(WindowProc);
        _source.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, int flags);

    [DllImport("user32.dll")]
    private static extern int GetWindowLongW(nint hwnd, int index);
}
