using System.Runtime.InteropServices;
using SkiaSharp;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// One decoded image frame sequence in tightly packed BGRA8888 premultiplied pixels, ready to
/// copy into an Avalonia writeable bitmap. Static images carry a single frame; animated GIF
/// and WebP files carry every frame with its duration. Instances are immutable until disposed
/// and are owned by the view or preview cache that requested them.
/// </summary>
public sealed class DecodedImage : IDisposable
{
    public static readonly TimeSpan DefaultFrameDuration = TimeSpan.FromMilliseconds(100);

    private byte[][]? _frames;
    private TimeSpan[]? _durations;

    internal DecodedImage(int width, int height, byte[][] frames, TimeSpan[] durations)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Decoded image dimensions must be positive.");
        }

        if (frames.Length == 0 || frames.Length != durations.Length)
        {
            throw new ArgumentException("Decoded image frame and duration counts must match.");
        }

        Width = width;
        Height = height;
        _frames = frames;
        _durations = durations;
    }

    public int Width { get; }

    public int Height { get; }

    public int ByteCount => Width * Height * 4;

    public bool IsAnimated => FrameCount > 1;

    public int FrameCount => _frames?.Length ?? 0;

    public bool IsDisposed => _frames is null;

    public IReadOnlyList<byte[]> Frames => _frames is null ? Array.Empty<byte[]>() : _frames;

    public IReadOnlyList<TimeSpan> FrameDurations => _durations is null ? Array.Empty<TimeSpan>() : _durations;

    public byte[] FrameAt(int index)
    {
        var frames = _frames ?? throw new ObjectDisposedException(nameof(DecodedImage));
        if (index < 0 || index >= frames.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return frames[index];
    }

    public TimeSpan DurationAt(int index)
    {
        var durations = _durations ?? throw new ObjectDisposedException(nameof(DecodedImage));
        if (index < 0 || index >= durations.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return durations[index];
    }

    /// <summary>
    /// Converts a Skia bitmap (for example the first page rendered by PDFtoImage) into a
    /// single-frame decoded image. Non-BGRA or non-premultiplied bitmaps are drawn through an
    /// offscreen surface first so callers always receive pixels in the layout the animation
    /// control expects.
    /// </summary>
    public static DecodedImage FromSkBitmap(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (bitmap.Width <= 0 || bitmap.Height <= 0)
        {
            throw new InvalidDataException("The rendered bitmap is empty.");
        }

        SKBitmap? converted = null;
        try
        {
            var source = bitmap;
            if (bitmap.ColorType != SKColorType.Bgra8888 || bitmap.AlphaType != SKAlphaType.Premul)
            {
                converted = new SKBitmap(new SKImageInfo(
                    bitmap.Width,
                    bitmap.Height,
                    SKColorType.Bgra8888,
                    SKAlphaType.Premul));
                using var canvas = new SKCanvas(converted);
                canvas.Clear(SKColors.Transparent);
                canvas.DrawBitmap(bitmap, 0, 0);
                canvas.Flush();
                source = converted;
            }

            int width = source.Width;
            int height = source.Height;
            int rowBytes = source.RowBytes;
            int packedRowBytes = width * 4;
            var pixels = new byte[height * packedRowBytes];
            var pointer = source.GetPixels();
            if (pointer == IntPtr.Zero)
            {
                throw new InvalidDataException("The rendered bitmap has no pixels.");
            }

            if (rowBytes == packedRowBytes)
            {
                Marshal.Copy(pointer, pixels, 0, pixels.Length);
            }
            else
            {
                var row = new byte[packedRowBytes];
                for (var y = 0; y < height; y++)
                {
                    Marshal.Copy(IntPtr.Add(pointer, y * rowBytes), row, 0, packedRowBytes);
                    Buffer.BlockCopy(row, 0, pixels, y * packedRowBytes, packedRowBytes);
                }
            }

            return new DecodedImage(
                width,
                height,
                [pixels],
                [DefaultFrameDuration]);
        }
        finally
        {
            converted?.Dispose();
        }
    }

    public void Dispose()
    {
        if (_frames is null)
        {
            return;
        }

        _frames = null;
        _durations = null;
    }
}

/// <summary>
/// Decodes PNG, JPEG, BMP, GIF and WebP images with SkiaSharp. Animated GIF/WebP files are
/// decoded frame by frame into full-size BGRA frames with their durations, capped at a
/// reasonable frame count and scaled down when either dimension exceeds
/// <see cref="MaxDecodeDimension"/> so previews stay bounded in memory.
/// </summary>
public static class ImageDecoding
{
    public const int MaxDecodeDimension = 1600;
    public const int MaxFrameCount = 600;
    public const long MaxInputBytes = 256L * 1024 * 1024;

    public static async Task<DecodedImage> DecodeAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return await Task.Run(() => Decode(stream, cancellationToken), cancellationToken);
    }

    public static DecodedImage Decode(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        cancellationToken.ThrowIfCancellationRequested();

        using var memory = new MemoryStream();
        CopyBounded(stream, memory, cancellationToken);
        memory.Position = 0;

        using var codec = SKCodec.Create(memory)
            ?? throw new InvalidDataException("Unsupported image format.");
        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0)
        {
            throw new InvalidDataException("The image has invalid dimensions.");
        }

        int requestedFrames = codec.FrameCount > 1 ? codec.FrameCount : 1;
        int frameCount = Math.Min(requestedFrames, MaxFrameCount);
        int sourceWidth = info.Width;
        int sourceHeight = info.Height;
        int targetWidth = sourceWidth;
        int targetHeight = sourceHeight;
        var maxDimension = Math.Max(sourceWidth, sourceHeight);
        if (maxDimension > MaxDecodeDimension)
        {
            var scale = (double)MaxDecodeDimension / maxDimension;
            targetWidth = Math.Max(1, (int)Math.Round(sourceWidth * scale));
            targetHeight = Math.Max(1, (int)Math.Round(sourceHeight * scale));
        }

        var decodeInfo = new SKImageInfo(
            sourceWidth,
            sourceHeight,
            SKColorType.Bgra8888,
            SKAlphaType.Premul);
        var forceOpaque = info.AlphaType == SKAlphaType.Opaque;
        var frames = new byte[frameCount][];
        var durations = new TimeSpan[frameCount];

        for (var frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pixels = new byte[decodeInfo.BytesSize];
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            SKCodecResult result;
            try
            {
                var options = new SKCodecOptions(frameIndex, -1);
                result = codec.GetPixels(decodeInfo, handle.AddrOfPinnedObject(), options);
            }
            finally
            {
                handle.Free();
            }

            if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            {
                throw new InvalidDataException($"Image frame {frameIndex} could not be decoded ({result}).");
            }

            if (forceOpaque)
            {
                for (var alphaIndex = 3; alphaIndex < pixels.Length; alphaIndex += 4)
                {
                    pixels[alphaIndex] = 255;
                }
            }

            if (targetWidth != sourceWidth || targetHeight != sourceHeight)
            {
                pixels = ResizeBgra(pixels, sourceWidth, sourceHeight, targetWidth, targetHeight);
            }

            frames[frameIndex] = pixels;
            if (requestedFrames > 1)
            {
                if (codec.GetFrameInfo(frameIndex, out var frameInfo) && frameInfo.Duration > 0)
                {
                    durations[frameIndex] = TimeSpan.FromMilliseconds(frameInfo.Duration);
                }
                else
                {
                    durations[frameIndex] = DecodedImage.DefaultFrameDuration;
                }
            }
            else
            {
                durations[frameIndex] = DecodedImage.DefaultFrameDuration;
            }
        }

        return new DecodedImage(targetWidth, targetHeight, frames, durations);
    }

    private static void CopyBounded(Stream source, MemoryStream destination, CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = source.Read(buffer, 0, buffer.Length);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > MaxInputBytes)
            {
                throw new InvalidDataException("The image file is too large to decode.");
            }

            destination.Write(buffer, 0, read);
        }
    }

    private static byte[] ResizeBgra(
        byte[] pixels,
        int width,
        int height,
        int targetWidth,
        int targetHeight)
    {
        using var source = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        Marshal.Copy(pixels, 0, source.GetPixels(), pixels.Length);
        using var resized = source.Resize(
            new SKImageInfo(targetWidth, targetHeight, SKColorType.Bgra8888, SKAlphaType.Premul),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None))
            ?? throw new InvalidDataException("The image could not be resized.");
        var result = new byte[targetWidth * targetHeight * 4];
        var rowBytes = targetWidth * 4;
        var pointer = resized.GetPixels();
        if (resized.RowBytes == rowBytes)
        {
            Marshal.Copy(pointer, result, 0, result.Length);
        }
        else
        {
            var row = new byte[rowBytes];
            for (var y = 0; y < targetHeight; y++)
            {
                Marshal.Copy(IntPtr.Add(pointer, y * resized.RowBytes), row, 0, rowBytes);
                Buffer.BlockCopy(row, 0, result, y * rowBytes, rowBytes);
            }
        }

        return result;
    }
}
