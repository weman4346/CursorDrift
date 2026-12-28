# CursorDrift

[简体中文](#简体中文) · [English](#english)

[![CI](https://github.com/zqs534/CursorDrift/actions/workflows/ci.yml/badge.svg)](https://github.com/zqs534/CursorDrift/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

给 Windows 光标加一点真实物理惯性：快速甩出鼠标，它会滑行、撞墙或撞窗弹开、被微型黑洞牵引出轨道。  
Add tactile physics to your Windows cursor — fling it across monitors, bounce off desktop windows, and orbit miniature gravity wells.

[下载 Windows x64 单文件版](https://github.com/zqs534/CursorDrift/releases/latest/download/CursorDrift-win-x64.exe) · [Release Notes & SHA256](https://github.com/zqs534/CursorDrift/releases/latest) · [12s Demo MP4](https://github.com/zqs534/CursorDrift/releases/download/v0.2.0/CursorDrift-preview.mp4)

> **紧急退出 / Emergency Exit：按 `F12`（备用键 `Ctrl + Alt + Esc`）。**  
> Press **F12** (or **Ctrl + Alt + Esc**) anytime to stop physics, unhook input immediately, and exit.

![CursorDrift 物理模式模拟演示：冰面漂移、橡皮筋牵引与重力弹珠](docs/preview.gif)

<!-- v0.3.0 Demo Slot: 将录制好的 v0.3.0 演示动图/视频替换或取消注释后展示于首屏 -->
<!--
![CursorDrift v0.3.0 Demo: Window Pinball, Gravity Wells & Presets](docs/demo-v0.3.0.gif)
-->

演示使用模拟输入驱动真实物理引擎；实际运行时透明特效直接叠加在 Windows 桌面上。

---

## 简体中文

### v0.3.0 新特性

- **窗口弹珠台（Window Pinball）**：通过独立的低频后台线程（约 16.7 Hz，不阻塞钩子线程）调用 Win32 `EnumWindows` 与 `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)`，采集可见、未最小化的非穿透顶层窗口边框（自动排除自身覆盖层/设置窗口、任务栏与隐藏窗口）。光标从窗口外部撞击边缘时会弹性反弹并触发火花与短促高光边线；若光标起始就位于窗口内部，则允许自由穿透防卡死。
- **微型黑洞（Gravity Well）**：按 `Ctrl + Alt + G` 在当前位置放置或移除引力中心（最多 3 颗；在已有黑洞附近再次按下会移除该颗，已有 3 颗时再次按下会一键清空）。采用平滑截断的 Plummer 平方反比引力与加速度上限，避免 r → 0 数值爆炸，可甩出绕行轨道；WPF 覆盖层同步绘制克制的极简吸积光环动画。
- **预设手感 + 系统托盘设置面板**：新增系统托盘图标与轻量深色设置面板（左键点击托盘打开，右键快速切换）。内置 3 套一键预设，切换时参数会平滑插值过渡：
  - `Ice Rink`（冰场滑行）：较低摩擦、丝滑冰面漂移
  - `Pinball`（桌面弹珠台）：重力弹珠 + 自动开启窗口边缘碰撞
  - `Zero-G`（零重力轨道）：极低阻尼、高弹性，适合搭配微型黑洞甩轨道
- **程序化撞击音效（零外部音频文件）**：使用纯 44.1 kHz 16-bit PCM 波形合成撞墙/撞窗闷响，音量与音高随法向撞击速度映射，撞窗声略更清脆；支持在托盘菜单或设置面板随时静音，无音频设备时静默降级。

### 快速上手

在 Windows 10 / 11 x64 上下载并运行 `CursorDrift-win-x64.exe`（无需另装 .NET），启动后即可使用：

- **系统托盘**：任务栏右下角出现 CursorDrift 图标。**左键点击**打开深色设置面板（预设、物理参数滑块、窗口弹珠台、黑洞状态与静音开关）；**右键菜单**支持快速切换与退出。
- **全局快捷键**：无需打开面板，在任意窗口下都可随时切换模式、开启弹珠台、放置黑洞或紧急退出。

### 快捷键一览

| 快捷键 | 效果 |
| --- | --- |
| **F12** 或 **Ctrl + Alt + Esc** | 停止物理模拟，卸载输入钩子并退出 |
| `Ctrl + Alt + 0` | 暂停或恢复。暂停后可正常操作鼠标，恢复时从当前位置起步 |
| `Ctrl + Alt + 1` | **冰面漂移**（Ice Drift） |
| `Ctrl + Alt + 2` | **橡皮筋牵引**（Spring Cursor） |
| `Ctrl + Alt + 3` | **重力弹珠**（Gravity Bounce） |
| `Ctrl + Alt + W` | 开启或关闭**窗口弹珠台**（Window Pinball） |
| `Ctrl + Alt + G` | 放置 / 移除**微型黑洞**（最多 3 颗，满 3 颗再按清空） |

> 提示：透明覆盖层始终点击穿透，鼠标点击与滚轮仍作用于当前光标位置。需要精细操作时，请先按 `Ctrl + Alt + 0` 暂停。  
> 若 `Ctrl + Alt + W`（常见于微信）或 `Ctrl + Alt + G` 已被其他软件占用，程序会自动回退到 `Ctrl + Alt + P` / `Ctrl + Alt + B`；若均被占用，则优雅降级为仅通过托盘菜单与设置面板切换，不影响正常启动。

### 安全与输入架构

- 使用 Raw Input 读取鼠标相对位移，鼠标钩子仅拦截移动，键盘钩子仅识别 `F12`（不记录任何按键内容）。
- 若全局快捷键冲突、输入/物理线程卡顿超过 750 ms 或 Raw Input 流中断，程序会自动卸载钩子并安全退出。
- 物理引擎以 120 Hz 固定步长运行，独立 WPF 渲染线程目标 60 Hz，支持多显示器错位拼接与 PerMonitorV2 DPI。
- 窗口枚举与音频合成播放分别运行在独立后台线程中，严禁阻塞 Hook 与物理线程。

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

独立桌面窗口集成测试（验证点击穿透、跨屏裁剪与帧率）：

```powershell
dotnet run --project tests/CursorDrift.Tests -c Release --no-build -- --window-test
```

---

## English

### What's New in v0.3.0

- **Window Pinball**: A throttled background thread (~16.7 Hz, never blocking the hook thread) polls visible, unminimized, non-click-through top-level windows using Win32 `EnumWindows` and `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)`, filtering out CursorDrift's own windows, taskbars, and cloaked/hidden windows. The cursor bounces off external window edges with sparks and a crisp edge highlight, while cursors starting inside a window pass through freely to avoid getting trapped.
- **Gravity Wells**: Press `Ctrl + Alt + G` to place or remove miniature gravity wells (up to 3; toggling near an existing well removes it, and toggling with 3 active clears all). Uses softened inverse-square gravity with outer smoothstep taper and strict acceleration clamping so r → 0 never explodes, allowing orbital slingshots rendered with a minimal accretion ring on the WPF overlay.
- **Feel Presets & System Tray UI**: Added a lightweight system tray icon and dark quick-settings panel (left-click the tray icon to open, right-click for quick toggles). Switch smoothly between three presets with interpolated physics parameters:
  - `Ice Rink`: Low drag, smooth ice drifting
  - `Pinball`: Gravity bounce with Window Pinball enabled
  - `Zero-G`: Minimal drag and high elasticity for orbital play
- **Procedural PCM Impact Audio**: Zero external audio files — 44.1 kHz 16-bit mono PCM waveforms synthesize dull wall/window thumps whose volume and pitch scale with normal impact velocity, complete with a mute toggle and graceful fallback when no audio device is present.

### Quick Start

Download and run `CursorDrift-win-x64.exe` on Windows 10/11 x64 (self-contained, no .NET runtime required):

- **System Tray & Settings**: **Left-click** the tray icon to open the dark quick-settings panel (presets, live sliders, Window Pinball, Gravity Well counter, and Mute toggle), or **right-click** for quick toggles and exit.
- **Global Shortcuts**: Switch modes, toggle Window Pinball, drop Gravity Wells, or trigger emergency exit anytime from any window.

### Global Shortcuts

| Shortcut | Action |
| --- | --- |
| **F12** or **Ctrl + Alt + Esc** | Stop simulation, unhook input immediately, and exit |
| `Ctrl + Alt + 0` | Pause / Resume physics (resumes from current cursor position) |
| `Ctrl + Alt + 1` | **Ice Drift** mode |
| `Ctrl + Alt + 2` | **Spring Cursor** mode |
| `Ctrl + Alt + 3` | **Gravity Bounce** mode |
| `Ctrl + Alt + W` | Toggle **Window Pinball** obstacle collisions |
| `Ctrl + Alt + G` | Place / remove **Gravity Well** (max 3; 4th press clears all) |

> If `Ctrl + Alt + W` (e.g. WeChat) or `Ctrl + Alt + G` is already occupied by another app, CursorDrift automatically falls back to `Ctrl + Alt + P` / `Ctrl + Alt + B`, or gracefully degrades to the System Tray / Settings Panel without failing to start.

### Build & Test

Requires Windows 10/11 x64 and [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0):

```powershell
dotnet build CursorDrift.sln -c Release
dotnet test CursorDrift.sln -c Release --no-build
dotnet publish src/CursorDrift/CursorDrift.csproj -c Release -p:PublishProfile=win-x64 -o artifacts/publish/win-x64
```

## License

CursorDrift is released under the [MIT License](LICENSE).
