using PassVibe.Audio.Detection;
using PassVibe.Audio.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PassVibe.Tests.Detection;

[TestClass]
public sealed class ConversationTests
{
    /// <summary>播放音乐、语音软件后台驻留、单独的录音或静默播放不能打开工具话筒。</summary>
    [TestMethod]
    public void MusicOrIdleCommunicationsProcessesCannotOpenMicrophone()
    {
        var gate = new ConversationGate();
        Assert.AreEqual(0, gate.Update(0, []).Length);
        Assert.AreEqual(0, gate.Update(500, [new(7, false, true, true)]).Length);
        Assert.AreEqual(0, gate.Update(1500, [new(7, true, false, false)]).Length);
        Assert.AreEqual(0, gate.Update(3000, [new(7, true, true, false)]).Length);
        Assert.AreEqual(0, gate.Update(4500, [new(7, false, true, false)]).Length);
    }

    /// <summary>先启动工具也保持麦克风关闭，直到其它应用真实录音、对端说话且通过启动等待。</summary>
    [TestMethod]
    public void VoiceStartupGraceAndConversationExitGateTheLocalMic()
    {
        var gate = new ConversationGate();
        Assert.AreEqual(0, gate.Update(0, []).Length);
        Assert.AreEqual(0, gate.Update(200, [new(4, true, true, false)]).Length);
        Assert.AreEqual(0, gate.Update(320, [new(4, true, true, true)]).Length);
        CollectionAssert.AreEqual(new uint[] { 4 }, gate.Update(450, [new(4, true, true, false)]));
        Assert.AreEqual(0, gate.Update(600, [new(4, false, true, false)]).Length);
        Assert.AreEqual(0, gate.Update(850, [new(4, true, true, false)]).Length);
    }

    /// <summary>可信应用成对启动录音和播放后，无需对端先发声。双方静默时保留已建立会话。</summary>
    [TestMethod]
    public void EstablishedDuplexCallAllowsLocalFirstSpeakerAndLaterTurn()
    {
        var gate = new ConversationGate();
        Assert.AreEqual(0, gate.Update(0, [new(4, false, false, false)]).Length);
        Assert.AreEqual(0, gate.Update(200, [new(4, true, false, false)]).Length);
        Assert.AreEqual(0, gate.Update(300, [new(4, true, true, false, TrustedRenderStart: 300)]).Length);
        CollectionAssert.AreEqual(new uint[] { 4 }, gate.Update(450, [new(4, true, true, false, TrustedRenderStart: 300)]));
        CollectionAssert.AreEqual(new uint[] { 4 }, gate.Update(4500, [new(4, true, true, false)]));
        Assert.AreEqual(0, gate.Update(4600, [new(4, false, true, false)]).Length);
    }

    /// <summary>腾讯会议已经打开双向音频时允许己方先说，单独播放、单独录音和其他应用的录音不能确认通话。</summary>
    [TestMethod]
    public void TencentMeetingAllowsLocalFirstSpeakerWithExistingDuplexAudio()
    {
        var tree = new ProcessTree(new Dictionary<uint, ProcessEntry>
        {
            [60] = new() { ExecutableName = "WeMeetApp.exe" },
            [61] = new() { ExecutableName = "wemeetapp.exe", ParentId = 60 },
            [62] = new() { ExecutableName = "wemeetapp.exe", ParentId = 60 },
            [70] = new() { ExecutableName = "WeMeetApp.exe" }
        });
        var output = new PlaybackSession("meeting", "session:meeting", null, "腾讯会议", "耳机", 61, null!);
        Assert.AreEqual(0, AutomaticSourcePlan.Resolve(tree, [output], [70]).Sources.Length);
        var source = AutomaticSourcePlan.Resolve(tree, [output], [62]).Sources.Single();
        var gate = new ConversationGate();
        var duplex = new ConversationEvidence(source.Owner, source.HasRecording, true, false,
            TrustedRenderStart: 10, ConfirmsCallWithActiveDuplex: source.ConfirmsCallWithActiveDuplex);

        Assert.IsEmpty(gate.Update(1000, [duplex with { HasRecording = false }]));
        Assert.IsEmpty(gate.Update(2000, [duplex with { HasActiveRender = false }]));
        Assert.IsEmpty(gate.Update(2200, [duplex]));
        CollectionAssert.AreEqual(new uint[] { 60 }, gate.Update(2300, [duplex]));
        Assert.IsTrue(source.AllowsPeakDetection(nativeSettled: true, conversationConfirmed: true));
        Assert.IsFalse(source.AllowsPeakDetection(nativeSettled: true, conversationConfirmed: false));
        Assert.IsEmpty(gate.Update(2500, [duplex with { HasRecording = false }]));
    }

    /// <summary>企业微信内置会议单独关联麦克风和播放，己方先开口时无需等待企业微信其他会话或对端发声。</summary>
    [TestMethod]
    public void EmbeddedTencentMeetingOwnsItsRecordingAndPlayback()
    {
        var tree = new ProcessTree(new Dictionary<uint, ProcessEntry>
        {
            [70] = new() { ExecutableName = "WXWork.exe" },
            [71] = new() { ExecutableName = "wwmapp.exe", ParentId = 70 },
            [72] = new() { ExecutableName = "wwmapp.exe", ParentId = 71 },
            [73] = new() { ExecutableName = "wwmapp.exe", ParentId = 70 }
        });
        var weCom = new PlaybackSession("wecom", "session:wecom", null, "企业微信", "耳机", 70, null!);
        var meeting = new PlaybackSession("meeting", "session:meeting", null, "会议", "耳机", 72, null!);
        var otherMeeting = meeting with { Instance = "other", ProcessId = 73 };

        var plan = AutomaticSourcePlan.Resolve(tree, [weCom, meeting, otherMeeting], [72]);
        var source = plan.Sources.Single();
        Assert.AreSame(meeting, source.Session);
        Assert.AreEqual("腾讯会议", source.Name);
        Assert.AreEqual(71u, source.Owner);
        Assert.IsTrue(source.HasRecording);
        StringAssert.Contains(plan.Description, "腾讯会议（有麦克风会话）");
        Assert.IsTrue(plan.Protected.Contains(weCom.Instance));
        Assert.IsTrue(plan.Protected.Contains(otherMeeting.Instance));

        var gate = new ConversationGate();
        var signal = new ConversationEvidence(source.Owner, source.HasRecording, true, false,
            ConfirmsCallWithActiveDuplex: source.ConfirmsCallWithActiveDuplex);
        Assert.IsEmpty(gate.Update(1000, [signal]));
        CollectionAssert.AreEqual(new uint[] { 71 }, gate.Update(1250, [signal]));
        Assert.IsTrue(source.AllowsPeakDetection(nativeSettled: true, conversationConfirmed: true));
    }

    /// <summary>准确归属的通讯类会话允许己方先说，历史常驻播放和不同进程的通知无效。</summary>
    [TestMethod]
    public void OperatingSystemCommunicationProofIsScopedToTheCallOwner()
    {
        var gate = new ConversationGate();
        var ownRecordingOldOutput = new ConversationEvidence(4, true, true, false, TrustedRenderStart: 10);
        var otherApplication = new ConversationEvidence(8, false, true, false, IsCommunicationsStream: true);
        Assert.AreEqual(0, gate.Update(1800, [ownRecordingOldOutput, otherApplication]).Length);
        Assert.AreEqual(0, gate.Update(2200, [ownRecordingOldOutput, otherApplication]).Length);
        CollectionAssert.AreEqual(new uint[] { 4 }, gate.Update(2220,
            [ownRecordingOldOutput with { IsCommunicationsStream = true }, otherApplication]));
        Assert.AreEqual(0, gate.Update(2340, [ownRecordingOldOutput with { HasRecording = false }]).Length);
    }

    /// <summary>确认企业微信只用自己的独立双向会话确认通话，已有播放流时也能检测己方先开口。</summary>
    [TestMethod]
    public void WeComNeedsItsOwnRecordingAndAnIndependentOutput()
    {
        var tree = new ProcessTree(new Dictionary<uint, ProcessEntry>
        {
            [70] = new() { ExecutableName = "WXWork.exe" },
            [71] = new() { ExecutableName = "msedgewebview2.exe", ParentId = 70 },
            [80] = new() { ExecutableName = "QQMusic.exe" }
        });
        var voice = new PlaybackSession("wecom", "session:wecom", null, "企业微信", "耳机", 71, null!);
        var shared = voice with { Instance = "shared", SessionKey = "session:shared", HasSingleOwner = false };
        Assert.AreEqual(0, AutomaticSourcePlan.Resolve(tree, [voice], [80]).Sources.Length);
        Assert.AreEqual(0, AutomaticSourcePlan.Resolve(tree, [shared], [70]).Sources.Length);
        var paired = AutomaticSourcePlan.Resolve(tree, [voice, shared], [70]);
        var source = paired.Sources.Single();
        Assert.AreEqual("企业微信", source.Name);
        Assert.IsTrue(source.HasRecording);
        Assert.IsTrue(paired.Protected.Contains(shared.Instance));
        Assert.IsTrue(paired.Protected.Contains(voice.Instance));

        var gate = new ConversationGate();
        var duplex = new ConversationEvidence(source.Owner, source.HasRecording, true, false,
            TrustedRenderStart: 100, ConfirmsCallWithActiveDuplex: source.ConfirmsCallWithActiveDuplex);
        Assert.IsEmpty(gate.Update(2000, [duplex with { HasActiveRender = false }]));
        Assert.IsEmpty(gate.Update(2100, [duplex]));
        CollectionAssert.AreEqual(new uint[] { 70 }, gate.Update(2250, [duplex]));
        Assert.IsEmpty(gate.Update(2500, [duplex with { HasRecording = false }]));
    }

    /// <summary>验证启动峰值只接受持续活动，普通短提示音无法通过。</summary>
    [TestMethod]
    public void StartupPeakHandlesShortSpeechWithoutSingleNotificationPulse()
    {
        var gate = new PeakGate(125);
        for (var i = 0; i <= 64; i += 16)
        {
            Assert.IsFalse(gate.Tick(i, true));
        }

        Assert.IsFalse(gate.Tick(170, false));
        for (var i = 200; i <= 312; i += 16)
        {
            Assert.IsFalse(gate.Tick(i, true));
        }

        Assert.IsTrue(gate.Tick(328, true));
    }
}
