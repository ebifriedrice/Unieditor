using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Unieditor.Avalonia.Services;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Draws a <see cref="DecodedImage"/> with uniform aspect-ratio fitting and advances animated
/// GIF/WebP frames on a one-shot scheduler. Frames are copied into a single reusable
/// WriteableBitmap so animation does not allocate a new bitmap per frame. The control starts
/// its timer only while attached to the visual tree, stops and releases the bitmap on detach,
/// and rebuilds from <see cref="Source"/> when reattached. The owning view remains responsible
/// for disposing the decoded image itself.
/// </summary>
public class AnimatedImageControl : Control
{
    public static readonly StyledProperty<double> MaxImageHeightProperty =
        AvaloniaProperty.Register<AnimatedImageControl, double>(nameof(MaxImageHeight), 520d);

    public static readonly StyledProperty<bool> FitWidthProperty =
        AvaloniaProperty.Register<AnimatedImageControl, bool>(nameof(FitWidth));

    private DecodedImage? _source;
    private WriteableBitmap? _bitmap;
    private IDisposable? _timer;
    private int _frameIndex;
    private bool _isAttached;

    public AnimatedImageControl()
    {
        AttachedToVisualTree += (_, _) =>
        {
            _isAttached = true;
            if (_source is { IsDisposed: false })
            {
                EnsureBitmap();
                UpdateBitmapFrame();
                StartAnimation();
                InvalidateMeasure();
                InvalidateVisual();
            }
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _isAttached = false;
            StopAnimation();
            DisposeBitmap();
            InvalidateVisual();
        };
    }

    /// <summary>
    /// Decoded image to display. Setting a new image resets playback to frame zero and
    /// rebuilds the backing bitmap when attached. The control never disposes the source.
    /// </summary>
    public DecodedImage? Source
    {
        get => _source;
        set
        {
            if (ReferenceEquals(_source, value))
            {
                return;
            }

            StopAnimation();
            DisposeBitmap();
            _source = value;
            _frameIndex = 0;
            if (_isAttached && value is { IsDisposed: false })
            {
                EnsureBitmap();
                UpdateBitmapFrame();
                StartAnimation();
            }

            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Maximum display height in DIPs for natural-size images. Fit-width content (PDF pages)
    /// ignores this cap so the page can fill the available column width.
    /// </summary>
    public double MaxImageHeight
    {
        get => GetValue(MaxImageHeightProperty);
        set => SetValue(MaxImageHeightProperty, value);
    }

    /// <summary>
    /// When true the control fills the available width and derives height from the image
    /// aspect ratio (used for PDF page previews). When false it keeps the image's natural
    /// pixel size up to the available width and <see cref="MaxImageHeight"/>.
    /// </summary>
    public bool FitWidth
    {
        get => GetValue(FitWidthProperty);
        set => SetValue(FitWidthProperty, value);
    }

    internal IImageAnimationScheduler? SchedulerOverride { get; set; }

    public int FrameIndex => _frameIndex;

    public int FrameCount => _source is { IsDisposed: false } ? _source.FrameCount : 0;

    public bool IsAnimationRunning => _timer is not null;

    internal bool HasBitmap => _bitmap is not null;

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_bitmap is null || Bounds.Width <= 0d || Bounds.Height <= 0d)
        {
            return;
        }

        var pixelWidth = _bitmap.PixelSize.Width;
        var pixelHeight = _bitmap.PixelSize.Height;
        if (pixelWidth <= 0 || pixelHeight <= 0)
        {
            return;
        }

        var scale = Math.Min(Bounds.Width / pixelWidth, Bounds.Height / pixelHeight);
        var width = pixelWidth * scale;
        var height = pixelHeight * scale;
        var destination = new Rect(
            (Bounds.Width - width) / 2d,
            (Bounds.Height - height) / 2d,
            width,
            height);
        context.DrawImage(
            _bitmap,
            new Rect(0, 0, pixelWidth, pixelHeight),
            destination);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var source = _source;
        if (source is null || source.IsDisposed || source.Width <= 0 || source.Height <= 0)
        {
            return default;
        }

        double naturalWidth = source.Width;
        double naturalHeight = source.Height;
        double availableWidth = double.IsInfinity(availableSize.Width)
            ? double.PositiveInfinity
            : Math.Max(0d, availableSize.Width);
        double availableHeight = double.IsInfinity(availableSize.Height)
            ? double.PositiveInfinity
            : Math.Max(0d, availableSize.Height);

        if (FitWidth)
        {
            double width = double.IsInfinity(availableWidth) ? naturalWidth : availableWidth;
            if (width <= 0d)
            {
                width = naturalWidth;
            }

            double height = width * naturalHeight / naturalWidth;
            if (!double.IsInfinity(availableHeight) && availableHeight > 0d && height > availableHeight)
            {
                height = availableHeight;
                width = height * naturalWidth / naturalHeight;
            }

            return new Size(Math.Max(0d, width), Math.Max(0d, height));
        }

        double naturalFitWidth = Math.Min(naturalWidth, availableWidth);
        if (double.IsInfinity(availableWidth))
        {
            naturalFitWidth = naturalWidth;
        }

        double naturalFitHeight = naturalFitWidth * naturalHeight / naturalWidth;
        var maxHeight = MaxImageHeight;
        if (maxHeight > 0d && naturalFitHeight > maxHeight)
        {
            var limitedScale = maxHeight / naturalFitHeight;
            naturalFitHeight = maxHeight;
            naturalFitWidth *= limitedScale;
        }

        if (!double.IsInfinity(availableHeight) && availableHeight > 0d && naturalFitHeight > availableHeight)
        {
            var limitedScale = availableHeight / naturalFitHeight;
            naturalFitHeight = availableHeight;
            naturalFitWidth *= limitedScale;
        }

        return new Size(Math.Max(0d, naturalFitWidth), Math.Max(0d, naturalFitHeight));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MaxImageHeightProperty || change.Property == FitWidthProperty)
        {
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    private IImageAnimationScheduler Scheduler =>
        SchedulerOverride ?? new DispatcherImageAnimationScheduler();

    private void EnsureBitmap()
    {
        if (_bitmap is not null || _source is null || _source.IsDisposed)
        {
            return;
        }

        _bitmap = new WriteableBitmap(
            new PixelSize(_source.Width, _source.Height),
            new Vector(96d, 96d),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);
    }

    private void UpdateBitmapFrame()
    {
        var source = _source;
        var bitmap = _bitmap;
        if (source is null || source.IsDisposed || bitmap is null)
        {
            return;
        }

        if (source.FrameCount == 0)
        {
            return;
        }

        var index = _frameIndex % source.FrameCount;
        byte[] frame;
        try
        {
            frame = source.FrameAt(index);
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        var rowBytes = source.Width * 4;
        using var locked = bitmap.Lock();
        for (var y = 0; y < source.Height; y++)
        {
            Marshal.Copy(
                frame,
                y * rowBytes,
                IntPtr.Add(locked.Address, y * locked.RowBytes),
                rowBytes);
        }
    }

    private void StartAnimation()
    {
        StopAnimation();
        if (!_isAttached || _source is null || _source.IsDisposed || !_source.IsAnimated)
        {
            return;
        }

        ScheduleNextFrame();
    }

    private void ScheduleNextFrame()
    {
        var source = _source;
        if (_timer is not null || !_isAttached || source is null || source.IsDisposed || !source.IsAnimated)
        {
            return;
        }

        var index = _frameIndex % source.FrameCount;
        var duration = source.DurationAt(index);
        if (duration <= TimeSpan.Zero)
        {
            duration = DecodedImage.DefaultFrameDuration;
        }

        _timer = Scheduler.Schedule(duration, OnAnimationTick);
    }

    private void OnAnimationTick()
    {
        var timer = _timer;
        _timer = null;
        timer?.Dispose();

        var source = _source;
        if (!_isAttached || source is null || source.IsDisposed || source.FrameCount == 0)
        {
            return;
        }

        _frameIndex = (_frameIndex + 1) % source.FrameCount;
        UpdateBitmapFrame();
        InvalidateVisual();
        ScheduleNextFrame();
    }

    private void StopAnimation()
    {
        var timer = _timer;
        _timer = null;
        timer?.Dispose();
    }

    private void DisposeBitmap()
    {
        var bitmap = _bitmap;
        _bitmap = null;
        bitmap?.Dispose();
    }
}
