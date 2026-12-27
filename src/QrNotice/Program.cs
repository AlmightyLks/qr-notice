using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using FlashCap;
using FlashCap.Devices;

namespace QrNotice;

[ExcludeFromCodeCoverage(Justification = "Entry point: needs a real display and blocks until quit.")]
internal static class Program
{
    [STAThread]
    private static void Main(string[] args) => AppBuilder.Configure(() => new App(FindCameras))
        .UsePlatformDetect()
        .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);

    // FlashCap's default enumeration includes DirectShow, which does not work with Native AOT.
    private static CaptureDeviceDescriptor[] FindCameras()
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return new MediaFoundationDevices().GetDescriptors();
        if (OperatingSystem.IsLinux()) return new V4L2Devices().GetDescriptors();
        throw new PlatformNotSupportedException("QR Notice runs on Linux and Windows.");
    }
}
