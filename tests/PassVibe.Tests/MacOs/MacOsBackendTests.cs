using PassVibe.Audio.Detection;
using PassVibe.Audio.MacOs;
using PassVibe.Audio.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PassVibe.Tests.MacOs;

[TestClass]
public sealed class MacOsBackendTests
{
    /// <summary>验证 macOS CoreAudio 传输类型正确映射为实体、蓝牙与虚拟设备，且自动路由避开蓝牙输入。</summary>
    [TestMethod]
    public void CoreAudioTransportClassificationProtectsBluetoothHeadsets()
    {
        Assert.AreEqual(InputTransport.InternalOrUsb, MacOsInputDevice.ClassifyTransport(CoreAudioInterop.TransportBuiltIn));
        Assert.AreEqual(InputTransport.InternalOrUsb, MacOsInputDevice.ClassifyTransport(CoreAudioInterop.TransportUsb));
        Assert.AreEqual(InputTransport.Bluetooth, MacOsInputDevice.ClassifyTransport(CoreAudioInterop.TransportBluetooth));
        Assert.AreEqual(InputTransport.Bluetooth, MacOsInputDevice.ClassifyTransport(CoreAudioInterop.TransportBluetoothLe));
        Assert.AreEqual(InputTransport.Software, MacOsInputDevice.ClassifyTransport(CoreAudioInterop.TransportVirtual));

        MacOsInputDevice[] devices =
        [
            new(1, "airpods", "AirPods Pro", InputTransport.Bluetooth, IsDefault: true, IsRunningSomewhere: false),
            new(2, "macbook-mic", "MacBook Pro Microphone", InputTransport.InternalOrUsb, IsDefault: false, IsRunningSomewhere: false),
            new(3, "blackhole", "BlackHole 2ch Virtual", InputTransport.Software, IsDefault: false, IsRunningSomewhere: false)
        ];
        var choices = MacOsDeviceCatalog.ToMicrophoneChoices(devices);
        var auto = MicrophoneRouting.Choose(choices, [], "airpods", "airpods", "airpods");

        Assert.AreEqual("macbook-mic", auto.EndpointId);
        Assert.IsTrue(auto.IsPhysicalInput);
        Assert.IsFalse(choices.Single(x => x.Key == "airpods").IsPhysicalInput);
        Assert.IsTrue(choices.Single(x => x.Key == "airpods").RequiresExplicitCapture);
    }

    /// <summary>验证 macOS 进程扫描能识别常见 AI 语音助手、会议应用与桌面媒体播放器。</summary>
    [TestMethod]
    public void RunningProcessMatchingIdentifiesVoiceAppsAndPlayers()
    {
        var (voiceApps, players) = MacOsDeviceCatalog.MatchRunningApplications(
            ["ChatGPT", "WeChat", "Spotify", "Music", "QQMusic", "Finder"]);

        CollectionAssert.AreEquivalent(new[] { "ChatGPT", "微信" }, voiceApps.Select(x => x.Name).ToArray());
        Assert.IsFalse(voiceApps.Single(x => x.Name == "ChatGPT").IsCall);
        Assert.IsTrue(voiceApps.Single(x => x.Name == "微信").IsCall);
        Assert.IsTrue(players.Single(x => x.Kind == MacOsPlayerKind.Spotify).SupportsPerAppVolume);
        Assert.IsTrue(players.Single(x => x.Kind == MacOsPlayerKind.AppleMusic).SupportsPerAppVolume);
        Assert.IsFalse(players.Single(x => x.Kind == MacOsPlayerKind.QqMusic).SupportsPerAppVolume);
    }

    /// <summary>验证 AppleScript 播放状态与音量输出按不同播放器量程准确归一化。</summary>
    [TestMethod]
    public void AppleScriptStateParserNormalizesMusicSpotifyAndVlcVolumes()
    {
        var music = MacOsPlayerController.ParseStateOutput(MacOsPlayerKind.AppleMusic, "true, 65");
        Assert.IsTrue(music.IsPlaying);
        Assert.AreEqual(0.65f, music.Volume!.Value, 0.001f);

        var vlc = MacOsPlayerController.ParseStateOutput(MacOsPlayerKind.Vlc, "false, 128");
        Assert.IsFalse(vlc.IsPlaying);
        Assert.AreEqual(0.5f, vlc.Volume!.Value, 0.001f);

        var invalid = MacOsPlayerController.ParseStateOutput(MacOsPlayerKind.Spotify, "");
        Assert.IsFalse(invalid.IsPlaying);
        Assert.IsNull(invalid.Volume);
    }
}
