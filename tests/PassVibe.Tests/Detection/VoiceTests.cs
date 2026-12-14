using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using PassVibe.Audio.Detection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PassVibe.Tests.Detection;

[TestClass]
public sealed class VoiceTests
{
    /// <summary>验证 44.1 kHz 双声道内存流能不漂移地生成模型的 16 kHz 语音帧。</summary>
    [TestMethod]
    public void PcmStereoUsesStableSampleCount()
    {
        var stream = new PcmFrames(44100, 2);
        var input = Enumerable.Repeat((short)8192, 44100 * 2).ToArray();
        var frames = 0;
        stream.Feed(input, input.Length, samples =>
        {
            Assert.AreEqual(0.25f, samples[0], 0.000001f);
            frames++;
        });
        Assert.AreEqual(31, frames);
    }

    /// <summary>用本地系统合成语音测试模型正例，并验证静音与干净提示音不会被判为语音。</summary>
    [TestMethod]
    public void NativeVoiceModelAcceptsSyntheticSpeechAndRejectsTone()
    {
        using var detector = new LocalVoiceDetector(-55);
        var frame = new float[512];
        for (var i = 0; i < 30; i++)
        {
            Assert.IsFalse(detector.Accept(frame));
        }

        for (var n = 0; n < 30; n++)
        {
            for (var i = 0; i < frame.Length; i++)
            {
                frame[i] = 0.15f * MathF.Sin(2 * MathF.PI * 780 * ((n * 512 + i) / 16000f));
            }

            Assert.IsFalse(detector.Accept(frame));
        }

        using var voice = new SpeechSynthesizer();
        using var pcm = new MemoryStream();
        voice.SetOutputToAudioStream(pcm, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
        voice.Speak("Please turn down the background music while we are speaking. Keep listening through the next sentence.");
        var raw = pcm.ToArray();
        var start = raw.AsSpan().StartsWith("RIFF"u8) ? raw.AsSpan().IndexOf("data"u8) + 8 : 0;
        for (var repetition = 0; repetition < 2; repetition++)
        {
            var detectedAtStart = false;
            var detectedLater = false;
            for (var offset = start; offset + 1024 <= raw.Length; offset += 1024)
            {
                for (var s = 0; s < frame.Length; s++)
                {
                    frame[s] = BitConverter.ToInt16(raw, offset + s * 2) / 32768f;
                }

                if (detector.Accept(frame))
                {
                    detectedAtStart |= offset - start < 48 * 1024;
                    detectedLater |= offset - start >= 96 * 1024;
                }
            }

            Assert.IsTrue(detectedAtStart);
            Assert.IsTrue(detectedLater);
            Array.Clear(frame);
            for (var i = 0; i < 30; i++)
            {
                Assert.IsFalse(detector.Accept(frame));
            }
        }
    }
}
