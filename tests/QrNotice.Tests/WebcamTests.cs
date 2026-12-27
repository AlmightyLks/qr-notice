using System.Diagnostics;
using FlashCap;
using static QrNotice.Tests.FakeCamera;

namespace QrNotice.Tests;

public class WebcamTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Keeps_the_frame_with_the_most_codes_and_releases_the_camera()
    {
        var both = TestImage.Jpeg("a", "b");
        var camera = new FakeCamera("cam", [1, 2, 3], TestImage.Jpeg(), TestImage.Jpeg("a"), both);

        var scan = await Webcam.ScanAsync(camera, Timeout * 5, Ct);

        Assert.Equal(both, scan.Image);
        Assert.Equal(["a", "b"], scan.Codes.Select(c => c.Text).Order());
        Assert.True(camera.Released);
    }

    [Fact]
    public async Task Stops_early_once_a_code_is_found()
    {
        var clock = Stopwatch.StartNew();
        await Webcam.ScanAsync(new FakeCamera("cam", TestImage.Jpeg("a")), TimeSpan.FromSeconds(10), Ct);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0.8, 8);
    }

    [Fact]
    public async Task Returns_a_frame_even_without_codes()
    {
        var empty = TestImage.Jpeg();
        var scan = await Webcam.ScanAsync(new FakeCamera("cam", empty), Timeout, Ct);
        Assert.Equal(empty, scan.Image);
        Assert.Empty(scan.Codes);
    }

    [Fact]
    public async Task Reports_a_camera_that_sends_nothing()
    {
        var error = await Assert.ThrowsAsync<TimeoutException>(() => Webcam.ScanAsync(new FakeCamera("cam"), Timeout / 10, Ct));
        Assert.StartsWith("cam sent no image", error.Message);
    }

    [Fact]
    public async Task Cancelling_releases_the_camera()
    {
        var camera = new FakeCamera("cam", TestImage.Jpeg());
        using var cancel = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Webcam.ScanAsync(camera, Timeout, cancel.Token));
        Assert.True(camera.Released);
    }

    [Fact]
    public void Picks_the_largest_fast_format_up_to_full_hd()
    {
        var best = Format(PixelFormats.JPEG, 1920, 1080, 60);
        Assert.Same(best, Best(
            Format(PixelFormats.Unknown, 1920, 1080, 90), Format(PixelFormats.JPEG, 3840, 2160), Format(PixelFormats.YUYV, 1920, 1080, 90),
            Format(PixelFormats.JPEG, 1920, 1080), best, Format(PixelFormats.JPEG, 1280, 720, 90)));
    }

    [Fact]
    public void Falls_back_to_the_smallest_format_above_full_hd()
    {
        var best = Format(PixelFormats.JPEG, 2560, 1440);
        Assert.Same(best, Best(Format(PixelFormats.JPEG, 3840, 2160), best));
    }

    private static VideoCharacteristics Best(params VideoCharacteristics[] formats) => Webcam.BestFormat(new Descriptor(formats));

    private sealed class Descriptor(VideoCharacteristics[] formats) : CaptureDeviceDescriptor("", "", formats, new DefaultBufferPool())
    {
        public override object Identity => Name;
        public override DeviceTypes DeviceType => DeviceTypes.V4L2;
        protected override Task<CaptureDevice> OnOpenWithFrameProcessorAsync(
            VideoCharacteristics c, TranscodeFormats t, FrameProcessor p, CancellationToken ct) => throw new NotSupportedException();
    }
}
