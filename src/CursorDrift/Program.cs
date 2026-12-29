using System.Windows;
using CursorDrift.Audio;
using CursorDrift.Core;
using CursorDrift.Overlay;
using CursorDrift.UI;

namespace CursorDrift;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Allow packaging checks without ever arming the input path.
        if (args.Length != 0)
            return args is ["--check"] ? CheckDesktop() : 2;

        using var configStore = new UserConfigStore();
        using var windows = new WindowColliderSource();
        using var audio = new ImpactAudioPlayer();
        var input = new InputManager(new Win32Input(), windows, audio, configStore);
        AppDomain.CurrentDomain.UnhandledException += (_, _) => input.Stop();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => input.Stop();
        try
        {
            using var overlay = new OverlayHost(
                () => input.Trace,
                input.Fail,
                () => input.Wells,
                () => input.HudFeedbackEnabled,
                () => input.Portals,
                () => input.GlassCrackEnabled,
                () => input.TypePulseEnabled,
                () => input.TypePulseSequence,
                input.ReadSandbox);
            overlay.Start();
            using var tray = new TrayHost(input);
            tray.Start();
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
