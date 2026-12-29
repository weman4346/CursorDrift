namespace CursorDrift.Tests;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args is ["--showcase"] && Console.IsOutputRedirected)
            {
                Showcase.Write(Console.OpenStandardOutput());
                return 0;
            }
            if (args is ["--preview"] && Console.IsOutputRedirected)
            {
                OverlayPreview.Write(Console.OpenStandardOutput());
                return 0;
            }
            if (args is ["--window-test"])
            {
                OverlayWindowTests.Run();
                Console.WriteLine($"PASS ({Check.Count} window checks)");
                return 0;
            }
            BoundsTests.Run();
            ModeTests.Run();
            EngineTests.Run();
            InputPolicyTests.Run();
            InputManagerTests.Run();
            OverlayTests.Run();
            WindowColliderTests.Run();
            GravityWellTests.Run();
            PortalTests.Run();
            PlaygroundTests.Run();
            GlassCrackAndTypePulseTests.Run();
            PresetAndAudioTests.Run();
            UserConfigTests.Run();
            Console.WriteLine($"PASS ({Check.Count:N0} checks)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}

internal static class Check
{
    public static int Count { get; private set; }

    public static void True(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Count++;
    }

    public static void Near(float expected, float actual, float tolerance, string message) =>
        True(Math.Abs(expected - actual) <= tolerance, $"{message}: expected {expected}, got {actual}");
}
