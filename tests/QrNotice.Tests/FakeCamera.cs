using System.Runtime.CompilerServices;
using FlashCap;
using FlashCap.Utilities;

namespace QrNotice.Tests;

/// <summary>A FlashCap device that plays the given JPEG frames in a loop.</summary>
internal sealed class FakeCamera(string name, params byte[][] frames)
    : CaptureDeviceDescriptor(name, name, [Format(PixelFormats.JPEG, 1280, 720)], new DefaultBufferPool())
{
    public static VideoCharacteristics Format(PixelFormats format, int width, int height, int fps = 30) =>
        new(format, width, height, new Fraction(fps, 1));

    public bool IsBusy { get; init; }
    public int Opened { get; private set; }
    public bool Released { get; private set; }

    public override object Identity => Name;
    public override DeviceTypes DeviceType => DeviceTypes.V4L2;

    protected override async Task<CaptureDevice> OnOpenWithFrameProcessorAsync(
        VideoCharacteristics characteristics, TranscodeFormats transcodeFormat, FrameProcessor processor, CancellationToken ct)
    {
        Opened++;
        await Task.Yield();
        if (IsBusy) throw new ArgumentException("Couldn't set video format");
        return new Device(this, frames, processor);
    }

    private sealed class Device(FakeCamera owner, byte[][] frames, FrameProcessor processor) : CaptureDevice(owner.Name, owner.Name)
    {
        private readonly CancellationTokenSource _stop = new();
        private Task _playing = Task.CompletedTask;

        protected override Task OnInitializeAsync(
            VideoCharacteristics characteristics, TranscodeFormats transcodeFormat, FrameProcessor frameProcessor, CancellationToken ct) =>
            Task.CompletedTask;

        protected override Task OnStartAsync(CancellationToken ct)
        {
            _playing = Task.Run(Play, ct);
            return Task.CompletedTask;
        }

        protected override async Task OnStopAsync(CancellationToken ct)
        {
            _stop.Cancel();
            await _playing;
        }

        protected override async Task OnDisposeAsync()
        {
            await processor.DisposeAsync();
            owner.Released = true;
        }

        private async Task Play()
        {
            for (var i = 0; frames.Length > 0 && !_stop.IsCancellationRequested; i++)
            {
                Send(frames[i % frames.Length], i);
                await Task.Delay(15);
            }
        }

        private unsafe void Send(byte[] frame, int index)
        {
            fixed (byte* data = frame) processor.OnFrameArrived(this, (nint)data, frame.Length, index, index);
        }

        protected override unsafe void OnCapture(nint data, int size, long timestamp, long index, PixelBuffer buffer)
        {
            // BITMAPINFOHEADER: size, width, height, planes + bits, "MJPG", image size, ...
            var header = stackalloc int[10] { 40, 1280, 720, 1 | 24 << 16, 0x47504A4D, size, 0, 0, 0, 0 };
            CopyIn(buffer, (nint)header, data, size, timestamp, index, TranscodeFormats.Auto);
        }

        [UnsafeAccessor(UnsafeAccessorKind.Method)]
        private static extern void CopyIn(
            PixelBuffer buffer, nint header, nint data, int size, long timestamp, long index, TranscodeFormats format);
    }
}
