namespace Chitra.Desktops;

/// <summary>KDE Plasma 6.</summary>
public sealed class KdePlasmaDesktop : IDesktop
{
    private const string ImagePlugin = "org.kde.image";

    public bool HasLockScreen => true;

    public Task SetWallpaperAsync(string imagePath) =>
        CommandRunner.RunAsync("plasma-apply-wallpaperimage", "--fill-mode", "preserveAspectCrop", imagePath);

    public async Task SetLockScreenAsync(string imagePath)
    {
        // The lock screen reads this file each time it starts.
        var uri = new Uri(imagePath).AbsoluteUri;
        await WriteLockSettingAsync("Image", uri, "Wallpaper", ImagePlugin, "General");
        await WriteLockSettingAsync("PreviewImage", uri, "Wallpaper", ImagePlugin, "General");
        await WriteLockSettingAsync("WallpaperPlugin", ImagePlugin);
    }

    private static Task WriteLockSettingAsync(string key, string value, params string[] subgroups)
    {
        List<string> arguments = ["--file", "kscreenlockerrc", "--group", "Greeter"];
        foreach (var group in subgroups)
        {
            arguments.AddRange(["--group", group]);
        }

        arguments.AddRange(["--key", key, value]);
        return CommandRunner.RunAsync("kwriteconfig6", [.. arguments]);
    }
}
