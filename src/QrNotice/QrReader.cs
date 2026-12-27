using Avalonia;
using SkiaSharp;
using ZXingCpp;

namespace QrNotice;

internal sealed record QrCode(string Text, Point[] Corners);

internal static class QrReader
{
    /// <summary>Finds every QR code in an encoded image, or returns null if the image is damaged.</summary>
    public static QrCode[]? Read(ReadOnlySpan<byte> image)
    {
        using var data = SKData.CreateCopy(image);
        using var codec = SKCodec.Create(data);
        if (codec is null) return null;

        using var bitmap = SKBitmap.Decode(codec, codec.Info.WithColorType(SKColorType.Bgra8888));
        return bitmap is null ? null : Read(bitmap);
    }

    public static QrCode[] Read(SKBitmap bitmap)
    {
        using var reader = new BarcodeReader { Formats = BarcodeFormat.QRCode };
        return Array.ConvertAll(
            reader.Read(bitmap.GetPixelSpan(), bitmap.Width, bitmap.Height, ImageFormat.BGRA, bitmap.RowBytes),
            ToQrCode);
    }

    private static QrCode ToQrCode(Barcode barcode)
    {
        using (barcode)
        {
            var p = barcode.Position;
            return new(barcode.Text, [At(p.TopLeft), At(p.TopRight), At(p.BottomRight), At(p.BottomLeft)]);
        }
    }

    private static Point At(PointI p) => new(p.X, p.Y);
}
