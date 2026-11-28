using PassVibe.Audio.Detection;
using PassVibe.Audio.Models;
using PassVibe.Audio.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PassVibe.Tests.Detection;

[TestClass]
public sealed class SourceTests
{
    /// <summary>确认微信和会议需要同一桌面应用实例的麦克风会话，助手语音可单独回录，支付宝不自动入选。</summary>
    [TestMethod]
    public void CallMediaNeedsPairedCaptureAndAlipayIsExcluded()
    {
        var tree = new ProcessTree(new Dictionary<uint, ProcessEntry>
        {
            [1] = new() { ExecutableName = "Weixin.exe" },
            [2] = new() { ExecutableName = "ms-teams.exe" },
            [3] = new() { ExecutableName = "msedgewebview2.exe", ParentId = 2 },
            [4] = new() { ExecutableName = "Codex.exe" },
            [5] = new() { ExecutableName = "Alipay.exe" },
            [6] = new() { ExecutableName = "chrome.exe", ParentId = 4 },
            [7] = new() { ExecutableName = "wemeetapp.exe" },
            [8] = new() { ExecutableName = "Zoom.exe" }
        });
        PlaybackSession[] sessions = [Session(1), Session(3), Session(4), Session(5), Session(6), Session(7), Session(8)];
        var plan = AutomaticSourcePlan.Resolve(tree, sessions, [2, 5, 7]);
        CollectionAssert.AreEquivalent(new[] { "Teams", "Codex", "腾讯会议" }, plan.Sources.Select(x => x.Name).ToArray());
        Assert.IsTrue(plan.Sources.Single(x => x.Name == "Teams").IsCall);
        Assert.IsFalse(plan.Sources.Single(x => x.Name == "Codex").HasRecording);
        Assert.IsTrue(plan.Protected.Contains("instance-1"));
        Assert.IsFalse(plan.Protected.Contains("instance-5"));
        Assert.IsFalse(plan.Protected.Contains("instance-6"));
        Assert.IsTrue(plan.Protected.Contains("instance-8"));
    }

    /// <summary>精确会话标识遇到重名实例时不扩大范围，应用选项必须明确选择才覆盖多个实例。</summary>
    [TestMethod]
    public void ExactChoiceDoesNotExpandWithAmbiguousInstances()
    {
        var first = Session(1);
        var second = Session(2) with { SessionKey = first.SessionKey, AppKey = first.AppKey };
        Assert.AreEqual(0, AudioCatalog.Select(new AudioChoice(first.SessionKey, "会话"), [first, second]).Length);
        Assert.AreEqual(2, AudioCatalog.Select(new AudioChoice(first.AppKey!, "应用"), [first, second]).Length);
        Assert.AreEqual(second, AudioCatalog.Select(new AudioChoice("instance:" + second.Instance, "实例"), [first, second]).Single());
    }

    /// <summary>峰值降级要求持续活动，短通知被过滤，持续活动才触发。</summary>
    [TestMethod]
    public void PeakFallbackRejectsShortNotification()
    {
        var gate = new PeakGate();
        for (var now = 0; now < 140; now += 35)
        {
            Assert.IsFalse(gate.Tick(now, true));
        }

        Assert.IsFalse(gate.Tick(250, false));
        for (var now = 300; now < 545; now += 35)
        {
            Assert.IsFalse(gate.Tick(now, true));
        }

        Assert.IsTrue(gate.Tick(545, true));
        Assert.IsFalse(gate.Tick(650, false));
    }

    /// <summary>验证模型已就绪时，只有已确认通话的已知助手能用持续电平补足短词。</summary>
    [TestMethod]
    public void ReadyModelKeepsPeakDetectionForConfirmedAssistants()
    {
        var assistant = new ResolvedAudioSource(Session(1), "ChatGPT", false, 1, true);
        Assert.IsTrue(assistant.AllowsPeakDetection(nativeSettled: false, conversationConfirmed: false));
        Assert.IsTrue(assistant.AllowsPeakDetection(nativeSettled: true, conversationConfirmed: true));
        Assert.IsFalse(assistant.AllowsPeakDetection(nativeSettled: true, conversationConfirmed: false));
        Assert.IsFalse((assistant with { HasRecording = false }).AllowsPeakDetection(nativeSettled: true, conversationConfirmed: true));
        Assert.IsFalse((assistant with { KnownApplication = false }).AllowsPeakDetection(nativeSettled: true, conversationConfirmed: true));
        Assert.IsFalse((assistant with { IsCall = true }).AllowsPeakDetection(nativeSettled: true, conversationConfirmed: true));
    }

    /// <summary>构造不接触 Windows 滑块的模拟播放会话。</summary>
    /// <param name="pid">供进程关系查找和比较的进程编号。</param>
    /// <returns>只提供身份属性的会话模型。</returns>
    private static PlaybackSession Session(uint pid) =>
        new($"instance-{pid}", $"session:{pid}", $"app:{pid}", $"进程 {pid}", "模拟设备", pid, null!);
}
