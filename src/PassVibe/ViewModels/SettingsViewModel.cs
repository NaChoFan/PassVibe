using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using PassVibe.Audio.Models;
using PassVibe.Audio.Services;
using PassVibe.Startup;

namespace PassVibe.ViewModels;

/// <summary>主设置窗口与系统托盘共享的跨平台视图模型，支持三档预设、即时生效与折叠高级参数。</summary>
internal sealed class SettingsViewModel : INotifyPropertyChanged
{
    private readonly IDuckingEngine engine;
    private readonly SettingsStore? store;
    private readonly ILoginStartup? loginStartup;
    private bool startOnLogin;
    private DuckingSettings applied;
    private bool enabled;
    private bool refreshing;
    private bool loading;
    private bool allowExplicitInputInSession;
    private string micKey;
    private string assistantKey;
    private string musicKey;
    private readonly AudioOptions micChoices = [];
    private readonly AudioOptions assistantChoices = [];
    private readonly AudioOptions musicChoices = [];
    private string message = "";
    private string status = "已暂停";
    private string micState = "已暂停";
    private string assistantState = "已暂停";
    private string callState = "已暂停";
    private string discovery = "";
    private string musicTarget = "";
    private string musicVolume = "";
    private int remainingPercent;
    private int micFloorDb;
    private int assistantFloorDb;
    private int holdMilliseconds;
    private int restoreMilliseconds;
    private bool autoDetect;
    private bool micSpeaking;
    private bool assistantSpeaking;
    private bool callSpeaking;
    private bool isDiagnosticsExpanded;
    private bool isTuningExpanded;
    private bool isManualSourcesExpanded;
    private string refreshButtonLabel = "刷新设备";

    /// <summary>无参构造方法专供 Avalonia 设计器预览，不连接真实音频引擎或读写磁盘。</summary>
    public SettingsViewModel()
        : this(new DesignDuckingEngine(), null)
    {
    }

    /// <summary>载入上次保存的选择和启用状态，首次启动时使用推荐默认方案和自动识别。</summary>
    /// <param name="engine">跨平台音频降音引擎服务。</param>
    /// <param name="store">当前用户的本地设置存储；设计器预览时可为空。</param>
    /// <param name="loginStartup">平台登录启动项服务；设计器和不提供该选项的平台传空。</param>
    public SettingsViewModel(IDuckingEngine engine, SettingsStore? store, ILoginStartup? loginStartup = null)
    {
        this.engine = engine;
        this.store = store;
        this.loginStartup = loginStartup;
        loading = true;
        try
        {
            var loaded = store is null
                ? (Settings: new DuckingSettings(Microphone: new("default", "自动选择实体麦克风")), Warning: (string?)null)
                : store.Load();
            applied = loaded.Settings;
            message = loaded.Warning ?? "已按当前方案自动生效。";
            micKey = applied.Microphone?.Key ?? "";
            assistantKey = applied.Assistant?.Key ?? "";
            musicKey = applied.Music?.Key ?? "";
            remainingPercent = applied.RemainingPercent;
            micFloorDb = applied.MicFloorDb;
            assistantFloorDb = applied.AssistantFloorDb;
            holdMilliseconds = applied.HoldMilliseconds;
            restoreMilliseconds = applied.RestoreMilliseconds;
            autoDetect = applied.AutoDetect;
        }
        finally
        {
            loading = false;
        }

        try
        {
            startOnLogin = loginStartup?.IsRegistered == true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            message = "无法读取开机自动启动设置。";
        }

        ToggleCommand = new RelayCommand(Toggle);
        RefreshCommand = new RelayCommand(RequestRefresh);
        SelectRecommendedCommand = new RelayCommand(() => ApplyPreset(DuckingPresetKind.Recommended));
        SelectGentleCommand = new RelayCommand(() => ApplyPreset(DuckingPresetKind.Gentle));
        SelectFocusCommand = new RelayCommand(() => ApplyPreset(DuckingPresetKind.Focus));
        ResetToDefaultCommand = new RelayCommand(() => ApplyPreset(DuckingPresetKind.Recommended));
        ToggleDiagnosticsCommand = new RelayCommand(() => IsDiagnosticsExpanded = !IsDiagnosticsExpanded);
        ToggleTuningCommand = new RelayCommand(() => IsTuningExpanded = !IsTuningExpanded);
        ToggleManualSourcesCommand = new RelayCommand(() => IsManualSourcesExpanded = !IsManualSourcesExpanded);

        SetEnabled(applied.EnabledOnLaunch && applied.Validate() is null);
        UpdateSnapshot();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>更新状态与命令独立于音频刷新，设计器使用无网络的空实例。</summary>
    public UpdateViewModel Updates { get; init; } = new();

    /// <summary>是否定期检查正式版，单独保存此项，避免触发音频引擎重新配置。</summary>
    public bool AutoCheckUpdates
    {
        get => applied.AutoCheckUpdates;
        set
        {
            if (value == applied.AutoCheckUpdates) return;
            applied = applied with { AutoCheckUpdates = value };
            SaveApplied(value ? "已开启自动检查更新。" : "已关闭自动检查，仍可手动检查更新。");
            Changed(nameof(AutoCheckUpdates));
        }
    }

    /// <summary>当前运行环境提供登录启动项服务时显示复选框。</summary>
    public bool CanSetLoginStartup => loginStartup is not null;

    /// <summary>是否在当前用户登录时启动到托盘；写入成功后才更新勾选状态。</summary>
    public bool StartOnLogin
    {
        get => startOnLogin;
        set
        {
            if (loginStartup is null || startOnLogin == value)
            {
                return;
            }

            try
            {
                loginStartup.IsRegistered = value;
                startOnLogin = value;
                Message = value ? "已开启开机自动启动，登录后将在托盘运行。" : "已关闭开机自动启动。";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                Message = $"无法更新开机自动启动设置：{ex.Message}";
            }
            Changed(nameof(StartOnLogin));
        }
    }

    /// <summary>当前可选的麦克风与关闭选项集合。</summary>
    public AudioOptions MicChoices => micChoices;

    /// <summary>当前可选的语音助手或手动补充来源集合。</summary>
    public AudioOptions AssistantChoices => assistantChoices;

    /// <summary>当前可选的背景音乐或媒体播放器集合。</summary>
    public AudioOptions MusicChoices => musicChoices;

    /// <summary>是否已启用自动降音；切换后立即通知引擎并保存启停状态。</summary>
    public bool IsEnabled
    {
        get => enabled;
        set
        {
            if (enabled == value)
            {
                return;
            }

            if (value)
            {
                ApplyImmediate(enableNow: true, allowExplicitInput: allowExplicitInputInSession);
            }
            else
            {
                applied = applied with { EnabledOnLaunch = false };
                SetEnabled(false);
                SaveApplied("已暂停，媒体保持原音量。");
            }
        }
    }

    /// <summary>顶部主开关旁的简短状态文字。</summary>
    public string SwitchStateLabel => enabled ? "已启用" : "已暂停";

    /// <summary>当前选中的麦克风选项；用户在界面手动选择后立即生效。</summary>
    public AudioOption? SelectedMic
    {
        get => micChoices.Find(micKey);
        set => UpdateChoice(ref micKey, value?.Key, isExplicitMicSelection: true);
    }

    /// <summary>当前选中的手动补充语音来源；修改后立即生效。</summary>
    public AudioOption? SelectedAssistant
    {
        get => assistantChoices.Find(assistantKey);
        set => UpdateChoice(ref assistantKey, value?.Key, isExplicitMicSelection: false);
    }

    /// <summary>当前选中的背景音乐目标；留空表示自动识别播放中的媒体。</summary>
    public AudioOption? SelectedMusic
    {
        get => musicChoices.Find(musicKey);
        set => UpdateChoice(ref musicKey, value?.Key, isExplicitMicSelection: false);
    }

    /// <summary>说话时保留原音乐音量的比例，单位百分比，范围 5–80，修改后立即生效。</summary>
    public int RemainingPercent
    {
        get => remainingPercent;
        set => ChangeParameter(ref remainingPercent, Math.Clamp(value, 5, 80));
    }

    /// <summary>麦克风触发最低电平门限，单位 dBFS，范围 -65 至 -18，修改后立即生效。</summary>
    public int MicFloorDb
    {
        get => micFloorDb;
        set => ChangeParameter(ref micFloorDb, Math.Clamp(value, -65, -18));
    }

    /// <summary>对端语音触发最低电平门限，单位 dBFS，范围 -70 至 -18，修改后立即生效。</summary>
    public int AssistantFloorDb
    {
        get => assistantFloorDb;
        set => ChangeParameter(ref assistantFloorDb, Math.Clamp(value, -70, -18));
    }

    /// <summary>说话停顿后的保持降音时长，单位毫秒，范围 150–1600，修改后立即生效。</summary>
    public int HoldMilliseconds
    {
        get => holdMilliseconds;
        set => ChangeParameter(ref holdMilliseconds, Math.Clamp(value, 150, 1600));
    }

    /// <summary>音量恢复到基准所需的渐变时长，单位毫秒，范围 200–1800，修改后立即生效。</summary>
    public int RestoreMilliseconds
    {
        get => restoreMilliseconds;
        set => ChangeParameter(ref restoreMilliseconds, Math.Clamp(value, 200, 1800));
    }

    /// <summary>是否自动识别常见智能体、会议和语音视频通话；修改后立即生效。</summary>
    public bool AutoDetect
    {
        get => autoDetect;
        set
        {
            if (autoDetect != value)
            {
                autoDetect = value;
                Changed(nameof(AutoDetect));
                Changed(nameof(AutoDetectHint));
                ApplyImmediate(enableNow: enabled, allowExplicitInput: allowExplicitInputInSession);
            }
        }
    }

    /// <summary>当前参数匹配的预设档位。</summary>
    public DuckingPresetKind ActivePreset => DuckingPresets.Match(
        remainingPercent, micFloorDb, assistantFloorDb, holdMilliseconds, restoreMilliseconds);

    /// <summary>当前是否处于“推荐默认”预设。</summary>
    public bool IsRecommendedPreset => ActivePreset == DuckingPresetKind.Recommended;

    /// <summary>当前是否处于“柔和保留”预设。</summary>
    public bool IsGentlePreset => ActivePreset == DuckingPresetKind.Gentle;

    /// <summary>当前是否处于“深度专注”预设。</summary>
    public bool IsFocusPreset => ActivePreset == DuckingPresetKind.Focus;

    /// <summary>当前是否为用户自定义微调参数。</summary>
    public bool IsCustomPreset => ActivePreset == DuckingPresetKind.Custom;

    /// <summary>是否显示“恢复默认”快捷操作（只要偏离推荐默认即显示）。</summary>
    public bool CanResetToDefault => !IsRecommendedPreset;

    /// <summary>降音卡片标题旁显示的状态徽章文案。</summary>
    public string PresetBadgeText => ActivePreset switch
    {
        DuckingPresetKind.Recommended => "默认方案",
        DuckingPresetKind.Gentle => "柔和保留",
        DuckingPresetKind.Focus => "深度专注",
        _ => "自定义"
    };

    /// <summary>高级微调折叠条上的单行参数摘要。</summary>
    public string TuningSummary =>
        $"高级微调 · 保留 {remainingPercent}% · 停顿 {holdMilliseconds} ms · 恢复 {restoreMilliseconds} ms";

    /// <summary>格式化后的音乐保留比例读数。</summary>
    public string RemainingPercentText => $"{remainingPercent}%";

    /// <summary>格式化后的麦克风门限读数。</summary>
    public string MicFloorDbText => $"{micFloorDb} dBFS";

    /// <summary>格式化后的对端门限读数。</summary>
    public string AssistantFloorDbText => $"{assistantFloorDb} dBFS";

    /// <summary>格式化后的停顿保持读数。</summary>
    public string HoldMillisecondsText => $"{holdMilliseconds} ms";

    /// <summary>格式化后的恢复渐变读数。</summary>
    public string RestoreMillisecondsText => $"{restoreMilliseconds} ms";

    /// <summary>引擎报告的精简主状态文本。</summary>
    public string Status { get => status; private set => Set(ref status, value); }

    /// <summary>当前是否处于实际压低或恢复音乐音量的活跃降音状态。</summary>
    public bool IsDucking => enabled && (status.Contains("压低") || status.Contains("恢复"));

    /// <summary>麦克风详细诊断状态。</summary>
    public string MicState { get => micState; private set => Set(ref micState, value); }

    /// <summary>助手详细诊断状态。</summary>
    public string AssistantState { get => assistantState; private set => Set(ref assistantState, value); }

    /// <summary>通话详细诊断状态。</summary>
    public string CallState { get => callState; private set => Set(ref callState, value); }

    /// <summary>自动发现的应用信息。</summary>
    public string Discovery { get => discovery; private set => Set(ref discovery, value); }

    /// <summary>当前受控媒体目标详细说明。</summary>
    public string MusicTarget { get => musicTarget; private set => Set(ref musicTarget, value); }

    /// <summary>受控媒体的原音量、当前音量与目标音量详情。</summary>
    public string MusicVolume { get => musicVolume; private set => Set(ref musicVolume, value); }

    /// <summary>当前麦克风是否判定有语音活动。</summary>
    public bool MicSpeaking { get => micSpeaking; private set => Set(ref micSpeaking, value); }

    /// <summary>当前助手侧是否判定有语音活动。</summary>
    public bool AssistantSpeaking { get => assistantSpeaking; private set => Set(ref assistantSpeaking, value); }

    /// <summary>当前通话侧是否判定有语音活动。</summary>
    public bool CallSpeaking { get => callSpeaking; private set => Set(ref callSpeaking, value); }

    /// <summary>任一对端来源是否处于说话状态，用于高亮语音胶囊。</summary>
    public bool PeerSpeaking => assistantSpeaking || callSpeaking;

    /// <summary>顶部状态胶囊显示的麦克风简短状态。</summary>
    public string MicChipText
    {
        get
        {
            if (!enabled) return "已暂停";
            if (micSpeaking) return "说话中";
            if (micState.Contains("已关闭")) return "已关闭";
            if (micState.Contains("无") || micState.Contains("待手动")) return "未启用";
            return "待机";
        }
    }

    /// <summary>顶部状态胶囊显示的语音来源简短状态。</summary>
    public string VoiceChipText
    {
        get
        {
            if (!enabled) return "已暂停";
            if (assistantSpeaking) return ExtractPrimaryName(assistantState, "助手") + " · 说话中";
            if (callSpeaking) return ExtractPrimaryName(callState, "通话") + " · 通话中";
            if (HasDiscoveredSources)
            {
                return discovery.Length <= 20 ? discovery : discovery[..20] + "…";
            }

            return "等待识别";
        }
    }

    /// <summary>顶部状态胶囊显示的媒体简短状态。</summary>
    public string MediaChipText
    {
        get
        {
            if (!enabled) return "已暂停";
            if (musicTarget.StartsWith("自动 · ", StringComparison.Ordinal) || musicTarget.StartsWith("手动 · ", StringComparison.Ordinal))
            {
                var parts = musicTarget.Split(" · ", StringSplitOptions.RemoveEmptyEntries);
                var name = parts.Length >= 2 ? parts[1] : "媒体";
                return IsDucking ? $"{name} · 降音中" : name;
            }

            return "等待媒体";
        }
    }

    /// <summary>音频来源卡片内自动识别复选框下方的单行精简说明。</summary>
    public string AutoDetectHint
    {
        get
        {
            if (!autoDetect)
            {
                return "已关闭自动识别，可在下方手动补充语音来源";
            }

            return HasDiscoveredSources
                ? $"当前已发现：{discovery} · 自动避开蓝牙通话降质"
                : "等待识别常见桌面应用 · 自动避开蓝牙通话降质";
        }
    }

    /// <summary>识别可显示的来源列表，保留列表中各应用各自的等待通话提示。</summary>
    private bool HasDiscoveredSources => autoDetect && !string.IsNullOrWhiteSpace(discovery)
        && !discovery.StartsWith("等待", StringComparison.Ordinal)
        && !discovery.StartsWith("启用后", StringComparison.Ordinal)
        && !discovery.StartsWith("自动识别已关闭", StringComparison.Ordinal)
        && !discovery.StartsWith("尚未发现", StringComparison.Ordinal)
        && !discovery.StartsWith("Windows 音频", StringComparison.Ordinal)
        && !discovery.StartsWith("暂时无法读取 Windows", StringComparison.Ordinal);

    /// <summary>手动指定设备折叠条上的单行摘要。</summary>
    public string ManualSourcesSummary
    {
        get
        {
            var micSummary = micKey.Length == 0 ? "关闭" : micKey == "default" ? "自动" : "手动";
            var musicSummary = musicKey.Length == 0 ? "自动" : "手动";
            return $"手动指定设备与软件 · 麦克风：{micSummary} · 媒体：{musicSummary}";
        }
    }

    /// <summary>是否展开顶部状态卡的诊断详情。</summary>
    public bool IsDiagnosticsExpanded
    {
        get => isDiagnosticsExpanded;
        set
        {
            if (Set(ref isDiagnosticsExpanded, value))
            {
                Changed(nameof(DiagnosticsToggleText));
            }
        }
    }

    /// <summary>顶部诊断详情切换按钮文案。</summary>
    public string DiagnosticsToggleText => isDiagnosticsExpanded ? "收起 ▴" : "详情 ▾";

    /// <summary>是否展开降音与检测的高级微调滑块区。</summary>
    public bool IsTuningExpanded
    {
        get => isTuningExpanded;
        set
        {
            if (Set(ref isTuningExpanded, value))
            {
                Changed(nameof(TuningArrowText));
            }
        }
    }

    /// <summary>高级微调折叠箭头符号。</summary>
    public string TuningArrowText => isTuningExpanded ? "▴" : "▾";

    /// <summary>是否展开音频来源的手动指定下拉框区。</summary>
    public bool IsManualSourcesExpanded
    {
        get => isManualSourcesExpanded;
        set
        {
            if (Set(ref isManualSourcesExpanded, value))
            {
                Changed(nameof(ManualSourcesArrowText));
            }
        }
    }

    /// <summary>手动来源折叠箭头符号。</summary>
    public string ManualSourcesArrowText => isManualSourcesExpanded ? "▴" : "▾";

    /// <summary>底部精简反馈信息，例如校验提示或保存确认。</summary>
    public string Message { get => message; private set => Set(ref message, value); }

    /// <summary>托盘菜单中的启停切换文案。</summary>
    public string ToggleLabel => enabled ? "暂停降音" : "继续降音";

    /// <summary>刷新按钮显示文案。</summary>
    public string RefreshButtonLabel { get => refreshButtonLabel; private set => Set(ref refreshButtonLabel, value); }

    /// <summary>平台提示文案，说明浏览器共用会话或 macOS 播放器支持范围。</summary>
    public string PlatformHint => OperatingSystem.IsMacOS()
        ? "提示：macOS 自动调音支持 Apple Music、Spotify 与 VLC，首次控制会弹出系统自动化授权。"
        : "提示：若网页语音与网页视频在同一浏览器中共用音量，可将其中一项移到另一个浏览器。";

    /// <summary>托盘与快捷方式使用的暂停/继续命令。</summary>
    public ICommand ToggleCommand { get; }

    /// <summary>立即重新枚举设备与播放会话的命令。</summary>
    public ICommand RefreshCommand { get; }

    /// <summary>切换到“推荐默认”预设并立即生效的命令。</summary>
    public ICommand SelectRecommendedCommand { get; }

    /// <summary>切换到“柔和保留”预设并立即生效的命令。</summary>
    public ICommand SelectGentleCommand { get; }

    /// <summary>切换到“深度专注”预设并立即生效的命令。</summary>
    public ICommand SelectFocusCommand { get; }

    /// <summary>一键恢复到“推荐默认”检测参数的命令。</summary>
    public ICommand ResetToDefaultCommand { get; }

    /// <summary>展开或收起顶部诊断详情的命令。</summary>
    public ICommand ToggleDiagnosticsCommand { get; }

    /// <summary>展开或收起高级微调滑块的命令。</summary>
    public ICommand ToggleTuningCommand { get; }

    /// <summary>展开或收起手动设备下拉框的命令。</summary>
    public ICommand ToggleManualSourcesCommand { get; }

    /// <summary>从后台引擎拉取最新只读快照并原地刷新下拉框集合，不丢失当前选择。</summary>
    public void UpdateSnapshot()
    {
        var current = engine.Snapshot;
        // 快照同时驱动直接绑定和派生状态，发出实际属性名才能刷新界面。
        var statusChanged = Set(ref status, current.Status, nameof(Status));
        var micStateChanged = Set(ref micState, current.MicStatus, nameof(MicState));
        var assistantStateChanged = Set(ref assistantState, current.AssistantStatus, nameof(AssistantState));
        var callStateChanged = Set(ref callState, current.CallStatus, nameof(CallState));
        var discoveryChanged = Set(ref discovery, current.Discovery, nameof(Discovery));
        var musicTargetChanged = Set(ref musicTarget, current.MusicTarget, nameof(MusicTarget));
        MusicVolume = current.MusicVolume;
        var micSpeakingChanged = Set(ref micSpeaking, current.MicSpeech, nameof(MicSpeaking));
        var assistantSpeakingChanged = Set(ref assistantSpeaking, current.AssistantSpeech, nameof(AssistantSpeaking));
        var callSpeakingChanged = Set(ref callSpeaking, current.CallSpeech, nameof(CallSpeaking));

        if (statusChanged)
        {
            Changed(nameof(IsDucking));
            Changed(nameof(MediaChipText));
        }

        if (micStateChanged || micSpeakingChanged)
        {
            Changed(nameof(MicChipText));
        }

        if (assistantStateChanged || callStateChanged || discoveryChanged || assistantSpeakingChanged || callSpeakingChanged)
        {
            Changed(nameof(PeerSpeaking));
            Changed(nameof(VoiceChipText));
            Changed(nameof(AutoDetectHint));
        }

        if (musicTargetChanged)
        {
            Changed(nameof(MediaChipText));
        }

        refreshing = true;
        try
        {
            AudioChoice[] liveMics = current.Microphones.Length == 0
                ? [new("default", "自动 · 正在枚举非蓝牙输入")]
                : current.Microphones;
            UpdateOptions(micChoices, liveMics, micKey, applied.Microphone, "关闭麦克风检测", nameof(SelectedMic));
            UpdateOptions(assistantChoices, current.Sources, assistantKey, applied.Assistant, "无手动来源（推荐）", nameof(SelectedAssistant));
            UpdateOptions(musicChoices, current.Sources, musicKey, applied.Music, "自动 · 所有可识别的播放中媒体", nameof(SelectedMusic));
        }
        finally
        {
            refreshing = false;
        }
    }

    /// <summary>应用指定预设的五个降音与检测参数，并立即提交生效与持久化。</summary>
    /// <param name="kind">目标预设档位。</param>
    private void ApplyPreset(DuckingPresetKind kind)
    {
        var preset = DuckingPresets.Resolve(kind);
        remainingPercent = preset.RemainingPercent;
        micFloorDb = preset.MicFloorDb;
        assistantFloorDb = preset.AssistantFloorDb;
        holdMilliseconds = preset.HoldMilliseconds;
        restoreMilliseconds = preset.RestoreMilliseconds;
        NotifyParameterProperties();
        ApplyImmediate(enableNow: enabled, allowExplicitInput: allowExplicitInputInSession);
    }

    /// <summary>通过托盘或快捷命令切换启停状态。</summary>
    private void Toggle() => IsEnabled = !enabled;

    /// <summary>触发后台立即重新枚举设备，并在界面给出短暂反馈。</summary>
    private void RequestRefresh()
    {
        engine.Refresh();
        RefreshButtonLabel = "已刷新";
        Message = "已刷新音频设备与会话列表。";
        _ = Task.Delay(900).ContinueWith(_ => RefreshButtonLabel = "刷新设备", TaskScheduler.Default);
    }

    /// <summary>校验当前视图模型中的参数并立即推送到引擎与本地配置文件。</summary>
    /// <param name="enableNow">提交后引擎是否保持启用。</param>
    /// <param name="allowExplicitInput">是否允许在本次运行中打开手动选择的风险输入。</param>
    private void ApplyImmediate(bool enableNow, bool allowExplicitInput)
    {
        var settings = new DuckingSettings(
            Find(micChoices, micKey) ?? (micKey == applied.Microphone?.Key ? applied.Microphone : null),
            Find(assistantChoices, assistantKey) ?? (assistantKey == applied.Assistant?.Key ? applied.Assistant : null),
            Find(musicChoices, musicKey) ?? (musicKey == applied.Music?.Key ? applied.Music : null),
            remainingPercent,
            micFloorDb,
            assistantFloorDb,
            holdMilliseconds,
            restoreMilliseconds,
            autoDetect,
            enableNow,
            applied.AutoCheckUpdates).Normalize();

        if (settings.Validate() is string error)
        {
            Message = error;
            return;
        }

        settings = settings with
        {
            Microphone = CleanLabel(settings.Microphone),
            Assistant = CleanLabel(settings.Assistant),
            Music = CleanLabel(settings.Music)
        };
        applied = settings;
        SetEnabled(enableNow, allowExplicitInput);
        SaveApplied(enableNow ? $"已生效 · {PresetBadgeText}（保留 {remainingPercent}%）" : "设置已保存（当前已暂停）。");
    }

    /// <summary>将生效后的配置原子写入磁盘；无存储实例（设计器预览）时跳过磁盘操作。</summary>
    /// <param name="success">保存成功后展示在底部状态条的简短反馈。</param>
    private void SaveApplied(string success)
    {
        if (store is null)
        {
            Message = success;
            return;
        }

        try
        {
            store.Save(applied);
            Message = success;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "设置已实时生效，但无法写入本地配置文件。";
        }
    }

    /// <summary>同步引擎运行标志并刷新界面所有依赖启停状态的绑定。</summary>
    /// <param name="value">启用时为真。</param>
    /// <param name="allowExplicitInput">是否允许打开用户显式选中的风险输入。</param>
    private void SetEnabled(bool value, bool allowExplicitInput = false)
    {
        enabled = value;
        engine.Configure(applied, enabled, allowExplicitInput);
        Changed(nameof(IsEnabled));
        Changed(nameof(SwitchStateLabel));
        Changed(nameof(ToggleLabel));
        Changed(nameof(IsDucking));
        Changed(nameof(MicChipText));
        Changed(nameof(VoiceChipText));
        Changed(nameof(MediaChipText));
    }

    /// <summary>原地同步选项列表，在首次出现已选条目时通知绑定更新。</summary>
    /// <param name="choices">目标稳定选项集合。</param>
    /// <param name="live">系统最新枚举项。</param>
    /// <param name="key">当前已选标识。</param>
    /// <param name="saved">历史保存的完整显示元数据。</param>
    /// <param name="emptyLabel">空值对应的展示名称。</param>
    /// <param name="keyProperty">受影响的选中属性名。</param>
    private void UpdateOptions(
        AudioOptions choices,
        AudioChoice[] live,
        string key,
        AudioChoice? saved,
        string emptyLabel,
        string keyProperty)
    {
        if (choices.Synchronize(live, key, saved?.Key == key ? saved : null, emptyLabel))
        {
            Changed(keyProperty);
            Changed(nameof(ManualSourcesSummary));
        }
    }

    /// <summary>处理下拉框选项变更并立即生效，同时记录用户主动授权的手动麦克风选择。</summary>
    /// <param name="field">目标标识字段引用。</param>
    /// <param name="value">新选中的选项标识。</param>
    /// <param name="isExplicitMicSelection">是否为用户主动调整麦克风下拉框。</param>
    private void UpdateChoice(ref string field, string? value, bool isExplicitMicSelection)
    {
        if (refreshing || loading || value is null || field == value)
        {
            return;
        }

        field = value;
        if (isExplicitMicSelection && value.Length > 0 && value != "default")
        {
            allowExplicitInputInSession = true;
        }

        Changed(nameof(ManualSourcesSummary));
        ApplyImmediate(enableNow: enabled, allowExplicitInput: allowExplicitInputInSession);
    }

    /// <summary>处理单个滑块数值变更，更新预设高亮并立即生效。</summary>
    /// <param name="field">参数后备字段。</param>
    /// <param name="value">限幅后的新值。</param>
    private void ChangeParameter(ref int field, int value)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        NotifyParameterProperties();
        if (!loading)
        {
            ApplyImmediate(enableNow: enabled, allowExplicitInput: allowExplicitInputInSession);
        }
    }

    /// <summary>批量通知五个参数滑块、预设高亮状态及折叠摘要刷新。</summary>
    private void NotifyParameterProperties()
    {
        Changed(nameof(RemainingPercent));
        Changed(nameof(MicFloorDb));
        Changed(nameof(AssistantFloorDb));
        Changed(nameof(HoldMilliseconds));
        Changed(nameof(RestoreMilliseconds));
        Changed(nameof(RemainingPercentText));
        Changed(nameof(MicFloorDbText));
        Changed(nameof(AssistantFloorDbText));
        Changed(nameof(HoldMillisecondsText));
        Changed(nameof(RestoreMillisecondsText));
        Changed(nameof(ActivePreset));
        Changed(nameof(IsRecommendedPreset));
        Changed(nameof(IsGentlePreset));
        Changed(nameof(IsFocusPreset));
        Changed(nameof(IsCustomPreset));
        Changed(nameof(CanResetToDefault));
        Changed(nameof(PresetBadgeText));
        Changed(nameof(TuningSummary));
    }

    /// <summary>按标识查找对应音频选项，空标识返回空。</summary>
    /// <param name="choices">稳定选项集合。</param>
    /// <param name="key">选项标识。</param>
    /// <returns>匹配的音频选项或空。</returns>
    private static AudioChoice? Find(AudioOptions choices, string key) =>
        key.Length == 0 ? null : choices.Find(key)?.Choice;

    /// <summary>移除临时“等待出现 · ”前缀以保存纯净设备名。</summary>
    /// <param name="choice">待存储选项。</param>
    /// <returns>清理后的选项副本。</returns>
    private static AudioChoice? CleanLabel(AudioChoice? choice) =>
        choice?.Label.StartsWith("等待出现 · ", StringComparison.Ordinal) == true
            ? choice with { Label = choice.Label["等待出现 · ".Length..] }
            : choice;

    /// <summary>从引擎详细状态字符串中提取首段产品名称用于状态胶囊。</summary>
    /// <param name="detail">引擎返回的详细状态文本。</param>
    /// <param name="fallback">无法提取时的回退名称。</param>
    /// <returns>简短名称。</returns>
    private static string ExtractPrimaryName(string detail, string fallback)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return fallback;
        }

        var separator = detail.IndexOf(" · ", StringComparison.Ordinal);
        return separator > 0 ? detail[..separator] : fallback;
    }

    /// <summary>更新属性值并仅在发生变化时发出通知。</summary>
    /// <typeparam name="T">属性类型。</typeparam>
    /// <param name="field">后备字段引用。</param>
    /// <param name="value">最新值。</param>
    /// <param name="property">绑定属性名称。</param>
    /// <returns>值发生变更时返回真。</returns>
    private bool Set<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        Changed(property);
        return true;
    }

    /// <summary>触发 MVVM 属性变更事件。</summary>
    /// <param name="property">属性名称。</param>
    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
