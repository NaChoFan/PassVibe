<div align="center">

# 🎧 通透律动 · PassVibe

**既能通话，又不耽误节奏**

专为桌面多任务与 AI 语音时代打造的跨平台智能自动降音（Audio Ducking）工具

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Avalonia + AtomUI](https://img.shields.io/badge/UI-Avalonia%2012%20%2B%20AtomUI-1677FF)](https://github.com/AtomUI/AtomUI)
[![Platform](https://img.shields.io/badge/Platform-Windows%20%7C%20macOS-176548)](#平台能力矩阵)
[![Privacy](https://img.shields.io/badge/Audio-100%25%20Local%20VAD-2E8B57)](#隐私与安全)
[![License: MITNC-1.0](https://img.shields.io/badge/License-MITNC--1.0-22C55E)](LICENSE)

**简体中文** · [English](README.en.md)

[下载 Windows 或 macOS 版本](https://github.com/NaChoFan/PassVibe/releases/latest)

</div>

---

## 🎵 送给爱音乐的你

写代码、工作、放空的时候，耳机里总少不了音乐陪着。

但总有些时候会被打断——有人突然打来语音、拉进会议，或者你想随口跟 ChatGPT、Claude 聊两句。每次都要切过去手动把音乐关掉，回应完再重新点开，好不容易进入的节奏一下就断了。

**通透律动（PassVibe）** 想做的事很简单：当有声音打扰进来时，替你轻轻把音乐调低；聊完安静下来，旋律再自然回来。不用关歌、不用动手，既能回应别人，也不耽误你的节奏。

---

## 🚀 核心特性

- **🎯 三档听感预设 + 改动即时生效**：默认启用「推荐默认（保留 25%）」，一键切换「柔和保留（45%）」「深度专注（10%）」，所有调整实时生效；高级微调滑块与手动设备选择默认折叠，界面清爽不嘈杂。
- **🧠 100% 本机内存推理**：内置 `sherpa-onnx` + `Silero VAD` 模型，音频流仅在内存中实时判定语音活动，**无录音文件、无云端转写、无任何网络上传**。
- **🎧 保护蓝牙耳机音质**：通过系统硬件设备树（Windows PnP / macOS CoreAudio 传输类型）自动识别物理内置或 USB 麦克风，默认避开蓝牙免提话筒，避免耳机被强行降级为低音质通话模式。
- **🤝 不与你抢滑块**：降音期间如果你手动调整了播放器音量，PassVibe 会立即礼让当前轮次，并在下一轮自动以你调整后的音量为新基准。
- **🖥️ 跨平台现代 UI**：基于 **.NET 10 + Avalonia 12 + AtomUI（Ant Design）** 构建，支持 Windows 与 macOS 原生托盘及 Windows 开机自动启动（静默驻留托盘）。

---

## 界面预览

在主窗口选择降音强度，或展开「高级微调」调整停顿与恢复时间。

![Windows 设置窗口，显示三档降音预设、音频来源和开机自启开关](assets/screenshots/settings-content.png)

窗口隐藏到托盘后，可以从右键菜单暂停降音、打开设置或退出。

![Windows 托盘右键菜单](assets/screenshots/tray-menu.png)

---

## 🎛️ 预设方案一览

| 方案 | 背景音保留比例 | 停顿保持 | 恢复渐变 | 适用场景 |
| :--- | :---: | :---: | :---: | :--- |
| **推荐默认 ★** | `25%` | `600 ms` | `650 ms` | 日常 AI 语音对话与会议，自然均衡 |
| **柔和保留** | `45%` | `500 ms` | `800 ms` | 轻音乐陪伴，保留更多环境氛围 |
| **深度专注** | `10%` | `750 ms` | `650 ms` | 严肃会议或语音录入，极致清晰 |

> 展开界面中的「高级微调」即可精细调节保留比例（`5%–80%`）、麦克风门限（`-65` 至 `-18 dBFS`）、对端门限（`-70` 至 `-18 dBFS`）、停顿保持与恢复渐变，随时支持一键「恢复默认」。

---

## 💻 平台能力矩阵

| 能力 | Windows (`win-x64`) | macOS (`osx-arm64` / `osx-x64`) |
| :--- | :--- | :--- |
| **音频底层** | WASAPI + 进程级音频回录 + 本地 Silero VAD | CoreAudio + AudioQueue + 本地 Silero VAD |
| **自动识别语音/通话** | Codex、ChatGPT、Claude、微信、企业微信、腾讯会议、Teams、Zoom | Codex、ChatGPT、Claude、微信、企业微信、腾讯会议、Teams、Zoom、FaceTime |
| **自动独立控音播放器** | QQ 音乐、网易云音乐、酷狗、酷我、Spotify、foobar2000、AIMP、MusicBee、VLC、MPV、PotPlayer 等 | Apple Music、Spotify、VLC（通过系统自动化独立控音） |
| **手动覆盖与隔离** | 支持按独立会话或整个应用手动指定语音/媒体来源 | 支持手动选择输入麦克风与受控播放器 |
| **开机自动启动** | 支持（静默启动至系统托盘） | 可通过系统设置「登录项」添加 |
| **配置保存位置** | `%LOCALAPPDATA%\PassVibe\settings.json` | `~/Library/Application Support/PassVibe/settings.json` |

---

## 📦 快速上手

### 选择发布版

从[最新正式版](https://github.com/NaChoFan/PassVibe/releases/latest)下载，校验值见同页的 `SHA256SUMS.txt`。包内已包含 .NET 运行时。

| 平台 | 下载文件 | 使用方法 |
| --- | --- | --- |
| Windows x64 安装版 | `PassVibe-版本-win-x64-setup.exe` | 安装到当前用户的 `%LOCALAPPDATA%\Programs\PassVibe`，从开始菜单启动，在 Windows 的「已安装的应用」中卸载。 |
| Windows x64 便携版 | `PassVibe-版本-win-x64.zip` | 完整解压，在独立的 `PassVibe` 文件夹中运行 `PassVibe.exe`。不要放入上述安装路径或设置目录。 |
| macOS | `PassVibe-版本-osx-arm64.zip` 或 `-osx-x64.zip` | Apple 芯片选 arm64，Intel 选 x64。解压后将 `PassVibe.app` 移入「应用程序」。 |

**从便携版切换到安装版**时，先从托盘退出旧程序，再运行安装包。两种版本共用设置，安装和卸载都会保留设置文件。若曾开启「开机自动启动」，在新位置重新开启，使启动项指向安装版。请勿把安装包改名为 `PassVibe.exe` 覆盖程序。

Windows 安装包未做代码签名，macOS 版本未使用 Apple Developer ID 签名或公证。首次启动时系统可能提示确认来源。

> **macOS 首次运行提示**：系统会请求「麦克风」权限（用于本地语音活动检测）以及「自动化」权限（用于调节 Apple Music / Spotify / VLC 的独立音量）。

### 检查更新

点击设置底部「自动检查更新」旁的「检查更新」或窗口顶部的版本号，在状态栏上方查看结果。默认在启动约 8 秒后检查，持续运行时每 24 小时再检查一次。后台联网失败不会阻塞启动。即使自动检查已关闭、当天已检查或后台仍在等待，恢复网络后也可立即检查，失败时点击「重新检查」。只查询 GitHub 最新正式版，确认后才会下载。

- **安装版**点击「下载并安装」。程序校验大小、GitHub 的 SHA-256、安装器身份和版本后正常退出，安装向导原位升级并重新启动。
- **便携版**点击「下载并重启」。程序校验 ZIP 大小、SHA-256、目录和程序集版本后正常退出。旧目录保留在同级的 `PassVibe.backup-日期时间`，确认新版正常后可自行清理。若新版启动后 5 秒内退出，更新助手会尝试恢复旧版。v1.1.x 可点击顶部版本号继续通过 ZIP 升级。
- **v1.0.x、macOS 或未显示安装按钮**请从发布页手动下载。安装目录不完整、资产名称或摘要不符时不会跨渠道更新。

### 从源码构建与发布

环境要求：[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

```powershell
# 构建项目
dotnet build .\src\PassVibe\PassVibe.csproj -c Release

# 运行单元测试（Windows 下包含 WASAPI 隔离静音会话集成测试与 Silero VAD 测试）
dotnet test .\tests\PassVibe.Tests\PassVibe.Tests.csproj -c Release

# 发布 Windows (x64)
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64

# 发布 macOS (Apple Silicon / Intel)
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r osx-arm64 --self-contained true -o .\publish\osx-arm64
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r osx-x64 --self-contained true -o .\publish\osx-x64
```

完整打包、安装测试和正式发布步骤见[发布说明](.github/owner-release/README.md)。

### 只读设备诊断模式

排查设备识别或蓝牙安全过滤问题时，可运行只读诊断命令（不开启麦克风、不改写任何音量）：

```powershell
PassVibe --probe .\audio-probe.json
```

---

## 🏗️ 项目结构

```text
src/PassVibe/
├── Audio/
│   ├── Control/        # 降音包络曲线 (DuckEnvelope) 与基准音量租约保护 (VolumeLease)
│   ├── Detection/      # 本地 Silero VAD、PCM 重采样、自动来源规划、蓝牙输入安全路由
│   ├── Models/         # 配置模型、三档预设定义、跨线程只读快照
│   ├── Services/       # 跨平台引擎抽象 (IDuckingEngine)、工厂、配置持久化
│   ├── Windows/        # Windows WASAPI 会话枚举、进程回录、PnP 设备树安全分类
│   └── MacOs/          # macOS CoreAudio / AudioQueue 采集与 AppleScript 播放器控音
├── Diagnostics/        # 跨平台只读音频诊断 (--probe)
├── Startup/            # 登录自启抽象与 Windows Run 注册实现
├── ViewModels/         # MVVM 视图模型与设计器无副作用预览数据
└── Views/              # AtomUI (Ant Design) 声明式 AXAML 界面
tests/PassVibe.Tests/   # 包络控制、检测逻辑、MVVM、macOS 后端与 Windows 隔离音频测试
```

---

## 🔒 隐私与安全

- 所有音频帧仅在本地内存中经过 Silero VAD 输出布尔说话状态，**绝不保存音频、绝不联网上传**。
- Windows 端仅向通过进程身份与独占归属校验的音乐会话写入音量，严格保护系统通讯流与语音进程本身。
- 本地 `settings.json` 保存所选设备标识、降音参数及自动检查更新偏好。更新请求不包含音频或配置内容。

---

## 项目许可

PassVibe 的原创代码采用 [MIT + NO CLAUDE（MITNC-1.0）](LICENSE) 许可公开源码。第 2 条明确排除 Anthropic 等特定主体。使用、修改和再分发须遵守完整许可条款。下列第三方组件和模型各自遵循其上游许可。

## 🙏 第三方组件与许可

感谢以下开源项目的作者、维护者和贡献者。你们分享的代码和模型，让 PassVibe 能在电脑上听出说话声、单独调低播放器的音量，再把音乐平滑地带回来。也感谢你们持续维护文档和示例，让我们能把这些能力用在同一个桌面工具里。

| 组件 | 在 PassVibe 中的用途 | 许可 |
| --- | --- | --- |
| [Avalonia UI 12.1.6](https://github.com/AvaloniaUI/Avalonia) | Windows 和 macOS 设置窗口、系统托盘 | [MIT](https://github.com/AvaloniaUI/Avalonia/blob/cf8e564674700348947e93ab19105f27afe859a9/licence.md) |
| [AtomUI 6.3.0](https://github.com/AtomUI/AtomUI) | 桌面控件与 Ant Design 主题 | [LGPL v3](licenses/AtomUI-LICENSE.txt) |
| [NAudio 2.2.1](https://github.com/naudio/NAudio/tree/v2.2.1) | Windows WASAPI 采集、音频会话控制与 PCM 缓冲 | [MIT](licenses/NAudio-LICENSE.txt) |
| [sherpa-onnx 1.13.8](https://github.com/k2-fsa/sherpa-onnx/tree/v1.13.8) | 在本机调用语音活动检测模型 | [Apache 2.0](licenses/sherpa-onnx-LICENSE.txt) |
| [ONNX Runtime 1.28.2](https://github.com/microsoft/onnxruntime) | 为 sherpa-onnx 执行模型推理 | [MIT](licenses/ONNX-Runtime-LICENSE.txt) · [第三方声明](https://github.com/microsoft/onnxruntime/blob/main/ThirdPartyNotices.txt) |
| [Silero VAD](https://github.com/snakers4/silero-vad) | 判断音频片段中是否有人说话 | [MIT](licenses/Silero-VAD-LICENSE.txt) |

随项目分发的 `silero_vad.onnx` 来自 [sherpa-onnx 模型发布页](https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/silero_vad.onnx)，SHA-256 为 `9E2449E1087496D8D4CABA907F23E0BD3F78D91FA552479BB9C23AC09CBB1FD6`。

也感谢微软提供的 [Application Loopback 示例](https://learn.microsoft.com/samples/microsoft/windows-classic-samples/applicationloopbackaudio-sample/)，它为 Windows 进程回录的音频格式和激活参数提供了参考。
