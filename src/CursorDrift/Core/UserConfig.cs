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
    public SandboxPiece[] SandboxPieces { get; set; } = [];
    public bool SandboxEnabled { get; set; } = true;
    public bool OrbitalsEnabled { get; set; }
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
            SandboxEnabled = SandboxEnabled,
            SandboxPieces = (SandboxPieces ?? []).Where(p => p.Valid).Take(SandboxBoard.Limit).ToArray(),
            OrbitalsEnabled = OrbitalsEnabled,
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
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });
            var root = document.RootElement;
            var config = UserConfig.CreateDefault();
            config.ActiveMode = Read(root, nameof(config.ActiveMode), config.ActiveMode);
            config.ActivePreset = Read(root, nameof(config.ActivePreset), config.ActivePreset);
            config.WindowPinball = Read(root, nameof(config.WindowPinball), config.WindowPinball);
            config.AudioMuted = Read(root, nameof(config.AudioMuted), config.AudioMuted);
            config.WellPolarity = Read(root, nameof(config.WellPolarity), config.WellPolarity);
            config.HudFeedbackEnabled = Read(root, nameof(config.HudFeedbackEnabled), config.HudFeedbackEnabled);
            config.GlassCrackEnabled = Read(root, nameof(config.GlassCrackEnabled), config.GlassCrackEnabled);
            config.SandboxEnabled = Read(root, nameof(config.SandboxEnabled), true);
            var pieces = Read(root, nameof(config.SandboxPieces), default(JsonElement));
            if (pieces.ValueKind == JsonValueKind.Array)
            {
                var valid = new List<SandboxPiece>();
                foreach (var item in pieces.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    var piece = new SandboxPiece(Read(item, "Tool", (SandboxTool)(-1)),
                        Read(item, "X", int.MinValue), Read(item, "Y", int.MinValue),
                        Read(item, "EndX", int.MinValue), Read(item, "EndY", int.MinValue));
                    if (piece.Valid) valid.Add(piece);
                    if (valid.Count == SandboxBoard.Limit) break;
                }
                config.SandboxPieces = valid.ToArray();
            }
            config.OrbitalsEnabled = Read(root, nameof(config.OrbitalsEnabled), false);
            config.TypePulseEnabled = Read(root, nameof(config.TypePulseEnabled), config.TypePulseEnabled);

            var modes = Read(root, nameof(config.ModeSettings), default(JsonElement));
            if (modes.ValueKind == JsonValueKind.Object)
            {
                foreach (var item in modes.EnumerateObject())
                {
                    if (!Enum.TryParse<ModeKind>(item.Name, true, out var kind) ||
                        !config.ModeSettings.TryGetValue(kind, out var defaults)) continue;
                    config.ModeSettings[kind] = new ModeSettingsRecord(
                        Read(item.Value, nameof(defaults.Friction), defaults.Friction),
                        Read(item.Value, nameof(defaults.Elasticity), defaults.Elasticity),
                        Read(item.Value, nameof(defaults.Stiffness), defaults.Stiffness));
                }
            }
            return config.Normalize();
        }
        catch
        {
            return UserConfig.CreateDefault();
        }
    }

    // Preserve unrelated preferences when one field has the wrong type.
    private static T Read<T>(JsonElement parent, string name, T fallback)
    {
        if (parent.ValueKind != JsonValueKind.Object) return fallback;
        JsonElement value = default;
        foreach (var property in parent.EnumerateObject())
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) value = property.Value;
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return fallback;
        try { return value.Deserialize<T>(JsonOptions) ?? fallback; }
        catch (JsonException) { return fallback; }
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
