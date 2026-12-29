using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Windows.Threading;
using CursorDrift.Core;
using CursorDrift.Physics;

namespace CursorDrift.UI;

// Runs the system tray icon and settings window on a dedicated STA thread,
// completely isolated from the Win32 input hook and physics threads.
internal sealed class TrayHost : IDisposable
{
    private readonly InputManager _input;
    private readonly ManualResetEventSlim _ready = new(false);
    private readonly Thread _thread;
    private volatile Dispatcher? _dispatcher;
    private volatile bool _disposing;

    internal TrayHost(InputManager input)
    {
        _input = input;
        _thread = new Thread(Run) { IsBackground = true, Name = "CursorDrift tray" };
        _thread.SetApartmentState(ApartmentState.STA);
    }

    internal void Start()
    {
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(3));
    }

    private void Run()
    {
        NotifyIcon? icon = null;
        ContextMenuStrip? menu = null;
        SettingsWindow? settings = null;
        Icon? appIcon = null;
        nint iconHandle = 0;

        try
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            (appIcon, iconHandle) = CreateTrayIcon();
            settings = new SettingsWindow(_input);

            menu = new ContextMenuStrip();
            var toggleItem = new ToolStripMenuItem("暂停 / 恢复 (Ctrl+Alt+0)", null, (_, _) => _input.PostTogglePause());
            var iceRinkItem = new ToolStripMenuItem("Ice Rink (冰场滑行)", null, (_, _) => _input.PostApplyPreset(PresetKind.IceRink));
            var pinballPresetItem = new ToolStripMenuItem("Pinball (桌面弹珠台)", null, (_, _) => _input.PostApplyPreset(PresetKind.Pinball));
            var zeroGItem = new ToolStripMenuItem("Zero-G (零重力轨道)", null, (_, _) => _input.PostApplyPreset(PresetKind.ZeroG));
            var iceModeItem = new ToolStripMenuItem("冰面漂移 (Ctrl+Alt+1)", null, (_, _) => _input.PostSetMode(ModeKind.IceDrift));
            var springModeItem = new ToolStripMenuItem("橡皮筋牵引 (Ctrl+Alt+2)", null, (_, _) => _input.PostSetMode(ModeKind.SpringCursor));
            var gravityModeItem = new ToolStripMenuItem("重力弹珠 (Ctrl+Alt+3)", null, (_, _) => _input.PostSetMode(ModeKind.GravityBounce));
            var orbitalsItem = new ToolStripMenuItem("卫星伴飞 Orbitals", null, (_, _) => _input.PostToggleOrbitals());
            var pinballToggleItem = new ToolStripMenuItem("窗口弹珠台 Window Pinball (Ctrl+Alt+W)", null, (_, _) => _input.PostToggleWindowPinball());
            var portalToggleItem = new ToolStripMenuItem("放置蓝色入口门 (Ctrl+Alt+T)", null, (_, _) => _input.PostTogglePortal());
            var wellToggleItem = new ToolStripMenuItem("放置/移除黑洞 (Ctrl+Alt+G)", null, (_, _) => _input.PostToggleGravityWell());
            var whiteHoleItem = new ToolStripMenuItem("白洞斥力模式 White Hole", null, (_, _) => _input.PostToggleWellPolarity());
            var wellClearItem = new ToolStripMenuItem("清除所有力场", null, (_, _) => _input.PostClearGravityWells());
            var glassCrackItem = new ToolStripMenuItem("超速撞击玻璃裂纹 Glass Crack", null, (_, _) => _input.PostToggleGlassCrack());
            var typePulseItem = new ToolStripMenuItem("码字节奏推力 Type Pulse (不记录按键)", null, (_, _) => _input.PostToggleTypePulse());
            var hudItem = new ToolStripMenuItem("极简互动反馈 (连击 / ORBIT)", null, (_, _) => _input.PostToggleHudFeedback());
            var muteItem = new ToolStripMenuItem("静音 Mute Sound", null, (_, _) => _input.ToggleMute());
            var resetItem = new ToolStripMenuItem("恢复默认参数 Reset Defaults", null, (_, _) => _input.PostResetDefaults());
            var settingsItem = new ToolStripMenuItem("打开设置面板 / Settings...", null, (_, _) => ShowSettings(settings));
            var exitItem = new ToolStripMenuItem("退出 CursorDrift (F12)", null, (_, _) => _input.RequestExit());

            var modeMenu = new ToolStripMenuItem("物理模式 Mode");
            modeMenu.DropDownItems.AddRange([iceModeItem, springModeItem, gravityModeItem]);

            var sandbox = new ToolStripMenuItem("桌面沙盒 Sandbox");
            var enabled = new ToolStripMenuItem("启用沙盒", null, (_, _) => _input.PostToggleSandbox());
            sandbox.DropDownItems.Add(enabled);
            var tools = new Dictionary<SandboxTool, ToolStripMenuItem>();
            foreach (var tool in Enum.GetValues<SandboxTool>())
            {
                var option = new ToolStripMenuItem(SandboxBoard.Names[(int)tool], null, (_, _) => _input.PostSandboxTool(tool));
                tools.Add(tool, option);
                sandbox.DropDownItems.Add(option);
            }
            sandbox.DropDownItems.Add(new ToolStripSeparator());
            var mark = new ToolStripMenuItem("定时取点", null, (_, _) => _input.PostTimedMark());
            var undo = new ToolStripMenuItem("撤销", null, (_, _) => _input.PostUndo());
            sandbox.DropDownItems.Add(mark);
            sandbox.DropDownItems.Add(undo);
            sandbox.DropDownItems.Add("清空沙盒", null, (_, _) => _input.PostClearSandbox());

            menu.Items.Add(toggleItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripLabel("手感预设 Presets"));
            menu.Items.Add(iceRinkItem);
            menu.Items.Add(pinballPresetItem);
            menu.Items.Add(zeroGItem);
            menu.Items.Add(modeMenu);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(sandbox);
            menu.Items.Add(orbitalsItem);
            menu.Items.Add(pinballToggleItem);
            menu.Items.Add(portalToggleItem);
            menu.Items.Add(wellToggleItem);
            menu.Items.Add(whiteHoleItem);
            menu.Items.Add(wellClearItem);
            menu.Items.Add(glassCrackItem);
            menu.Items.Add(typePulseItem);
            menu.Items.Add(hudItem);
            menu.Items.Add(muteItem);
            menu.Items.Add(resetItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(settingsItem);
            menu.Items.Add(exitItem);

            menu.Opening += (_, _) =>
            {
                var snap = _input.Snapshot();
                toggleItem.Text = snap.Active ? "暂停物理 (Ctrl+Alt+0)" : "恢复物理 (Ctrl+Alt+0)";
                iceRinkItem.Checked = snap.ActivePreset == PresetKind.IceRink;
                pinballPresetItem.Checked = snap.ActivePreset == PresetKind.Pinball;
                zeroGItem.Checked = snap.ActivePreset == PresetKind.ZeroG;
                iceModeItem.Checked = snap.Kind == ModeKind.IceDrift;
                springModeItem.Checked = snap.Kind == ModeKind.SpringCursor;
                gravityModeItem.Checked = snap.Kind == ModeKind.GravityBounce;
                var board = snap.Board;
                sandbox.Text = $"桌面沙盒 {board.Pieces.Length}/{SandboxBoard.Limit} ({snap.PlaceKey ?? "定时取点"})";
                enabled.Checked = board.Enabled;
                foreach (var (tool, option) in tools) option.Checked = board.Tool == tool;
                mark.Enabled = board.Pieces.Length < SandboxBoard.Limit;
                mark.Text = snap.MarkPending ? "取消定时取点" : board.Start.HasValue ? "2 秒后取终点" : "2 秒后取起点";
                undo.Text = board.Start.HasValue ? "取消起点" : "撤销上一个机关";
                undo.Enabled = board.Start.HasValue || board.Pieces.Length > 0;
                orbitalsItem.Text = $"卫星伴飞 Orbitals ({snap.OrbitalsHotkey ?? "托盘/面板"})";
                orbitalsItem.Checked = snap.OrbitalsEnabled;
                pinballToggleItem.Text = snap.WindowPinballHotkey is { } pinballKey
                    ? $"窗口弹珠台 Window Pinball ({pinballKey})"
                    : "窗口弹珠台 Window Pinball (托盘/面板)";
                pinballToggleItem.Checked = snap.WindowPinball;
                string portalAction = snap.PortalCount switch
                {
                    0 => "放置蓝色入口门",
                    1 => "放置橙色出口门",
                    _ => "清除传送门对"
                };
                portalToggleItem.Text = snap.PortalHotkey is { } portalKey
                    ? $"{portalAction} ({portalKey})"
                    : $"{portalAction} (托盘/面板)";
                wellToggleItem.Text = snap.GravityWellHotkey is { } wellKey
                    ? $"放置/移除{(snap.WellPolarity == WellPolarity.WhiteHole ? "白洞" : "黑洞")} ({wellKey})"
                    : $"放置/移除{(snap.WellPolarity == WellPolarity.WhiteHole ? "白洞" : "黑洞")} (托盘/面板)";
                whiteHoleItem.Checked = snap.WellPolarity == WellPolarity.WhiteHole;
                wellClearItem.Text = $"清除所有力场 ({snap.WellCount}/{GravityWellField.MaxWells})";
                wellClearItem.Enabled = snap.WellCount > 0;
                glassCrackItem.Checked = snap.GlassCrackEnabled;
                typePulseItem.Checked = snap.TypePulseEnabled;
                hudItem.Checked = snap.HudFeedbackEnabled;
                muteItem.Checked = snap.AudioMuted;
            };

            icon = new NotifyIcon
            {
                Icon = appIcon,
                Text = "CursorDrift v0.6.0 — F12 紧急退出",
                ContextMenuStrip = menu,
                Visible = true
            };
            icon.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    ToggleSettings(settings);
            };

            _ready.Set();
            if (!_disposing) Dispatcher.Run();
        }
        catch
        {
            // Tray UI is optional; never prevent emergency shutdown or strand hooks.
            _ready.Set();
        }
        finally
        {
            if (icon is not null)
            {
                icon.Visible = false;
                icon.Dispose();
            }
            menu?.Dispose();
            if (settings is not null)
            {
                settings.AllowClose();
                settings.Close();
            }
            appIcon?.Dispose();
            if (iconHandle != 0) _ = NativeMethods.DestroyIcon(iconHandle);
        }
    }

    private static void ToggleSettings(SettingsWindow settings)
    {
        if (settings.IsVisible)
            settings.Hide();
        else
            ShowSettings(settings);
    }

    private static void ShowSettings(SettingsWindow settings)
    {
        if (!settings.IsVisible) settings.Show();
        if (settings.WindowState == System.Windows.WindowState.Minimized)
            settings.WindowState = System.Windows.WindowState.Normal;
        settings.Activate();
    }

    private static (Icon Icon, nint Handle) CreateTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var bg = new SolidBrush(Color.FromArgb(245, 16, 22, 36));
            using var ring = new Pen(Color.FromArgb(255, 65, 231, 255), 2.5f);
            using var trail = new Pen(Color.FromArgb(220, 96, 175, 255), 2.5f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            using var dot = new SolidBrush(Color.FromArgb(255, 255, 232, 160));
            g.FillEllipse(bg, 2, 2, 28, 28);
            g.DrawArc(ring, 5, 5, 22, 22, 200, 210);
            g.DrawBezier(trail, 8, 21, 13, 19, 17, 15, 22, 10);
            g.FillEllipse(dot, 20, 8, 5, 5);
        }
        nint handle = bmp.GetHicon();
        var icon = Icon.FromHandle(handle);
        return (icon, handle);
    }

    public void Dispose()
    {
        if (_disposing) return;
        _disposing = true;
        _dispatcher?.BeginInvokeShutdown(DispatcherPriority.Send);
        bool exited = !_thread.IsAlive || _thread.Join(500);
        if (exited) _ready.Dispose();
    }
}
