using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CursorDrift.Physics;

namespace CursorDrift.Core;

internal sealed record ModeSettingsRecord(float Friction, float Elasticity, float Stiffness)
{
    internal static ModeSettingsRecord From(PhysicsSettings settings) =>
        new(settings.Friction, settings.Elasticity, settings.Stiffness);

    internal PhysicsSettings ToPhysicsSettings()
    {
        var fallback = PhysicsSettings.Default;
        float friction = float.IsFinite(Friction) ? Math.Clamp(Friction, 0f, 12f) : fallback.Friction;
        float elasticity = float.IsFinite(Elasticity) ? Math.Clamp(Elasticity, 0f, 1f) : fallback.Elasticity;
        float stiffness = float.IsFinite(Stiffness) ? Math.Clamp(Stiffness, 0f, 1600f) : fallback.Stiffness;
        return new PhysicsSettings(friction, elasticity, stiffness);
    }
}

internal sealed class UserConfig
{
    public int SchemaVersion { get; set; } = 1;
    public ModeKind ActiveMode { get; set; } = ModeKind.IceDrift;
    public PresetKind? ActivePreset { get; set; }
    public bool WindowPinball { get; set; }
    public bool AudioMuted { get; set; }
    public WellPolarity WellPolarity { get; set; } = WellPolarity.BlackHole;
    public bool HudFeedbackEnabled { get; set; } = true;
    public bool GlassCrackEnabled { get; set; } = true;
    public bool TypePulseEnabled { get; set; }
    public Dictionary<ModeKind, ModeSettingsRecord> ModeSettings { get; set; } = CreateDefaultModeSettings();

    internal static UserConfig CreateDefault() => new();

    internal static Dictionary<ModeKind, ModeSettingsRecord> CreateDefaultModeSettings()
    {
        var def = ModeSettingsRecord.From(PhysicsSettings.Default);
        return new Dictionary<ModeKind, ModeSettingsRecord>
        {
            [ModeKind.IceDrift] = def,
            [ModeKind.SpringCursor] = def,
            [ModeKind.GravityBounce] = def
        };
    }

    internal PhysicsSettings GetModeSettings(ModeKind kind)
    {
        if (ModeSettings is not null && ModeSettings.TryGetValue(kind, out var rec) && rec is not null)
            return rec.ToPhysicsSettings();
        return PhysicsSettings.Default;
    }

    internal UserConfig Normalize()
    {
        var mode = Enum.IsDefined(ActiveMode) ? ActiveMode : ModeKind.IceDrift;
        PresetKind? preset = ActivePreset is { } p && Enum.IsDefined(p) ? p : null;
        var polarity = Enum.IsDefined(WellPolarity) ? WellPolarity : WellPolarity.BlackHole;
        var modes = CreateDefaultModeSettings();
        if (ModeSettings is not null)
        {
            foreach (var (kind, value) in ModeSettings)
            {
                if (!Enum.IsDefined(kind) || value is null) continue;
                modes[kind] = ModeSettingsRecord.From(value.ToPhysicsSettings());
            }
        }
        return new UserConfig
        {
            SchemaVersion = 1,
            ActiveMode = mode,
            ActivePreset = preset,
            WindowPinball = WindowPinball,
            AudioMuted = AudioMuted,
            WellPolarity = polarity,
            HudFeedbackEnabled = HudFeedbackEnabled,
            GlassCrackEnabled = GlassCrackEnabled,
            TypePulseEnabled = TypePulseEnabled,
            ModeSettings = modes
        };
    }
}

// Atomic, failure-tolerant JSON settings persistence with debounced async writes.
// Never throws on missing/corrupt files or IO errors so startup and hooks stay safe.
internal sealed class UserConfigStore : IDisposable
{
    private const int DebounceMs = 250;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _path;
    private readonly object _gate = new();
    private readonly object _writeGate = new();
    private readonly Timer _timer;
    private UserConfig? _pending;
    private bool _disposed;

    internal static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "CursorDrift",
        "settings.json");

    internal UserConfigStore() : this(DefaultPath) { }

    internal UserConfigStore(string filePath)
    {
        _path = filePath;
        _timer = new Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
    }

    internal string FilePath => _path;

    internal UserConfig Load()
    {
        try
        {
            if (!File.Exists(_path)) return UserConfig.CreateDefault();
            string json = File.ReadAllText(_path, Encoding.UTF8);
            var parsed = JsonSerializer.Deserialize<UserConfig>(json, JsonOptions);
            return parsed is null ? UserConfig.CreateDefault() : parsed.Normalize();
        }
        catch
        {
            return UserConfig.CreateDefault();
        }
    }

    internal void SaveAtomic(UserConfig config)
    {
        lock (_writeGate)
        {
            string? tempPath = null;
            try
            {
                var normalized = (config ?? UserConfig.CreateDefault()).Normalize();
                string? directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                string json = JsonSerializer.Serialize(normalized, JsonOptions);
                tempPath = $"{_path}.{Guid.NewGuid():N}.tmp";
                File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                File.Move(tempPath, _path, overwrite: true);
                tempPath = null;
            }
            catch
            {
                if (tempPath is not null)
                {
                    try { File.Delete(tempPath); } catch { }
                }
            }
        }
    }

    internal void ScheduleSave(UserConfig snapshot)
    {
        lock (_gate)
        {
            if (_disposed) return;
            _pending = snapshot.Normalize();
            _timer.Change(DebounceMs, Timeout.Infinite);
        }
    }

    internal void Flush()
    {
        UserConfig? toWrite;
        lock (_gate)
        {
            if (_disposed) return;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
            toWrite = _pending;
            _pending = null;
        }
        if (toWrite is not null)
            SaveAtomic(toWrite);
    }

    public void Dispose()
    {
        UserConfig? toWrite;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
            toWrite = _pending;
            _pending = null;
        }
        _timer.Dispose();
        if (toWrite is not null)
            SaveAtomic(toWrite);
    }
}
