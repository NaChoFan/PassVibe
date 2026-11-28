using System.Diagnostics;
using PassVibe.Audio.Control;
using PassVibe.Audio.Detection;
using PassVibe.Audio.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using CaptureState = PassVibe.Audio.Detection.CaptureState;

namespace PassVibe.Tests.Windows;

[TestClass, DoNotParallelize]
public sealed class IsolatedSessionTests
{
    /// <summary>创建专用静音播放会话，测试真实会话滑块以及 Windows 进程回录，不操作其他进程的音量。</summary>
    /// <returns>验证结束并释放本次测试的所有设备资源后完成。</returns>
    [TestMethod, TestCategory("WindowsAudio")]
    public async Task OwnSilentSessionCanBeDuckedRestoredAndCaptured()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var endpoint = FindTestEndpoint(enumerator);
        using var output = endpoint.AudioClient;
        var guid = Guid.NewGuid();
        output.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.None, 1000000, 0, output.MixFormat, guid);
        var renderer = output.AudioRenderClient;
        output.Start();
        try
        {
            using var sessions = new SessionQuery();
            using var session = FindOwnedSession(sessions, endpoint.ID, guid);
            Assert.IsNotNull(session, "Windows 未报告属于测试进程及随机 GUID 的会话，不能安全写入音量。");
            var owned = new PlaybackSession("test", "session:test", null, "隔离静音测试", endpoint.FriendlyName,
                (uint)Environment.ProcessId, session);
            var original = owned.Volume;
            var lease = new VolumeLease();
            try
            {
                owned.Volume = 0.6f;
                lease.Apply(owned, 0.25);
                Assert.AreEqual(0.15f, owned.Volume, 0.0002f);
                lease.Restore(owned);
                Assert.AreEqual(0.6f, owned.Volume, 0.0002f);
            }
            finally
            {
                owned.Volume = original;
            }

            using var capture = new SpeechCapture(null, (uint)Environment.ProcessId, -55);
            for (var n = 0; n < 120 && capture.State != CaptureState.Failed && capture.PacketsRead == 0; n++)
            {
                var frames = output.BufferSize - output.CurrentPadding;
                if (frames > 0)
                {
                    renderer.GetBuffer(frames);
                    renderer.ReleaseBuffer(frames, AudioClientBufferFlags.Silent);
                }

                await Task.Delay(29);
            }

            Assert.AreEqual(CaptureState.Ready, capture.State, capture.Error);
            Assert.IsTrue(capture.PacketsRead > 0, "进程回录处于就绪，但没有收到静音测试的 WASAPI 音频包。");
            Assert.IsFalse(capture.Speaking);
        }
        finally
        {
            output.Stop();
        }
    }

    /// <summary>两路真实静音会话验证指定滑块的 39% 到 3.9%、实际写入延迟、全局与语音会话保护。</summary>
    /// <returns>完成实际时钟驱动的两次降音和恢复后返回。</returns>
    [TestMethod, TestCategory("WindowsAudio")]
    public async Task BothVoiceStatesDuckOnlyTheSelectedWindowsSessionAndRestore()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var endpoint = FindTestEndpoint(enumerator);
        using var secondEndpoint = enumerator.GetDevice(endpoint.ID);
        using var selectedClient = endpoint.AudioClient;
        using var otherClient = secondEndpoint.AudioClient;
        var selectedId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        selectedClient.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.None, 1000000, 0, selectedClient.MixFormat, selectedId);
        otherClient.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.None, 1000000, 0, otherClient.MixFormat, otherId);
        selectedClient.Start();
        otherClient.Start();
        try
        {
            using var query = new SessionQuery();
            using var selectedControl = FindOwnedSession(query, endpoint.ID, selectedId);
            using var otherControl = FindOwnedSession(query, endpoint.ID, otherId);
            var selected = new PlaybackSession("test:selected", "test:selected", null, "受控静音会话", endpoint.FriendlyName,
                (uint)Environment.ProcessId, selectedControl);
            var other = new PlaybackSession("test:other", "test:other", null, "未选静音会话", endpoint.FriendlyName,
                (uint)Environment.ProcessId, otherControl);
            var original = selected.Volume;
            var otherOriginal = other.Volume;
            var masterOriginal = endpoint.AudioEndpointVolume.MasterVolumeLevelScalar;
            var volume = new SessionVolumes();
            try
            {
                PlaybackSession[] all = [selected, other];
                var protectedIds = new HashSet<string> { other.Instance };
                var envelope = new DuckEnvelope();
                foreach (var (local, remote) in new[] { (true, false), (false, true) })
                {
                    envelope.Reset(0);
                    selected.Volume = 0.39f;
                    var watch = Stopwatch.StartNew();
                    long? firstWrite = null;
                    while (watch.ElapsedMilliseconds < 450 && envelope.Gain != .1)
                    {
                        await Task.Delay(15);
                        envelope.Tick(watch.ElapsedMilliseconds, local || remote, .1, 150, 200);
                        // 故意将对端误放入写入目标，末级保护仍必须隔离它。
                        Assert.IsFalse(volume.Update(all, [selected, other], envelope.Gain, protectedIds));
                        if (selected.Volume < 0.3899f)
                        {
                            firstWrite ??= watch.ElapsedMilliseconds;
                        }
                    }

                    Console.WriteLine($"First Windows volume change ({(local ? "local" : "peer")}): {firstWrite} ms, controlled trigger.");
                    Assert.IsTrue(firstWrite is > 0 and <= 180, "可控测试的 Windows 滑块应在首批节拍内发生变化。");
                    Assert.AreEqual(.039f, selected.Volume, .0002f);
                    Assert.AreEqual(otherOriginal, other.Volume, .0002f);
                    var till = watch.ElapsedMilliseconds + 550;
                    while (watch.ElapsedMilliseconds < till && envelope.Gain < 1)
                    {
                        await Task.Delay(15);
                        envelope.Tick(watch.ElapsedMilliseconds, false, .1, 150, 200);
                        Assert.IsFalse(volume.Update(all, [selected, other], envelope.Gain, protectedIds));
                    }

                    Assert.AreEqual(.39f, selected.Volume, .0002f);
                    Assert.AreEqual(otherOriginal, other.Volume, 0.0002f);
                    Assert.AreEqual(masterOriginal, endpoint.AudioEndpointVolume.MasterVolumeLevelScalar, .0002f);
                }

                volume.Update(all, [selected], .1, protectedIds);
                volume.RestoreMissing(all, [other]);
                Assert.AreEqual(.39f, selected.Volume, .0002f);
            }
            finally
            {
                selected.Volume = original;
            }
        }
        finally
        {
            otherClient.Stop();
            selectedClient.Stop();
        }
    }

    /// <summary>只选择已核对的非蓝牙输出，避免测试触碰耳机免提设备。</summary>
    /// <param name="enumerator">本次测试使用的 Windows 端点枚举器。</param>
    /// <returns>用于专用静音播放会话的端点。</returns>
    private static MMDevice FindTestEndpoint(MMDeviceEnumerator enumerator)
    {
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            if (EndpointDeviceTree.ReadInputTransport(device.ID, device.InstanceId) is InputTransport.InternalOrUsb or InputTransport.Software)
            {
                return device;
            }

            device.Dispose();
        }

        Assert.Inconclusive("找不到可用于静音测试的非蓝牙输出。");
        throw new InvalidOperationException("无可用静音测试端点。");
    }

    /// <summary>只返回 PID 和随机会话 GUID 都与当前测试匹配的控制句柄。</summary>
    /// <param name="query">当前 Core Audio 会话查询器。</param>
    /// <param name="endpoint">由测试选中的输出端点。</param>
    /// <param name="id">初始化静音流时指定的随机会话 GUID。</param>
    /// <returns>当前测试专有的会话控制。</returns>
    private static AudioSessionControl FindOwnedSession(SessionQuery query, string endpoint, Guid id)
    {
        foreach (var identity in query.Read(endpoint))
        {
            var session = identity.Control;
            if (identity.HasSingleOwner && identity.ProcessId == Environment.ProcessId
                && session.GetSessionIdentifier.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return session;
            }

            session.Dispose();
        }

        Assert.Fail("未找到指定随机 GUID 对应的测试会话，未尝试写入音量。");
        throw new InvalidOperationException("无测试会话。");
    }
}
