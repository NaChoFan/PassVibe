using PassVibe.Audio.Windows;
using PassVibe.Audio.Models;
using PassVibe.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PassVibe.Tests.Detection;

[TestClass]
public sealed class InputSafetyTests
{
    /// <summary>覆盖本机观察到的免提、Intel 和虚拟设备链，以及蓝牙控制器输入出现在 USB 总线下的情况。</summary>
    [TestMethod]
    public void PnpIdentifiesBluetoothBeforeAnyUpstreamUsbController()
    {
        Assert.AreEqual(InputTransport.Bluetooth,
            EndpointDeviceTree.Classify([@"SWD\MMDEVAPI\endpoint", @"BTHHFENUM\BthHFPAudio\headset", @"USB\VID_1234&PID_5678\controller"]));
        Assert.AreEqual(InputTransport.Bluetooth, EndpointDeviceTree.Classify([@"BTHLEDEVICE\audio"]));
        Assert.AreEqual(InputTransport.InternalOrUsb,
            EndpointDeviceTree.Classify([@"SWD\MMDEVAPI\endpoint", @"INTELAUDIO\internal"]));
        Assert.AreEqual(InputTransport.Software,
            EndpointDeviceTree.Classify([@"SWD\MMDEVAPI\endpoint", @"ROOT\MEDIA\virtual"]));
        Assert.AreEqual(InputTransport.Unknown, EndpointDeviceTree.Classify([@"SWD\MMDEVAPI\endpoint", @"PCI\VEN_1234\controller"]));
    }

    /// <summary>自动项获得设备、设备暂时离开及名称刷新期间始终保留同一个下拉框对象。</summary>
    [TestMethod]
    public void AutomaticMicrophoneOptionKeepsItsSelectionDuringRefresh()
    {
        var options = new AudioOptions();
        Assert.IsTrue(options.Synchronize([new("default", "自动 · 等待设备")], "default", null, "关闭"));
        var selected = options.Find("default");

        Assert.IsFalse(options.Synchronize([new("default", "自动 · Intel", EndpointId: "intel", IsPhysicalInput: true)],
            "default", null, "关闭"));
        Assert.AreSame(selected, options.Find("default"));
        Assert.AreEqual("自动 · Intel", selected!.Label);
        Assert.AreEqual("intel", selected.Choice.EndpointId);

        options.Synchronize([new("default", "自动 · 仅对端语音")], "default", null, "关闭");
        Assert.AreSame(selected, options.Find("default"));
        Assert.AreEqual("自动 · 仅对端语音", selected.Label);
        Assert.IsNull(selected.Choice.EndpointId);
    }
}
