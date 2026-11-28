namespace PassVibe.Audio.Models;

/// <summary>集中维护推荐默认、柔和保留和深度专注三套降音预设及匹配规则。</summary>
internal static class DuckingPresets
{
    /// <summary>推荐默认方案，与引擎历来验证稳定的默认参数保持一致。</summary>
    public static DuckingPreset Recommended { get; } = new(
        DuckingPresetKind.Recommended, "推荐默认", "自然均衡", 25, -47, -55, 600, 650);

    /// <summary>柔和保留方案，保留更多背景音乐氛围。</summary>
    public static DuckingPreset Gentle { get; } = new(
        DuckingPresetKind.Gentle, "柔和保留", "轻音乐氛围", 45, -47, -55, 500, 800);

    /// <summary>深度专注方案，在说话期间大幅压低媒体音量。</summary>
    public static DuckingPreset Focus { get; } = new(
        DuckingPresetKind.Focus, "深度专注", "清晰通话", 10, -47, -55, 750, 650);

    /// <summary>界面展示用的固定三档预设顺序。</summary>
    public static IReadOnlyList<DuckingPreset> All { get; } = [Recommended, Gentle, Focus];

    /// <summary>根据五个检测与恢复参数识别当前属于哪一预设，否则判定为自定义。</summary>
    /// <param name="remainingPercent">保留音量百分比。</param>
    /// <param name="micFloorDb">麦克风门限，单位 dBFS。</param>
    /// <param name="assistantFloorDb">对端语音门限，单位 dBFS。</param>
    /// <param name="holdMilliseconds">停顿保持毫秒数。</param>
    /// <param name="restoreMilliseconds">恢复渐变毫秒数。</param>
    /// <returns>完全匹配到的预设枚举，或 <see cref="DuckingPresetKind.Custom"/>。</returns>
    public static DuckingPresetKind Match(
        int remainingPercent,
        int micFloorDb,
        int assistantFloorDb,
        int holdMilliseconds,
        int restoreMilliseconds)
    {
        foreach (var preset in All)
        {
            if (preset.RemainingPercent == remainingPercent
                && preset.MicFloorDb == micFloorDb
                && preset.AssistantFloorDb == assistantFloorDb
                && preset.HoldMilliseconds == holdMilliseconds
                && preset.RestoreMilliseconds == restoreMilliseconds)
            {
                return preset.Kind;
            }
        }

        return DuckingPresetKind.Custom;
    }

    /// <summary>按预设类型读取具体参数模板，遇到未知值回退到推荐默认。</summary>
    /// <param name="kind">目标预设类型。</param>
    /// <returns>对应的固定预设参数。</returns>
    public static DuckingPreset Resolve(DuckingPresetKind kind) => kind switch
    {
        DuckingPresetKind.Gentle => Gentle,
        DuckingPresetKind.Focus => Focus,
        _ => Recommended
    };
}
