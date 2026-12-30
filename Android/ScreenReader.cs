using Android.Content;
using Android.Runtime;
using Android.Views;
using Avalonia.Controls;
using Chitra.Sources;

namespace Chitra;

/// <summary>The phone's screen size. The desktop app has its own class of this name.</summary>
public static class ScreenReader
{
    public static ScreenSize Read(Control view) => Read();

    /// <summary>The whole display in real pixels, always upright, as the wallpaper is.</summary>
    public static ScreenSize Read()
    {
        var windows = Android.App.Application.Context.GetSystemService(Context.WindowService)?.JavaCast<IWindowManager>();
        var bounds = windows?.MaximumWindowMetrics.Bounds;
        return bounds is not null && bounds.Width() > 0 && bounds.Height() > 0
            ? new ScreenSize(Math.Min(bounds.Width(), bounds.Height()), Math.Max(bounds.Width(), bounds.Height()))
            : throw new InvalidOperationException("Could not read the screen size.");
    }
}
