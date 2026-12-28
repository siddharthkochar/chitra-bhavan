namespace Chitra.Desktops;

/// <summary>Sets images on one kind of desktop. Add new ones to <see cref="Desktop.Current"/>.</summary>
public interface IDesktop
{
    Task SetWallpaperAsync(string imagePath);

    Task SetLockScreenAsync(string imagePath);
}

public static class Desktop
{
    /// <summary>The desktop in use, or null when it is not supported yet.</summary>
    public static IDesktop? Current { get; } = Detect();

    private static IDesktop? Detect()
    {
        var names = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "";
        return OperatingSystem.IsLinux() && names.Split(':').Contains("KDE") ? new KdePlasmaDesktop() : null;
    }
}
