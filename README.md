# CursorDrift

[简体中文](#简体中文) · [English](#english)

[![CI](https://github.com/zqs534/CursorDrift/actions/workflows/ci.yml/badge.svg)](https://github.com/zqs534/CursorDrift/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/zqs534/CursorDrift)](https://github.com/zqs534/CursorDrift/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

给 Windows 光标加一点真实物理惯性：快速甩出鼠标，它会滑行、撞墙或撞窗弹开、被微型黑洞牵引出轨道。  
Add tactile physics to your Windows cursor — fling it across monitors, bounce off desktop windows, and orbit miniature gravity wells.

[下载 Windows x64 单文件版](https://github.com/zqs534/CursorDrift/releases/latest/download/CursorDrift-win-x64.exe) · [Release Notes & SHA256](https://github.com/zqs534/CursorDrift/releases/latest) · [12s Demo MP4](https://github.com/zqs534/CursorDrift/releases/download/v0.2.0/CursorDrift-preview.mp4)

> **紧急退出 / Emergency Exit：按 `F12`（备用键 `Ctrl + Alt + Esc`）。**  
> Press **F12** (or **Ctrl + Alt + Esc**) anytime to stop physics, unhook input immediately, and exit.

![CursorDrift 物理模式模拟演示：冰面漂移、橡皮筋牵引与重力弹珠](docs/preview.gif)

<!-- v0.3 Demo Slot: 录制好新演示动图/视频后取消注释或替换上方图片 -->
<!--
![CursorDrift v0.3 Demo: Window Pinball, Gravity Wells & Presets](docs/demo-v0.3.0.gif)
-->

演示使用模拟输入驱动真实物理引擎；实际运行时透明特效直接叠加在 Windows 桌面上。

---

## 简体中文

### 快速上手

1. 在 Windows 10 / 11 x64 上下载并双击 `CursorDrift-win-x64.exe`（自包含单文件版，无需另装 .NET）。
2. 启动后光标立即进入物理模式；**首次运行建议先按一次 `F12` 确认可以随时退出**。
3. 任务栏右下角会出现 **CursorDrift 托盘图标**：
   - **左键点击**：打开深色设置面板（一键预设、实时参数滑块、窗口弹珠台、黑洞计数与静音开关）。
   - **右键点击**：快速切换预设、模式、黑洞、弹珠台与退出，菜单里会实时显示当前实际生效的快捷键。

### 玩法指南

#### 1. 三种物理模式
- **冰面漂移（`Ctrl + Alt + 1`）**：手停了光标仍沿蓝色拖尾惯性滑行，撞到屏幕边缘后反弹并迸出火花。
- **橡皮筋牵引（`Ctrl + Alt + 2`）**：紫色圆点标出真实手部目标，光标像挂在弹簧上一样追逐并产生过冲回弹。
- **重力弹珠（`Ctrl + Alt + 3`）**：光标受重力下坠并落地弹跳；落到底边或窗口顶边后，向上一甩即可重新抛起。

#### 2. 窗口弹珠台（Window Pinball）
- **怎么开启**（推荐用预设，一步到位）：
  - 右键托盘图标 → 点击 **`Pinball (桌面弹珠台)`**（或左键打开设置面板点 **`Pinball`** 按钮），会自动切到重力弹珠并开启窗口边缘碰撞。
  - 也可以在任意模式下单独按 **`Ctrl + Alt + W`** 开关（若被微信等软件占用，程序会自动回退为 **`Ctrl + Alt + P`**，也可直接在托盘/面板里勾选）。
- **怎么玩最好玩**：
  - 在桌面上留 2～3 个**不要最大化**的普通窗口（如记事本、资源管理器、浏览器缩小一点，彼此留出空隙）。
  - 把光标放到窗口**外面的桌面空白处**，用力甩向窗口边框：光标会被窗口外边缘弹开、迸出火花并点亮短促高光边线，同时发出清脆撞窗声；在 `Pinball` 预设下还能落在窗口**顶边**弹跳停住。
  - 如果光标一开始就在某个窗口内部，会自动允许穿透出去防卡死；离开窗口后再撞回来就会正常反弹。

#### 3. 微型黑洞 / 斥力白洞（Gravity Well）
- **怎么放置与清除**：
  - 按 **`Ctrl + Alt + G`**（若被占用会自动回退为 **`Ctrl + Alt + B`**）在当前光标位置生成一颗力场（默认黑洞吸引），最多同时存在 **3 颗**。
  - **切换白洞斥力**：按住 **`Shift`**（`Ctrl + Alt + Shift + G` / `B`）可直接放置反向极性的白洞/黑洞，或在托盘菜单、设置面板勾选 **「白洞斥力模式」**。
  - **移除单颗**：把光标移到已有力场附近（48 像素内）再按一次该键。
  - **一键清空**：场上已有 3 颗时在空白处再按一次即可全部清空，也可以在托盘菜单或设置面板点 **「清除全部」**。
- **甩轨道小技巧**：
  - 先切到 **`Zero-G（零重力轨道）`** 预设（超低阻尼、高弹性），在屏幕中央放一颗黑洞。
  - 把光标移到黑洞旁边约 150～250 像素处，沿**切线方向轻轻一甩**，就能看到光标绕着极简吸积光环滑出弧线轨道；累计绕行约 285° 时会闪出克制的 `ORBIT` 提示环！

#### 4. 屏幕传送门（Portals）
- **放置与清除**：按 **`Ctrl + Alt + T`**（若冲突自动回退为 **`Ctrl + Alt + Y`**，均冲突时也可在托盘菜单或设置面板一键操作）：
  - 第 1 次：在当前光标位置放置**蓝色入口门**；
  - 第 2 次：在当前光标位置放置**橙色出口门**（配对生效）；
  - 第 3 次：清除整对传送门。
- **物理与视听**：采用连续线段穿越检测（高速单帧跨越也不会漏检），保留速度大小并从出口门外侧弹出，自带 **100 ms 冷却保护**与出射速度微幅上限，杜绝两门间无限瞬移死循环；支持多屏虚拟桌面坐标，并触发双色扩散波纹与程序化穿梭电子音效（遵循静音开关）。
- **“无限自由落体”小技巧**：切换到 **`Gravity Bounce`（`Ctrl + Alt + 3`）**，在屏幕**上方**放蓝门、**正下方**放橙门，把光标放到两门之间即可体验经典无限坠落循环；也能与黑洞/白洞、窗口弹珠台叠加组合！

#### 5. 超速撞击玻璃裂纹（Glass Crack）
- 当光标撞击屏幕边缘或窗口边缘的法向速度达到 **`>= 1800 px/s`** 时，会在撞击点程序化生成极简半透明几何折线裂纹（5～8 条主/次分支，尺寸与速度映射）。
- 裂纹在 **1.8～2.5 秒**内从外向内缓慢淡出愈合，同时最多保留 **8 处**（超出淘汰最旧），完全点击穿透且可在设置面板/托盘及 `%APPDATA%\CursorDrift\settings.json`（`GlassCrackEnabled`，默认开启）独立开关。

#### 6. 码字节奏推力（Type Pulse）
- **隐私承诺（最高优先级）**：**严禁且绝不记录、存储、打印或传递任何具体按键/字符内容**！低级键盘钩子仅将普通硬件按键按下识别为“一次无内容的脉冲”，原子递增计数后立即放行（`<1 ms` 非阻塞）。
- 默认关闭（可在设置面板/托盘一键启停，持久化为 `TypePulseEnabled`）：开启后每次击键会在光标处扩散一圈极细低透明度呼吸声波环；光标在物理模式移动时，会随近期击键频率轻微增亮拖尾，并可选施加极其柔和的顺向微扰推力，不影响正常打字与精确点击。

#### 7. 三套预设、参数持久化与程序化音效
- **`Ice Rink`（冰场滑行）**：较低阻尼，丝滑冰面漂移。
- **`Pinball`（桌面弹珠台）**：重力弹珠 + 自动开启窗口边缘碰撞（连续撞击不同窗口会显示极简 `x2`、`x3` 连击提示，可在托盘或面板关闭）。
- **`Zero-G`（零重力轨道）**：极低阻尼、高弹性，适合搭配微型黑洞甩轨道。
- 当前预设、各模式独立物理滑块参数、静音、窗口弹珠台、白洞极性、互动反馈、玻璃裂纹与 `Type Pulse` 开关会自动原子保存至 `%APPDATA%\CursorDrift\settings.json`，损坏、缺失或旧版配置缺字段时自动回退默认值；设置面板与托盘菜单均提供 **「恢复默认参数」**。
- 切换预设时物理参数会平滑过渡；撞墙/撞窗会实时合成 44.1 kHz PCM 闷响（音量与音高随撞击速度变化），无需任何外部音频文件，托盘与面板均提供一键静音开关。

### 快捷键一览

| 快捷键 | 备用 / 自动回退 | 效果 |
| --- | --- | --- |
| **F12** | **Ctrl + Alt + Esc** | 停止物理模拟，卸载输入钩子并退出 |
| `Ctrl + Alt + 0` | — | 暂停或恢复（暂停时正常使用鼠标，恢复时从当前位置起步） |
| `Ctrl + Alt + 1` | — | 冰面漂移（Ice Drift） |
| `Ctrl + Alt + 2` | — | 橡皮筋牵引（Spring Cursor） |
| `Ctrl + Alt + 3` | — | 重力弹珠（Gravity Bounce） |
| `Ctrl + Alt + W` | `Ctrl + Alt + P`（冲突自动回退） | 开关窗口弹珠台（均冲突时仍可在托盘/面板切换） |
| `Ctrl + Alt + G` | `Ctrl + Alt + B`（冲突自动回退） | 放置/移除黑洞或白洞（最多 3 颗，满 3 颗再按清空） |
| `Ctrl + Alt + Shift + G` | `Ctrl + Alt + Shift + B`（冲突自动回退） | 以反向极性放置/移除力场（黑洞 ↔ 白洞） |
| `Ctrl + Alt + T` | `Ctrl + Alt + Y`（冲突自动回退） | 放置蓝色入口门 → 放置橙色出口门 → 清除传送门对 |

> 提示：透明覆盖层始终点击穿透，鼠标点击与滚轮仍作用于光标所在位置。需要精细操作时，请先按 `Ctrl + Alt + 0` 暂停。

### 技术与安全说明

- 使用 Raw Input 读取鼠标相对位移；鼠标钩子仅拦截移动，键盘钩子仅识别 `F12`（启用 `Type Pulse` 时仅递增无内容脉冲计数，**绝不记录、存储或打印任何按键内容**）。
- 若核心快捷键冲突、输入或物理线程卡顿超过 750 ms 或 Raw Input 流中断，程序会自动卸载钩子并安全退出。
- 物理引擎以 120 Hz 固定步长运行，独立 WPF 覆盖层目标 60 Hz，支持多屏错位拼接与 PerMonitorV2 DPI。
- 窗口边界通过独立后台线程（约 16.7 Hz）调用 Win32 `EnumWindows` + `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` 采集，自动排除自身窗口、任务栏与隐藏/穿透窗口；音频播放使用非阻塞 WinMM 独立线程，无音频设备时静默降级。
- 微型黑洞使用平滑截断的 Plummer 平方反比引力与加速度上限，确保 r → 0 数值稳定不爆炸。

### 从源码构建与测试

安装 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) 后在仓库根目录运行：

```powershell
dotnet build CursorDrift.sln -c Release
dotnet test CursorDrift.sln -c Release --no-build
dotnet publish src/CursorDrift/CursorDrift.csproj -c Release -p:PublishProfile=win-x64 -o artifacts/publish/win-x64
```

隐藏覆盖层与 DPI 自检（不安装输入钩子，返回 `0` 表示通过）：

```powershell
$app = Start-Process .\src\CursorDrift\bin\Release\net8.0-windows\CursorDrift.exe -ArgumentList '--check' -Wait -PassThru
$app.ExitCode
```

隔离桌面窗口集成测试（验证点击穿透、跨屏裁剪与帧率）：

```powershell
dotnet run --project tests/CursorDrift.Tests -c Release --no-build -- --window-test
```

---

## English

### Quick Start

1. Download and run `CursorDrift-win-x64.exe` on Windows 10/11 x64 (self-contained single file, no .NET runtime required).
2. Physics start immediately; **try pressing `F12` once on first launch** to confirm instant exit works.
3. Use the **CursorDrift system tray icon**:
   - **Left-click** to open the dark quick-settings panel (presets, live sliders, Window Pinball, Gravity Well counter, and Mute toggle).
   - **Right-click** for quick toggles and exit; the menu always shows the actually bound shortcut keys.

### How to Play

#### 1. Three Physics Modes
- **Ice Drift (`Ctrl + Alt + 1`)**: Flick the mouse and watch the cursor glide along a blue trail, bouncing off screen edges with sparks.
- **Spring Cursor (`Ctrl + Alt + 2`)**: A purple dot tracks your real hand target while the cursor chases it on a damped spring.
- **Gravity Bounce (`Ctrl + Alt + 3`)**: Gravity pulls the cursor down to bounce on screen floors or window tops; flick upward to relaunch.

#### 2. Window Pinball
- **How to enable**:
  - Right-click the tray icon and choose **`Pinball`** (or click **`Pinball`** in the settings panel) to switch to Gravity Bounce with window collisions turned on.
  - Or toggle it on top of any mode with **`Ctrl + Alt + W`** (automatically falls back to **`Ctrl + Alt + P`** if occupied by WeChat or another app; always available in the tray/panel).
- **Best way to play**:
  - Keep 2–3 **non-maximized** windows on screen with gaps between them.
  - Fling the cursor from **outside** a window toward its border: it rebounds with sparks, a brief glowing edge highlight, and a crisp knock sound — and in the `Pinball` preset it can settle on top edges.
  - Cursors starting inside a window pass through freely to prevent getting stuck; once outside, the exterior edge becomes solid again.

#### 3. Gravity Wells (Black Hole & White Hole)
- **How to place & clear**:
  - Press **`Ctrl + Alt + G`** (auto-falls back to **`Ctrl + Alt + B`** if occupied) to drop a well at the cursor (up to **3** active).
  - **Repulsive White Hole**: Hold **`Shift`** (`Ctrl + Alt + Shift + G` / `B`) to drop the opposite polarity, or toggle **White Hole** mode in the tray menu / settings panel.
  - Press the shortcut again within 48 px of an existing well to remove that well, or press it in empty space when 3 wells are active to clear all (or click **Clear All** in the tray/panel).
- **Orbit tip**:
  - Switch to the **`Zero-G`** preset, drop one Black Hole near the center of the screen, move ~150–250 px away, and flick **tangentially** to sling the cursor into a curved orbit; sweeping ~285° triggers a restrained `ORBIT` cue ring.

#### 4. Screen Portals
- **Cycle placement**: Press **`Ctrl + Alt + T`** (auto-falls back to **`Ctrl + Alt + Y`** on conflict; also available via tray/settings):
  1. 1st press drops the **Blue** portal at the cursor;
  2. 2nd press drops the **Orange** portal (pair activates);
  3. 3rd press clears the pair.
- Uses continuous segment-vs-disk collision detection (catches high-speed single-frame jumps), preserves speed magnitude with exit clearance, exit speed capping, and a **100 ms cooldown** to prevent infinite loops across multi-monitor desktops, accompanied by expanding dual ripples and a procedural whoosh synth (respects Mute).
- **Infinite free-fall tip**: Switch to **`Gravity Bounce` (`Ctrl + Alt + 3`)**, drop the Blue portal near the top and the Orange portal directly below it, and let the cursor drop between them for a classic endless falling loop. Works alongside Gravity Wells and Window Pinball!

#### 5. High-Speed Glass Crack
- Normal edge/window impacts at **`>= 1800 px/s`** procedurally spawn a minimalist translucent polyline crack (5–8 primary/secondary branches, scaled by speed).
- Cracks heal smoothly from the outer tips inward over **1.8–2.5 seconds**, capped at **8 concurrent cracks** (oldest evicted). Fully click-through and independently toggleable via UI or `GlassCrackEnabled` in `settings.json` (enabled by default).

#### 6. Type Pulse
- **Privacy guarantee**: **CursorDrift never records, stores, logs, or transmits any pressed key or character content.** When enabled, the low-level keyboard hook only increments a content-free atomic pulse counter on plain hardware key-downs and returns immediately (`<1 ms`).
- Opt-in toggle (`TypePulseEnabled` in `settings.json`, **off by default**): emits a subtle, low-opacity breathing ring at the cursor, gently brightens the trail while moving, and applies a very soft forward cadence nudge without disrupting typing or clicking.

#### 7. Presets, Persistent Settings & Procedural Audio
- **`Ice Rink`**: Lower drag for smooth gliding across monitors.
- **`Pinball`**: Gravity Bounce with Window Pinball enabled (bouncing across distinct windows shows a minimal `x2` / `x3` combo badge, toggleable in tray/panel).
- **`Zero-G`**: Minimal drag and high elasticity, tuned for gravity well orbits.
- Your active preset, per-mode slider values, mute state, Window Pinball, well polarity, HUD feedback, Glass Crack, and Type Pulse toggles are saved atomically to `%APPDATA%\CursorDrift\settings.json` (with safe defaults on missing/corrupt files or older v0.4 configs), and you can reset anytime via **Reset Defaults**.
- Parameters interpolate smoothly when switching presets. Impact thumps are synthesized in real time as 44.1 kHz 16-bit mono PCM (no external audio files), scaling pitch and volume with normal impact speed, with a one-click Mute toggle.

### Global Shortcuts

| Shortcut | Backup / Auto-Fallback | Action |
| --- | --- | --- |
| **F12** | **Ctrl + Alt + Esc** | Stop simulation, unhook input immediately, and exit |
| `Ctrl + Alt + 0` | — | Pause / Resume (normal mouse control while paused) |
| `Ctrl + Alt + 1` | — | **Ice Drift** mode |
| `Ctrl + Alt + 2` | — | **Spring Cursor** mode |
| `Ctrl + Alt + 3` | — | **Gravity Bounce** mode |
| `Ctrl + Alt + W` | `Ctrl + Alt + P` (on conflict) | Toggle **Window Pinball** (always available in tray/panel) |
| `Ctrl + Alt + G` | `Ctrl + Alt + B` (on conflict) | Place / remove **Gravity Well** (max 3; 4th press clears all) |
| `Ctrl + Alt + Shift + G` | `Ctrl + Alt + Shift + B` (on conflict) | Place / remove **opposite polarity** well (Black Hole ↔ White Hole) |
| `Ctrl + Alt + T` | `Ctrl + Alt + Y` (on conflict) | Place Blue portal → place Orange portal → clear portal pair |

> The transparent overlay is always click-through. Pause with `Ctrl + Alt + 0` whenever you need precision clicking.

### Safety & Architecture

- Raw Input reads relative mouse counts; the mouse hook suppresses movement only, and the keyboard hook observes `F12` only (when **Type Pulse** is enabled, it only increments a content-free atomic pulse counter and **never logs or stores any keystrokes**).
- Core hotkey conflicts, thread stalls (>750 ms), or dropped Raw Input streams automatically unhook and exit safely.
- 120 Hz fixed-step physics and a separate 60 Hz target WPF overlay with multi-monitor seam handling and PerMonitorV2 DPI.
- A throttled background thread (~16.7 Hz) polls top-level windows via `EnumWindows` and `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)`, filtering out CursorDrift itself, taskbars, and cloaked/transparent windows.
- Procedural WinMM audio runs asynchronously and degrades silently if no audio device exists; gravity wells use softened inverse-square attraction with outer smoothstep taper and clamping so r → 0 stays numerically stable.

### Build & Test

Requires Windows 10/11 x64 and [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0):

```powershell
dotnet build CursorDrift.sln -c Release
dotnet test CursorDrift.sln -c Release --no-build
dotnet publish src/CursorDrift/CursorDrift.csproj -c Release -p:PublishProfile=win-x64 -o artifacts/publish/win-x64
```

## License

CursorDrift is released under the [MIT License](LICENSE).
