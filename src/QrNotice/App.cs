using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Themes.Fluent;
using FlashCap;
using SkiaSharp;

namespace QrNotice;

internal sealed class App(Func<CaptureDeviceDescriptor[]> findCameras, Action<Action<SKBitmap>> forEachWindow) : Application
{
    private static readonly TimeSpan ScanTimeout = TimeSpan.FromSeconds(2);

    private readonly NativeMenu _cameraMenu = new();
    private CaptureDeviceDescriptor? _camera;
    private ResultWindow? _window;

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        RefreshCameras();
        TrayIcon.SetIcons(this,
        [
            new TrayIcon
            {
                Icon = new(AssetLoader.Open(new("avares://QrNotice/Assets/icon.png"))),
                ToolTipText = "QR Notice",
                Menu =
                [
                    Item("Detect", Detect),
                    new NativeMenuItem("Webcam") { Menu = _cameraMenu },
                    new NativeMenuItemSeparator(),
                    Item("Quit", Quit),
                ],
            },
        ]);
        base.OnFrameworkInitializationCompleted();
    }

    internal void Quit() => (ApplicationLifetime as IControlledApplicationLifetime)?.Shutdown();

    private async void Detect()
    {
        if (_window is null)
        {
            _window = new(ScanAsync);
            _window.Closed += (_, _) => _window = null;
            _window.Show();
        }

        _window.Activate();
        await _window.ScanAsync();
    }

    private Task<Scan> ScanAsync(CancellationToken ct) => _camera is { } camera
        ? Task.Run(() => ScanAsync(camera, ct), ct)
        : throw new ScanException(
            "We couldn't find a webcam. Plug one in, then right-click the tray icon and choose Webcam → Refresh.");

    private async Task<Scan> ScanAsync(CaptureDeviceDescriptor camera, CancellationToken ct)
    {
        try
        {
            return await Webcam.ScanAsync(camera, ScanTimeout, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Usually another app holds the webcam, so look for the picture in that app's window.
            return await WindowScanner.ScanAsync(forEachWindow, ScanTimeout, ct) ?? throw new ScanException(
                "We couldn't use your webcam. Another app, like Discord, is probably using it right now.\n\n" +
                "Make your camera picture bigger in that app so the QR code is easy to see, or turn the camera off there. " +
                "Then press Retry.", e);
        }
    }

    private void RefreshCameras()
    {
        var cameras = Array.FindAll(findCameras(), Webcam.IsUsable);
        _camera = cameras.FirstOrDefault(c => c.Identity.Equals(_camera?.Identity)) ?? cameras.FirstOrDefault();

        _cameraMenu.Items.Clear();
        foreach (var camera in cameras)
        {
            var item = Item(camera.Name, () => { _camera = camera; RefreshCameras(); });
            item.ToggleType = MenuItemToggleType.CheckBox;
            item.IsChecked = camera == _camera;
            _cameraMenu.Items.Add(item);
        }

        _cameraMenu.Items.Add(new NativeMenuItemSeparator());
        _cameraMenu.Items.Add(Item("Refresh", RefreshCameras));
    }

    private static NativeMenuItem Item(string header, Action onClick)
    {
        var item = new NativeMenuItem(header);
        item.Click += (_, _) => onClick();
        return item;
    }
}
