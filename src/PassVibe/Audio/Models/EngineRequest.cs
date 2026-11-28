namespace PassVibe.Audio.Models;

/// <param name="Settings">已应用的选择和检测参数。</param>
/// <param name="Enabled">是否允许开启检测与修改会话音量。</param>
/// <param name="AllowExplicitInput">用户是否在本次运行中启用了已明确选择的风险输入。</param>
internal sealed record EngineRequest(DuckingSettings Settings, bool Enabled, bool AllowExplicitInput = false);
