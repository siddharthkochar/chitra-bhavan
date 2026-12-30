namespace Chitra.Sources;

/// <summary>A site that wallpapers come from. Add new ones to <see cref="WallpaperSources.All"/>.</summary>
public interface IWallpaperSource
{
    /// <summary>Stored in the settings file; never change it once released.</summary>
    string Id { get; }

    string Name { get; }

    /// <summary>The lists this source offers, such as random or newest. The first one is the default.</summary>
    IReadOnlyList<WallpaperList> Lists { get; }

    /// <summary>The types this source can filter by. When empty, the setting is hidden.</summary>
    IReadOnlyList<WallpaperType> Types { get; }

    /// <summary>The colours this source can filter by. When empty, the setting is hidden.</summary>
    IReadOnlyList<WallpaperColor> Colors { get; }

    /// <summary>Whether the source marks images as SFW or NSFW. When false, the setting is hidden.</summary>
    bool HasRatings { get; }

    /// <summary>Explains what an API key is for. When null, the source takes no key and the setting is hidden.</summary>
    string? ApiKeyHint { get; }

    /// <summary>Whether wallpapers have tags to filter by. When false, the setting is hidden.</summary>
    bool HasTags { get; }

    /// <summary>Reads the tags of one wallpaper.</summary>
    Task<IReadOnlyList<string>> GetTagsAsync(Wallpaper wallpaper, string? apiKey, CancellationToken token);

    /// <summary>
    /// Reads matching wallpapers from the chosen list: newest first for a list of new ones, otherwise shuffled.
    /// Reads details only, no images.
    /// </summary>
    IAsyncEnumerable<Wallpaper> ListAsync(WallpaperFilter filter, CancellationToken token);

    Task<byte[]> DownloadPreviewAsync(Wallpaper wallpaper, CancellationToken token);

    /// <summary>Downloads the wallpaper cropped to exactly the screen's size.</summary>
    Task<byte[]> DownloadAsync(Wallpaper wallpaper, ScreenSize screen, CancellationToken token);

    /// <summary>Gets ready to choose from everything, when there is time for it: the run without a window.</summary>
    Task PrepareAsync(CancellationToken token) => Task.CompletedTask;
}

/// <summary>A problem whose message is shown to the user as it is.</summary>
public sealed class SourceException(string message) : Exception(message);

public enum ContentRating
{
    Sfw,
    Sketchy,
    Nsfw,
    Both,
}

public sealed record WallpaperList(string Key, string Name);

public sealed record WallpaperType(string Key, string Name);

public sealed record WallpaperColor(string Key, string Name);

/// <param name="List">A list key; an unknown one means the default list.</param>
/// <param name="Types">Type keys, any of which may match. Empty means every type.</param>
/// <param name="Tags">Tags, any of which may match, on top of the type. Empty means every tag.</param>
/// <param name="Color">A colour key, or null for any colour.</param>
/// <param name="Rating">Ignored by a source without ratings.</param>
public sealed record WallpaperFilter(
    string? List,
    IReadOnlyCollection<string> Types,
    IReadOnlyCollection<string> Tags,
    ContentRating Rating,
    ScreenSize Screen,
    string? Color = null,
    string? ApiKey = null);

public sealed record Wallpaper(string SourceId, string Id, string Title, int Width, int Height, string PreviewUrl)
{
    /// <summary>Identifies the wallpaper across all sources.</summary>
    public string Key => $"{SourceId}-{Id}";
}

public static class WallpaperSources
{
#if ANDROID
    public static GooglePhotosSource Albums { get; } = new(() => Settings.Load().Albums);

    // Wallhalla has no pictures tall enough for a phone. The first one is the default.
    public static IReadOnlyList<IWallpaperSource> All { get; } = [Albums, new WallhavenSource(forPhone: true)];
#else
    public static IReadOnlyList<IWallpaperSource> All { get; } = [new WallhallaSource(), new WallhavenSource()];
#endif

    public static IWallpaperSource Get(string id) => All.FirstOrDefault(source => source.Id == id) ?? All[0];
}
