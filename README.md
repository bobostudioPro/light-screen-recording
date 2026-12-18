<div align="center">
  <img src="Recorder.png" width="48" alt="">
  <h1>轻录屏</h1>
  <p>双击打开，录下整个屏幕或你框选的区域。<br>支持系统声音与麦克风混录，直接保存为 MP4。</p>
  <p>
    <a href="https://github.com/bobostudioPro/light-screen-recording/releases/latest/download/LightScreenRecorder-win-x64.exe"><img src="docs/images/download.svg" width="310" alt="下载轻录屏 Windows x64 独立版"></a>
    <a href="https://github.com/bobostudioPro/light-screen-recording/releases/latest/download/LightScreenRecorder-Lite-win-x64.exe"><img src="docs/images/download-lite.svg" width="310" alt="下载轻录屏 Windows x64 轻量版"></a>
  </p>
  <p>Windows x64 · 独立版内置 FFmpeg，轻量版支持一键安装 FFmpeg</p>
  <p><a href="https://github.com/bobostudioPro/light-screen-recording/releases/latest">版本说明与 SHA-256 校验</a> · <a href="https://github.com/bobostudioPro/light-screen-recording/issues">反馈问题</a></p>
  <img src="docs/images/main.png" width="470" alt="轻录屏主窗口，左侧全屏录制，右侧框选区域">
</div>

## 选择下载版本

| Windows x64 | 下载大小 | 适合谁 |
| --- | ---: | --- |
| [独立版](https://github.com/bobostudioPro/light-screen-recording/releases/latest/download/LightScreenRecorder-win-x64.exe) | 31.4 MiB | 推荐大多数用户。已内置 FFmpeg，下载后直接运行 |
| [轻量版](https://github.com/bobostudioPro/light-screen-recording/releases/latest/download/LightScreenRecorder-Lite-win-x64.exe) | 696.5 KiB | 自动检测 FFmpeg，缺少时可一键下载安装 |

**轻量版首次运行**会自动检测 FFmpeg。若没有可用版本，点击「一键安装」即可下载约 30 MB 的组件，无需管理员权限。程序会校验下载包和编码器的 SHA-256，安装到 `%LOCALAPPDATA%\轻录屏\runtime`，不修改 PATH。也可自行将 ffmpeg.exe 放在程序同目录，再点击「重新检测」。离线首次使用建议下载独立版。

## [更新日志](CHANGELOG.md) 与一键更新

点击软件名称旁的 **版本号 · 日志**，即可离线查看历史更新，也可以手动检查新版。启动时软件会向 GitHub 查询最新正式版，不上传录像或设置。

发现更新后，点击红色 **新版 v…** 按钮，先查看本次改动和下载大小。选择 **稍后再说** 可继续使用，不会下载。选择 **立即更新** 会下载相同类型的 EXE，校验文件大小、SHA-256 和版本号，保留旧版备份后重启。程序目录需可写，录制、暂停及保存期间禁用更新。

v1.0.x 用户需先手动下载新版。v1.1.0 用户仍可用旧更新按钮直接升级。更新前预览从 v1.2.0 开始提供。

<div align="center"><img src="docs/images/changelog.png" width="490" alt="轻录屏更新日志，当前和历史版本分色显示"></div>

<div align="center"><img src="docs/images/update-preview.png" width="490" alt="发现新版本弹窗示例"><br><sub>新版弹窗示意图，版本号和更新内容为测试数据。</sub></div>

## 第一次录制

1. 双击下载的 EXE。默认录制系统声音，讲解时可在「设置」中打开麦克风。
2. 点击 **全屏录制** 录制主屏，或点击 **框选区域** 拖出录制范围。按 <kbd>Esc</kbd> 可取消框选。
3. 用 <kbd>F7</kbd> 暂停或继续，用 <kbd>F8</kbd> 停止并保存。点击 **打开录屏文件夹** 即可找到成片，默认保存在「视频 → 轻录屏」。

| 录制中 | 已暂停 |
| :---: | :---: |
| ![录制中，悬浮窗显示计时和音源](docs/images/recording.png) | ![暂停后计时停止，点击继续恢复录制](docs/images/paused.png) |

拖动计时区域可移动悬浮窗。暂停期间的画面和声音不会写入成片。如果提示「处理中」，请等到状态变回「录制中」再继续演示。

## 选择适合你的画质

默认 **4K · 超清 · 60 帧**。展开右上角的「设置」可以调整录制参数，重启后会恢复上次选择。

| 场景 | 建议设置 |
| --- | --- |
| 录制代码、文档 | 原尺寸 · 超清 · 开启文字增强，减少小字边缘的彩边 |
| 演示操作、录制教程 | 1080P · 高清 · 30 帧，按需开启麦克风 |
| 滚动页面、动态演示 | 60 帧或自定义帧率，实际流畅度取决于刷新率和硬件性能 |
| 保留原始像素 | 原尺寸 · 无损，关闭文字滤镜并使用 RGB H.264，文件较大 |

<div align="center">
  <img src="docs/images/settings.png" width="470" alt="展开设置后可以调整帧率、输出尺寸、画质、声音、文字增强和保存路径">
</div>

支持 **1–240 FPS**，可选原尺寸、1080P、2K（2560 × 1440）、4K 和 8K。固定尺寸会等比缩放并补边。放大画面无法增加原屏幕没有的细节。

## 使用须知

- **系统要求**　Windows 10 22H2 或 Windows 11 x64，需系统 .NET Framework 4.8。两个版本均无需 Python。
- **下载校验**　程序尚未签名。可在下载目录执行 `Get-FileHash .\LightScreenRecorder*.exe`，与发行页的 `SHA256SUMS.txt`（独立版）或 `SHA256SUMS-Lite.txt`（轻量版）比对。
- **本地存储**　首次录制时，独立版会将编码器解压到 `%LOCALAPPDATA%\轻录屏\runtime` 并校验 SHA-256。设置保存在 `%LOCALAPPDATA%\轻录屏`。如果导出失败，请保留对应的 `.parts` 文件夹，里面可能还有可恢复的片段。
- **播放兼容性**　音轨为 AAC。部分播放器不支持 4:4:4 或 HEVC。若文字增强模式下播放异常，可尝试支持该格式的播放器，或关闭文字增强后重新录制。

<details>
<summary><strong>硬件加速与编码方式</strong></summary>

常规录制使用 H.264。需要缩放时优先使用 AMD HEVC，失败后回退到软件编码。8K 实时加速需要兼容的 NVIDIA 显卡和驱动，无损模式使用软件编码。

独立版使用内置编码器。轻量版一键安装的编码器也支持 NVIDIA 加速。若轻量版使用外部 FFmpeg 并需要启用 8K 实时加速，请将支持 CUDA、scale_cuda、hevc_nvenc 和 ddagrab 的兼容 FFmpeg 放到 `%LOCALAPPDATA%\轻录屏\ffmpeg-nv71.exe`。未提供时使用常规导出流程。

</details>

<details>
<summary><strong>开发者指南 · 构建、打包与测试</strong></summary>

在 Windows x64 上使用 PowerShell 和 .NET Framework 4.8。首次构建会从 NuGet 下载 NAudio 1.10.0，校验 SHA-256 后使用 Framework64 的 csc.exe 编译。

**生成独立版**

```powershell
.\package.ps1
.\test.ps1 -Standalone
```

打包脚本会下载并校验固定版本的编码器，生成 `bin\LightScreenRecorder-win-x64.exe` 和校验文件。

**构建轻量版**

```powershell
winget install --id Gyan.FFmpeg -e
.\build.ps1
.\test.ps1
& '.\bin\轻录屏.exe'
```

程序依次查找同目录、WinGet 链接、轻录屏本地组件目录和 PATH。FFmpeg 需支持 libx264、libx264rgb、libx265、gdigrab 和 ddagrab。

**回归测试**

默认测试使用独立目录验证设置恢复，不采集屏幕。在有音频输出设备的交互桌面运行 `.\test.ps1 -Record`，会录制主屏从 (50, 50) 开始的 640 × 360 区域和系统音频约四秒，验证快速暂停、恢复与合并。测试独立版时加上 `-Standalone`。结果位于 `bin/test-*`，请避免录入敏感信息。

</details>

---

基于 C# WinForms、NAudio 和 FFmpeg 构建。分发时请保留相应许可文件。参见 [第三方声明](NOTICE.txt) · [NAudio 许可](NAudio-LICENSE.txt) · [FFmpeg 许可](FFmpeg-GPLv3.txt)。
