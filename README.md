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

#### 4. 三套预设、参数持久化与程序化音效
- **`Ice Rink`（冰场滑行）**：较低阻尼，丝滑冰面漂移。
- **`Pinball`（桌面弹珠台）**：重力弹珠 + 自动开启窗口边缘碰撞（连续撞击不同窗口会显示极简 `x2`、`x3` 连击提示，可在托盘或面板关闭）。
- **`Zero-G`（零重力轨道）**：极低阻尼、高弹性，适合搭配微型黑洞甩轨道。
- 当前预设、各模式独立物理滑块参数、静音、窗口弹珠台、白洞极性与互动反馈开关会自动原子保存至 `%APPDATA%\CursorDrift\settings.json`，损坏或缺失时自动回退默认配置；设置面板与托盘菜单均提供 **「恢复默认参数」**。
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

> 提示：透明覆盖层始终点击穿透，鼠标点击与滚轮仍作用于光标所在位置。需要精细操作时，请先按 `Ctrl + Alt + 0` 暂停。

### 技术与安全说明

- 使用 Raw Input 读取鼠标相对位移；鼠标钩子仅拦截移动，键盘钩子仅识别 `F12`（不记录任何按键内容）。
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

#### 4. Presets, Persistent Settings & Procedural Audio
- **`Ice Rink`**: Lower drag for smooth gliding across monitors.
- **`Pinball`**: Gravity Bounce with Window Pinball enabled (bouncing across distinct windows shows a minimal `x2` / `x3` combo badge, toggleable in tray/panel).
- **`Zero-G`**: Minimal drag and high elasticity, tuned for gravity well orbits.
- Your active preset, per-mode slider values, mute state, Window Pinball, well polarity, and HUD feedback toggle are saved atomically to `%APPDATA%\CursorDrift\settings.json` (with safe fallback on missing/corrupt files), and you can reset anytime via **Reset Defaults**.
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

> The transparent overlay is always click-through. Pause with `Ctrl + Alt + 0` whenever you need precision clicking.

### Safety & Architecture

- Raw Input reads relative mouse counts; the mouse hook suppresses movement only, and the keyboard hook observes `F12` only (never logs keystrokes).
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
