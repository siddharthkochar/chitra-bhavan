using Chitra.Sources;

namespace Chitra;

public enum Target
{
    Wallpaper,
    LockScreen,
    Both,
}

public enum IntervalUnit
{
    Hours,
    Days,
}

/// <summary>What the user chose. Written only by the window; the automatic change just reads it.</summary>
public sealed class Settings
{
    // Create: without it the path is empty while the folder does not exist yet, as on a new phone.
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
        "chitra", "settings.json");

#if ANDROID
    public string SourceId { get; set; } =
        GooglePhotosSource.StartAlbums.Count > 0 ? GooglePhotosSource.SourceId : "wallhaven";

    /// <summary>The shared Google Photos albums to show.</summary>
    public List<PhotoAlbum> Albums { get; set; } = [.. GooglePhotosSource.StartAlbums];

    /// <summary>False in settings saved before albums existed.</summary>
    public bool AlbumsOffered { get; set; }
#else
    public string SourceId { get; set; } = "wallhalla";
#endif

    /// <summary>A list key of the source, or null for its default list.</summary>
    public string? List { get; set; }

    /// <summary>Any of these tags may match; empty means every tag.</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>Type keys of the source; empty means every type.</summary>
    public List<string> Types { get; set; } = [];

    /// <summary>A colour key of the source, or null for any colour.</summary>
    public string? Color { get; set; }

    public ContentRating Rating { get; set; } = ContentRating.Sfw;

    /// <summary>API keys by source id.</summary>
    public Dictionary<string, string> ApiKeys { get; set; } = [];

    public Target Target { get; set; } = Target.Both;

    public bool AutoChange { get; set; } = true;

    public int IntervalCount { get; set; } = 1;

    public IntervalUnit IntervalUnit { get; set; } = IntervalUnit.Days;

    public static Settings Load()
    {
        var settings = JsonFile.Load<Settings>(FilePath);
#if ANDROID
        // Once only: a phone that had Wallhaven, the only source before, now starts with the albums, if there are any.
        if (!settings.AlbumsOffered && settings.SourceId == "wallhaven" && settings.Albums.Count > 0)
        {
            settings.SourceId = GooglePhotosSource.SourceId;
            settings.List = null;
            settings.Types.Clear();
            settings.Tags.Clear();
            settings.Color = null;
        }

        settings.AlbumsOffered = true;
#endif
        return settings;
    }

    public void Save() => JsonFile.Save(FilePath, this);

    /// <summary>Days follow the calendar, so "every day" means the first chance after midnight.</summary>
    public bool IsChangeDue(DateTimeOffset? lastChange, DateTimeOffset now)
    {
        if (lastChange is not { } last)
        {
            return true;
        }

        // The timer fires on the hour but not to the second, so allow a little slack.
        return IntervalUnit == IntervalUnit.Days
            ? (now.LocalDateTime.Date - last.LocalDateTime.Date).Days >= IntervalCount
            : now - last >= TimeSpan.FromHours(IntervalCount) - TimeSpan.FromMinutes(5);
    }
}
