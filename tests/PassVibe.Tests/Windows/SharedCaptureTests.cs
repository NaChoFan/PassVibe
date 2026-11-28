using PassVibe.Audio.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NAudio.CoreAudioApi;

namespace PassVibe.Tests.Windows;

[TestClass, DoNotParallelize]
public sealed class SharedCaptureTests
{
    /// <summary>在虚拟输入建立两个使用原生格式的共享客户端，验证后打开者可与先打开者并行。不读取采样。</summary>
    [TestMethod, TestCategory("WindowsAudio")]
    public void TwoClientsCanStartInSharedNativeInputFormat()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var endpoint = FindVirtualCable(enumerator);
        using var laterEndpoint = enumerator.GetDevice(endpoint.ID);
        using var first = endpoint.AudioClient;
        using var later = laterEndpoint.AudioClient;
        first.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.None, 1000000, 0, first.MixFormat, Guid.NewGuid());
        first.Start();
        try
        {
            later.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.None, 1000000, 0, later.MixFormat, Guid.NewGuid());
            later.Start();
            try
            {
                Assert.IsGreaterThan(0, later.BufferSize);
                Assert.IsGreaterThan(0, first.BufferSize);
            }
            finally
            {
                later.Stop();
            }
        }
        finally
        {
            first.Stop();
        }
    }

    /// <summary>找到本机用于并行共享验证的虚拟线，不使用任何实体或蓝牙话筒。</summary>
    /// <param name="enumerator">本轮测试的 Windows 端点枚举器。</param>
    /// <returns>已经通过设备树核对的软件端点。</returns>
    private static MMDevice FindVirtualCable(MMDeviceEnumerator enumerator)
    {
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            if (device.FriendlyName.Contains("VB-Audio Virtual Cable", StringComparison.OrdinalIgnoreCase)
                && EndpointDeviceTree.ReadInputTransport(device.ID, device.InstanceId) == InputTransport.Software)
            {
                return device;
            }

            device.Dispose();
        }

        Assert.Inconclusive("本机没有可信虚拟测试输入，跳过并行共享验证。");
        throw new InvalidOperationException("没有虚拟录音测试端点。");
    }
}
