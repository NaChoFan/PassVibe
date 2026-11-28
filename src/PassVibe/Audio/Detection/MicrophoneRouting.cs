using PassVibe.Audio.Models;
using PassVibe.Audio.Windows;

namespace PassVibe.Audio.Detection;

internal static class MicrophoneRouting
{
    /// <summary>只批准通过设备树确认的内置或有线 USB 输入，并排除常见虚拟回录设备。</summary>
    /// <param name="transport">根据 Windows PnP 父链确认的设备传输方式。</param>
    /// <param name="formFactor">Windows 的输入端点形态，4、5、6 对应麦克风、耳麦和听筒。</param>
    /// <param name="endpointName">输入端点在 Windows 中的名称。</param>
    /// <param name="deviceName">驱动或设备适配器名称。</param>
    /// <returns>具有实体输入信号且无已知虚拟路由特征时返回真。</returns>
    public static bool IsPhysicalInput(InputTransport transport, uint? formFactor, string endpointName, string deviceName)
    {
        if (transport != InputTransport.InternalOrUsb)
        {
            return false;
        }

        string[] virtualSigns = ["virtual", "虚拟", "cable", "vb-audio", "voicemeeter", "loopback",
            "stereo mix", "立体声混音", "sonar", "broadcast", "what u hear"];
        if (virtualSigns.Any(x => endpointName.Contains(x, StringComparison.OrdinalIgnoreCase)
            || deviceName.Contains(x, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return formFactor is 4 or 5 or 6
            || (formFactor is null or 10 && (endpointName.Contains("麦克风") || endpointName.Contains("耳麦")
                || endpointName.Contains("microphone", StringComparison.OrdinalIgnoreCase)
                || endpointName.Contains("headset", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>优先使用 Windows 当前默认的安全输入。蓝牙、软件及未确认端点不参与自动选择。</summary>
    /// <param name="inputs">Windows 报告的固定输入列表。</param>
    /// <param name="activeEndpointIds">正在参与通话的进程关联的输入端点。</param>
    /// <param name="consoleId">Windows 当前默认输入端点。</param>
    /// <param name="communicationsId">Windows 默认通讯端点。</param>
    /// <param name="multimediaId">Windows 默认多媒体端点。</param>
    /// <returns>带实际设备 ID 的自动选项。无安全目标时仍保留该选项等待用户操作。</returns>
    public static AudioChoice Choose(AudioChoice[] inputs, IEnumerable<string> activeEndpointIds,
        string? consoleId, string? communicationsId, string? multimediaId)
    {
        var physical = inputs.Where(x => x.IsPhysicalInput).ToArray();
        var inUse = activeEndpointIds.ToHashSet(StringComparer.Ordinal);
        var active = physical.Where(x => inUse.Contains(x.Key)).ToArray();
        var selected = physical.FirstOrDefault(x => x.Key == consoleId)
            ?? physical.FirstOrDefault(x => x.Key == multimediaId)
            ?? physical.FirstOrDefault(x => x.Key == communicationsId)
            ?? (active.Length == 1 ? active[0] : null)
            ?? (physical.Length == 1 ? physical[0] : null);
        return selected is null ? new("default", "自动 · 仅对端语音（无可确认的非蓝牙输入）") :
            new("default", $"自动 · {selected.Label}", EndpointId: selected.Key, IsPhysicalInput: true);
    }

    /// <summary>在真正打开录音前再次核对自动和手动授权，避免存量设置在启动时直开蓝牙话筒。</summary>
    /// <param name="choice">当轮系统枚举中对应的选择，缺失或关闭时为空。</param>
    /// <param name="allowExplicitInput">用户是否在当前运行中明确启用了带提示的固定输入。</param>
    /// <returns>可以传给 WASAPI 的端点 ID，否则为空。</returns>
    public static string? ResolveCaptureEndpoint(AudioChoice? choice, bool allowExplicitInput)
    {
        if (choice is null)
        {
            return null;
        }

        if (choice.Key == "default")
        {
            return choice.IsPhysicalInput ? choice.EndpointId : null;
        }

        return choice.IsPhysicalInput || allowExplicitInput ? choice.Key : null;
    }
}
