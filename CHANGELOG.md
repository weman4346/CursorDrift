# 更新日志 / Changelog

按 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/) 整理面向用户的变更。
This log follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased] / 未发布

## [v0.6.0] - 2026-12-29

### 新增 / Added

![卫星伴飞与桌面沙盒 / Orbitals and Desktop Sandbox](https://raw.githubusercontent.com/zqs534/CursorDrift/v0.6.0/docs/playground.gif)

- **卫星伴飞**。按 `Ctrl+Alt+O` 开启三颗卫星。它们会撞墙反弹，受黑洞和白洞影响，穿过传送门时依次跟上。默认关闭。

  **Orbitals**. Press `Ctrl+Alt+O` to launch three satellites. They bounce off walls, respond to gravity wells and follow you through portals one at a time. Off by default.

- **桌面沙盒**。用普通挡板、超弹挡板、单向平台、弹射圆盘、减速区、加速带和旋转挡板搭建关卡。最多放置 24 个机关。支持预览、撤销和清空，关闭沙盒后仍保留布局。

  **Desktop Sandbox**. Build with walls, spring walls, one-way platforms, bumpers, slow zones, boost strips and rotating paddles. Preview, undo or clear up to 24 pieces. Turning the sandbox off keeps your layout.

### 试一试 / Try it

按 `Ctrl+Alt+0` 暂停，从托盘选一个机关。按两次 `Ctrl+Alt+D` 定位，用 `Ctrl+Alt+Shift+D` 取消或移除，再按 `Ctrl+Alt+0` 恢复。快捷键冲突时，设置面板会显示备用键，也可以定时取点。

Pause with `Ctrl+Alt+0`, choose a tool in the tray and press `Ctrl+Alt+D` at each end. Use `Ctrl+Alt+Shift+D` to cancel or remove a piece. Press `Ctrl+Alt+0` to resume. Check settings for fallback keys or use the two-second placement timer.

**紧急退出 / Emergency exit** · **F12** / **Ctrl+Alt+Esc**

### 下载与校验 / Download and verify

- `CursorDrift-win-x64.exe` 自带运行时，推荐直接下载。Self-contained, recommended for Windows x64.
- `CursorDrift-win-x64-net8-lite.exe` 功能相同，需预装 [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0)。Same features, requires the x64 .NET 8 Desktop Runtime.

在 PowerShell 中运行下方命令，按文件名比对本页的 `SHA256SUMS.txt`。Run this in PowerShell and compare the hash with the matching filename in this release’s `SHA256SUMS.txt`.

```powershell
Get-FileHash .\CursorDrift-win-x64*.exe -Algorithm SHA256
```

[完整变更 / Full changelog](https://github.com/zqs534/CursorDrift/compare/v0.5.1...v0.6.0)

## [v0.5.1] - 2026-12-29

### 下载 / Downloads

- **CursorDrift-win-x64.exe** 推荐下载。自带运行时，双击即可运行。

  Recommended for Windows x64. Includes the runtime.
- **CursorDrift-win-x64-net8-lite.exe** 功能相同，需安装 [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0)。

  Same features, smaller download. Requires the .NET 8 Desktop Runtime for Windows x64.

### 修复 / Fixed

- 光标在同一步内穿门又撞墙时，按实际路径判断先后。出口被挡住时会尝试附近的空位。暂停恢复后仍遵守 100 ms 冷却。

  Portals check each leg of a bounce in order, look for a clear exit and keep the 100 ms cooldown across pauses.
- 玻璃裂纹消失后释放引用，减少连续撞击时的内存分配。

  Glass Crack releases expired effects and allocates less memory during repeated impacts.
- 暂停期间打字不再累积推力，Esc 不触发脉冲。

  Type Pulse ignores typing while paused and skips Esc.
- 配置字段类型错误时只重置该字段，保留其他有效设置。

  A mistyped setting now falls back to its default without resetting other preferences.

### 变更 / Changed

- 发布流程增加轻量版，并从本文件提取对应版本的说明。

  Releases now include a framework-dependent build and use notes from this file.

**紧急退出 / Emergency exit** — **F12** 或 **Ctrl+Alt+Esc**.

在 PowerShell 中运行以下命令，按文件名与本页 `SHA256SUMS.txt` 中的校验值比对。

Run this in PowerShell and compare the hash with the matching filename in this release’s `SHA256SUMS.txt`.

```powershell
Get-FileHash .\CursorDrift-win-x64*.exe -Algorithm SHA256
```

[完整变更 / Full changelog](https://github.com/zqs534/CursorDrift/compare/v0.5.0...v0.5.1)

## [v0.5.0] - 2026-12-29

### 新增 / Added

- **屏幕传送门**。按 `Ctrl+Alt+T` 依次放置蓝门、橙门，再按一次清除。若快捷键冲突，程序会尝试 `Ctrl+Alt+Y`。两扇门都能进入，传送后有 100 ms 冷却。

  **Screen Portals**. Press `Ctrl+Alt+T` to place blue, place orange, then clear both. If T is busy, the app tries `Ctrl+Alt+Y`. Travel works both ways with a 100 ms cooldown.
- **玻璃裂纹**。以至少 1,800 px/s 的法向速度撞上屏幕或窗口边缘，裂纹会从撞击点散开，在 1.8–2.5 秒内愈合。默认开启，最多同时显示 8 处。

  **Glass Crack**. Hit a screen or window edge at a normal speed of at least 1,800 px/s. Up to eight cracks heal in 1.8–2.5 seconds. On by default.
- **码字节奏推力**。在托盘中开启后，打字会让移动中的光标沿原方向轻轻加速。默认关闭，只统计脉冲，不保存键码或字符。

  **Type Pulse**. Enable it in the tray to give a moving cursor a gentle push as you type. Off by default. It counts pulses without saving key codes or characters.

**紧急退出 / Emergency exit** — 按 / Press **F12** 或 / or **Ctrl+Alt+Esc**.

**校验 / Verify** — 在 PowerShell 运行下方命令，将结果与同一版本 `SHA256SUMS.txt` 中对应文件名的值比对。

Run this in PowerShell and compare the hash for your download with the matching filename in this release’s `SHA256SUMS.txt`.

```powershell
Get-FileHash .\CursorDrift-win-x64*.exe -Algorithm SHA256
```

## [v0.4.0] - 2026-12-29

### 新增 / Added

- 自动保存模式参数和开关，支持恢复默认参数。白洞提供斥力，HUD 增加窗口连击和绕轨提示。

  Settings persist across launches and can be reset. White holes repel the cursor. The HUD shows window combos and orbits.
- 新增标签触发的自动发布和 SHA-256 校验清单。

  Version tags trigger release builds with SHA-256 checksums.

## [v0.3.1] - 2026-12-28

### 修复 / Fixed

- 窗口弹珠台和引力场快捷键被占用时，分别尝试 P 和 B。两组键都冲突时仍可从托盘操作。

  Window Pinball and Gravity Wells try P and B when W and G are taken. Tray controls remain available if both bindings fail.

## [v0.3.0] - 2026-12-28

### 新增 / Added

- 窗口边框可当作弹板，桌面上最多能放三颗黑洞。新增 Ice Rink、Pinball、Zero-G 预设。

  Bounce off windows, place up to three black holes and try the Ice Rink, Pinball and Zero-G presets.
- 新增系统托盘、实时设置面板和程序化 PCM 撞击音效。

  Added tray controls, live parameter sliders and synthesized PCM impact sounds.

## [v0.2.0] - 2026-12-28

### 新增 / Added

- 首次公开发布冰面漂移、橡皮筋牵引和重力弹珠。透明覆盖层绘制拖尾、弹簧线与火花，鼠标点击可穿透。

  First public release with Ice Drift, Spring Cursor and Gravity Bounce. A click-through overlay draws trails, spring lines and sparks.
- 提供 Windows x64 自包含单文件、紧急退出快捷键和 MIT 许可证。

  Shipped a self-contained Windows x64 executable, emergency shortcuts and the MIT license.

[Unreleased]: https://github.com/zqs534/CursorDrift/compare/v0.6.0...HEAD
[v0.6.0]: https://github.com/zqs534/CursorDrift/compare/v0.5.1...v0.6.0
[v0.5.1]: https://github.com/zqs534/CursorDrift/compare/v0.5.0...v0.5.1
[v0.5.0]: https://github.com/zqs534/CursorDrift/compare/v0.4.0...v0.5.0
[v0.4.0]: https://github.com/zqs534/CursorDrift/compare/v0.3.1...v0.4.0
[v0.3.1]: https://github.com/zqs534/CursorDrift/compare/v0.3.0...v0.3.1
[v0.3.0]: https://github.com/zqs534/CursorDrift/compare/v0.2.0...v0.3.0
[v0.2.0]: https://github.com/zqs534/CursorDrift/releases/tag/v0.2.0
