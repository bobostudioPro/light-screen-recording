# 轻录屏

Windows 桌面录屏工具，使用 C# WinForms、NAudio 和 FFmpeg。支持全屏、框选、系统回放声与麦克风混音、暂停续录和 MP4 导出。默认输出 4K、超清、60 FPS，默认开启系统声音，麦克风关闭。

## 下载单文件版

从 [GitHub Releases](https://github.com/bobostudioPro/light-screen-recording/releases/latest) 下载 **LightScreenRecorder-win-x64.exe**，双击运行。适用于 Windows 10 22H2 / Windows 11 x64，依赖系统 .NET Framework 4.8。无需安装 FFmpeg、Python 或额外插件。首次录制时将内置编码器解压到用户目录 `%LOCALAPPDATA%\轻录屏\runtime` 并校验 SHA-256。可在 Release 页面下载校验文件。程序未签名。

开发者可以运行 `./package.ps1` 生成同款单文件包。该脚本下载并校验固定版编码器，来源及许可见 [NOTICE.txt](NOTICE.txt)。独立版 8K 实时加速直接使用内置编码器，对显卡及驱动的要求不变。

## 构建与运行（外部编码器版）

在 Windows 11 x64、.NET Framework 4.8 和 PowerShell 下运行。需要包含 libx264、libx264rgb、libx265、gdigrab、ddagrab 的 FFmpeg 完整版。可使用 WinGet 安装。

```powershell
winget install --id Gyan.FFmpeg -e
.\build.ps1
.\test.ps1
& '.\bin\轻录屏.exe'
```

首次构建从 NuGet 下载 NAudio 1.10.0 并校验 SHA-256，使用系统 Framework64 下的 csc.exe 编译。分发时保留 bin 中的 NAudio-LICENSE.txt。FFmpeg 单独安装，程序依次查找同目录、WinGet 链接和 PATH。

## 操作

- 点「设置」选择输出尺寸、画质、1–240 FPS、音源及保存目录。设置保存在 `%LOCALAPPDATA%\轻录屏`。
- 点击「全屏录制」录制主屏，或点击「框选区域」拖动选择，按 Esc 取消。
- F7 暂停或继续，F8 停止。也可以拖动悬浮窗并点击对应按钮。显示「处理中」时仍在完成上一段，显示「录制中」后才开始下一段。
- 默认保存在「视频」下的「轻录屏」目录。导出失败时请保留 .parts 目录，里面可能有可恢复的录制片段。

## 画质与硬件

原尺寸保留捕获大小，固定档位为 1920×1080、2560×1440、3840×2160、7680×4320。缩放时等比补边。放大不能恢复屏幕上不存在的细节。实际帧率受屏幕刷新率及硬件性能限制。

标准、高清、超清使用不同压缩参数。文字增强抑制小字彩边，4:4:4 格式需要播放器支持。无损使用 RGB H.264，禁用文字滤镜，文件较大。需要像素一致时选择原尺寸。音轨使用 AAC。

常规录制使用 H.264，需要缩放时优先使用 AMD HEVC，失败后回退到软件编码。可选的 8K 实时加速要求 NVIDIA 显卡及支持 CUDA、scale_cuda、hevc_nvenc 和 ddagrab 的兼容版 FFmpeg。将可信的兼容版本放在 `%LOCALAPPDATA%\轻录屏\ffmpeg-nv71.exe`。未提供该文件时使用常规导出流程。

## 回归测试

`test.ps1` 使用独立目录检测配置恢复，不采集屏幕。可在有音频输出设备的交互桌面中运行 `./test.ps1 -Record`，会录制主屏左上角从 (50, 50) 开始的 640×360 区域及系统音频约四秒，测试快速暂停、恢复与合并。结果保存在 bin/test-* 中，请避免录入敏感信息。

NAudio 1.10.0 © Mark Heath 2020，许可见 [Ms-PL](NAudio-LICENSE.txt)。仓库不包含 FFmpeg 二进制文件。
