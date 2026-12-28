using System.Net.Http.Json;
using System.Runtime.CompilerServices;

namespace Chitra.Sources;

public sealed class WallhallaSource : IWallpaperSource
{
    private const string LatestList = "recent";
    private const int PageSize = 100;
    private const int MaximumPages = 20;

    private static readonly HttpClient Http = CreateClient();

    public string Id => "wallhalla";

    public string Name => "Wallhalla (wallhalla.com)";

    public IReadOnlyList<WallpaperList> Lists { get; } =
        [new("random", "Random"), new("best", "Best"), new(LatestList, "Latest")];

    public bool HasTags => true;

    public IReadOnlyList<WallpaperType> Types { get; } =
    [
        new("abstract", "Abstract"),
        new("anime", "Anime"),
        new("black-and-white", "Black & white"),
        new("cats", "Cats"),
        new("dark", "Dark"),
        new("fantasy", "Fantasy"),
        new("minimalist", "Minimalist"),
        new("nature", "Nature"),
        new("neon", "Neon"),
        new("night-sky", "Night sky"),
        new("purple", "Purple"),
        new("space", "Space"),
        new("sunset", "Sunset"),
        new("surreal", "Surreal"),
    ];

    public IReadOnlyList<WallpaperColor> Colors => [];

    public bool HasRatings => false;

    public string? ApiKeyHint => null;

    public async IAsyncEnumerable<Wallpaper> ListAsync(
        WallpaperFilter filter, [EnumeratorCancellation] CancellationToken token)
    {
        // For the random list, the first page returns the seed of a new shuffle; later pages must send it, or the site
        // shuffles again.
        var list = Lists.FirstOrDefault(list => list.Key == filter.List) ?? Lists[0];
        var url = $"api/catalogue/{list.Key}?limit={PageSize}";
        var next = url;
        for (var number = 0; number < MaximumPages; number++)
        {
            var page = await Http.GetFromJsonAsync<Page>(next, token);
            var items = page?.Items ?? [];
            if (list.Key != LatestList)
            {
                Random.Shared.Shuffle(items);
            }

            foreach (var item in items.Where(item => Matches(item, filter)))
            {
                yield return ToWallpaper(item);
            }

            if (page?.NextCursor is null)
            {
                yield break;
            }

            var seed = page.Seed is null ? "" : $"&seed={Uri.EscapeDataString(page.Seed)}";
            next = $"{url}{seed}&cursor={Uri.EscapeDataString(page.NextCursor)}";
        }
    }

    public async Task<IReadOnlyList<string>> GetTagsAsync(Wallpaper wallpaper, string? apiKey, CancellationToken token)
    {
        var url = $"api/catalogue/item/{Uri.EscapeDataString(wallpaper.Id)}";
        return (await Http.GetFromJsonAsync<ItemPage>(url, token))?.Item.Tags ?? [];
    }

    public Task<byte[]> DownloadPreviewAsync(Wallpaper wallpaper, CancellationToken token) =>
        Http.GetByteArrayAsync(wallpaper.PreviewUrl, token);

    public Task<byte[]> DownloadAsync(Wallpaper wallpaper, ScreenSize screen, CancellationToken token) =>
        Http.GetByteArrayAsync(
            $"api/wallpapers/uuid/{Uri.EscapeDataString(wallpaper.Id)}/download?w={screen.Width}&h={screen.Height}",
            token);

    private static bool Matches(Item item, WallpaperFilter filter) =>
        (filter.Types.Count == 0 || (item.Topics ?? []).Any(filter.Types.Contains))
        && (filter.Tags.Count == 0
            || (item.Tags ?? []).Append(item.Category).Any(tag => filter.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase)));

    private Wallpaper ToWallpaper(Item item)
    {
        // The id becomes part of a file name, so accept nothing but a real UUID.
        var id = Guid.Parse(item.Uuid).ToString();
        return new Wallpaper(Id, id, item.Title ?? "Untitled", item.Width, item.Height, $"{item.Images.Base}1200.webp");
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new RetryHandler())
        {
            BaseAddress = new Uri("https://wallhalla.com/"),
            Timeout = TimeSpan.FromSeconds(60),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Chitra/1.0");
        return client;
    }

    private sealed record Page(string? Seed, Item[] Items, string? NextCursor);

    private sealed record ItemPage(Item Item);

    private sealed record Item(
        string Uuid,
        string? Title,
        string? Category,
        string[]? Tags,
        string[]? Topics,
        int Width,
        int Height,
        ItemImages Images);

    private sealed record ItemImages(string Base);
}
