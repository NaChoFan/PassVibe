namespace PassVibe.Audio.Models;

/// <param name="Key">用于后续重连的会话或应用标识。</param>
/// <param name="Label">显示给用户的名称及作用范围。</param>
/// <param name="ApplicationKey">已知的完整应用路径标识，用于判断会话和应用选项是否重叠。</param>
/// <param name="EndpointId">默认输入选项当前对应的真实 Windows 端点，固定输入可沿用 Key。</param>
/// <param name="IsPhysicalInput">已通过 PnP 传输方式与设备类型核对，可自动打开的非蓝牙实体输入。</param>
/// <param name="RequiresExplicitCapture">输入可能影响播放音质或无法确认为实体设备，只能由用户在本次运行中明确启用。</param>
internal sealed record AudioChoice(string Key, string Label, string? ApplicationKey = null, string? EndpointId = null,
    bool IsPhysicalInput = false, bool RequiresExplicitCapture = false);
