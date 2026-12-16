#pragma warning disable xUnit1051
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class AnimatedImageControlTests
{
    private static DecodedImage DecodeFixture(string fileName)
    {
        using var stream = File.OpenRead(TestFixtures.PathOf(fileName));
        return ImageDecoding.Decode(stream);
    }

    [AvaloniaFact]
    public void StaticImageControlRendersWithoutSchedulingAnimation()
    {
        using var image = DecodeFixture("preview.png");
        var scheduler = new FakeImageAnimationScheduler();
        var control = new AnimatedImageControl { SchedulerOverride = scheduler, Source = image };
        control.Measure(new Size(300, double.PositiveInfinity));
        Assert.Equal(300, control.DesiredSize.Width, precision: 3);
        Assert.InRange(control.DesiredSize.Height, 168.5, 169.5);

        var window = new Window { Width = 360, Height = 260 };
        TestThemeSupport.ApplyTheme(window);
        window.Content = control;
        window.Show();
        try
        {
            control.UpdateLayout();

            Assert.True(control.HasBitmap);
            Assert.False(control.IsAnimationRunning);
            Assert.Equal(0, scheduler.ScheduleCount);
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Dispose();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AnimatedGifAdvancesWithFrameDurationsLoopsAndDisposesOnDetach()
    {
        var image = DecodeFixture("anim.gif");
        var scheduler = new FakeImageAnimationScheduler();
        var control = new AnimatedImageControl { SchedulerOverride = scheduler };
        var window = new Window { Width = 300, Height = 300 };
        TestThemeSupport.ApplyTheme(window);
        window.Content = control;
        window.Show();
        try
        {
            control.Source = image;
            window.UpdateLayout();

            Assert.True(control.HasBitmap);
            Assert.True(control.IsAnimationRunning);
            Assert.Equal(0, control.FrameIndex);
            Assert.Equal(4, control.FrameCount);
            Assert.Equal(TimeSpan.FromMilliseconds(250), scheduler.PendingInterval);

            Assert.True(scheduler.FireNext());
            Assert.Equal(1, control.FrameIndex);
            Assert.Equal(TimeSpan.FromMilliseconds(250), scheduler.PendingInterval);

            Assert.True(scheduler.FireNext());
            Assert.True(scheduler.FireNext());
            Assert.Equal(3, control.FrameIndex);
            Assert.True(scheduler.FireNext());
            Assert.Equal(0, control.FrameIndex);
            Assert.Equal(4, scheduler.FireCount);
            Assert.True(control.IsAnimationRunning);

            window.Content = null;
            window.UpdateLayout();
            Assert.False(control.IsAnimationRunning);
            Assert.False(control.HasBitmap);
            Assert.False(scheduler.HasPending);
            Assert.False(scheduler.FireNext());
            Assert.False(image.IsDisposed);
        }
        finally
        {
            window.Close();
            image.Dispose();
        }
    }

    [AvaloniaFact]
    public void AnimatedWebPSwitchesFramePixels()
    {
        using var image = DecodeFixture("anim.webp");
        var scheduler = new FakeImageAnimationScheduler();
        var control = new AnimatedImageControl { SchedulerOverride = scheduler };
        var window = new Window { Width = 300, Height = 300 };
        TestThemeSupport.ApplyTheme(window);
        window.Content = control;
        window.Show();
        try
        {
            control.Source = image;
            window.UpdateLayout();
            var first = window.CaptureRenderedFrame();
            Assert.NotNull(first);
            byte[] firstBytes;
            using (var locked = first!.Lock())
            {
                firstBytes = new byte[locked.RowBytes * locked.Size.Height];
                Marshal.Copy(locked.Address, firstBytes, 0, firstBytes.Length);
            }
            first.Dispose();

            Assert.True(scheduler.FireNext());
            window.UpdateLayout();
            Assert.Equal(1, control.FrameIndex);
            var second = window.CaptureRenderedFrame();
            Assert.NotNull(second);
            byte[] secondBytes;
            using (var locked = second!.Lock())
            {
                secondBytes = new byte[locked.RowBytes * locked.Size.Height];
                Marshal.Copy(locked.Address, secondBytes, 0, secondBytes.Length);
            }
            second.Dispose();

            Assert.NotEqual(firstBytes, secondBytes);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void FitWidthFillsAvailableWidthAndCapsNaturalHeight()
    {
        using var image = DecodeFixture("preview.png");

        var fitWidth = new AnimatedImageControl { FitWidth = true };
        fitWidth.Measure(new Size(400, double.PositiveInfinity));
        fitWidth.Source = image;
        fitWidth.Measure(new Size(400, double.PositiveInfinity));
        Assert.Equal(400, fitWidth.DesiredSize.Width, precision: 3);
        Assert.Equal(225, fitWidth.DesiredSize.Height, precision: 3);

        var limited = new AnimatedImageControl { MaxImageHeight = 100 };
        limited.Source = image;
        limited.Measure(new Size(800, double.PositiveInfinity));
        Assert.Equal(100, limited.DesiredSize.Height, precision: 3);
        Assert.InRange(limited.DesiredSize.Width, 177d, 178d);
    }
}
