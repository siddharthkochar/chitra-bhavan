using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using SkiaSharp;

namespace Chitra.Sources;

/// <summary>A shared album the user added: the id and key from its link, and its name.</summary>
public sealed record PhotoAlbum(string Id, string? Key, string Name);

/// <param name="Added">When it was added to the album, in milliseconds since 1970.</param>
/// <param name="Page">The page of the album that listed it, so that its address can be read again.</param>
public sealed record Photo(string Id, string Url, int Width, int Height, long Added, int Page);

/// <param name="Count">Pictures known so far.</param>
public sealed record AlbumStatus(string Name, int Count, bool Reading, string? Problem);

/// <summary>What is known about one album; kept in a file so that it is not read again every time.</summary>
public sealed class AlbumIndex
{
    public string Name { get; set; } = "";

    /// <summary>The pictures of the last complete reading.</summary>
    public List<Photo> Items { get; set; } = [];

    /// <summary>The cursor that asked for each page of <see cref="Items"/>; the first page needs none.</summary>
    public List<string> Cursors { get; set; } = [];

    /// <summary>The pictures of a reading that is not complete yet.</summary>
    public List<Photo> Pending { get; set; } = [];

    public List<string> PendingCursors { get; set; } = [];

    /// <summary>The cursor of the next page to read, or null when no reading is under way.</summary>
    public string? Next { get; set; }

    public DateTimeOffset? ReadAt { get; set; }
}

/// <summary>
/// Shared Google Photos albums, read from the same pages a browser reads. This is not an official Google service, so it
/// can stop working; everything that comes back is checked before it is used.
/// </summary>
/// <param name="albums">The albums the user added.</param>
/// <param name="folder">Where the index of each album is kept; null for the app's data folder.</param>
/// <param name="handler">For tests; null for the network.</param>
public sealed partial class GooglePhotosSource(
    Func<IReadOnlyList<PhotoAlbum>> albums, string? folder = null, HttpMessageHandler? handler = null) : IWallpaperSource
{
    public const string SourceId = "google-photos";
    private const string PageHost = "photos.google.com";
    private const string ShortHost = "photos.app.goo.gl";
    private const string PicturePrefix = "https://lh3.googleusercontent.com/";
    private const string PageRequestUrl = "https://photos.google.com/_/PhotosUi/data/batchexecute?rpcids=snAcKc";
    private const string PreviewSize = "=w1200-h2700";
    private const string VideoMark = "76647426";
    private const string LatestList = "latest";
    private const int MaximumPages = 100;
    private const int PagesBetweenSaves = 5;
    private const long MaximumPixels = 40_000_000;

    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan MaximumAge = TimeSpan.FromDays(3);

    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _pageRequests = new(1);
    private readonly Dictionary<string, AlbumIndex> _indexes = [];
    private readonly Dictionary<string, Reading> _readings = [];
    private readonly Dictionary<string, string> _problems = [];
    private readonly HttpClient _http = CreateClient(handler);

    /// <summary>
    /// The albums a new install starts with. None in the public code: a file Sources/StartAlbums.local.cs, which git
    /// ignores, can add some by implementing <see cref="AddStartAlbums"/>.
    /// </summary>
    public static IReadOnlyList<PhotoAlbum> StartAlbums { get; } = ReadStartAlbums();

    public string Id => SourceId;

    public string Name => "Google Photos albums";

    // The album's own order is newest first.
    public IReadOnlyList<WallpaperList> Lists { get; } = [new("random", "Random"), new(LatestList, "Latest")];

    public IReadOnlyList<WallpaperType> Types => [];

    public IReadOnlyList<WallpaperColor> Colors => [];

    public bool HasRatings => false;

    public bool HasTags => false;

    public string? ApiKeyHint => null;

    /// <summary>Why one of the albums could not be read the last time pictures were listed, or null.</summary>
    public string? Problem { get; private set; }

    static partial void AddStartAlbums(List<PhotoAlbum> albums);

    private static List<PhotoAlbum> ReadStartAlbums()
    {
        List<PhotoAlbum> albums = [];
        AddStartAlbums(albums);
        return albums;
    }

    public Task<IReadOnlyList<string>> GetTagsAsync(Wallpaper wallpaper, string? apiKey, CancellationToken token) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public async IAsyncEnumerable<Wallpaper> ListAsync(
        WallpaperFilter filter, [EnumeratorCancellation] CancellationToken token)
    {
        var chosen = albums();
        if (chosen.Count == 0)
        {
            throw new SourceException("No albums yet. Add a shared Google Photos album in Settings.");
        }

        // The index of a large album takes a moment to load and shuffle: not on the screen's thread.
        var ordered = await Task.Run(() => GatherAsync(chosen, filter.List, token), token);
        foreach (var (photo, title) in ordered)
        {
            // Larger ones do not fit in a phone's memory.
            if ((long)photo.Width * photo.Height <= MaximumPixels)
            {
                yield return new Wallpaper(Id, photo.Id, title, photo.Width, photo.Height, photo.Url);
            }
        }
    }

    /// <summary>The pictures of every album that can be read, in the order of the chosen list.</summary>
    private async Task<(Photo Photo, string Title)[]> GatherAsync(
        IReadOnlyList<PhotoAlbum> chosen, string? list, CancellationToken token)
    {
        Problem = null;
        List<(Photo Photo, string Title)> all = [];
        ExceptionDispatchInfo? failure = null;
        foreach (var album in chosen)
        {
            try
            {
                var index = await ReadyAsync(album, token);
                lock (_lock)
                {
                    var title = index.Name.Length > 0 ? index.Name : album.Name;
                    all.AddRange(Usable(index).Select(photo => (photo, title)));
                    Problem ??= _problems.GetValueOrDefault(album.Id);
                }
            }
            catch (Exception e) when (!token.IsCancellationRequested)
            {
                // One album that cannot be read must not stop the others.
                failure ??= ExceptionDispatchInfo.Capture(e);
                Problem ??= e is SourceException ? e.Message : null;
            }
        }

        if (all.Count == 0)
        {
            failure?.Throw();
        }

        var ordered = all.ToArray();
        if (list == LatestList)
        {
            return [.. ordered.OrderByDescending(item => item.Photo.Added)];
        }

        Random.Shared.Shuffle(ordered);
        return ordered;
    }

    /// <summary>Only the preview: the original is downloaded when the picture is applied.</summary>
    public Task<byte[]> DownloadPreviewAsync(Wallpaper wallpaper, CancellationToken token) =>
        Task.Run(() => PictureAsync(wallpaper, PreviewSize, token), token);

    public async Task<byte[]> DownloadAsync(Wallpaper wallpaper, ScreenSize screen, CancellationToken token)
    {
        var image = await Task.Run(() => PictureAsync(wallpaper, "=d", token), token);
        if (!CanBeFitted(image))
        {
            // Google sends a copy that is upright, in a common format and small enough, still larger than the screen.
            image = await Task.Run(() => PictureAsync(wallpaper, $"=w{screen.Width * 2}-h{screen.Height * 2}", token), token);
        }

        return await Task.Run(() => ImageFitter.Fit(image, screen), token);
    }

    /// <summary>Lets the hourly job choose from whole albums, not only from their first pages.</summary>
    public async Task PrepareAsync(CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromMinutes(4));
        foreach (var album in albums())
        {
            if (NeedsReading(IndexOf(album.Id)))
            {
                try
                {
                    await Read(album).Done.WaitAsync(limit.Token);
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    // Too slow: choose from what there is. The rest is kept for next time.
                    return;
                }
            }
        }
    }

    /// <summary>Continues or repeats in the background whatever readings are due.</summary>
    public Task ResumeAsync() => Task.Run(() =>
    {
        foreach (var album in albums())
        {
            if (NeedsReading(IndexOf(album.Id)))
            {
                Read(album);
            }
        }
    });

    public AlbumStatus Status(PhotoAlbum album)
    {
        var index = IndexOf(album.Id);
        lock (_lock)
        {
            return new AlbumStatus(
                index.Name.Length > 0 ? index.Name : album.Name, Usable(index).Count,
                _readings.ContainsKey(album.Id), _problems.GetValueOrDefault(album.Id));
        }
    }

    /// <summary>Opens a link the user pasted and returns its album, without adding it anywhere.</summary>
    public async Task<PhotoAlbum> CheckAsync(string link, CancellationToken token)
    {
        const string notALink =
            "That is not a shared album link. It starts with https://photos.google.com/share/ or https://photos.app.goo.gl/.";
        const string closed = "That album could not be opened. It may be private or deleted, or the link is not complete.";
        if (!Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || !(uri.Host == ShortHost || uri.Host == PageHost && AlbumId(uri) is not null))
        {
            throw new SourceException(notALink);
        }

        string html;
        Uri final;
        await _pageRequests.WaitAsync(token);
        try
        {
            (html, final) = await GetPageAsync(uri.ToString(), closed, token);
        }
        finally
        {
            _pageRequests.Release();
        }

        var id = AlbumId(final) ?? throw new SourceException(notALink);
        if (albums().Any(album => album.Id == id))
        {
            throw new SourceException("That album is already added.");
        }

        var key = final.Query.TrimStart('?').Split('&')
            .Select(part => part.Split('=', 2))
            .FirstOrDefault(part => part is ["key", _])?[1];
        if (key is not null && !IsPlain(key))
        {
            throw new SourceException(notALink);
        }

        var page = ParsePage(html, 0)
            ?? throw new SourceException("That album could not be read. Google may have changed its pages.");
        if (page.Photos.Count == 0)
        {
            throw new SourceException("That album has no pictures.");
        }

        var name = page.Name ?? "Shared album";
        lock (_lock)
        {
            var index = new AlbumIndex { Name = name };
            Start(index, page);
            _indexes[id] = index;
            _problems.Remove(id);
            Save(id, index);
        }

        return new PhotoAlbum(id, key, name);
    }

    /// <summary>Forgets an album the user removed.</summary>
    public void Forget(string albumId)
    {
        lock (_lock)
        {
            if (_readings.Remove(albumId, out var reading))
            {
                reading.Stop.Cancel();
            }

            _indexes.Remove(albumId);
            _problems.Remove(albumId);
            File.Delete(PathOf(albumId));
        }
    }

    private static List<Photo> Usable(AlbumIndex index) => index.Items.Count > 0 ? index.Items : index.Pending;

    private bool NeedsReading(AlbumIndex index)
    {
        lock (_lock)
        {
            return index.Next is not null || index.ReadAt is not { } read || DateTimeOffset.Now - read > MaximumAge;
        }
    }

    /// <summary>The album's index with something in it: waits for the first page only if there is nothing yet.</summary>
    private async Task<AlbumIndex> ReadyAsync(PhotoAlbum album, CancellationToken token)
    {
        var index = IndexOf(album.Id);
        bool empty;
        lock (_lock)
        {
            empty = Usable(index).Count == 0;
        }

        if (empty)
        {
            await Read(album).FirstPage.WaitAsync(token);
        }
        else if (NeedsReading(index))
        {
            Read(album);
        }

        return index;
    }

    private AlbumIndex IndexOf(string albumId)
    {
        lock (_lock)
        {
            if (!_indexes.TryGetValue(albumId, out var index))
            {
                _indexes[albumId] = index = JsonFile.Load<AlbumIndex>(PathOf(albumId));
            }

            return index;
        }
    }

    private string PathOf(string albumId)
    {
        // The id becomes a file name.
        if (!IsPlain(albumId))
        {
            throw new InvalidOperationException("An album has an unexpected id.");
        }

        var root = folder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
            "chitra", "albums");
        return Path.Combine(root, $"{albumId}.json");
    }

    /// <summary>Call while holding the lock.</summary>
    private void Save(string albumId, AlbumIndex index)
    {
        // A removed album's reading may still be finishing.
        if (_indexes.GetValueOrDefault(albumId) == index)
        {
            JsonFile.Save(PathOf(albumId), index);
        }
    }

    /// <summary>The reading of an album that is under way, starting one if there is none.</summary>
    private Reading Read(PhotoAlbum album)
    {
        lock (_lock)
        {
            if (!_readings.TryGetValue(album.Id, out var reading))
            {
                var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var stop = new CancellationTokenSource();
                var done = Task.Run(() => ReadAsync(album, first, stop.Token));
                _readings[album.Id] = reading = new Reading(done, first.Task, stop);
            }

            return reading;
        }
    }

    /// <summary>Reads an album to its end, keeping what it has as it goes, so a closed app continues from there.</summary>
    private async Task ReadAsync(PhotoAlbum album, TaskCompletionSource first, CancellationToken token)
    {
        var index = IndexOf(album.Id);
        try
        {
            bool resumed;
            lock (_lock)
            {
                resumed = index.Next is not null;
            }

            if (!resumed)
            {
                await ReadFirstPageAsync(album, index, token);
            }

            first.TrySetResult();
            while (true)
            {
                string? next;
                int number;
                lock (_lock)
                {
                    (next, number) = (index.Next, index.PendingCursors.Count);
                }

                if (next is null || number >= MaximumPages)
                {
                    break;
                }

                await Task.Delay(Pause, token);
                var page = await GetNextPageAsync(album, next, number, token);
                if (page is null)
                {
                    // A cursor kept from before may not be accepted any more; then start over once.
                    if (!resumed)
                    {
                        throw Unreadable(album);
                    }

                    resumed = false;
                    await ReadFirstPageAsync(album, index, token);
                    continue;
                }

                lock (_lock)
                {
                    var known = index.Pending.Select(photo => photo.Id).ToHashSet();
                    index.Pending.AddRange(page.Photos.Where(photo => known.Add(photo.Id)));
                    index.PendingCursors.Add(next);
                    index.Next = page.Next;
                    if (number % PagesBetweenSaves == 0)
                    {
                        Save(album.Id, index);
                    }
                }
            }

            lock (_lock)
            {
                Finish(index);
                _problems.Remove(album.Id);
                Save(album.Id, index);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            first.TrySetCanceled(token);
        }
        catch (Exception e)
        {
            lock (_lock)
            {
                _problems[album.Id] = e is SourceException
                    ? e.Message
                    : $"The album “{album.Name}” could not be read just now: {e.Message}";
                Save(album.Id, index);
            }

            first.TrySetException(e);
        }
        finally
        {
            lock (_lock)
            {
                // Not the reading of an album that was removed and added again.
                if (_readings.TryGetValue(album.Id, out var reading) && reading.Stop.Token == token)
                {
                    _readings.Remove(album.Id);
                }
            }
        }
    }

    private async Task ReadFirstPageAsync(PhotoAlbum album, AlbumIndex index, CancellationToken token)
    {
        var page = await GetFirstPageAsync(album, token);
        lock (_lock)
        {
            index.Name = page.Name ?? album.Name;
            Start(index, page);
            Save(album.Id, index);
        }
    }

    /// <summary>Begins a reading with the first page. Call while holding the lock.</summary>
    private static void Start(AlbumIndex index, AlbumPage page)
    {
        index.Pending = [.. page.Photos];
        index.PendingCursors = [""];
        index.Next = page.Next;
        if (page.Next is null)
        {
            Finish(index);
        }
    }

    /// <summary>Makes a reading that is under way the album's list. Call while holding the lock.</summary>
    private static void Finish(AlbumIndex index)
    {
        // An album of one page is finished as soon as it starts, so there may be nothing left to do.
        if (index.PendingCursors.Count > 0)
        {
            (index.Items, index.Cursors) = (index.Pending, index.PendingCursors);
            (index.Pending, index.PendingCursors, index.Next) = ([], [], null);
            index.ReadAt = DateTimeOffset.Now;
        }
    }

    private async Task<AlbumPage> GetFirstPageAsync(PhotoAlbum album, CancellationToken token)
    {
        var url = $"https://{PageHost}/share/{album.Id}" + (album.Key is null ? "" : $"?key={album.Key}");
        var closed = $"The album “{album.Name}” could not be opened. It may be private or deleted.";
        await _pageRequests.WaitAsync(token);
        try
        {
            var (html, _) = await GetPageAsync(url, closed, token);
            return ParsePage(html, 0) ?? throw Unreadable(album);
        }
        finally
        {
            _pageRequests.Release();
        }
    }

    private async Task<(string Html, Uri Final)> GetPageAsync(string url, string closed, CancellationToken token)
    {
        using var response = await _http.GetAsync(url, token);
        var final = response.RequestMessage?.RequestUri ?? new Uri(url);

        // A private album sends the browser to a sign-in page.
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Gone
            or HttpStatusCode.BadRequest || final.Host != PageHost)
        {
            throw new SourceException(closed);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new SourceException($"Google Photos did not answer ({(int)response.StatusCode}). Try again later.");
        }

        return (await response.Content.ReadAsStringAsync(token), final);
    }

    /// <summary>A page after the first one, or null when the answer is not what was expected.</summary>
    private async Task<AlbumPage?> GetNextPageAsync(PhotoAlbum album, string cursor, int number, CancellationToken token)
    {
        var request = JsonSerializer.Serialize(new object?[] { album.Id, cursor, null, album.Key });
        var form = JsonSerializer.Serialize(new object[] { new object[] { new object?[] { "snAcKc", request, null, "generic" } } });
        await _pageRequests.WaitAsync(token);
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    using var content = new FormUrlEncodedContent([new KeyValuePair<string, string>("f.req", form)]);
                    using var response = await _http.PostAsync(PageRequestUrl, content, token);
                    response.EnsureSuccessStatusCode();
                    return ParseAnswer(await response.Content.ReadAsStringAsync(token), number);
                }
                catch (Exception e) when (e is HttpRequestException or OperationCanceledException
                    && attempt < 3 && !token.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(attempt), token);
                }
            }
        }
        finally
        {
            _pageRequests.Release();
        }
    }

    private static AlbumPage? ParsePage(string html, int number)
    {
        var block = html.IndexOf("AF_initDataCallback({key: 'ds:1'", StringComparison.Ordinal);
        var data = block < 0 ? -1 : html.IndexOf("data:", block, StringComparison.Ordinal);
        if (data < 0)
        {
            return null;
        }

        try
        {
            // Reads the one value that starts here; the script goes on after it.
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(html[(data + "data:".Length)..]));
            using var document = JsonDocument.ParseValue(ref reader);
            return ParseData(document.RootElement, number);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static AlbumPage? ParseAnswer(string answer, int number)
    {
        var line = answer.Split('\n').FirstOrDefault(part => part.StartsWith("[[", StringComparison.Ordinal));
        if (line is null)
        {
            return null;
        }

        try
        {
            using var outer = JsonDocument.Parse(line);
            if (Item(Item(outer.RootElement, 0), 2) is not { ValueKind: JsonValueKind.String } text)
            {
                return null;
            }

            using var inner = JsonDocument.Parse(text.GetString()!);
            return ParseData(inner.RootElement, number);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>[1] holds the pictures, [2] the cursor of the next page and [3][1] the album's name.</summary>
    private static AlbumPage? ParseData(JsonElement data, int number)
    {
        if (Item(data, 1) is not { ValueKind: JsonValueKind.Array or JsonValueKind.Null } items)
        {
            return null;
        }

        List<Photo> photos = [];
        var videos = 0;
        var count = items.ValueKind == JsonValueKind.Array ? items.GetArrayLength() : 0;
        for (var i = 0; i < count; i++)
        {
            var item = items[i];
            if (IsVideo(item))
            {
                videos++;
                continue;
            }

            var picture = Item(item, 1);
            if (Text(Item(item, 0)) is { } id && IsPlain(id) && Text(Item(picture, 0)) is { } url
                && url.StartsWith(PicturePrefix, StringComparison.Ordinal)
                && Number(Item(picture, 1)) is > 0 and <= int.MaxValue and var width
                && Number(Item(picture, 2)) is > 0 and <= int.MaxValue and var height)
            {
                photos.Add(new Photo(id, url, (int)width, (int)height, Number(Item(item, 5)) ?? 0, number));
            }
        }

        // Entries that none can be read mean that the layout has changed.
        if (count > 0 && photos.Count == 0 && videos == 0)
        {
            return null;
        }

        var next = Text(Item(data, 2));
        return new AlbumPage(photos, string.IsNullOrEmpty(next) ? null : next, Text(Item(Item(data, 3), 1)));
    }

    private static JsonElement? Item(JsonElement? array, int index) =>
        array is { ValueKind: JsonValueKind.Array } value && value.GetArrayLength() > index ? value[index] : null;

    private static string? Text(JsonElement? value) =>
        value is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    private static long? Number(JsonElement? value) =>
        value is { ValueKind: JsonValueKind.Number } number && number.TryGetInt64(out var result) ? result : null;

    private static bool IsVideo(JsonElement item) =>
        item.ValueKind == JsonValueKind.Array && item.GetArrayLength() > 0
        && item[item.GetArrayLength() - 1] is { ValueKind: JsonValueKind.Object } extra
        && extra.TryGetProperty(VideoMark, out _);

    private static bool IsPlain(string text) =>
        text.Length > 0 && text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>The id in an address of the form .../share/id, or null.</summary>
    private static string? AlbumId(Uri uri)
    {
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var share = Array.IndexOf(parts, "share");
        return uri.Host == PageHost && share >= 0 && share + 1 < parts.Length && IsPlain(parts[share + 1])
            ? parts[share + 1]
            : null;
    }

    private static SourceException Unreadable(PhotoAlbum album) =>
        new($"The album “{album.Name}” could not be read. Google may have changed its pages.");

    /// <summary>Downloads a picture in the given size. An address that has expired is read from the album again.</summary>
    private async Task<byte[]> PictureAsync(Wallpaper wallpaper, string size, CancellationToken token)
    {
        try
        {
            return await GetPictureAsync((Find(wallpaper.Id)?.Url ?? wallpaper.PreviewUrl) + size, token);
        }
        catch (HttpRequestException e) when (e.StatusCode is
            HttpStatusCode.BadRequest or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            var url = await FreshUrlAsync(wallpaper.Id, token)
                ?? throw new SourceException("This picture is no longer in its album.");
            return await GetPictureAsync(url + size, token);
        }
    }

    private Task<byte[]> GetPictureAsync(string url, CancellationToken token) =>
        url.StartsWith(PicturePrefix, StringComparison.Ordinal)
            ? _http.GetByteArrayAsync(url, token)
            : throw new SourceException("This picture has an unexpected address, so it was not downloaded.");

    private Photo? Find(string photoId)
    {
        foreach (var album in albums())
        {
            var index = IndexOf(album.Id);
            lock (_lock)
            {
                if (index.Pending.Concat(index.Items).FirstOrDefault(photo => photo.Id == photoId) is { } photo)
                {
                    return photo;
                }
            }
        }

        return null;
    }

    /// <summary>Reads a picture's address again: from the page that listed it, else by going through the albums.</summary>
    private async Task<string?> FreshUrlAsync(string photoId, CancellationToken token)
    {
        foreach (var album in albums())
        {
            var index = IndexOf(album.Id);
            string? cursor = null;
            int? number = null;
            lock (_lock)
            {
                if (index.Items.FirstOrDefault(photo => photo.Id == photoId) is { } photo && photo.Page < index.Cursors.Count)
                {
                    (number, cursor) = (photo.Page, index.Cursors[photo.Page]);
                }

                // The other addresses are probably old too, so read the album again in the background.
                if (number is not null)
                {
                    index.ReadAt = null;
                }
            }

            if (number is not { } page)
            {
                continue;
            }

            try
            {
                var listed = page == 0
                    ? await GetFirstPageAsync(album, token)
                    : await GetNextPageAsync(album, cursor!, page, token);
                if (listed?.Photos.FirstOrDefault(photo => photo.Id == photoId) is { } fresh)
                {
                    Update(album.Id, index, listed.Photos);
                    Read(album);
                    return fresh.Url;
                }
            }
            catch (SourceException)
            {
                // Another album may still hold the picture.
            }
        }

        foreach (var album in albums())
        {
            try
            {
                var listed = await GetFirstPageAsync(album, token);
                for (var number = 1; ; number++)
                {
                    if (listed.Photos.FirstOrDefault(photo => photo.Id == photoId) is { } fresh)
                    {
                        Update(album.Id, IndexOf(album.Id), listed.Photos);
                        return fresh.Url;
                    }

                    if (listed.Next is null || number >= MaximumPages)
                    {
                        break;
                    }

                    await Task.Delay(Pause, token);
                    if (await GetNextPageAsync(album, listed.Next, number, token) is not { } next)
                    {
                        break;
                    }

                    listed = next;
                }
            }
            catch (SourceException)
            {
                // Another album may still hold the picture.
            }
        }

        return null;
    }

    /// <summary>Puts newly read addresses into the index.</summary>
    private void Update(string albumId, AlbumIndex index, IReadOnlyList<Photo> listed)
    {
        var urls = listed.ToDictionary(photo => photo.Id, photo => photo.Url);
        lock (_lock)
        {
            foreach (var list in new[] { index.Items, index.Pending })
            {
                for (var i = 0; i < list.Count; i++)
                {
                    if (urls.TryGetValue(list[i].Id, out var url))
                    {
                        list[i] = list[i] with { Url = url };
                    }
                }
            }

            Save(albumId, index);
        }
    }

    private static bool CanBeFitted(byte[] image)
    {
        using var data = SKData.CreateCopy(image);
        using var codec = SKCodec.Create(data);
        return codec is not null && codec.EncodedOrigin == SKEncodedOrigin.TopLeft
            && (long)codec.Info.Width * codec.Info.Height <= MaximumPixels;
    }

    private static HttpClient CreateClient(HttpMessageHandler? handler)
    {
        var client = new HttpClient(handler ?? new RetryHandler()) { Timeout = TimeSpan.FromSeconds(90) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (X11; Linux x86_64) Chitra/1.0");
        return client;
    }

    private sealed record AlbumPage(IReadOnlyList<Photo> Photos, string? Next, string? Name);

    private sealed record Reading(Task Done, Task FirstPage, CancellationTokenSource Stop);
}
