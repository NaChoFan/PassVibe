using PassVibe.Audio.Detection;
using PassVibe.Audio.Models;
using PassVibe.Audio.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PassVibe.Tests.Detection;

[TestClass]
public sealed class AutomaticMusicTests
{
    /// <summary>验证自动模式允许空白手动目标，只把原生播放器映像作为候选。</summary>
    [TestMethod]
    public void DefaultSettingsAllowAutomaticPlayerWithoutManualSelection()
    {
        var settings = new DuckingSettings();
        Assert.IsNull(settings.Validate());
        Assert.IsTrue(settings.EnabledOnLaunch);
        Assert.IsTrue(AutomaticMusicTarget.IsKnownPlayer("QQMusic.exe"));
        Assert.IsTrue(AutomaticMusicTarget.IsKnownPlayer("foobar2000.exe"));
        Assert.IsFalse(AutomaticMusicTarget.IsKnownPlayer("ChatGPT.exe"));
        Assert.IsFalse(AutomaticMusicTarget.IsKnownPlayer("Chrome.exe"));
        Assert.IsFalse(AutomaticMusicTarget.IsKnownPlayer("Weixin.exe"));
        Assert.IsFalse(AutomaticMusicTarget.IsKnownPlayer("douyin.exe"));
        Assert.IsFalse(AutomaticMusicTarget.IsKnownPlayer("PassVibe.exe"));
    }

    /// <summary>验证目标须先稳定出声、在降音及普通播放间隙保持原会话，随后才能切换。</summary>
    [TestMethod]
    public void PlaybackBedStaysLockedWhileAttenuatedAndThroughShortGaps()
    {
        var current = Candidate("QQMusic");
        var other = Candidate("VLC");
        var target = new AutomaticMusicTarget();
        Assert.IsNull(target.Select(0, [new(current, false)], false));
        Assert.IsNull(target.Select(20, [new(current, true)], false));
        Assert.IsNull(target.Select(250, [new(current, true)], false));
        Assert.AreEqual(current, target.Select(360, [new(current, true)], false));
        Assert.AreEqual(current, target.Select(1000, [new(current, false), new(other, true)], false));
        Assert.AreEqual(current, target.Select(5000, [new(current, false), new(other, true)], true));
        Assert.AreEqual(current, target.Select(7250, [new(current, false), new(other, true)], false));
        Assert.IsNull(target.Select(8250, [new(current, false), new(other, true)], false));
        Assert.AreEqual(other, target.Select(8600, [new(current, false), new(other, true)], false));
    }

    /// <summary>验证两个未锁定的播放器同时出声时不进行猜测，播放退出后释放旧目标。</summary>
    [TestMethod]
    public void ConcurrentUnassignedPlayersDoNotProduceAnAutomaticTarget()
    {
        var first = Candidate("QQMusic");
        var second = Candidate("VLC");
        var target = new AutomaticMusicTarget();
        Assert.IsNull(target.Select(100, [new(first, true), new(second, true)], false));
        Assert.IsTrue(target.IsAmbiguous);
        Assert.IsNull(target.Select(200, [new(first, true)], false));
        Assert.AreEqual(first, target.Select(550, [new(first, true)], false));
        Assert.IsNull(target.Select(600, [], true));
    }

    /// <summary>验证正在通话的蓝牙输入以及虚拟默认输入都不会覆盖 Windows 当前的实体默认输入。</summary>
    [TestMethod]
    public void AutomaticMicUsesSafeWindowsDefaultAndNeverFollowsBluetooth()
    {
        var inputs = new AudioChoice[]
        {
            new("cable", "CABLE Output"),
            new("intel", "麦克风阵列", IsPhysicalInput: true),
            new("beats", "Beats Studio Buds", RequiresExplicitCapture: true),
            new("usb", "有线 USB 麦克风", IsPhysicalInput: true)
        };
        Assert.IsFalse(MicrophoneRouting.IsPhysicalInput(InputTransport.Software, 4, "麦克风阵列", "网易虚拟音频设备"));
        Assert.IsFalse(MicrophoneRouting.IsPhysicalInput(InputTransport.Bluetooth, 5, "Beats", "Headset"));
        Assert.IsFalse(MicrophoneRouting.IsPhysicalInput(InputTransport.Unknown, 4, "不明确的麦克风", ""));
        Assert.IsTrue(MicrophoneRouting.IsPhysicalInput(InputTransport.InternalOrUsb, 4, "麦克风阵列", "英特尔智音技术"));
        Assert.AreEqual("intel", MicrophoneRouting.Choose(inputs, ["beats", "usb"], "intel", "beats", "usb").EndpointId);
        Assert.AreEqual("usb", MicrophoneRouting.Choose(inputs, ["usb"], "cable", "beats", "cable").EndpointId);
        Assert.IsNull(MicrophoneRouting.Choose([inputs[0], inputs[2]], ["beats"], "cable", "beats", "cable").EndpointId);
        Assert.IsNull(MicrophoneRouting.ResolveCaptureEndpoint(inputs[2], allowExplicitInput: false));
        Assert.AreEqual("beats", MicrophoneRouting.ResolveCaptureEndpoint(inputs[2], allowExplicitInput: true));
        Assert.IsNull(MicrophoneRouting.ResolveCaptureEndpoint(new("default", "不完整自动选项", EndpointId: "beats"), true));
    }

    /// <summary>验证同一 QQ 音乐应用同时有虚拟线和耳机时，实际出声的端点成为唯一受控会话。</summary>
    [TestMethod]
    public void AutomaticTargetMatchesAudibleEndpointWithinOnePlayer()
    {
        var virtualLine = Candidate("QQMusic") with { Instance = "qq-cable", Device = "CABLE Input" };
        var headphones = Candidate("QQMusic") with { Instance = "qq-beats", Device = "Beats Studio Buds" };
        var selector = new AutomaticMusicTarget();
        Assert.IsNull(selector.Select(100, [new(virtualLine, false), new(headphones, true)], false));
        Assert.AreEqual(headphones, selector.Select(450, [new(virtualLine, false), new(headphones, true)], false));
    }

    /// <summary>建立纯身份识别测试会话，不访问用户的 Windows 播放滑块。</summary>
    /// <param name="name">被引用的模拟播放器。</param>
    /// <returns>具有独立实例身份的模拟会话对象。</returns>
    private static PlaybackSession Candidate(string name) =>
        new(name, "session:" + name, "app:" + name, name, "隔离输出", 14, null!);
}
