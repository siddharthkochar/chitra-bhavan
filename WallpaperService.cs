using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Chitra.Desktops;
using Chitra.Sources;

namespace Chitra;

public sealed record ApplyResult(string Message, bool Succeeded);

/// <summary>Picks and applies wallpapers. Shared by the window and the automatic change.</summary>
public static class WallpaperService
{
    /// <summary>
    /// Returns a wallpaper from the chosen list that matches the settings and fits the screen. One that was already applied is
    /// returned only when every match has been applied; then it is the one applied longest ago.
    /// </summary>
    public static async Task<Wallpaper?> PickAsync(
        Settings settings, State state, ScreenSize screen, string? excludeKey, CancellationToken token)
    {
        var rule = new QualityRule(screen);
        var filter = new WallpaperFilter(
            settings.List, settings.Types, settings.Tags, settings.Rating, screen, settings.Color, settings.ApiKeys.GetValueOrDefault(settings.SourceId));
        var viewed = state.Viewed.Select(wallpaper => wallpaper.Key).ToHashSet();
        var applied = state.Applied.Select((key, index) => (key, index)).ToDictionary(x => x.key, x => x.index);

        Wallpaper? best = null;
        var bestRank = (Applied: int.MaxValue, Viewed: true, WideCrop: true);
        await foreach (var wallpaper in WallpaperSources.Get(settings.SourceId).ListAsync(filter, token))
        {
            var fit = rule.Check(wallpaper.Width, wallpaper.Height);
            if (fit == Fit.Rejected || wallpaper.Key == excludeKey)
            {
                continue;
            }

            // Lower is better: never applied, then not shown recently, then little cropping.
            var rank = (applied.GetValueOrDefault(wallpaper.Key, -1), viewed.Contains(wallpaper.Key), fit != Fit.Good);
            if (best is null || rank.CompareTo(bestRank) < 0)
            {
                (best, bestRank) = (wallpaper, rank);
            }

            if (bestRank == (-1, false, false))
            {
                break;
            }
        }

        return best;
    }

    public static async Task<ApplyResult> ApplyAsync(
        Wallpaper wallpaper, Target target, ScreenSize screen, CancellationToken token)
    {
        var desktop = Desktop.Current ?? throw new InvalidOperationException("This desktop is not supported yet.");
        target = desktop.HasLockScreen ? target : Target.Wallpaper;
        var path = ImageStore.PathFor($"{wallpaper.Key}-{screen.Width}x{screen.Height}.png");
        if (!File.Exists(path))
        {
            var image = await WallpaperSources.Get(wallpaper.SourceId).DownloadAsync(wallpaper, screen, token);
            await Task.Run(() => CheckSize(image, screen), token);
            await ImageStore.SaveAsync(path, image);
        }

        List<string> messages = [];
        var wallpaperError = target == Target.LockScreen ? null : await TryAsync(() => desktop.SetWallpaperAsync(path));
        var lockScreenError = target == Target.Wallpaper ? null : await TryAsync(() => desktop.SetLockScreenAsync(path));
        var wallpaperChanged = target != Target.LockScreen && wallpaperError is null;
        var lockScreenChanged = target != Target.Wallpaper && lockScreenError is null;
        if (target != Target.LockScreen)
        {
            messages.Add(wallpaperChanged ? "Wallpaper changed." : $"Wallpaper not changed: {wallpaperError}");
        }

        if (target != Target.Wallpaper)
        {
            messages.Add(lockScreenChanged ? "Lock screen changed." : $"Lock screen not changed: {lockScreenError}");
        }

        var succeeded = wallpaperError is null && lockScreenError is null;
        var state = State.Update(state =>
        {
            state.WallpaperPath = wallpaperChanged ? path : state.WallpaperPath;
            state.LockScreenPath = lockScreenChanged ? path : state.LockScreenPath;
            state.LastChange = succeeded ? DateTimeOffset.Now : state.LastChange;
            if (wallpaperChanged || lockScreenChanged)
            {
                state.AddApplied(wallpaper);
            }
        });
        ImageStore.DeleteOld(path, state.WallpaperPath, state.LockScreenPath);
        return new ApplyResult(string.Join(" ", messages), succeeded);
    }

    /// <summary>The largest connected screen, in real pixels.</summary>
    public static ScreenSize GetScreenSize(Screens screens)
    {
        var bounds = screens.All.Select(screen => screen.Bounds).MaxBy(b => (long)b.Width * b.Height);
        return bounds is { Width: > 0, Height: > 0 }
            ? new ScreenSize(bounds.Width, bounds.Height)
            : throw new InvalidOperationException("Could not read the screen size.");
    }

    private static void CheckSize(byte[] image, ScreenSize screen)
    {
        using var bitmap = new Bitmap(new MemoryStream(image));
        if (bitmap.PixelSize.Width < screen.Width || bitmap.PixelSize.Height < screen.Height)
        {
            throw new InvalidOperationException("The downloaded image is smaller than the screen, so it was not used.");
        }
    }

    private static async Task<string?> TryAsync(Func<Task> work)
    {
        try
        {
            await work();
            return null;
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }
}
