namespace CursorDrift.Physics;

internal enum PresetKind
{
    IceRink,
    Pinball,
    ZeroG
}

internal readonly record struct PhysicsPreset(
    PresetKind Kind,
    string Name,
    string LabelZh,
    ModeKind Mode,
    PhysicsSettings Settings,
    bool WindowPinball)
{
    internal static readonly PhysicsPreset IceRink = new(
        PresetKind.IceRink,
        "Ice Rink",
        "冰场滑行",
        ModeKind.IceDrift,
        new PhysicsSettings(Friction: 1.8f, Elasticity: 0.76f, Stiffness: 220f),
        WindowPinball: false);

    internal static readonly PhysicsPreset Pinball = new(
        PresetKind.Pinball,
        "Pinball",
        "桌面弹珠台",
        ModeKind.GravityBounce,
        new PhysicsSettings(Friction: 1.4f, Elasticity: 0.92f, Stiffness: 280f),
        WindowPinball: true);

    internal static readonly PhysicsPreset ZeroG = new(
        PresetKind.ZeroG,
        "Zero-G",
        "零重力轨道",
        ModeKind.IceDrift,
        new PhysicsSettings(Friction: 0.25f, Elasticity: 0.96f, Stiffness: 140f),
        WindowPinball: false);

    internal static readonly PhysicsPreset[] All = [IceRink, Pinball, ZeroG];

    internal static PhysicsPreset Get(PresetKind kind) => kind switch
    {
        PresetKind.IceRink => IceRink,
        PresetKind.Pinball => Pinball,
        PresetKind.ZeroG => ZeroG,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
