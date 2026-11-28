namespace PassVibe.Audio.Models;

/// <summary>表示降音与检测参数的预设档位或自定义状态。</summary>
internal enum DuckingPresetKind
{
    /// <summary>开箱即用的推荐默认方案，兼顾自然听感与清晰语音。</summary>
    Recommended,

    /// <summary>保留更多背景音乐，适合轻音乐陪伴场景。</summary>
    Gentle,

    /// <summary>说话时大幅压低背景音，适合严肃会议和深度语音对话。</summary>
    Focus,

    /// <summary>用户手动微调后的自定义参数组合。</summary>
    Custom
}
