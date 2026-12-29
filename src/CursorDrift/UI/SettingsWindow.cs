using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using CursorDrift.Core;
using CursorDrift.Physics;

namespace CursorDrift.UI;

// Minimal dark-themed quick settings panel built in pure WPF code-behind.
// Closing hides the window instead of exiting so global shortcuts stay active.
internal sealed class SettingsWindow : Window
{
    private readonly InputManager _input;
    private readonly Dictionary<PresetKind, Button> _presetButtons = new();
    private readonly Slider _frictionSlider;
    private readonly Slider _elasticitySlider;
    private readonly Slider _stiffnessSlider;
    private readonly TextBlock _frictionValue;
    private readonly TextBlock _elasticityValue;
    private readonly TextBlock _stiffnessValue;
    private readonly CheckBox _orbitalsCheck;
    private readonly CheckBox _pinballCheck;
    private readonly CheckBox _glassCrackCheck;
    private readonly CheckBox _typePulseCheck;
    private readonly CheckBox _muteCheck;
    private readonly CheckBox _pauseCheck;
    private readonly CheckBox _hudCheck;
    private readonly CheckBox _whiteHoleCheck;
    private readonly CheckBox _sandboxCheck;
    private readonly TextBlock _sandboxHint;
    private readonly Button _mark, _undo, _clear;
    private readonly Dictionary<SandboxTool, Button> _tools = new();
    private readonly TextBlock _portalStatus;
    private readonly Button _portalActionBtn;
    private readonly TextBlock _wellStatus;
    private readonly DispatcherTimer _syncTimer;
    private PhysicsSettings _lastSyncedTarget;
    private bool _syncing;
    private bool _allowClose;

    internal SettingsWindow(InputManager input)
    {
        _input = input;

        var bg = BrushOf(0x111520);
        var card = BrushOf(0x192030);
        var border = BrushOf(0x2d374e);
        var fg = BrushOf(0xe8eefc);
        var muted = BrushOf(0x94a3bf);
        var accent = BrushOf(0x41e7ff);
        var dangerBg = BrushOf(0x3a1d24);
        var dangerFg = BrushOf(0xff8e9e);

        Title = "CursorDrift v0.6.0";
        Width = 384;
        Height = 690;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = bg;
        Foreground = fg;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");

        var root = new StackPanel { Margin = new Thickness(18) };

        // Header
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var titleStack = new StackPanel();
        titleStack.Children.Add(new TextBlock
        {
            Text = "CursorDrift",
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = fg
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = "v0.6.0 · 物理光标控制",
            FontSize = 11.5,
            Foreground = muted,
            Margin = new Thickness(0, 2, 0, 0)
        });
        DockPanel.SetDock(titleStack, Dock.Left);
        header.Children.Add(titleStack);

        var brakePill = new Border
        {
            Background = dangerBg,
            BorderBrush = BrushOf(0x6e2b38),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 4, 9, 4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = "F12 / Ctrl+Alt+Esc 退出",
                FontSize = 10.5,
                Foreground = dangerFg,
                FontWeight = FontWeights.SemiBold
            }
        };
        DockPanel.SetDock(brakePill, Dock.Right);
        header.Children.Add(brakePill);
        root.Children.Add(header);

        // Presets card
        var presetPanel = new StackPanel();
        presetPanel.Children.Add(SectionLabel("手感预设 Presets", muted));
        var presetGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var preset in PhysicsPreset.All)
        {
            var p = preset;
            var btn = new Button
            {
                Margin = new Thickness(preset.Kind == PresetKind.IceRink ? 0 : 4, 0, preset.Kind == PresetKind.ZeroG ? 0 : 4, 0),
                Padding = new Thickness(6, 8, 6, 8),
                Background = BrushOf(0x212a3e),
                Foreground = fg,
                BorderBrush = border,
                BorderThickness = new Thickness(1.2),
                Cursor = System.Windows.Input.Cursors.Hand,
                Content = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = preset.Name, FontWeight = FontWeights.SemiBold, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center },
                        new TextBlock { Text = preset.LabelZh, FontSize = 10, Foreground = muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) }
                    }
                }
            };
            btn.Click += (_, _) =>
            {
                _input.PostApplyPreset(p.Kind);
                _lastSyncedTarget = p.Settings;
                ApplySliders(p.Settings);
                HighlightPreset(p.Kind);
            };
            _presetButtons[p.Kind] = btn;
            presetGrid.Children.Add(btn);
        }
        presetPanel.Children.Add(presetGrid);
        root.Children.Add(Card(presetPanel, card, border));

        // Parameters card
        var paramPanel = new StackPanel();
        var paramHeader = new DockPanel();
        var paramTitle = SectionLabel("物理参数 Physics", muted);
        DockPanel.SetDock(paramTitle, Dock.Left);
        paramHeader.Children.Add(paramTitle);
        var resetBtn = new Button
        {
            Content = "恢复默认参数",
            FontSize = 10.5,
            Padding = new Thickness(8, 2, 8, 2),
            Background = BrushOf(0x212a3e),
            Foreground = muted,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        resetBtn.Click += (_, _) =>
        {
            _input.PostResetDefaults();
            _lastSyncedTarget = PhysicsSettings.Default;
            ApplySliders(PhysicsSettings.Default);
            HighlightPreset(null);
        };
        DockPanel.SetDock(resetBtn, Dock.Right);
        paramHeader.Children.Add(resetBtn);
        paramPanel.Children.Add(paramHeader);
        (_frictionSlider, _frictionValue) = AddSlider(paramPanel, "摩擦 Friction (1/s)", 0, 10, 0.05, muted, fg, accent);
        (_elasticitySlider, _elasticityValue) = AddSlider(paramPanel, "弹性 Elasticity", 0, 1, 0.01, muted, fg, accent);
        (_stiffnessSlider, _stiffnessValue) = AddSlider(paramPanel, "弹簧刚度 Stiffness", 40, 1200, 5, muted, fg, accent);
        root.Children.Add(Card(paramPanel, card, border));

        // Toggles card
        var togglePanel = new StackPanel();
        togglePanel.Children.Add(SectionLabel("开关 Options", muted));
        _orbitalsCheck = MakeCheck("卫星伴飞 Orbitals", fg);
        _orbitalsCheck.Click += (_, _) => { if (!_syncing) _input.PostToggleOrbitals(); };
        togglePanel.Children.Add(_orbitalsCheck);
        _pinballCheck = MakeCheck("窗口弹珠台 Window Pinball (Ctrl+Alt+W)", fg);
        _glassCrackCheck = MakeCheck("超速撞击玻璃裂纹 Glass Crack", fg);
        _typePulseCheck = MakeCheck("码字节奏推力 Type Pulse (不记录按键内容)", fg);
        _hudCheck = MakeCheck("极简互动反馈 Combo / ORBIT", fg);
        _muteCheck = MakeCheck("静音 Mute Sound", fg);
        _pauseCheck = MakeCheck("暂停物理 Pause Physics (Ctrl+Alt+0)", fg);

        _pinballCheck.Click += (_, _) => { if (!_syncing) _input.PostToggleWindowPinball(); };
        _glassCrackCheck.Click += (_, _) => { if (!_syncing) _input.PostToggleGlassCrack(); };
        _typePulseCheck.Click += (_, _) => { if (!_syncing) _input.PostToggleTypePulse(); };
        _hudCheck.Click += (_, _) => { if (!_syncing) _input.PostToggleHudFeedback(); };
        _muteCheck.Click += (_, _) => { if (!_syncing) _input.ToggleMute(); };
        _pauseCheck.Click += (_, _) => { if (!_syncing) _input.PostTogglePause(); };

        togglePanel.Children.Add(_pinballCheck);
        togglePanel.Children.Add(_glassCrackCheck);
        togglePanel.Children.Add(_typePulseCheck);
        togglePanel.Children.Add(_hudCheck);
        togglePanel.Children.Add(_muteCheck);
        togglePanel.Children.Add(_pauseCheck);
        root.Children.Add(Card(togglePanel, card, border));

        var sandbox = new StackPanel();
        _sandboxCheck = MakeCheck("桌面沙盒 Sandbox", fg);
        _sandboxCheck.Click += (_, _) => { if (!_syncing) _input.PostToggleSandbox(); };
        sandbox.Children.Add(_sandboxCheck);
        var tools = new UniformGrid { Columns = 3, Margin = new Thickness(0, 6, 0, 2) };
        Button ActionButton(string title, Action click, bool danger = false)
        {
            var button = new Button
            {
                Background = BrushOf(0x212a3e), Foreground = fg, BorderBrush = border,
                Margin = new Thickness(2), Padding = new Thickness(2, 5, 2, 5), FontSize = 11.5,
                Content = title, Cursor = System.Windows.Input.Cursors.Hand
            };
            var textColor = danger ? dangerFg : fg;
            button.Foreground = textColor;
            button.IsEnabledChanged += (_, _) =>
            {
                button.Foreground = button.IsEnabled ? textColor : BrushOf(0x454e60);
                button.Opacity = button.IsEnabled ? 1 : 0.58;
            };
            button.Click += (_, _) => click();
            return button;
        }
        foreach (var tool in Enum.GetValues<SandboxTool>())
        {
            var button = ActionButton(SandboxBoard.Names[(int)tool], () => _input.PostSandboxTool(tool));
            _tools.Add(tool, button);
            tools.Children.Add(button);
        }
        _undo = ActionButton("撤销", _input.PostUndo);
        _clear = ActionButton("清空", _input.PostClearSandbox, danger: true);
        tools.Children.Add(_undo);
        tools.Children.Add(_clear);
        sandbox.Children.Add(tools);
        _sandboxHint = new TextBlock { Foreground = muted, FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 4, 2, 5) };
        sandbox.Children.Add(_sandboxHint);
        _mark = ActionButton("2 秒后取点", _input.PostTimedMark);
        sandbox.Children.Add(_mark);
        root.Children.Add(Card(sandbox, card, border));

        // Portals card
        var portalPanel = new DockPanel();
        var portalText = new StackPanel();
        portalText.Children.Add(SectionLabel("屏幕传送门 Portals", muted));
        _portalStatus = new TextBlock
        {
            Text = "当前传送门: 未放置 (0/2)",
            FontSize = 12,
            Foreground = fg,
            Margin = new Thickness(0, 4, 0, 0)
        };
        portalText.Children.Add(_portalStatus);
        DockPanel.SetDock(portalText, Dock.Left);
        portalPanel.Children.Add(portalText);

        _portalActionBtn = new Button
        {
            Content = "放置蓝门",
            Padding = new Thickness(12, 6, 12, 6),
            Background = BrushOf(0x1b3446),
            Foreground = fg,
            BorderBrush = accent,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        _portalActionBtn.Click += (_, _) => _input.PostTogglePortal();
        DockPanel.SetDock(_portalActionBtn, Dock.Right);
        portalPanel.Children.Add(_portalActionBtn);
        root.Children.Add(Card(portalPanel, card, border));

        // Gravity wells card
        var wellCard = new StackPanel();
        var wellPanel = new DockPanel();
        var wellText = new StackPanel();
        wellText.Children.Add(SectionLabel("微型黑洞 / 白洞 Gravity Wells", muted));
        _wellStatus = new TextBlock
        {
            Text = "当前力场: 0 / 3 (Ctrl+Alt+G)",
            FontSize = 12,
            Foreground = fg,
            Margin = new Thickness(0, 4, 0, 0)
        };
        wellText.Children.Add(_wellStatus);
        DockPanel.SetDock(wellText, Dock.Left);
        wellPanel.Children.Add(wellText);

        var clearBtn = new Button
        {
            Content = "清除全部",
            Padding = new Thickness(12, 6, 12, 6),
            Background = BrushOf(0x28213e),
            Foreground = fg,
            BorderBrush = BrushOf(0x5a4590),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        clearBtn.Click += (_, _) => _input.PostClearGravityWells();
        DockPanel.SetDock(clearBtn, Dock.Right);
        wellPanel.Children.Add(clearBtn);
        wellCard.Children.Add(wellPanel);

        _whiteHoleCheck = MakeCheck("白洞斥力模式 White Hole (按住 Shift 放置反向)", fg);
        _whiteHoleCheck.Click += (_, _) => { if (!_syncing) _input.PostToggleWellPolarity(); };
        wellCard.Children.Add(_whiteHoleCheck);
        root.Children.Add(Card(wellCard, card, border));

        Content = new ScrollViewer
        {
            Content = root,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        _frictionSlider.ValueChanged += OnSliderChanged;
        _elasticitySlider.ValueChanged += OnSliderChanged;
        _stiffnessSlider.ValueChanged += OnSliderChanged;

        _syncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _syncTimer.Tick += (_, _) => SyncFromState();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                SyncFromState(includeSliders: true);
                _syncTimer.Start();
            }
            else
            {
                _syncTimer.Stop();
            }
        };

        Closing += (_, e) =>
        {
            if (_allowClose) return;
            e.Cancel = true;
            Hide();
        };
    }

    internal void AllowClose() => _allowClose = true;

    private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderLabels();
        if (_syncing) return;
        HighlightPreset(null);
        var updated = new PhysicsSettings(
            (float)_frictionSlider.Value,
            (float)_elasticitySlider.Value,
            (float)_stiffnessSlider.Value);
        _lastSyncedTarget = updated;
        _input.PostSetSettings(updated);
    }

    private void SyncFromState(bool includeSliders = false)
    {
        var snap = _input.Snapshot();
        bool dragging = _frictionSlider.IsMouseCaptureWithin ||
            _elasticitySlider.IsMouseCaptureWithin ||
            _stiffnessSlider.IsMouseCaptureWithin;
        bool targetChanged = !_lastSyncedTarget.NearlyEquals(snap.TargetSettings);
        _syncing = true;
        try
        {
            HighlightPreset(snap.ActivePreset);
            var board = snap.Board;
            _sandboxCheck.IsChecked = board.Enabled;
            _sandboxCheck.Content = $"桌面沙盒 Sandbox   {board.Pieces.Length} / {SandboxBoard.Limit}";
            foreach (var (tool, button) in _tools)
                button.BorderBrush = tool == board.Tool ? _mark.Foreground : _clear.BorderBrush;
            _undo.Content = board.Start.HasValue ? "取消起点" : "撤销";
            _undo.IsEnabled = board.Start.HasValue || board.Pieces.Length > 0;
            _clear.IsEnabled = _undo.IsEnabled;
            _mark.IsEnabled = board.Pieces.Length < SandboxBoard.Limit;
            _mark.Content = snap.MarkPending ? "正在等待取点 · 点击取消" :
                $"2 秒后取{(board.Start.HasValue ? "终点" : "起点")} · 点击后移到桌面";
            var tip = board.Tool switch
            {
                SandboxTool.Spinner or SandboxTool.Bumper => "先定圆心，再定半径（18–240 像素）",
                SandboxTool.Boost => "取两个对角，沿起点到终点加速",
                SandboxTool.Platform => "取左右两端，只拦截从上方落下的光标",
                _ => "取矩形两个对角，横向或纵向可画细挡板"
            };
            _sandboxHint.Text = !_mark.IsEnabled ? "已达上限，撤销或移除机关后可继续放置。" :
                $"{tip}。建议先暂停。\n{snap.PlaceKey ?? "下方按钮"} 取点 · {snap.RemoveKey ?? "撤销按钮"} 取消或移除";
            _orbitalsCheck.Content = $"卫星伴飞 Orbitals ({snap.OrbitalsHotkey ?? "托盘/面板"})";
            _orbitalsCheck.IsChecked = snap.OrbitalsEnabled;
            _pinballCheck.Content = snap.WindowPinballHotkey is { } pinballKey
                ? $"窗口弹珠台 Window Pinball ({pinballKey})"
                : "窗口弹珠台 Window Pinball (托盘/面板)";
            _pinballCheck.IsChecked = snap.WindowPinball;
            _glassCrackCheck.IsChecked = snap.GlassCrackEnabled;
            _typePulseCheck.IsChecked = snap.TypePulseEnabled;
            _hudCheck.IsChecked = snap.HudFeedbackEnabled;
            _muteCheck.IsChecked = snap.AudioMuted;
            _pauseCheck.IsChecked = !snap.Active;
            string portalState = snap.PortalCount switch
            {
                0 => "未放置 (0/2)",
                1 => "已放蓝门 (1/2)",
                _ => "已连接 (2/2)"
            };
            _portalStatus.Text = $"当前传送门: {portalState} ({snap.PortalHotkey ?? "托盘/面板"})";
            _portalActionBtn.Content = snap.PortalCount switch
            {
                0 => "放置蓝门",
                1 => "放置橙门",
                _ => "清除传送门"
            };
            _whiteHoleCheck.IsChecked = snap.WellPolarity == WellPolarity.WhiteHole;
            _whiteHoleCheck.Content = snap.GravityWellAltHotkey is { } altKey
                ? $"白洞斥力模式 White Hole ({altKey} 反向)"
                : "白洞斥力模式 White Hole (Shift+热键反向)";
            _wellStatus.Text = $"当前力场: {snap.WellCount} / {GravityWellField.MaxWells} ({snap.GravityWellHotkey ?? "托盘/面板"})";
            if (includeSliders || (targetChanged && !dragging))
            {
                ApplySliders(snap.TargetSettings);
                _lastSyncedTarget = snap.TargetSettings;
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ApplySliders(PhysicsSettings settings)
    {
        bool prev = _syncing;
        _syncing = true;
        try
        {
            _frictionSlider.Value = settings.Friction;
            _elasticitySlider.Value = settings.Elasticity;
            _stiffnessSlider.Value = settings.Stiffness;
            UpdateSliderLabels();
        }
        finally
        {
            _syncing = prev;
        }
    }

    private void UpdateSliderLabels()
    {
        _frictionValue.Text = _frictionSlider.Value.ToString("F2", CultureInfo.InvariantCulture);
        _elasticityValue.Text = _elasticitySlider.Value.ToString("F2", CultureInfo.InvariantCulture);
        _stiffnessValue.Text = _stiffnessSlider.Value.ToString("F0", CultureInfo.InvariantCulture);
    }

    private void HighlightPreset(PresetKind? active)
    {
        foreach (var (kind, button) in _presetButtons)
        {
            bool selected = active == kind;
            button.BorderBrush = BrushOf(selected ? 0x41e7ff : 0x2d374e);
            button.Background = BrushOf(selected ? 0x1b3446 : 0x212a3e);
        }
    }

    private static Border Card(UIElement child, SolidColorBrush bg, SolidColorBrush border) => new()
    {
        Background = bg,
        BorderBrush = border,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(12),
        Margin = new Thickness(0, 0, 0, 10),
        Child = child
    };

    private static TextBlock SectionLabel(string text, SolidColorBrush color) => new()
    {
        Text = text,
        FontSize = 11.5,
        FontWeight = FontWeights.SemiBold,
        Foreground = color
    };

    private static CheckBox MakeCheck(string text, SolidColorBrush fg) => new()
    {
        Content = text,
        Foreground = fg,
        FontSize = 12,
        Margin = new Thickness(0, 7, 0, 0)
    };

    private static (Slider, TextBlock) AddSlider(
        StackPanel parent,
        string label,
        double min,
        double max,
        double step,
        SolidColorBrush muted,
        SolidColorBrush fg,
        SolidColorBrush accent)
    {
        var row = new DockPanel { Margin = new Thickness(0, 9, 0, 2) };
        var title = new TextBlock { Text = label, FontSize = 11.5, Foreground = fg };
        var value = new TextBlock
        {
            FontSize = 11.5,
            Foreground = accent,
            FontFamily = new FontFamily("Consolas"),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        DockPanel.SetDock(title, Dock.Left);
        DockPanel.SetDock(value, Dock.Right);
        row.Children.Add(title);
        row.Children.Add(value);
        parent.Children.Add(row);

        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            SmallChange = step,
            LargeChange = step * 5,
            TickFrequency = step,
            IsSnapToTickEnabled = false,
            Margin = new Thickness(0, 0, 0, 2)
        };
        parent.Children.Add(slider);
        return (slider, value);
    }

    private static SolidColorBrush BrushOf(int rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }
}
