using SkiaSharp;

namespace QrNotice.Tests;

public class WindowScannerTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_the_window_with_the_most_codes()
    {
        SKBitmap[] windows = [Image("a"), Image("a", "b"), Image(), Image("c")];
        var scan = await WindowScanner.ScanAsync(visit => Array.ForEach(windows, visit), Timeout, Ct);
        Assert.Equal(["a", "b"], scan!.Codes.Select(c => c.Text).Order());
        Assert.Equal(2, QrReader.Read(scan.Image)!.Length);
    }

    [Fact]
    public async Task Keeps_looking_until_a_code_appears()
    {
        var passes = 0;
        using var window = Image("late");
        var scan = await WindowScanner.ScanAsync(visit => { if (++passes == 3) visit(window); }, Timeout, Ct);
        Assert.Equal("late", Assert.Single(scan!.Codes).Text);
    }

    [Fact]
    public async Task Gives_up_after_the_timeout() => Assert.Null(await WindowScanner.ScanAsync(_ => { }, Timeout / 5, Ct));

    [Fact]
    public void Reads_mirrored_codes_like_a_video_call_preview()
    {
        using var original = Image("https://one.example");
        using var mirrored = new SKBitmap(original.Info);
        using var canvas = new SKCanvas(mirrored);
        canvas.Scale(-1, 1, original.Width / 2f, 0);
        canvas.DrawBitmap(original, 0, 0);
        canvas.Flush();
        Assert.Equal("https://one.example", Assert.Single(QrReader.Read(mirrored)).Text);
    }

    private static SKBitmap Image(params string[] texts) => SKBitmap.Decode(TestImage.Jpeg(texts));
}
