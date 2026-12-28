using System.Windows;
using CursorDrift.Core;
using CursorDrift.Overlay;

namespace CursorDrift;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Allow packaging checks without ever arming the input path.
        if (args.Length != 0)
            return args is ["--check"] ? CheckDesktop() : 2;

        var input = new InputManager(new Win32Input());
        AppDomain.CurrentDomain.UnhandledException += (_, _) => input.Stop();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => input.Stop();
        try
        {
            using var overlay = new OverlayHost(() => input.Trace, input.Fail);
            overlay.Start();
            input.Run();
            return 0;
        }
        catch (Exception ex)
        {
            input.Stop();
            MessageBox.Show(ex.Message, "CursorDrift", MessageBoxButton.OK, MessageBoxImage.Warning);
            return 1;
        }
        finally
        {
            input.Stop();
        }
    }

    private static int CheckDesktop()
    {
        try
        {
            // Construct all layered surfaces while hidden, without input hooks.
            using var renderer = new OverlayRenderer(() => null);
            return NativeMethods.AreDpiAwarenessContextsEqual(
                NativeMethods.GetThreadDpiAwarenessContext(), -4) ? 0 : 3;
        }
        catch (Exception)
        {
            return 1;
        }
    }
}
