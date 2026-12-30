using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Chitra.Sources;

/// <summary>
/// wallhaven.cc. Anyone can upload there, so quality varies: only images of at least 4K that people liked and that
/// are not strongly compressed are used. In a test of 40 such images, 37 had good detail; without this, 14 of 20.
/// </summary>
/// <param name="forPhone">
/// Search tall pictures at least as large as the screen, and skip files too large for mobile data or a phone's memory.
/// Most of the site's tall pictures are anime, so those are left out unless that type is chosen.
/// </param>
public sealed class WallhavenSource(bool forPhone = false) : IWallpaperSource
{
    private const int MaximumPagesPerSearch = 5;
    private const int MinimumFavorites = 10;
    private const double MinimumBitsPerPixel = 1.0;
    private const long MaximumBytes = 30_000_000;

    // The phone has no smaller preview, so every picture looked at is downloaded whole.
    private const long MaximumPhoneBytes = 8_000_000;
    private const long MaximumPhonePixels = 40_000_000;
    private const double MaximumPhoneCropLoss = 0.30;
    private const string LatestList = "latest";
    private const string AllCategories = "111";
    private const string GeneralCategory = "100";

    private static readonly (int Width, int Height)[] Ratios =
        [(16, 9), (16, 10), (21, 9), (32, 9), (3, 2), (4, 3), (5, 4), (1, 1), (10, 16), (9, 16)];

    private static readonly (int Width, int Height)[] PhoneRatios =
        [(9, 16), (10, 16), (9, 18), (9, 19), (9, 20), (9, 21), (1, 2)];

    // The site has categories only for anime and people; the other types are searches.
    private static readonly Dictionary<string, (string Search, string Category)> Queries = new()
    {
        ["abstract"] = ("abstract", AllCategories),
        ["anime"] = ("", "010"),
        ["black-and-white"] = ("monochrome", AllCategories),
        ["cars"] = ("cars", AllCategories),
        ["cats"] = ("cats", AllCategories),
        ["city"] = ("cityscape", AllCategories),
        ["cyberpunk"] = ("cyberpunk", AllCategories),
        ["dark"] = ("dark", AllCategories),
        ["fantasy"] = ("fantasy art", AllCategories),
        ["games"] = ("video games", AllCategories),
        ["landscape"] = ("landscape", AllCategories),
        ["minimalist"] = ("minimalism", AllCategories),
        ["nature"] = ("nature", AllCategories),
        ["neon"] = ("neon", AllCategories),
        ["night-sky"] = ("night sky", AllCategories),
        ["people"] = ("", "001"),
        ["space"] = ("space", AllCategories),
        ["sunset"] = ("sunset", AllCategories),
    };

    // The site's sorting for each list.
    private static readonly Dictionary<string, string> Sortings = new()
    {
        ["random"] = "random",
        ["hot"] = "hot",
        ["top-week"] = "toplist&topRange=1w",
        ["top-month"] = "toplist&topRange=1M",
        ["top-year"] = "toplist&topRange=1y",
        [LatestList] = "date_added",
    };

    private static readonly HttpClient Http = CreateClient();

    // The site has no medium-sized preview, so the original is shown and then reused by Apply.
    private (string Id, byte[] Image)? _latest;

    public string Id => "wallhaven";

    public string Name => "Wallhaven (wallhaven.cc)";

    public IReadOnlyList<WallpaperList> Lists { get; } =
    [
        new("random", "Random"),
        new("hot", "Hot"),
        new("top-week", "Top of the week"),
        new("top-month", "Top of the month"),
        new("top-year", "Top of the year"),
        new(LatestList, "Latest"),
    ];

    public bool HasTags => true;

    public IReadOnlyList<WallpaperType> Types { get; } =
    [
        new("abstract", "Abstract"),
        new("anime", "Anime"),
        new("black-and-white", "Black & white"),
        new("cars", "Cars"),
        new("cats", "Cats"),
        new("city", "City"),
        new("cyberpunk", "Cyberpunk"),
        new("dark", "Dark"),
        new("fantasy", "Fantasy"),
        new("games", "Games"),
        new("landscape", "Landscape"),
        new("minimalist", "Minimalist"),
        new("nature", "Nature"),
        new("neon", "Neon"),
        new("night-sky", "Night sky"),
        new("people", "People"),
        new("space", "Space"),
        new("sunset", "Sunset"),
    ];

    // The site accepts only colours from its own fixed list.
    public IReadOnlyList<WallpaperColor> Colors { get; } =
    [
        new("cc0000", "Red"),
        new("ea4c88", "Pink"),
        new("663399", "Purple"),
        new("333399", "Dark blue"),
        new("0066cc", "Blue"),
        new("0099cc", "Light blue"),
        new("66cccc", "Turquoise"),
        new("336600", "Dark green"),
        new("669900", "Green"),
        new("77cc33", "Light green"),
        new("ffff00", "Yellow"),
        new("ff9900", "Orange"),
        new("663300", "Brown"),
        new("000000", "Black"),
        new("999999", "Grey"),
        new("ffffff", "White"),
    ];

    public bool HasRatings => true;

    public string? ApiKeyHint =>
        "Only needed for NSFW. Sketchy, the site's name for mildly revealing images, works without a key. "
        + "Your key is on wallhaven.cc under Settings, Account.";

    public async IAsyncEnumerable<Wallpaper> ListAsync(
        WallpaperFilter filter, [EnumeratorCancellation] CancellationToken token)
    {
        // One search cannot say "this or that", so search each type with each tag, in random order.
        var types = filter.Types.Where(Queries.ContainsKey).Select(type => Queries[type])
            .DefaultIfEmpty((Search: "", Category: AllCategories));
        var queries = types.SelectMany(
            _ => filter.Tags.DefaultIfEmpty(""), (type, tag) => ($"{type.Search} {tag}".Trim(), type.Category)).ToArray();

        Random.Shared.Shuffle(queries);
        foreach (var query in queries)
        {
            var (search, category) = forPhone ? WithoutAnime(query) : query;
            string? seed = null;
            for (var number = 1; number <= MaximumPagesPerSearch; number++)
            {
                var page = await GetAsync<Page>(SearchUrl(filter, search, category, number, seed), filter.ApiKey, token);
                if (filter.List != LatestList)
                {
                    Random.Shared.Shuffle(page.Data);
                }

                foreach (var item in page.Data.Where(IsGoodQuality))
                {
                    yield return ToWallpaper(item);
                }

                // The seed keeps later pages in the same random order.
                seed = page.Meta.Seed;
                if (number >= page.Meta.LastPage)
                {
                    break;
                }
            }
        }
    }

    public async Task<IReadOnlyList<string>> GetTagsAsync(Wallpaper wallpaper, string? apiKey, CancellationToken token)
    {
        var url = $"https://wallhaven.cc/api/v1/w/{Uri.EscapeDataString(wallpaper.Id)}";
        var details = await GetAsync<DetailsPage>(url, apiKey, token);
        return details.Data.Tags.Select(tag => tag.Name.Trim()).ToArray();
    }

    public Task<byte[]> DownloadPreviewAsync(Wallpaper wallpaper, CancellationToken token) =>
        GetOriginalAsync(wallpaper, token);

    public async Task<byte[]> DownloadAsync(Wallpaper wallpaper, ScreenSize screen, CancellationToken token)
    {
        var original = await GetOriginalAsync(wallpaper, token);
        return await Task.Run(() => ImageFitter.Fit(original, screen), token);
    }

    /// <summary>Some drawings are filed under general, so the tag is excluded as well.</summary>
    private static (string Search, string Category) WithoutAnime((string Search, string Category) query) =>
        query.Category == AllCategories ? ($"{query.Search} -anime".Trim(), GeneralCategory) : query;

    private string SearchUrl(WallpaperFilter filter, string search, string category, int page, string? seed)
    {
        var screen = filter.Screen;
        var (width, height) = screen.Aspect >= 1 ? (3840, 2160) : (2160, 3840);
        (width, height) = forPhone ? (screen.Width, screen.Height) : (Math.Max(width, screen.Width), Math.Max(height, screen.Height));
        var loss = forPhone ? MaximumPhoneCropLoss : QualityRule.GoodCropLoss;
        var ratios = (forPhone ? PhoneRatios : Ratios)
            .Where(ratio => QualityRule.CropLoss((double)ratio.Width / ratio.Height, screen.Aspect) <= loss)
            .Select(ratio => $"{ratio.Width}x{ratio.Height}");

        // The three digits switch SFW, Sketchy and NSFW on or off. The last one needs a key.
        var nsfw = string.IsNullOrEmpty(filter.ApiKey) ? "10" : "11";
        var purity = filter.Rating switch
        {
            ContentRating.Sfw => "100",
            ContentRating.Sketchy => "010",
            ContentRating.Nsfw => "0" + nsfw,
            _ => "1" + nsfw,
        };
        var sorting = Sortings.GetValueOrDefault(filter.List ?? "", "random");
        var url = $"https://wallhaven.cc/api/v1/search?sorting={sorting}&categories={category}&purity={purity}"
            + $"&atleast={width}x{height}&ratios={string.Join(',', ratios)}&q={Uri.EscapeDataString(search)}&page={page}";
        url += filter.Color is null ? "" : $"&colors={Uri.EscapeDataString(filter.Color)}";
        return seed is null ? url : $"{url}&seed={Uri.EscapeDataString(seed)}";
    }

    private static async Task<T> GetAsync<T>(string url, string? apiKey, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(apiKey))
        {
            request.Headers.TryAddWithoutValidation("X-API-Key", apiKey);
        }

        using var response = await Http.SendAsync(request, token);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new InvalidOperationException("Wallhaven did not accept the API key. Check it in Settings.");
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(token)
            ?? throw new InvalidOperationException("Wallhaven sent an empty answer.");
    }

    private bool IsGoodQuality(Item item) =>
        item.Favorites >= MinimumFavorites
        && item.FileSize <= (forPhone ? MaximumPhoneBytes : MaximumBytes)
        && (!forPhone || (long)item.Width * item.Height <= MaximumPhonePixels)
        && item.FileSize * 8.0 / ((double)item.Width * item.Height) >= MinimumBitsPerPixel;

    private async Task<byte[]> GetOriginalAsync(Wallpaper wallpaper, CancellationToken token)
    {
        if (_latest is { } latest && latest.Id == wallpaper.Id)
        {
            return latest.Image;
        }

        var image = await Http.GetByteArrayAsync(wallpaper.PreviewUrl, token);
        _latest = (wallpaper.Id, image);
        return image;
    }

    private Wallpaper ToWallpaper(Item item)
    {
        // The id becomes part of a file name, so accept only letters and digits.
        if (!item.Id.All(char.IsAsciiLetterOrDigit))
        {
            throw new InvalidOperationException("Wallhaven sent an unexpected id.");
        }

        return new Wallpaper(Id, item.Id, $"Wallhaven {item.Id}", item.Width, item.Height, item.Path);
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new RetryHandler()) { Timeout = TimeSpan.FromSeconds(90) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Chitra/1.0");
        return client;
    }

    private sealed record Page(Item[] Data, Meta Meta);

    private sealed record DetailsPage(Details Data);

    private sealed record Details(Tag[] Tags);

    private sealed record Tag(string Name);

    private sealed record Meta([property: JsonPropertyName("last_page")] int LastPage, string? Seed);

    private sealed record Item(
        string Id,
        int Favorites,
        string Path,
        [property: JsonPropertyName("dimension_x")] int Width,
        [property: JsonPropertyName("dimension_y")] int Height,
        [property: JsonPropertyName("file_size")] long FileSize);
}
