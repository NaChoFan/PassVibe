using PassVibe.Audio.Control;
using PassVibe.Audio.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PassVibe.Tests.Control;

[TestClass]
public sealed class DuckingTests
{
    /// <summary>验证交替说话延长保持期，之后以指定时长平滑恢复。</summary>
    [TestMethod]
    public void AlternatingSpeechHoldsAndFades()
    {
        var gate = new DuckEnvelope();
        gate.Reset(0);
        gate.Tick(16, true, 0.25, 400, 500);
        Assert.IsTrue(gate.Gain < 1 && gate.Gain > 0.25);
        gate.Tick(50, false, 0.25, 400, 500);
        gate.Tick(100, false, 0.25, 400, 500);
        gate.Tick(200, true, 0.25, 400, 500);
        for (var now = 225; now <= 450; now += 25)
        {
            gate.Tick(now, false, 0.25, 400, 500);
        }

        Assert.AreEqual(0.25, gate.Gain, 0.0001);
        gate.Tick(500, false, 0.25, 400, 500);
        gate.Tick(545, false, 0.25, 400, 500);
        gate.Tick(590, false, 0.25, 400, 500);
        gate.Tick(635, false, 0.25, 400, 500);
        Assert.IsTrue(gate.Gain > 0.25 && gate.Gain < 1);
        for (var now = 651; now <= 1200; now += 16)
        {
            gate.Tick(now, false, 0.25, 400, 500);
        }

        Assert.AreEqual(1, gate.Gain, 0.0001);
    }

    /// <summary>验证语音抖动和短恢复曲线在正常节拍下有平滑连续的增量。</summary>
    [TestMethod]
    public void ShortRecoveryStaysSmoothAcrossPausesAndNewSpeech()
    {
        var envelope = new DuckEnvelope();
        envelope.Reset(0);
        for (var time = 16; time <= 96; time += 16)
        {
            envelope.Tick(time, true, .1, 150, 200);
        }

        Assert.AreEqual(.1, envelope.Gain, .0001);
        for (var time = 112; time <= 240; time += 16)
        {
            envelope.Tick(time, false, .1, 150, 200);
            Assert.AreEqual(.1, envelope.Gain, .0001);
        }

        var previous = envelope.Gain;
        for (var time = 256; time <= 320; time += 16)
        {
            envelope.Tick(time, false, .1, 150, 200);
            Assert.IsTrue(envelope.Gain - previous is > 0 and < .12);
            previous = envelope.Gain;
        }

        envelope.Tick(336, true, .1, 150, 200);
        Assert.IsTrue(envelope.Gain < previous && envelope.Gain > .1);
        for (var time = 352; time <= 720; time += 16)
        {
            envelope.Tick(time, false, .1, 150, 200);
        }

        Assert.AreEqual(1, envelope.Gain, .0001);
    }

    /// <summary>验证长时间漏采样不会耗尽当前保持期，恢复中再卡顿时也只推进一个有限步长。</summary>
    [TestMethod]
    public void DelayedTicksDoNotJumpToFullVolumeBetweenWords()
    {
        var envelope = new DuckEnvelope();
        envelope.Reset(0);
        envelope.Tick(32, true, 0.2, 150, 200);
        envelope.Tick(64, true, 0.2, 150, 200);
        envelope.Tick(96, true, 0.2, 150, 200);
        Assert.AreEqual(0.2, envelope.Gain, 0.0001);

        envelope.Tick(1000, false, 0.2, 150, 200);
        Assert.IsTrue(envelope.IsHolding);
        Assert.AreEqual(0.2, envelope.Gain, 0.0001);
        envelope.Tick(1050, false, 0.2, 150, 200);
        envelope.Tick(1100, false, 0.2, 150, 200);
        envelope.Tick(2000, false, 0.2, 150, 200);
        Assert.AreEqual(0.325, envelope.Gain, 0.0001);

        envelope.Tick(2016, true, 0.2, 150, 200);
        Assert.IsTrue(envelope.Gain is > 0.2 and < 0.325);

        for (var now = 2032; now <= 2450; now += 16)
        {
            envelope.Tick(now, false, 0.2, 150, 200);
        }

        Assert.AreEqual(1, envelope.Gain, 0.0001);
    }

    /// <summary>验证语音首帧不会把之前的静音计入降音，后续晚到的节拍能到达目标。</summary>
    [TestMethod]
    public void AttackUsesActualTimeAfterSpeechStarts()
    {
        var envelope = new DuckEnvelope();
        envelope.Reset(0);
        envelope.Tick(200, true, 0.2, 150, 200);
        Assert.IsTrue(envelope.Gain is > 0.2 and < 1);

        envelope.Tick(280, true, 0.2, 150, 200);
        Assert.AreEqual(0.2, envelope.Gain, 0.0001);
    }

    /// <summary>确认暂停后立即丢弃当前渐变和停顿延迟。</summary>
    [TestMethod]
    public void ResetReleasesEnvelope()
    {
        var gate = new DuckEnvelope();
        gate.Tick(100, true, 0.25, 400, 500);
        gate.Reset(110);
        gate.Tick(125, false, 0.25, 400, 500);
        Assert.AreEqual(1, gate.Gain, 0.0001);
    }

    /// <summary>验证下降以原会话音量为基准，不叠乘，并可随时释放。</summary>
    [TestMethod]
    public void VolumeUsesOriginalBaseline()
    {
        var session = new TestVolume();
        var lease = new VolumeLease();
        lease.Apply(session, 0.5);
        lease.Apply(session, 0.25);
        Assert.AreEqual(0.2f, session.Volume, 0.0001f);
        lease.Restore(session);
        Assert.AreEqual(0.8f, session.Volume, 0.0001f);
        Assert.IsFalse(lease.HasWrite);
    }

    /// <summary>验证界面外移动滑块后让出当前轮，下一轮以用户设置的值为准。</summary>
    [TestMethod]
    public void ManualChangeWinsAndBecomesNextBaseline()
    {
        var session = new TestVolume();
        var lease = new VolumeLease();
        lease.Apply(session, 0.2);
        session.Volume = 0.55f;
        lease.Apply(session, 0.4);
        lease.Apply(session, 0.15);
        Assert.AreEqual(0.55f, session.Volume, 0.0001f);
        lease.Restore(session);
        lease.Apply(session, 0.2);
        Assert.AreEqual(0.11f, session.Volume, 0.0001f);
        lease.Restore(session);
        Assert.AreEqual(0.55f, session.Volume, 0.0001f);
    }

    /// <summary>验证停止与外部音量更改同时发生时，原始音量不会盖掉手动更改。</summary>
    [TestMethod]
    public void StopDoesNotOverwriteUnobservedManualChange()
    {
        var session = new TestVolume();
        var lease = new VolumeLease();
        lease.Apply(session, 0.2);
        session.Volume = 0.71f;
        lease.Restore(session);
        Assert.AreEqual(0.71f, session.Volume, 0.0001f);
    }

    /// <summary>验证明确选择整个同一应用时，与其下任何选定助手会话互斥。</summary>
    [TestMethod]
    public void RejectsOverlappingAppAndSession()
    {
        var app = new AudioChoice("app:ONE", "应用");
        var session = new AudioChoice("session:one", "会话", app.Key);
        Assert.IsNotNull(new DuckingSettings(Assistant: session, Music: app).Validate());
        Assert.IsNotNull(new DuckingSettings(Assistant: session, Music: session).Validate());
        Assert.IsNull(new DuckingSettings(Music: app).Validate());
    }
}
