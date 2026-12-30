using Chitra.Sources;

namespace Chitra;

/// <summary>
/// What the program has shown and applied. Both the window and the automatic change write it, so use
/// <see cref="Update"/>, which reads the newest version first.
/// </summary>
public sealed class State
{
    private const int MaximumViewed = 100;

    // The phone runs the screen and the hourly job in one process.
    private static readonly Lock Gate = new();

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "chitra", "state.json");

    /// <summary>Wallpapers for the Back and Forward buttons, oldest first, each only once.</summary>
    public List<Wallpaper> Viewed { get; set; } = [];

    /// <summary>Keys of every wallpaper ever applied, least recent first, each only once.</summary>
    public List<string> Applied { get; set; } = [];

    public DateTimeOffset? LastChange { get; set; }

    /// <summary>Images in use now; the clean-up never deletes these.</summary>
    public string? WallpaperPath { get; set; }

    public string? LockScreenPath { get; set; }

    public static State Load() => JsonFile.Load<State>(FilePath);

    public static State Update(Action<State> change)
    {
        lock (Gate)
        {
            var state = Load();
            change(state);
            JsonFile.Save(FilePath, state);
            return state;
        }
    }

    /// <summary>Adds a newly picked wallpaper right after the one on screen, so Back returns to that one.</summary>
    public void AddViewed(Wallpaper wallpaper, Wallpaper? onScreen = null)
    {
        foreach (var item in new[] { onScreen, wallpaper }.OfType<Wallpaper>())
        {
            Viewed.RemoveAll(viewed => viewed.Key == item.Key);
            Viewed.Add(item);
        }

        Viewed.RemoveRange(0, Math.Max(0, Viewed.Count - MaximumViewed));
    }

    public void AddApplied(Wallpaper wallpaper)
    {
        Applied.Remove(wallpaper.Key);
        Applied.Add(wallpaper.Key);
    }
}
