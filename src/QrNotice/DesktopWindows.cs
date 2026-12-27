using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace QrNotice;

/// <summary>Passes the pixels of every visible window to a callback, including windows covered by others.</summary>
[ExcludeFromCodeCoverage(Justification = "Native calls: need a real desktop.")]
internal static unsafe partial class DesktopWindows
{
    private const int MinSize = 100;

    public static void ForEach(Action<SKBitmap> visit)
    {
        if (OperatingSystem.IsWindows()) ForEachWin32(visit);
        else ForEachX11(visit);
    }

    private static void Visit(Action<SKBitmap> visit, void* pixels, int width, int height, int stride)
    {
        using var bitmap = new SKBitmap();
        bitmap.InstallPixels(new(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque), (nint)pixels, stride);
        visit(bitmap);
    }

    // ---- X11. Windows that vanish meanwhile only raise errors that Avalonia's X error handler absorbs. ----

    private const string X11 = "libX11.so.6";
    private const int Viewable = 2, InputOutput = 1, ZPixmap = 2;

    private static void ForEachX11(Action<SKBitmap> visit)
    {
        var display = XOpenDisplay(0);
        if (display == 0) return;
        try
        {
            if (XQueryTree(display, XDefaultRootWindow(display), out _, out _, out var windows, out var count) == 0) return;
            for (var i = 0; i < count; i++)
            {
                if (XGetWindowAttributes(display, windows[i], out var a) == 0) continue;
                if (a.MapState != Viewable || a.Class != InputOutput || a.Width < MinSize || a.Height < MinSize) continue;

                var image = XGetImage(display, windows[i], 0, 0, (uint)a.Width, (uint)a.Height, nuint.MaxValue, ZPixmap);
                if (image is null) continue;
                if (image->BitsPerPixel == 32) Visit(visit, image->Data, image->Width, image->Height, image->BytesPerLine);
                XDestroyImage(image);
            }

            XFree(windows);
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XWindowAttributes
    {
        public int X, Y, Width, Height, BorderWidth, Depth;
        public nint Visual, Root;
        public int Class, BitGravity, WinGravity, BackingStore;
        public nuint BackingPlanes, BackingPixel;
        public int SaveUnder;
        public nint Colormap;
        public int MapInstalled, MapState;
        public nint AllEventMasks, YourEventMask, DoNotPropagateMask;
        public int OverrideRedirect;
        public nint Screen;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XImage
    {
        public int Width, Height, XOffset, Format;
        public byte* Data;
        public int ByteOrder, BitmapUnit, BitmapBitOrder, BitmapPad, Depth, BytesPerLine, BitsPerPixel;
        // More fields follow; Xlib allocates and frees the struct, so they are not needed here.
    }

    [LibraryImport(X11)] private static partial nint XOpenDisplay(nint name);
    [LibraryImport(X11)] private static partial int XCloseDisplay(nint display);
    [LibraryImport(X11)] private static partial nint XDefaultRootWindow(nint display);
    [LibraryImport(X11)] private static partial int XQueryTree(nint display, nint window, out nint root, out nint parent, out nint* children, out uint count);
    [LibraryImport(X11)] private static partial int XGetWindowAttributes(nint display, nint window, out XWindowAttributes attributes);
    [LibraryImport(X11)] private static partial XImage* XGetImage(nint display, nint window, int x, int y, uint width, uint height, nuint planes, int format);
    [LibraryImport(X11)] private static partial int XDestroyImage(XImage* image);
    [LibraryImport(X11)] private static partial int XFree(void* data);

    // ---- Windows ----

    private const uint RenderFullContent = 2;

    private static void ForEachWin32(Action<SKBitmap> visit)
    {
        var handle = GCHandle.Alloc(visit);
        try
        {
            EnumWindows(&OnWindow, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }
    }

    [UnmanagedCallersOnly]
    private static int OnWindow(nint window, nint state)
    {
        if (IsWindowVisible(window) == 0 || IsIconic(window) != 0 || GetWindowRect(window, out var r) == 0) return 1;
        var (width, height) = (r.Right - r.Left, r.Bottom - r.Top);
        if (width < MinSize || height < MinSize) return 1;

        // A negative height makes the rows run from top to bottom.
        var header = new BitmapInfoHeader { Size = sizeof(BitmapInfoHeader), Width = width, Height = -height, Planes = 1, BitCount = 32 };
        var dc = CreateCompatibleDC(0);
        var bitmap = CreateDIBSection(dc, &header, 0, out var pixels, 0, 0);
        if (bitmap != 0)
        {
            var previous = SelectObject(dc, bitmap);
            if (PrintWindow(window, dc, RenderFullContent) != 0)
                Visit((Action<SKBitmap>)GCHandle.FromIntPtr(state).Target!, pixels, width, height, width * 4);
            SelectObject(dc, previous);
            DeleteObject(bitmap);
        }

        DeleteDC(dc);
        return 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size, Width, Height;
        public short Planes, BitCount;
        public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ColorsUsed, ColorsImportant;
    }

    [LibraryImport("user32")] private static partial int EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint state);
    [LibraryImport("user32")] private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32")] private static partial int IsIconic(nint window);
    [LibraryImport("user32")] private static partial int GetWindowRect(nint window, out Rect rect);
    [LibraryImport("user32")] private static partial int PrintWindow(nint window, nint dc, uint flags);
    [LibraryImport("gdi32")] private static partial nint CreateCompatibleDC(nint dc);
    [LibraryImport("gdi32")] private static partial nint CreateDIBSection(nint dc, BitmapInfoHeader* info, uint usage, out void* pixels, nint section, uint offset);
    [LibraryImport("gdi32")] private static partial nint SelectObject(nint dc, nint item);
    [LibraryImport("gdi32")] private static partial int DeleteObject(nint item);
    [LibraryImport("gdi32")] private static partial int DeleteDC(nint dc);
}
