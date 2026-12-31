<div align="center">

# 🎧 PassVibe（通透律动）

**Talk clearly without breaking your rhythm.**

A cross-platform smart audio ducking utility built with **.NET 10, Avalonia 12, and AtomUI (Ant Design)** for Windows and macOS.

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Avalonia + AtomUI](https://img.shields.io/badge/UI-Avalonia%2012%20%2B%20AtomUI-1677FF)](https://github.com/AtomUI/AtomUI)
[![Platform](https://img.shields.io/badge/Platform-Windows%20%7C%20macOS-176548)](#platform-support)
[![Privacy](https://img.shields.io/badge/Audio-100%25%20Local%20VAD-2E8B57)](#privacy)
[![License: MITNC-1.0](https://img.shields.io/badge/License-MITNC--1.0-22C55E)](LICENSE)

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

Use **检查更新** beside the automatic update switch or click the version at the top of Settings. Results appear above the status bar. By default, PassVibe checks for a stable GitHub release about eight seconds after startup and every 24 hours while running. A manual check works even if automatic checks are off or still waiting for a connection. After a network failure, click **重新检查** to retry immediately. Downloads require confirmation.

**Windows x64 installer** — Run `PassVibe-<version>-win-x64-setup.exe` for a per-user install in `%LOCALAPPDATA%\Programs\PassVibe`. Launch from Start and uninstall from Installed apps. To switch from portable, quit the old copy from the tray first. Settings are shared and retained. Re-enable login startup in the new copy if needed. Use **下载并安装** for future upgrades. PassVibe checks the file size, GitHub SHA-256 digest, installer identity and version before handing off to Setup. Never replace the application executable with the installer.

**Windows x64 portable** — Extract all of `PassVibe-<version>-win-x64.zip` to its own `PassVibe` folder outside the install and settings directories. Users on v1.1.x can still click the version at the top to update via ZIP. **下载并重启** verifies the size, digest, layout and assembly version before replacing the folder. The helper retains a sibling backup and attempts rollback if the new process exits within five seconds.

Use the [latest release](https://github.com/NaChoFan/PassVibe/releases/latest) for macOS, nonstandard installations, missing digests or the first upgrade from v1.0.x. Choose osx-arm64 for Apple silicon or osx-x64 for Intel and move PassVibe.app to Applications. Checksums are in `SHA256SUMS.txt`. Windows packages are unsigned. Mac builds lack Developer ID signing and notarization.

## 🛠️ Build & Test from Source

Requires [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
# Build
dotnet build .\src\PassVibe\PassVibe.csproj -c Release

# Run tests
dotnet test .\tests\PassVibe.Tests\PassVibe.Tests.csproj -c Release

# Publish Windows (x64)
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64

# Publish macOS (Apple Silicon / Intel)
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r osx-arm64 --self-contained true -o .\publish\osx-arm64
dotnet publish .\src\PassVibe\PassVibe.csproj -c Release -r osx-x64 --self-contained true -o .\publish\osx-x64
```

Read-only device diagnostics (does not open microphones or touch session volumes):

```powershell
PassVibe --probe .\audio-probe.json
```

---

## 🔒 Privacy

All audio processing runs locally in RAM. The local `settings.json` contains device identifiers, ducking parameters and the automatic update check preference. Update requests contain no audio or settings.

## Project License

The original code of PassVibe is source-available under the [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE). Section 2 excludes Anthropic and other specified parties. See the license for the full terms of use, modification and redistribution. The third-party components and model below retain their respective licenses.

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
