using Android.Animation;
using Android.App;
using Android.Views;

namespace Chitra.Phone;

/// <summary>The few things the screens ask Android directly.</summary>
public static class Platform
{
    /// <summary>The activity on screen, for the system bars.</summary>
    public static Activity? Activity { get; set; }

    /// <summary>A colour of the phone's own palette as 0xRRGGBB, or null before Android 12.</summary>
    public static uint? SystemColor(string name)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            return null;
        }

        var context = Application.Context;
        var id = context.Resources!.GetIdentifier(name, "color", "android");
        return id == 0 ? null : (uint)(int)context.GetColor(id) & 0xFFFFFF;
    }

    /// <summary>The text size chosen in the phone's settings; Avalonia does not apply it itself.</summary>
    public static double FontScale => Application.Context.Resources?.Configuration?.FontScale ?? 1;

    /// <summary>False when "Remove animations" is on in the phone's settings.</summary>
    public static bool Animations => ValueAnimator.AreAnimatorsEnabled();

    /// <summary>Space to leave for the system bars where Avalonia does not say. The phone always says.</summary>
    public static Avalonia.Thickness Insets => default;

    /// <summary>Dark icons suit a light background behind a system bar.</summary>
    public static void SetBarIcons(bool darkStatus, bool darkNavigation)
    {
        var bars = Activity?.Window?.InsetsController;
        const int status = (int)WindowInsetsControllerAppearance.LightStatusBars;
        const int navigation = (int)WindowInsetsControllerAppearance.LightNavigationBars;
        bars?.SetSystemBarsAppearance(
            (darkStatus ? status : 0) | (darkNavigation ? navigation : 0), status | navigation);
    }
}
