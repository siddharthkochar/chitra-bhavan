using Chitra.Sources;

namespace Chitra.Scheduling;

/// <summary>The run without a window that the scheduler starts every hour.</summary>
public static class AutoChange
{
    public const string Argument = "--auto-change";

    /// <summary>Returns the exit code: 0 when done or not due, 1 when it should be tried again.</summary>
    public static async Task<int> RunAsync(Func<ScreenSize> getScreen, CancellationToken token = default)
    {
        try
        {
            var settings = Settings.Load();
            var state = State.Load();
            if (!settings.AutoChange || !settings.IsChangeDue(state.LastChange, DateTimeOffset.Now))
            {
                return 0;
            }

            var screen = getScreen();
            var current = state.Applied.LastOrDefault();
            await WallpaperSources.Get(settings.SourceId).PrepareAsync(token);
            var wallpaper = await WallpaperService.PickAsync(settings, state, screen, current, token);
            if (wallpaper is null)
            {
                Console.WriteLine("No other wallpaper matches the settings.");
                return 0;
            }

            var result = await WallpaperService.ApplyAsync(wallpaper, settings.Target, screen, token);
            State.Update(newest => newest.AddViewed(wallpaper));
            Console.WriteLine($"{wallpaper.Title}: {result.Message}");
            return result.Succeeded ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
