using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using FlashCap;
using QrNotice.Tests;
using SkiaSharp;

[assembly: AvaloniaTestApplication(typeof(AppTests))]

namespace QrNotice.Tests;

public class AppTests
{
    private const string Link = "https://one.example/path";
    private static CaptureDeviceDescriptor[] _cameras = [];
    private static List<SKBitmap> _windowImages = [];

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure(() => new App(() => _cameras, visit => _windowImages.ForEach(visit)))
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    private static NativeMenu Menu => TrayIcon.GetIcons(Application.Current!)![0].Menu!;
    private static IEnumerable<NativeMenuItem> Cameras => Submenu.TakeWhile(i => i is not NativeMenuItemSeparator).Cast<NativeMenuItem>();
    private static IList<NativeMenuItemBase> Submenu => Find(Menu.Items, "Webcam").Menu!.Items;

    private static NativeMenuItem Find(IEnumerable<NativeMenuItemBase> items, string header) =>
        items.OfType<NativeMenuItem>().Single(i => i.Header == header);

    private static void Click(NativeMenuItem item) => ((INativeMenuItemExporterEventsImplBridge)item).RaiseClicked();

    private static void PlugIn(params CaptureDeviceDescriptor[] cameras)
    {
        _cameras = cameras;
        Click(Find(Submenu, "Refresh"));
    }

    [AvaloniaFact]
    public void Webcam_menu_ticks_the_choice_and_keeps_it_after_refresh()
    {
        PlugIn(new FakeCamera("Logitech"), new FakeCamera("Hama"));
        Assert.Equal([("Logitech", true), ("Hama", false)], Cameras.Select(i => (i.Header!, i.IsChecked)));

        Click(Find(Submenu, "Hama"));
        PlugIn(new FakeCamera("Logitech"), new FakeCamera("Hama"));
        Assert.Equal([("Logitech", false), ("Hama", true)], Cameras.Select(i => (i.Header!, i.IsChecked)));

        PlugIn(new FakeCamera("Logitech"));
        Assert.Equal([("Logitech", true)], Cameras.Select(i => (i.Header!, i.IsChecked)));
    }

    [AvaloniaFact]
    public async Task Detect_scans_with_the_chosen_webcam_and_reuses_the_window()
    {
        var (first, second) = (new FakeCamera("first"), new FakeCamera("second", TestImage.Jpeg(Link)));
        PlugIn(first, second);
        Click(Find(Submenu, "second"));

        Click(Find(Menu.Items, "Detect"));
        var window = Window();
        Click(Find(Menu.Items, "Detect"));

        await Until(() => Has(window, "1 QR code found"));
        Assert.Same(window, Window());
        Assert.Equal((0, 1), (first.Opened, second.Opened));
        window.Close();

        Click(Find(Menu.Items, "Detect"));
        Assert.NotSame(window, Window());
        Window().Close();
    }

    [AvaloniaFact]
    public void Detect_without_a_webcam_says_so()
    {
        PlugIn();
        Click(Find(Menu.Items, "Detect"));
        Assert.Contains(Texts(Window()), t => t.StartsWith("We couldn't find a webcam"));
        Window().Close();
    }

    [AvaloniaTheory]
    [InlineData(true, "1 QR code found")]
    [InlineData(false, "We couldn't use your webcam")]
    public async Task Detect_reads_open_windows_when_the_webcam_is_busy(bool shown, string expected)
    {
        PlugIn(new FakeCamera("busy") { IsBusy = true });
        _windowImages = shown ? [SKBitmap.Decode(TestImage.Jpeg(Link))] : [];
        Click(Find(Menu.Items, "Detect"));
        var window = Window();
        await Until(() => Texts(window).Any(t => t.StartsWith(expected)));
        window.Close();
    }

    [AvaloniaFact]
    public void Quit_shuts_the_app_down()
    {
        var quit = false;
        using var lifetime = new ClassicDesktopStyleApplicationLifetime();
        lifetime.Exit += (_, _) => quit = true;
        new App(() => [], _ => { }) { ApplicationLifetime = lifetime }.Quit();
        Assert.True(quit);
    }

    [AvaloniaFact]
    public void Quit_without_a_lifetime_does_nothing() => Click(Find(Menu.Items, "Quit"));

    [AvaloniaFact]
    public async Task Result_shows_outlines_texts_and_actions()
    {
        var jpeg = TestImage.Jpeg(Link, "javascript:alert(1)", "http://two.example");
        QrCode[] codes = [.. QrReader.Read(jpeg)!.OrderBy(c => c.Corners[0].X), new("plain text", [new(1, 1)])];
        var window = new ResultWindow(_ => Task.FromResult(new Scan(jpeg, codes)));
        window.Show();
        await window.ScanAsync();

        Assert.True(Has(window, "4 QR codes found"));
        Assert.Equal(codes.Select(c => c.Corners), All<Polygon>(window).Select(p => p.Points));
        Assert.Equal([$"1  {Link}", "2  javascript:alert(1)", "3  http://two.example", "4  plain text"], All<SelectableTextBlock>(window).Select(t => t.Text));
        Assert.Equal([new Uri(Link), new Uri("http://two.example")], All<HyperlinkButton>(window).Select(b => b.NavigateUri));

        All<Button>(window).First(b => b.Content is "Copy").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(Link, await window.Clipboard!.TryGetTextAsync());

        window.Close();
    }

    [AvaloniaFact]
    public async Task Retry_scans_again_and_closing_cancels()
    {
        var scans = new List<CancellationToken>();
        var window = new ResultWindow(ct =>
        {
            scans.Add(ct);
            return Task.FromResult(new Scan(TestImage.Jpeg(), []));
        });
        window.Show();
        await window.ScanAsync();
        Assert.Contains(Texts(window), t => t.StartsWith("No QR code found"));

        All<Button>(window).Single(b => b.Content is "Retry").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(2, scans.Count);

        window.Close();
        Assert.All(scans, ct => Assert.True(ct.IsCancellationRequested));
    }

    [AvaloniaFact]
    public async Task Technical_errors_are_not_shown()
    {
        var window = new ResultWindow(_ => throw new IOException("0x80070005"));
        window.Show();
        await window.ScanAsync();
        Assert.True(Has(window, "Sorry, something went wrong. Please press Retry."));
        window.Close();
    }

    private static ResultWindow Window() => Assert.Single(_windows);
    private static readonly List<ResultWindow> _windows = Track();

    private static List<ResultWindow> Track()
    {
        var open = new List<ResultWindow>();
        Avalonia.Controls.Window.WindowOpenedEvent.AddClassHandler<ResultWindow>((w, _) => open.Add(w));
        Avalonia.Controls.Window.WindowClosedEvent.AddClassHandler<ResultWindow>((w, _) => open.Remove(w));
        return open;
    }

    private static IEnumerable<T> All<T>(Window window) => window.GetLogicalDescendants().OfType<T>();
    private static IEnumerable<string> Texts(Window window) => All<TextBlock>(window).Select(t => t.Text ?? "");
    private static bool Has(Window window, string text) => Texts(window).Contains(text);

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++) await Task.Delay(25);
        Assert.True(condition());
    }
}
