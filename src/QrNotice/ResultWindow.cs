using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace QrNotice;

/// <summary>A failed scan, with a message written for the user.</summary>
internal sealed class ScanException(string message, Exception? cause = null) : Exception(message, cause);

internal sealed class ResultWindow : Window
{
    private readonly Func<CancellationToken, Task<Scan>> _scan;
    private readonly CancellationTokenSource _closed = new();
    private readonly TextBlock _status = new() { FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };
    private readonly Button _retry = new() { Content = "Retry" };
    private readonly StackPanel _codes = new() { Spacing = 16 };
    private readonly Viewbox _picture = new();

    public ResultWindow(Func<CancellationToken, Task<Scan>> scan)
    {
        _scan = scan;
        _retry.Click += async (_, _) => await ScanAsync();

        Title = "QR Notice";
        (Width, Height) = (1100, 560);
        var side = new DockPanel { Margin = new(16) };
        DockPanel.SetDock(_status, Dock.Top);
        DockPanel.SetDock(_retry, Dock.Bottom);
        side.Children.AddRange([_status, _retry, new ScrollViewer { Content = _codes, Margin = new(0, 16) }]);
        Grid.SetColumn(side, 1);
        Content = new Grid { ColumnDefinitions = new("*,340"), Children = { _picture, side } };
    }

    public async Task ScanAsync()
    {
        if (!_retry.IsEnabled) return;
        _retry.IsEnabled = false;
        _status.Text = "Scanning…";
        _codes.Children.Clear();
        _picture.Child = null;
        try
        {
            Display(await _scan(_closed.Token));
        }
        catch (Exception e)
        {
            _status.Text = e is ScanException ? e.Message : "Sorry, something went wrong. Please press Retry.";
        }
        _retry.IsEnabled = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed.Cancel();
        base.OnClosed(e);
    }

    private void Display(Scan scan)
    {
        var bitmap = new Bitmap(new MemoryStream(scan.Image));
        var (width, height) = (bitmap.PixelSize.Width, bitmap.PixelSize.Height);
        var canvas = new Canvas { Width = width, Height = height };
        canvas.Children.Add(new Image { Source = bitmap, Width = width, Height = height });

        for (var i = 0; i < scan.Codes.Length; i++)
        {
            var (text, corners) = scan.Codes[i];
            canvas.Children.Add(new Polygon { Points = corners, Stroke = Brushes.Lime, StrokeThickness = width / 240d });
            canvas.Children.Add(Badge(i + 1, corners[0], width / 40d));
            _codes.Children.Add(Row(i + 1, text));
        }

        _picture.Child = canvas;
        _status.Text = scan.Codes.Length switch
        {
            0 => "No QR code found.\n\nHold it a bit closer to the camera and keep it still, then press Retry.",
            1 => "1 QR code found",
            var n => $"{n} QR codes found",
        };
    }

    private static Border Badge(int number, Point at, double size) => new()
    {
        [Canvas.LeftProperty] = at.X,
        [Canvas.TopProperty] = at.Y,
        Background = Brushes.Lime,
        Padding = new(size / 4, 0),
        Child = new TextBlock { Text = $"{number}", FontSize = size, Foreground = Brushes.Black },
    };

    private StackPanel Row(int number, string text)
    {
        var copy = new Button { Content = "Copy" };
        copy.Click += async (_, _) => await Clipboard!.SetTextAsync(text);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { copy } };
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            actions.Children.Insert(0, new HyperlinkButton { Content = "Open", NavigateUri = uri });

        return new()
        {
            Spacing = 4,
            Children = { new SelectableTextBlock { Text = $"{number}  {text}", TextWrapping = TextWrapping.Wrap }, actions },
        };
    }
}
