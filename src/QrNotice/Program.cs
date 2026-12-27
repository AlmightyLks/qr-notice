using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using FlashCap;
using FlashCap.Devices;

namespace QrNotice;

[ExcludeFromCodeCoverage(Justification = "Entry point: needs a real display and blocks until quit.")]
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Every Linux desktop has HarfBuzz, so releases do not ship a copy.
        if (OperatingSystem.IsLinux())
            NativeLibrary.SetDllImportResolver(typeof(HarfBuzzSharp.Buffer).Assembly, (_, _, _) => NativeLibrary.Load("libharfbuzz.so.0"));

        UsePlatform(AppBuilder.Configure(() => new App(FindCameras, DesktopWindows.ForEach)))
            .UseSkia()
            .UseHarfBuzz()
            .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    // Unlike UsePlatformDetect, this lets the compiler drop the code of the other systems.
    private static AppBuilder UsePlatform(AppBuilder app) => OperatingSystem.IsWindows()
        ? app.UseWin32().With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
        : app.UseX11();

    // FlashCap's default enumeration includes DirectShow, which does not work with Native AOT.
    private static CaptureDeviceDescriptor[] FindCameras()
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return new MediaFoundationDevices().GetDescriptors();
        if (OperatingSystem.IsLinux()) return new V4L2Devices().GetDescriptors();
        throw new PlatformNotSupportedException("QR Notice runs on Linux and Windows.");
    }
}
