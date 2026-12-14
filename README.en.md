<div align="center">

# 🎧 PassVibe（通透律动）

**Talk clearly without breaking your rhythm.**

A cross-platform smart audio ducking utility built with **.NET 10, Avalonia 12, and AtomUI (Ant Design)** for Windows and macOS.

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Avalonia + AtomUI](https://img.shields.io/badge/UI-Avalonia%2012%20%2B%20AtomUI-1677FF)](https://github.com/AtomUI/AtomUI)
[![Platform](https://img.shields.io/badge/Platform-Windows%20%7C%20macOS-176548)](#platform-support)
[![Privacy](https://img.shields.io/badge/Audio-100%25%20Local%20VAD-2E8B57)](#privacy)

[简体中文](README.md) · **English**

[Download for Windows or macOS](https://github.com/NaChoFan/PassVibe/releases/latest)

</div>

---

## 🎵 For Everyone Who Loves Music

Whether you're coding, working, or just zoning out, music keeps the flow alive.

Interruptions happen anyway—a sudden call, a quick meeting, or a voice chat with ChatGPT or Claude. Stopping what you're doing to manually pause your music, respond, and hit play again breaks the mood every time.

**PassVibe** keeps it simple: when a voice comes in, it gently turns your music down; when things quiet down, the music fades right back in. No pausing, no switching windows—respond to the world without losing your rhythm.

---

## 🚀 Key Features

- **🎯 Three Built-in Presets & Instant Apply**: Out-of-the-box presets (**Recommended 25%**, **Gentle 45%**, **Focus 10%**) with immediate live application and one-click reset to defaults. Advanced tuning sliders and manual device overrides stay neatly collapsed until needed.
- **🧠 100% Local On-Device VAD**: Uses `sherpa-onnx` + `Silero VAD` purely in memory — **no recordings, no transcription, no cloud requests**.
- **🎧 Bluetooth Headphone Quality Protection**: Inspects hardware transport chains (Windows PnP / macOS CoreAudio) to prefer built-in or wired USB microphones automatically, avoiding Bluetooth HFP/HSP profile degradation.
- **🤝 Baseline-Safe Volume Leasing**: If you manually change your music volume while ducking is active, PassVibe yields immediately and adopts your new level as the baseline for the next turn.
- **🖥️ Modern Cross-Platform Desktop UI**: Built with **Avalonia 12 + AtomUI (Ant Design)** with native tray/menu bar integration and optional silent login startup on Windows.

---

## Screenshots

Choose a ducking preset in the settings window or expand the tuning controls to adjust how long the music stays quiet and how quickly it returns.

![PassVibe on Windows showing three ducking presets, audio sources, and the login startup toggle](assets/screenshots/settings-content.png)

After hiding the window, right-click the tray icon to pause ducking, reopen settings, or quit.

![Windows tray menu with Open settings, Pause ducking, and Quit](assets/screenshots/tray-menu.png)

---

## 💻 Platform Support

| Feature | Windows (`win-x64`) | macOS (`osx-arm64` / `osx-x64`) |
| :--- | :--- | :--- |
| **Audio Engine** | WASAPI + Process Loopback + Local Silero VAD | CoreAudio + AudioQueue + Local Silero VAD |
| **Auto-Detected Voice Apps** | Codex, ChatGPT, Claude, WeChat, WeCom, Tencent Meeting, Teams, Zoom | Codex, ChatGPT, Claude, WeChat, WeCom, Tencent Meeting, Teams, Zoom, FaceTime |
| **Auto Per-App Players** | QQMusic, NetEase Cloud Music, Spotify, foobar2000, AIMP, MusicBee, VLC, MPV, PotPlayer, etc. | Apple Music, Spotify, VLC (per-app AppleScript control) |
| **Config Location** | `%LOCALAPPDATA%\PassVibe\settings.json` | `~/Library/Application Support/PassVibe/settings.json` |

---

## Updates

Use the manual check button at the bottom of Settings or click the version at the top. Results appear above the status bar. By default, PassVibe checks for a stable GitHub release about eight seconds after startup and every 24 hours while running. Manual checks still work with automatic checks turned off. Downloads require your confirmation.

On Windows x64, keep the self-contained release in its own `PassVibe` folder. The download and restart button verifies the size, GitHub SHA-256 digest and assembly version before restoring media volume and exiting. The previous folder remains beside the new one as `PassVibe.backup-<timestamp>`. The helper attempts to roll back if the new process exits within five seconds. You can remove the backup after verifying the update.

Use the GitHub release page for macOS, nonstandard installations, missing digests, or the first upgrade from v1.0.1.

## 🛠️ Build & Test from Source

Requires [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
# Build
dotnet build .\src\PassVibe\PassVibe.csproj -c Release

# Run tests
dotnet test .\tests\PassVibe.Tests\PassVibe.Tests.csproj -c Release

# Publish Windows (x64)
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r win-x64 --self-contained false -o .\publish\win-x64

# Publish macOS (Apple Silicon / Intel)
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r osx-arm64 --self-contained false -o .\publish\osx-arm64
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r osx-x64 --self-contained false -o .\publish\osx-x64
```

Read-only device diagnostics (does not open microphones or touch session volumes):

```powershell
PassVibe --probe .\audio-probe.json
```

---

## 🔒 Privacy

All audio processing runs locally in RAM. The local `settings.json` contains device identifiers, ducking parameters and the automatic update check preference. Update requests contain no audio or settings.

## Project License

PassVibe's original code is available under the [MIT License](LICENSE). The third-party components and model below retain their respective licenses.

## 🙏 Third-Party Components and Licenses

Thank you to the authors, maintainers, and contributors of these projects. Your code and models let PassVibe recognize speech on the device, turn down a single player, and bring the music back as the conversation ends. Your documentation and examples helped us put those pieces together.

| Component | Role in PassVibe | License |
| --- | --- | --- |
| [Avalonia UI 12.1.6](https://github.com/AvaloniaUI/Avalonia) | Settings window and system tray on Windows and macOS | [MIT](https://github.com/AvaloniaUI/Avalonia/blob/cf8e564674700348947e93ab19105f27afe859a9/licence.md) |
| [AtomUI 6.3.0](https://github.com/AtomUI/AtomUI) | Desktop controls and the Ant Design theme | [LGPL v3](licenses/AtomUI-LICENSE.txt) |
| [NAudio 2.2.1](https://github.com/naudio/NAudio/tree/v2.2.1) | Windows WASAPI capture, audio session control, and PCM buffering | [MIT](licenses/NAudio-LICENSE.txt) |
| [sherpa-onnx 1.13.8](https://github.com/k2-fsa/sherpa-onnx/tree/v1.13.8) | Runs voice activity detection locally | [Apache 2.0](licenses/sherpa-onnx-LICENSE.txt) |
| [ONNX Runtime 1.28.2](https://github.com/microsoft/onnxruntime) | Model inference for sherpa-onnx | [MIT](licenses/ONNX-Runtime-LICENSE.txt) · [Third-party notices](https://github.com/microsoft/onnxruntime/blob/main/ThirdPartyNotices.txt) |
| [Silero VAD](https://github.com/snakers4/silero-vad) | Detects speech in audio frames | [MIT](licenses/Silero-VAD-LICENSE.txt) |

The bundled `silero_vad.onnx` comes from the [sherpa-onnx model release](https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/silero_vad.onnx). Its SHA-256 is `9E2449E1087496D8D4CABA907F23E0BD3F78D91FA552479BB9C23AC09CBB1FD6`.

Thanks also to Microsoft for the [Application Loopback sample](https://learn.microsoft.com/samples/microsoft/windows-classic-samples/applicationloopbackaudio-sample/), which guided the audio format and activation parameters for Windows process capture.
