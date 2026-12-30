namespace Chitra.Desktops;

/// <summary>Sets images on one kind of desktop. Add new ones to <see cref="Desktop.Current"/>.</summary>
public interface IDesktop
{
    /// <summary>Whether the lock screen can be set. When false, that choice is hidden.</summary>
    bool HasLockScreen { get; }

    Task SetWallpaperAsync(string imagePath);

    Task SetLockScreenAsync(string imagePath);
}

public static class Desktop
{
    /// <summary>The desktop in use, or null when it is not supported yet.</summary>
    public static IDesktop? Current { get; } = Detect();

    private static IDesktop? Detect()
    {
#if ANDROID
        return new Chitra.Phone.AndroidDesktop();
#else
        if (OperatingSystem.IsWindows())
        {
            return new WindowsDesktop();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new MacDesktop();
        }

        var names = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "";
        return OperatingSystem.IsLinux() && names.Split(':').Contains("KDE") ? new KdePlasmaDesktop() : null;
#endif
    }
}
