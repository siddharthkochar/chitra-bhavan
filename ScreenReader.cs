using Avalonia.Controls;
using Chitra.Sources;

namespace Chitra;

/// <summary>The desktop's screen size. The phone app has its own class of this name.</summary>
public static class ScreenReader
{
    public static ScreenSize Read(Control view) => Read(((WindowBase)TopLevel.GetTopLevel(view)!).Screens);

    /// <summary>The largest connected screen, in real pixels.</summary>
    public static ScreenSize Read(Screens screens)
    {
        var bounds = screens.All.Select(screen => screen.Bounds).MaxBy(b => (long)b.Width * b.Height);
        return bounds is { Width: > 0, Height: > 0 }
            ? new ScreenSize(bounds.Width, bounds.Height)
            : throw new InvalidOperationException("Could not read the screen size.");
    }
}
