using FlashCap;

namespace QrNotice;

internal sealed record Scan(byte[] Image, QrCode[] Codes);

internal static class Webcam
{
    private const int MaxPixels = 1920 * 1080;

    /// <summary>
    /// Scans until <paramref name="timeout"/> and returns the frame with the most QR codes.
    /// After the first hit it only keeps looking for a tenth of that time.
    /// </summary>
    public static async Task<Scan> ScanAsync(CaptureDeviceDescriptor camera, TimeSpan timeout, CancellationToken ct)
    {
        Scan? best = null;
        using var done = CancellationTokenSource.CreateLinkedTokenSource(ct);

        await using (var device = await camera.OpenAsync(BestFormat(camera), OnFrame, ct))
        {
            done.CancelAfter(timeout);
            await device.StartAsync(ct);
            await Task.Delay(Timeout.Infinite, done.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await device.StopAsync(CancellationToken.None);
        }

        ct.ThrowIfCancellationRequested();
        return best ?? throw new TimeoutException($"{camera.Name} sent no image. Is another app using it?");

        void OnFrame(PixelBufferScope frame)
        {
            if (QrReader.Read(frame.Buffer.ReferImage()) is not { } codes || codes.Length < best?.Codes.Length) return;
            if (codes.Length > 0 && best is not { Codes.Length: > 0 }) done.CancelAfter(timeout / 10);
            best = new(frame.Buffer.CopyImage(), codes);
        }
    }

    public static bool IsUsable(CaptureDeviceDescriptor camera) => camera.Characteristics.Any(IsSupported);

    /// <summary>Largest format up to Full HD, preferring JPEG (higher frame rates over USB), then speed.</summary>
    internal static VideoCharacteristics BestFormat(CaptureDeviceDescriptor camera) =>
        camera.Characteristics.Where(IsSupported).MaxBy(f =>
        {
            var pixels = f.Width * f.Height;
            return (pixels <= MaxPixels ? pixels : -pixels, f.PixelFormat == PixelFormats.JPEG, f.FramesPerSecond);
        })!;

    private static bool IsSupported(VideoCharacteristics format) => format.PixelFormat != PixelFormats.Unknown;
}
