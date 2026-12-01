using PassVibe.Audio.Models;
using PassVibe.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PassVibe.Tests.ViewModels;

[TestClass]
public sealed class SettingsViewModelTests
{
    /// <summary>验证视图模型默认载入推荐默认方案，切换三档预设及微调滑块后立即生效，并支持一键恢复默认。</summary>
    [TestMethod]
    public void PresetsAndSlidersApplyImmediatelyAndResetToDefault()
    {
        var engine = new FakeDuckingEngine();
        var vm = new SettingsViewModel(engine, null);

        Assert.IsTrue(vm.IsEnabled);
        Assert.IsTrue(vm.IsRecommendedPreset);
        Assert.IsFalse(vm.CanResetToDefault);
        Assert.AreEqual(25, engine.LastSettings!.RemainingPercent);
        Assert.AreEqual("默认方案", vm.PresetBadgeText);

        var before = engine.ConfigureCount;
        vm.SelectFocusCommand.Execute(null);
        Assert.IsTrue(vm.IsFocusPreset);
        Assert.IsTrue(vm.CanResetToDefault);
        Assert.AreEqual(10, engine.LastSettings.RemainingPercent);
        Assert.AreEqual(750, engine.LastSettings.HoldMilliseconds);
        Assert.IsGreaterThan(before, engine.ConfigureCount);

        vm.SelectGentleCommand.Execute(null);
        Assert.IsTrue(vm.IsGentlePreset);
        Assert.AreEqual(45, engine.LastSettings.RemainingPercent);
        Assert.AreEqual(800, engine.LastSettings.RestoreMilliseconds);

        vm.RemainingPercent = 33;
        Assert.IsTrue(vm.IsCustomPreset);
        Assert.AreEqual("自定义", vm.PresetBadgeText);
        Assert.AreEqual(33, engine.LastSettings.RemainingPercent);

        vm.ResetToDefaultCommand.Execute(null);
        Assert.IsTrue(vm.IsRecommendedPreset);
        Assert.IsFalse(vm.CanResetToDefault);
        Assert.AreEqual(25, engine.LastSettings.RemainingPercent);
        Assert.AreEqual(600, engine.LastSettings.HoldMilliseconds);
        Assert.AreEqual(650, engine.LastSettings.RestoreMilliseconds);
    }

    /// <summary>验证主开关立即暂停和恢复引擎，并且默认折叠高级面板、生成简洁状态胶囊。</summary>
    [TestMethod]
    public void MainSwitchAndCompactStatusChipsReflectEngineState()
    {
        var engine = new FakeDuckingEngine();
        var vm = new SettingsViewModel(engine, null);

        Assert.IsFalse(vm.IsDiagnosticsExpanded);
        Assert.IsFalse(vm.IsTuningExpanded);
        Assert.IsFalse(vm.IsManualSourcesExpanded);
        Assert.AreEqual("ChatGPT", vm.VoiceChipText);
        Assert.AreEqual("QQMusic", vm.MediaChipText);

        vm.IsEnabled = false;
        Assert.IsFalse(engine.LastEnabled);
        Assert.AreEqual("已暂停", vm.SwitchStateLabel);
        Assert.AreEqual("已暂停", vm.MicChipText);

        vm.IsEnabled = true;
        Assert.IsTrue(engine.LastEnabled);
        Assert.AreEqual("已启用", vm.SwitchStateLabel);
    }

    /// <summary>验证快照会通知主状态和诊断属性，其他应用正在等待时仍显示已识别的腾讯会议。</summary>
    [TestMethod]
    public void SnapshotRefreshNotifiesBindingsAndShowsAllDiscoveredApps()
    {
        var engine = new FakeDuckingEngine();
        var vm = new SettingsViewModel(engine, null);
        var changes = new List<string?>();
        vm.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        engine.Snapshot = engine.Snapshot with
        {
            Status = "音乐已压低 · 保留约 25%",
            MicStatus = "USB 麦克风",
            CallStatus = "腾讯会议 · 本地语音",
            CallSpeech = true,
            Discovery = "企业微信（等待通话证据）、腾讯会议（有麦克风会话）"
        };

        vm.UpdateSnapshot();

        CollectionAssert.IsSubsetOf(new[] { nameof(vm.Status), nameof(vm.MicState), nameof(vm.CallState),
            nameof(vm.CallSpeaking), nameof(vm.IsDucking), nameof(vm.AutoDetectHint) }, changes);
        Assert.IsTrue(vm.IsDucking);
        StringAssert.Contains(vm.AutoDetectHint, "腾讯会议（有麦克风会话）");
    }

    /// <summary>验证用户在界面主动切换到蓝牙等风险麦克风时立即授权本次会话生效。</summary>
    [TestMethod]
    public void ExplicitMicrophoneSelectionEnablesSessionExplicitCaptureImmediately()
    {
        var engine = new FakeDuckingEngine();
        var vm = new SettingsViewModel(engine, null);

        Assert.IsFalse(engine.LastAllowExplicitInput);
        vm.SelectedMic = vm.MicChoices.Find("bt");
        Assert.IsTrue(engine.LastAllowExplicitInput);
        Assert.AreEqual("bt", engine.LastSettings!.Microphone?.Key);
    }
}
