using SkiaSharp;
using ZXingCpp;

namespace QrNotice.Tests;

internal static class TestImage
{
    public const int Width = 1280, Height = 720, CodeSize = 260;

    /// <summary>A grey webcam-like JPEG with one QR code per text, each tilted a little more than the last.</summary>
    public static byte[] Jpeg(params string[] texts)
    {
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Gray);
        for (var i = 0; i < texts.Length; i++)
        {
            using var code = QrCode(texts[i]);
            canvas.Save();
            canvas.Translate(200 + i * 420, 360);
            canvas.RotateDegrees(i * 20);
            canvas.DrawImage(code, SKRect.Create(-CodeSize / 2f, -CodeSize / 2f, CodeSize, CodeSize));
            canvas.Restore();
        }

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 85);
        return data.ToArray();
    }

    private static SKImage QrCode(string text)
    {
        using var barcode = new Barcode(text, BarcodeFormat.QRCode);
        using var options = new WriterOptions { Scale = 8, AddQuietZones = true };
        using var image = barcode.ToImage(options);
        return SKImage.FromPixelCopy(new SKImageInfo(image.Width, image.Height, SKColorType.Gray8), image.ToArray());
    }
}
