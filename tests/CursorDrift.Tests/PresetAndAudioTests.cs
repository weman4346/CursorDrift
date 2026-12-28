using System.Text;
using CursorDrift.Audio;
using CursorDrift.Core;
using CursorDrift.Physics;

namespace CursorDrift.Tests;

internal static class PresetAndAudioTests
{
    private static readonly MonitorBounds Box = new(new MonitorRect(0, 0, 1920, 1080));

    public static void Run()
    {
        PresetDefinitions();
        SmoothSettingsTransition();
        ProceduralAudioSynthesis();
    }

    private static void PresetDefinitions()
    {
        Check.True(PhysicsPreset.All.Length == 3, "Three built-in presets");
        Check.True(PhysicsPreset.IceRink.Name == "Ice Rink" && !PhysicsPreset.IceRink.WindowPinball,
            "Ice Rink preset");
        Check.True(PhysicsPreset.Pinball.Name == "Pinball" && PhysicsPreset.Pinball.WindowPinball &&
            PhysicsPreset.Pinball.Mode == ModeKind.GravityBounce, "Pinball preset enables window collisions");
        Check.True(PhysicsPreset.ZeroG.Name == "Zero-G" && PhysicsPreset.ZeroG.Settings.Friction < 0.5f &&
            PhysicsPreset.ZeroG.Settings.Elasticity > 0.9f, "Zero-G preset is low-drag high-elasticity");
    }

    private static void SmoothSettingsTransition()
    {
        var engine = new PhysicsEngine(() => { });
        engine.Activate(ModeKind.IceDrift, Box, new(400, 400));
        var start = engine.CurrentSettings;
        var target = PhysicsPreset.ZeroG.Settings;
        engine.SetTargetSettings(target);

        engine.Advance(1, 1.0);
        var mid = engine.CurrentSettings;
        Check.True(mid.Friction < start.Friction && mid.Friction > target.Friction,
            "Friction interpolates smoothly on first step");
        Check.True(mid.Elasticity > start.Elasticity && mid.Elasticity < target.Elasticity,
            "Elasticity interpolates smoothly on first step");

        engine.Advance(120, 2.0);
        Check.True(engine.CurrentSettings.NearlyEquals(target),
            "Settings converge to target within 1 second");
    }

    private static void ProceduralAudioSynthesis()
    {
        Check.True(ImpactSynthesizer.SynthesizePcm(0f, false).Length == 0, "Zero speed silent");
        Check.True(ImpactSynthesizer.SynthesizePcm(100f, false).Length == 0, "Below threshold silent");
        Check.True(ImpactSynthesizer.SynthesizePcm(float.NaN, true).Length == 0, "NaN speed silent");

        short[] softWall = ImpactSynthesizer.SynthesizePcm(320f, isWindow: false);
        short[] hardWall = ImpactSynthesizer.SynthesizePcm(2800f, isWindow: false);
        Check.True(softWall.Length > 1000 && hardWall.Length > 1000, "Valid PCM sample count");
        Check.True(Rms(hardWall) > Rms(softWall) * 1.5, "Higher impact speed yields louder thump");
        Check.True(ImpactSynthesizer.MapFrequency(2800f, false) > ImpactSynthesizer.MapFrequency(320f, false),
            "Higher impact speed raises frequency");
        Check.True(ImpactSynthesizer.MapFrequency(1500f, true) > ImpactSynthesizer.MapFrequency(1500f, false),
            "Window knock pitch is brighter than wall thump");

        byte[] wav = ImpactSynthesizer.SynthesizeWav(1600f, isWindow: true);
        Check.True(wav.Length > 44 &&
            Encoding.ASCII.GetString(wav, 0, 4) == "RIFF" &&
            Encoding.ASCII.GetString(wav, 8, 4) == "WAVE" &&
            Encoding.ASCII.GetString(wav, 12, 4) == "fmt " &&
            Encoding.ASCII.GetString(wav, 36, 4) == "data", "Valid RIFF/WAVE PCM header");
    }

    private static double Rms(short[] samples)
    {
        double sum = 0;
        foreach (short s in samples) sum += (double)s * s;
        return Math.Sqrt(sum / samples.Length);
    }
}
