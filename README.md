# CursorDrift

给 Windows 光标加一点惯性。快速甩一下鼠标，手停了，光标还会沿着冰面滑出去，撞到屏幕边缘再弹回来。

[下载 Windows x64 单文件版](https://github.com/zqs534/CursorDrift/releases/latest/download/CursorDrift-win-x64.exe) · [查看发布说明和校验值](https://github.com/zqs534/CursorDrift/releases/latest) · [观看 12 秒演示](https://github.com/zqs534/CursorDrift/releases/download/v0.2.0/CursorDrift-preview.mp4)

> **按 F12 退出，备用键为 Ctrl + Alt + Esc。** 双击程序后，系统光标立即进入冰面漂移模式。第一次运行建议先试一次退出，再重新打开。

![三种模式的模拟演示，依次为冰面漂移、橡皮筋牵引和重力弹珠](docs/preview.gif)

演示用模拟输入驱动实际物理引擎。运行时特效直接叠在桌面上，画面中的背景和文字只出现在演示里。

## 怎么玩

在 Windows 10 / 11 x64 上下载并双击 `CursorDrift-win-x64.exe`，无需另装 .NET。当前版本没有主窗口或托盘图标，所有操作都用全局快捷键。

| 快捷键 | 效果 |
| --- | --- |
| **F12** 或 **Ctrl + Alt + Esc** | 停止物理模拟，卸载钩子并退出 |
| Ctrl + Alt + 0 | 暂停或恢复。暂停后可以正常使用鼠标，恢复时从当前位置起步 |
| Ctrl + Alt + 1 | **冰面漂移**。斜着甩向屏幕边缘，观察蓝色拖尾如何折返 |
| Ctrl + Alt + 2 | **橡皮筋牵引**。快速画圈，紫色圆点标出牵引目标，光标沿弹簧追上它 |
| Ctrl + Alt + 3 | **重力弹珠**。等光标落到底边，向上一甩就能把它重新抛起来 |

暂停时也可以切换模式，再按一次 `Ctrl + Alt + 0` 才会恢复。特效层允许点击穿透，鼠标按键和滚轮仍会作用于光标所在的位置。要做精细操作时，请先暂停。

## 输入与显示

- 程序用 Raw Input 读取鼠标的相对位移。绝对坐标设备和部分触摸板可能无法提供可用的位移数据，建议使用普通鼠标。
- 鼠标钩子只拦截移动。键盘钩子用于识别 F12，不记录按键内容。若注册全局快捷键失败，程序会提示冲突并退出。
- 物理引擎按 120 Hz 固定步长运行。独立的 WPF 线程以 60 Hz 为目标绘制拖尾、弹簧和火花，实际显示帧率受设备和系统负载影响。
- 相邻显示器的公共边缘可以直接穿过。两块屏幕上下错开时，露出的边缘会反弹。正面撞击比擦边滑过产生更多火花。

## 从源码构建

在 Windows 上安装 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)，在仓库根目录打开 PowerShell。

```powershell
dotnet build CursorDrift.sln -c Release
dotnet run --project tests/CursorDrift.Tests -c Release --no-build
dotnet publish src/CursorDrift/CursorDrift.csproj -c Release -p:PublishProfile=win-x64 -o artifacts/publish/win-x64
```

生成的程序位于 `artifacts/publish/win-x64/CursorDrift.exe`。想先检查 WPF 覆盖层和 DPI 配置，可以运行以下命令。自检只创建隐藏窗口，不接管鼠标。

```powershell
$app = Start-Process .\artifacts\publish\win-x64\CursorDrift.exe -ArgumentList '--check' -Wait -PassThru
$app.ExitCode
```

返回 `0` 表示自检通过。若要验证窗口穿透、跨屏裁剪和更新频率，可在构建后运行 `dotnet run --project tests/CursorDrift.Tests -c Release --no-build -- --window-test`。它在独立的 Windows 桌面上创建测试窗口，不会切换当前桌面。

## 许可证

CursorDrift 采用 [MIT 许可证](LICENSE)。
