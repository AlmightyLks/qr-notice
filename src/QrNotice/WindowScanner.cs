using System.Diagnostics;
using SkiaSharp;

namespace QrNotice;

/// <summary>Reads QR codes from other apps' windows, for when one of them is using the webcam.</summary>
internal static class WindowScanner
{
    /// <summary>Returns the window with the most QR codes, or null if none shows up before <paramref name="timeout"/>.</summary>
    public static async Task<Scan?> ScanAsync(Action<Action<SKBitmap>> forEachWindow, TimeSpan timeout, CancellationToken ct)
    {
        Scan? best = null;
        var clock = Stopwatch.StartNew();
        do
        {
            // Waiting first lets our own window clear the previous result, so it is not read again.
            await Task.Delay(100, ct);
            forEachWindow(window =>
            {
                var codes = QrReader.Read(window);
                if (codes.Length <= (best?.Codes.Length ?? 0)) return;
                using var jpeg = window.Encode(SKEncodedImageFormat.Jpeg, 90);
                best = new(jpeg.ToArray(), codes);
            });
        } while (best is null && clock.Elapsed < timeout);

        return best;
    }
}
