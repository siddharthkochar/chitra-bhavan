using Android.App;
using Chitra.Desktops;

namespace Chitra.Phone;

/// <summary>The phone's home and lock screen wallpapers.</summary>
public sealed class AndroidDesktop : IDesktop
{
    public bool HasLockScreen => true;

    public Task SetWallpaperAsync(string imagePath) => SetAsync(imagePath, WallpaperManagerFlags.System);

    public Task SetLockScreenAsync(string imagePath) => SetAsync(imagePath, WallpaperManagerFlags.Lock);

    private static Task SetAsync(string imagePath, WallpaperManagerFlags screen) => Task.Run(() =>
    {
        var manager = WallpaperManager.GetInstance(Application.Context)
            ?? throw new InvalidOperationException("This phone has no wallpaper service.");
        using var image = File.OpenRead(imagePath);

        // The answer is 0 when the phone did not take the picture.
        if (manager.SetStream(image, null, true, screen) == 0)
        {
            throw new InvalidOperationException("The phone did not accept the picture.");
        }
    });
}
