# PulseBar · 微温

在 Windows 主任务栏用两行文字轮播 CPU 和 GPU 温度、使用率、功耗以及内存和显存使用率。只勾选一项，就能固定显示这项读数。

[下载 Windows x64 版](https://github.com/TeapoyY/PulseBar/releases/latest) · [构建与测试](#构建与测试) · [MIT 许可证](LICENSE)

![同一控件在常规、偏高、高温三种状态下的模拟读数](docs/temperatures.png)

## 快速开始

1. 准备 Windows x64 和 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)。请选带有 **Desktop** 字样的运行时。
2. 从 [Releases](https://github.com/TeapoyY/PulseBar/releases) 下载应用压缩包，解压后运行 `PulseBar.exe`。程序会请求管理员权限以读取硬件传感器。
3. 在主任务栏通知区域左侧找到两行读数，单击打开设置。如果找不到控件，再运行一次程序也能打开面板。

部分硬件需要 [PawnIO](https://pawnio.eu/) 驱动才能读取 CPU 温度和功耗。PulseBar 不附带驱动，不会安装驱动、修改风扇策略或设置开机启动。

## 设置轮播

<img src="docs/panel.png" width="376" alt="PulseBar 设置面板，模拟 CPU 偏高和 GPU 高温">

上图使用模拟数据。默认轮播 CPU 温度、GPU 温度和两项使用率，每 3 秒切换一次。传感器约每秒采样一次，暂停轮播后读数仍会更新。

| 操作 | 效果 |
| --- | --- |
| 单击或右击控件 | 打开设置面板 |
| 点击指标所在行 | 加入或移出轮播，至少保留一项 |
| 在控件上滚动滚轮 | 切换到上一项或下一项 |
| 点击“暂停轮播” | 停在当前项目，点击“继续轮播”恢复 |
| 选择间隔 | 可选 1、2、3、5 或 10 秒 |
| 按 Esc 或点击面板外 | 收起面板，保留任务栏读数 |
| 点击右下角“退出” | 结束程序 |

设置保存在 `%LOCALAPPDATA%\PulseBar\settings.json`。退出后删除该文件可恢复默认设置。趋势图保留最近最多 28 次连续采样，数据仅驻留内存。温度持续相同时，曲线会呈水平直线。

## 温度提醒

| 读数 | 黄色偏高 | 红色高温 |
| --- | --- | --- |
| CPU 温度 | ≥ 85°C | ≥ 95°C |
| GPU 温度 | ≥ 83°C | ≥ 90°C |

提醒按显示的整数温度触发。温度降到相应阈值以下 2°C 时解除该级别，减少临界点附近的颜色闪烁。例如 CPU 达到 95°C 时标红，降到 93°C 时转黄，降到 83°C 时恢复常规配色。

阈值固定，程序不会按型号自动调整。默认值参考 [Intel Core i5-14600KF](https://www.intel.com/content/www/us/en/products/sku/236778/intel-core-i5-processor-14600kf-24m-cache-up-to-5-30-ghz/specifications.html) 和 [GeForce RTX 3090](https://www.nvidia.com/en-eu/geforce/graphics-cards/30-series/rtx-3090/) 的规格，仅用于提前提醒。其他型号请核对厂商资料，可修改 [Thermal.cs](src/Thermal.cs) 中的 `Limits`，同步调整测试后重新构建。

## 兼容性

- 已在 Windows 10 x64 上验证。控件是与主任务栏对齐的独立透明窗口。检测到空间不足时，它会移到任务栏外侧。其他系统版本及任务栏布局尚未充分验证。
- 传感器由 [LibreHardwareMonitorLib](https://www.nuget.org/packages/LibreHardwareMonitorLib/0.9.6) 提供。CPU 优先读取封装温度，GPU 优先读取核心温度。多显卡环境优先选择 NVIDIA，其次为 AMD 和 Intel。
- `…` 表示等待读数，`—` 表示数据不可用。可将鼠标悬停在指标上查看设备信息或排查提示。

## 构建与测试

在安装了 [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) 的 Windows x64 电脑上，从仓库根目录运行以下命令。

```powershell
dotnet restore src/PulseBar.csproj --locked-mode
dotnet publish src/PulseBar.csproj -c Release --no-restore -o artifacts/app
dotnet run --project tests/Checks.csproj -c Release
```

可执行文件为 `artifacts/app/PulseBar.exe`。测试使用模拟采样，检查轮播顺序、温度提醒的触发与解除、传感器断读和曲线变化。

## 许可证

PulseBar 自有代码按 [MIT](LICENSE) 发布。第三方组件沿用各自的许可证，版本与对应源码见 [第三方声明](src/Licenses/NOTICE.txt)。
