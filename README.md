# CursorDrift

[简体中文](#简体中文) · [English](#english) · [快捷键 / Shortcuts](#shortcuts) · [更新日志 / Changelog](CHANGELOG.md)
[![CI](https://github.com/zqs534/CursorDrift/actions/workflows/ci.yml/badge.svg)](https://github.com/zqs534/CursorDrift/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

让三颗卫星绕着 Windows 光标飞，再用加速带、弹射圆盘和旋转挡板搭一座桌面弹珠台。

Give your Windows cursor three satellites and build a desktop pinball table with boost strips, bumpers and rotating paddles.

**[Windows x64 完整版 / Full](https://github.com/zqs534/CursorDrift/releases/latest/download/CursorDrift-win-x64.exe)** · [轻量版 / Lite (.NET 8 Desktop)](https://github.com/zqs534/CursorDrift/releases/latest/download/CursorDrift-win-x64-net8-lite.exe) · [SHA256SUMS.txt](https://github.com/zqs534/CursorDrift/releases/latest/download/SHA256SUMS.txt)

> **紧急退出 / Emergency exit**　**F12** 或 / or **Ctrl + Alt + Esc**　·　**暂停 / Pause**　**Ctrl + Alt + 0**

![卫星伴飞与桌面沙盒模拟演示 / Orbitals and Desktop Sandbox simulation](docs/playground.gif)

**v0.6.0 · 10 秒模拟演示**　按 `Ctrl+Alt+O` 开启卫星，在托盘里选择沙盒机关，按两次 `Ctrl+Alt+D` 放置。

**10-second simulation** · Toggle satellites with `Ctrl+Alt+O`. Pick a tool in the tray and press `Ctrl+Alt+D` twice to place it.

[穿门、裂纹与击键推力 / Portals, Glass Crack & Type Pulse](docs/showcase.gif) · [三种基础模式 / Original modes](docs/preview.gif) · [MP4](https://github.com/zqs534/CursorDrift/releases/download/v0.2.0/CursorDrift-preview.mp4)

### Windows 10 / 11 x64

| [Release 下载 / Downloads](https://github.com/zqs534/CursorDrift/releases/latest) | 适用场景 / Requirements |
| --- | --- |
| `CursorDrift-win-x64.exe` | **推荐**。自带运行时，下载后双击即可。 **Recommended**. Self-contained, no runtime installation needed. |
| `CursorDrift-win-x64-net8-lite.exe` | 功能相同，需预装 [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0)。 Same features, requires the x64 **Desktop Runtime** for .NET 8. |

旧版若没有轻量版附件，请选完整版。下载后在 PowerShell 中校验，按文件名对照同一版本的 `SHA256SUMS.txt`。

For older releases without a lite build, choose the full EXE. Compare the hash with the matching filename in that release’s `SHA256SUMS.txt`.

```powershell
Get-FileHash .\CursorDrift-win-x64*.exe -Algorithm SHA256
```

<a id="shortcuts"></a>
## 快捷键 / Global shortcuts

| 快捷键 / Shortcut | 备用 / Fallback | 操作 / Action |
| --- | --- | --- |
| **F12** | **Ctrl + Alt + Esc** | 停止物理、卸载钩子并退出 / Stop, unhook and exit |
| Ctrl + Alt + 0 | — | 暂停或从当前位置恢复 / Pause or resume at the current position |
| Ctrl + Alt + 1 | — | 冰面漂移 / Ice Drift |
| Ctrl + Alt + 2 | — | 橡皮筋牵引 / Spring Cursor |
| Ctrl + Alt + 3 | — | 重力弹珠 / Gravity Bounce |
| Ctrl + Alt + W | Ctrl + Alt + P | 开关窗口弹珠台 / Toggle Window Pinball |
| Ctrl + Alt + G | Ctrl + Alt + B | 按当前极性放置或移除力场 / Toggle a well with current polarity |
| Ctrl + Alt + Shift + G | Ctrl + Alt + Shift + B | 临时使用相反极性 / Toggle a well with opposite polarity |
| Ctrl + Alt + T | Ctrl + Alt + Y | 放蓝门 → 放橙门 → 清除两门 / Blue → orange → clear both |

**F12** 由键盘钩子识别，两个退出键都可用。Ctrl + Alt 搭配 Esc 或数字 0–3 是必需组合，注册失败时程序停止启动。最后四行分别尝试备用键，G 和 Shift + G 独立回退。若主备键均冲突，可从托盘操作，反向放置时先切换黑洞或白洞。

The keyboard hook handles **F12**. Both exit shortcuts work. Startup stops if Ctrl + Alt with Esc or 0–3 cannot register. The last four rows fall back independently, including G and Shift + G. If both bindings fail, use the tray menu and switch polarity manually when needed.

### 卫星伴飞与桌面沙盒 / Orbitals & Desktop Sandbox

卫星会撞墙反弹，受黑洞和白洞影响，穿过传送门时依次跟上。它们不会移动主光标或产生点击。

Satellites bounce off walls, respond to gravity wells and follow you through portals one at a time. They never steer the cursor or generate clicks.

| 快捷键 / Shortcut | 自动回退 / Fallback | 操作 / Action |
| --- | --- | --- |
| Ctrl + Alt + O | Ctrl + Alt + I | 开关三颗伴飞卫星 / Toggle three orbiting satellites |
| Ctrl + Alt + D | Ctrl + Alt + K | 取起点，再取终点 / Mark the first point, then the second |
| Ctrl + Alt + Shift + D | Ctrl + Alt + Shift + K | 取消起点，或移除指针下的机关 / Cancel a draft or remove the topmost piece under the cursor |

1. 按 **Ctrl + Alt + 0** 暂停，在托盘或设置面板的「桌面沙盒」里选择机关。按两次取点键，间距至少 12 像素。快捷键冲突时可用「2 秒后取点」，点完把鼠标移到目标位置。
2. 普通挡板、超弹挡板和减速区取两个对角。加速带沿起点到终点施力。单向平台只接住从上方落下的光标。弹射圆盘和旋转挡板先定中心，再定半径（18–240 像素）。
3. 再按 **Ctrl + Alt + 0** 恢复。试试把加速带对准弹射圆盘，开启卫星后再甩动鼠标。最多保留 24 个机关，布局按桌面像素坐标保存。关闭沙盒会隐藏机关并停止碰撞，清空才会删除布局。

Pause with **Ctrl + Alt + 0**, then pick a tool in the tray or settings. Mark two points at least 12 px apart. If both bindings are busy, use the two-second timer and move the pointer into position. Resume with the same pause shortcut.

Draw opposite corners for walls, spring walls and slow zones. Boost strips push from the first point toward the second. One-way platforms catch falling cursors. For bumpers and rotating paddles, mark the center and radius (18–240 px). Up to 24 pieces persist in desktop pixel coordinates. Disabling the sandbox keeps the layout.

## 简体中文

启动后物理效果立即生效。首次运行建议先按 **F12** 试一次退出，再重新打开。覆盖层允许点击穿透，点击和滚轮仍作用于光标所在位置。精细操作前按 **Ctrl + Alt + 0** 暂停。

左键单击托盘图标打开设置面板，调节摩擦、弹性和刚度。右键打开快捷菜单。设置面板会显示实际注册的可选快捷键。

**首次启动**使用冰面漂移，未选预设，摩擦 4、弹性 0.76、刚度 220。声音、互动反馈和玻璃裂纹开启，窗口弹珠台、码字节奏推力和卫星伴飞关闭。沙盒已开启，初始布局为空。默认放置吸引式黑洞，桌面上没有力场或传送门。

### 先试这三种玩法

1. **穿门下落**。暂停后在屏幕上方放蓝门，正下方放橙门。将光标移到两门之间，切到重力弹珠再恢复。两扇门都能进，传送有双色波纹和合成音。冷却 100 ms，出口速度上限 6,200 px/s。出口靠墙或有窗口挡住时会尝试附近的空位，找不到就跳过本次传送。
2. **拿窗口当弹板**。选 Pinball 预设，向未最大化的窗口外边框甩动鼠标。光标能从窗口内部移出，再从外侧撞回来。连续撞击不同窗口可触发连击提示。落在窗口顶边或屏幕底部后，向上一甩就能再抛起。
3. **绕黑洞转弯**。选 Zero-G，在屏幕中央放黑洞，从旁边沿切线轻甩。持续绕行约 285° 可触发 ORBIT 提示。白洞则把光标向外推。距已有力场 48 像素内按放置键会移除该力场。已有三颗时，在空白处再放一颗会清空全部。

### 手感与反馈

- **冰面漂移**会在手停下后继续滑行。**橡皮筋牵引**用弹簧线连接目标与光标。**重力弹珠**会下落和反弹。Ice Rink 和 Zero-G 预设都切到冰面漂移并关闭窗口碰撞，Zero-G 的阻尼更低。Pinball 切到重力弹珠并开启窗口碰撞。
- **玻璃裂纹**在撞击屏幕或窗口边缘的法向速度达到 1,800 px/s 时出现。每处 5–8 条分支，在 1.8–2.5 秒内从外向内愈合。最多显示 8 处，优先淘汰最早的裂纹。
- **码字节奏推力**需手动开启。它统计硬件按下事件，排除修饰键、Esc、F12、系统按键消息及注入事件。程序只累计脉冲，不保存或打印键码与字符。快速击键的光环会合并，间隔至少 65 ms。拖尾随节奏增亮，速度达到 45 px/s 才会获得顺向推力。
- 模式、预设、各模式参数、静音、力场极性和功能开关自动保存到 `%APPDATA%\CursorDrift\settings.json`。缺失或类型错误的字段使用默认值，无法解析的文件整体回退。恢复默认参数会保留当前模式，清除预设选择并关闭沙盒，但不会删除布局。力场和传送门位置不保存。

## English

Physics starts immediately. Try **F12** once, then relaunch. Clicks and scrolling pass through the overlay. Press **Ctrl + Alt + 0** for precise pointing. Left-click the tray icon for sliders and active bindings. Right-click for quick controls.

**First launch** starts in Ice Drift with no preset, friction 4, elasticity 0.76 and stiffness 220. Sound, HUD feedback and Glass Crack are on. Window Pinball, Type Pulse and Orbitals are off. The sandbox starts enabled and empty. Wells attract by default. No wells or portals are placed.

### Three things to try

1. **Fall through portals.** Pause, place blue near the top and orange directly below it. Move between them, select Gravity Bounce and resume. Either gate works as an entrance. Each transit triggers ripples and a synthesized sound. Cooldown is 100 ms and exit speed is capped at 6,200 px/s. Blocked exits use a nearby clear spot or skip the transit.
2. **Bounce off windows.** Pick Pinball for Gravity Bounce with window collisions enabled. Flick toward a non-maximized window from outside. You can leave a window from inside. Chain hits across different windows for a combo. Flick upward to launch again from a window ledge or the screen floor.
3. **Orbit a black hole.** Select Zero-G, place a black hole and flick tangentially past it. A sustained sweep of about 285° can trigger the ORBIT cue. White holes repel. Use either well shortcut within 48 px of a well to remove it. With three wells active, placing one in empty space clears all three.

### Motion and feedback

- Ice Drift keeps gliding after your hand stops. Spring Cursor draws a tether to the target. Gravity Bounce falls and rebounds. Ice Rink and Zero-G both select Ice Drift and disable window collisions. Zero-G has less drag.
- **Glass Crack** appears when the velocity perpendicular to a screen or window edge reaches 1,800 px/s. Each crack has 5–8 branches and heals inward in 1.8–2.5 seconds. The ninth crack replaces the oldest.
- **Type Pulse** counts hardware key-downs, excluding modifier keys, Esc, F12, system key messages and injected events. It stores only a pulse count and never saves or logs key codes or characters. Rings are spaced at least 65 ms apart. Typing brightens the trail and adds forward thrust at speeds of 45 px/s or more.
- Mode, preset, per-mode sliders, mute, polarity and toggles persist in `%APPDATA%\CursorDrift\settings.json`. Missing or mistyped fields use defaults. Unreadable files reset as a whole. Reset Defaults keeps the current mode and clears preset selection. It turns the sandbox off without deleting the layout. Wells and portals are temporary.

## 实现与安全 / Implementation and safety

Raw Input 提供相对位移，鼠标钩子只拦截移动。看门狗检测输入或物理线程超时（750 ms）。持续拦截移动却没有有效原始位移时，程序会停止接管光标。物理循环固定 120 Hz，独立 WPF 覆盖层以 60 Hz 为目标，支持多屏与 PerMonitorV2。撞击音由 WinMM 播放实时合成的 44.1 kHz PCM，无需外部素材。

Raw Input supplies relative motion. The mouse hook suppresses movement only. A watchdog checks for input or physics stalls over 750 ms. Sustained movement without matching raw deltas releases control. Physics runs at 120 Hz, with a separate WPF overlay targeting 60 Hz across monitors using PerMonitorV2. WinMM plays synthesized 44.1 kHz PCM impacts without external assets.

## 构建与测试 / Build and test

Windows x64 · [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) · PowerShell

```powershell
dotnet build CursorDrift.sln -c Release
dotnet test CursorDrift.sln -c Release --no-build
dotnet publish src/CursorDrift/CursorDrift.csproj -c Release -p:PublishProfile=win-x64 -o artifacts/publish/win-x64
dotnet publish src/CursorDrift/CursorDrift.csproj -c Release -p:PublishProfile=win-x64 --no-self-contained -p:EnableCompressionInSingleFile=false -o artifacts/publish/lite
```

隐藏窗口与 DPI 自检，不安装输入钩子。另可运行隔离桌面测试。

Run the hidden-window DPI check without input hooks, then the isolated desktop test.

```powershell
$app = Start-Process .\artifacts\publish\win-x64\CursorDrift.exe -ArgumentList '--check' -WindowStyle Hidden -Wait -PassThru
$app.ExitCode # 0 = OK
dotnet run --project tests/CursorDrift.Tests -c Release --no-build -- --window-test
```

## License

[MIT](LICENSE)
