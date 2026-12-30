using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Chitra.Desktops;
using Chitra.Scheduling;
using Chitra.Sources;

namespace Chitra;

/// <summary>The whole screen of the app. The desktop window and the phone app each have their own layout of it.</summary>
public partial class MainView : UserControl
{
    // Kept for the next view: Android may rebuild the screen, for example right after the wallpaper changed.
    private static Wallpaper? _lastShown;
    private static Task<ApplyResult>? _lastApply;

    private readonly Settings _settings = Settings.Load();
    private readonly CancellationTokenSource _closing = new();
    private Wallpaper? _current;

    public MainView()
    {
        InitializeComponent();
        ShowSettings();
        ConnectSettings();
        SetUpPhone();
    }

    /// <summary>Stops what is still running, when the window closes.</summary>
    public void Stop() => _closing.Cancel();

    partial void SetUpPhone();

    /// <summary>Lets a layout show a problem where <c>StatusText</c> is hidden. An empty message clears it.</summary>
    partial void ShowProblem(string message);

    // The phone shows these in its own way; the desktop has all of it in StatusText.

    /// <summary>A picture has just been put on screen.</summary>
    partial void ShowPicture(Wallpaper wallpaper, ScreenSize screen);

    /// <summary>Nothing new could be shown; <c>StatusText</c> says why.</summary>
    /// <param name="noMatch">The search worked, but the settings leave nothing to show.</param>
    partial void ShowFailure(bool noMatch);

    /// <summary>A wallpaper was applied, fully or partly; <c>StatusText</c> says which.</summary>
    partial void ShowApplied();

    /// <summary>The settings now show what the chosen source supports.</summary>
    partial void ShowSourceExtras(IWallpaperSource source);

    /// <summary>Lets the phone leave out a picture it should not start with.</summary>
    partial void ChooseFirst(ref Wallpaper? last);

    /// <summary>A tag button was made, in the settings or under the picture.</summary>
    partial void DecorateTag(Button button, string tag, bool inSettings);

    private void ShowSettings()
    {
        SourceLabel.IsVisible = SourceBox.IsVisible = WallpaperSources.All.Count > 1;
        SourceBox.ItemsSource = WallpaperSources.All.Select(source => source.Name).ToArray();
        SourceBox.SelectedIndex = WallpaperSources.All.ToList().IndexOf(WallpaperSources.Get(_settings.SourceId));
        ShowSourceSettings();
        RatingBox.SelectedIndex = (int)_settings.Rating;
        TargetBox.SelectedIndex = (int)_settings.Target;
        TargetBox.IsVisible = Desktop.Current?.HasLockScreen != false;
        AutoBox.IsChecked = _settings.AutoChange && Scheduler.Current is not null;
        AutoBox.IsEnabled = Scheduler.Current is not null;
        IntervalBox.Value = _settings.IntervalCount;
        UnitBox.SelectedIndex = (int)_settings.IntervalUnit;
    }

    /// <summary>Shows only the settings that the chosen source supports.</summary>
    private void ShowSourceSettings()
    {
        var source = WallpaperSources.Get(_settings.SourceId);
        ListBox.ItemsSource = source.Lists.Select(list => list.Name).ToArray();
        ListBox.SelectedIndex = Math.Max(0, source.Lists.ToList().FindIndex(list => list.Key == _settings.List));
        TagsLabel.IsVisible = TagsArea.IsVisible = source.HasTags;
        ShowTags();
        TypesLabel.IsVisible = TypesArea.IsVisible = source.Types.Count > 0;
        RatingLabel.IsVisible = RatingBox.IsVisible = source.HasRatings;
        ColorLabel.IsVisible = ColorBox.IsVisible = source.Colors.Count > 0;
        ColorBox.ItemsSource = source.Colors.Select(color => color.Name).Prepend("Any colour").ToArray();
        ColorBox.SelectedIndex = source.Colors.ToList().FindIndex(color => color.Key == _settings.Color) + 1;
        KeyLabel.IsVisible = KeyArea.IsVisible = source.ApiKeyHint is not null;
        KeyHint.Text = source.ApiKeyHint;
        KeyBox.Text = _settings.ApiKeys.GetValueOrDefault(source.Id);
        ShowSourceExtras(source);
        TypesPanel.Children.Clear();
        foreach (var type in source.Types)
        {
            var button = new ToggleButton { Content = type.Name, IsChecked = _settings.Types.Contains(type.Key) };
            button.IsCheckedChanged += (_, _) => SaveSettings(() =>
            {
                _settings.Types.Remove(type.Key);
                if (button.IsChecked == true)
                {
                    _settings.Types.Add(type.Key);
                }
            });
            TypesPanel.Children.Add(button);
        }
    }

    private void ShowTags()
    {
        TagsPanel.Children.Clear();
        foreach (var tag in _settings.Tags)
        {
            var button = new Button { Content = $"{tag}  ✕" };
            AutomationProperties.SetName(button, $"Remove tag {tag}");
            button.Click += (_, _) =>
            {
                SaveSettings(() => _settings.Tags.Remove(tag));
                ShowTags();
            };
            DecorateTag(button, tag, true);
            TagsPanel.Children.Add(button);
        }
    }

    private void AddTag(string? text)
    {
        var tag = text?.Trim() ?? "";
        if (tag.Length > 0 && !_settings.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
        {
            SaveSettings(() => _settings.Tags.Add(tag));
            ShowTags();
        }
    }

    private void OnAddTagClick(object? sender, RoutedEventArgs e)
    {
        AddTag(TagBox.Text);
        TagBox.Clear();
    }

    private void OnTagKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnAddTagClick(sender, e);
        }
    }

    private void ConnectSettings()
    {
        SourceBox.SelectionChanged += (_, _) =>
        {
            SaveSettings(() =>
            {
                // Each source has its own lists, types, tags and colours.
                _settings.SourceId = WallpaperSources.All[SourceBox.SelectedIndex].Id;
                _settings.List = null;
                _settings.Types.Clear();
                _settings.Tags.Clear();
                _settings.Color = null;
            });
            ShowSourceSettings();
            foreach (var button in CurrentTagsPanel.Children)
            {
                button.IsEnabled = _current?.SourceId == _settings.SourceId;
            }
        };
        ListBox.SelectionChanged += (_, _) =>
        {
            // The index is -1 while the list is being replaced.
            if (ListBox.SelectedIndex >= 0)
            {
                var lists = WallpaperSources.Get(_settings.SourceId).Lists;
                SaveSettings(() => _settings.List = lists[ListBox.SelectedIndex].Key);
            }
        };
        ColorBox.SelectionChanged += (_, _) =>
        {
            // The first entry is "Any colour". The index is -1 while the list is being replaced.
            if (ColorBox.SelectedIndex >= 0)
            {
                var colors = WallpaperSources.Get(_settings.SourceId).Colors;
                SaveSettings(() => _settings.Color = colors.ElementAtOrDefault(ColorBox.SelectedIndex - 1)?.Key);
            }
        };
        KeyBox.TextChanged += (_, _) =>
        {
            if (WallpaperSources.Get(_settings.SourceId).ApiKeyHint is not null)
            {
                SaveSettings(() => _settings.ApiKeys[_settings.SourceId] = KeyBox.Text?.Trim() ?? "");
            }
        };
        RatingBox.SelectionChanged += (_, _) =>
            SaveSettings(() => _settings.Rating = (ContentRating)RatingBox.SelectedIndex);
        TargetBox.SelectionChanged += (_, _) => SaveSettings(() => _settings.Target = (Target)TargetBox.SelectedIndex);
        UnitBox.SelectionChanged += (_, _) =>
            SaveSettings(() => _settings.IntervalUnit = (IntervalUnit)UnitBox.SelectedIndex);
        IntervalBox.ValueChanged += (_, _) => SaveSettings(() => _settings.IntervalCount = (int)(IntervalBox.Value ?? 1));
        AutoBox.IsCheckedChanged += async (_, _) =>
        {
            SaveSettings(() => _settings.AutoChange = AutoBox.IsChecked == true);
            await UpdateScheduleAsync();
        };
    }

    public async Task StartAsync()
    {
        await UpdateScheduleAsync();
        var first = _lastShown ?? State.Load().Viewed.LastOrDefault();
        ChooseFirst(ref first);
        if (first is not { } last)
        {
            await ShowRandomAsync();
            return;
        }

        var applying = _lastApply;
        await ShowAsync(last);
        if (applying is not null)
        {
            _lastApply = null;
            await RunBusyAsync("Downloading…", async () =>
            {
                StatusText.Text = (await applying).Message;
                ShowApplied();
            });
        }
    }

    private async void OnBackClick(object? sender, RoutedEventArgs e) => await MoveAsync(-1);

    private async void OnForwardClick(object? sender, RoutedEventArgs e) => await MoveAsync(1);

    private async void OnRandomClick(object? sender, RoutedEventArgs e) => await ShowRandomAsync();

    private async void OnApplyClick(object? sender, RoutedEventArgs e) => await ApplyAsync();

    private async Task MoveAsync(int step)
    {
        if (Neighbour(step) is { } wallpaper)
        {
            _lastApply = null;
            await ShowAsync(wallpaper);
        }
    }

    private Wallpaper? Neighbour(int step)
    {
        var viewed = State.Load().Viewed;
        var index = viewed.FindIndex(wallpaper => wallpaper.Key == _current?.Key);
        return index < 0 ? null : viewed.ElementAtOrDefault(index + step);
    }

    private Task ShowRandomAsync() => RunBusyAsync("Looking for a wallpaper…", async () =>
    {
        var screen = ScreenReader.Read(this);
        var found = await WallpaperService.PickAsync(_settings, State.Load(), screen, _current?.Key, _closing.Token);
        if (found is null)
        {
            StatusText.Text = "No other wallpaper matches your settings. Try fewer or other filters in Settings.";
            ShowFailure(noMatch: true);
            return;
        }

        var previous = _current;
        _lastApply = null;
        await LoadPreviewAsync(found);
        State.Update(state => state.AddViewed(found, previous));
    });

    private Task ShowAsync(Wallpaper wallpaper) => RunBusyAsync("Loading…", () => LoadPreviewAsync(wallpaper));

    private async Task LoadPreviewAsync(Wallpaper wallpaper)
    {
        // Set only once the preview has arrived, so Apply always matches the picture on screen.
        var bytes = await WallpaperSources.Get(wallpaper.SourceId).DownloadPreviewAsync(wallpaper, _closing.Token);
        var preview = await Task.Run(() => Bitmap.DecodeToWidth(new MemoryStream(bytes), 1200));
        (Preview.Source as Bitmap)?.Dispose();
        Preview.Source = preview;
        _current = wallpaper;
        _lastShown = wallpaper;
        var screen = ScreenReader.Read(this);
        TitleText.Text = wallpaper.Title;
        StatusText.Text = $"Original {wallpaper.Width} × {wallpaper.Height}, "
            + $"will be fitted to your {screen.Width} × {screen.Height} screen.";
        ShowPicture(wallpaper, screen);
        _ = ShowCurrentTagsAsync(wallpaper);
    }

    /// <summary>Shows the wallpaper's tags as buttons that add the tag to the settings.</summary>
    private async Task ShowCurrentTagsAsync(Wallpaper wallpaper)
    {
        CurrentTagsPanel.Children.Clear();
        IReadOnlyList<string> tags;
        try
        {
            var key = _settings.ApiKeys.GetValueOrDefault(wallpaper.SourceId);
            tags = await WallpaperSources.Get(wallpaper.SourceId).GetTagsAsync(wallpaper, key, _closing.Token);
        }
        catch (Exception)
        {
            // Tags are an extra; the wallpaper itself works without them.
            return;
        }

        // Another wallpaper may have been opened meanwhile. Tags of one source rarely exist on another.
        if (_current != wallpaper)
        {
            return;
        }

        foreach (var tag in tags)
        {
            var button = new Button { Content = $"+ {tag}", FontSize = 12, IsEnabled = wallpaper.SourceId == _settings.SourceId };
            AutomationProperties.SetName(button, $"Add tag {tag}");
            button.Click += (_, _) => AddTag(tag);
            DecorateTag(button, tag, false);
            CurrentTagsPanel.Children.Add(button);
        }
    }

    private Task ApplyAsync() => RunBusyAsync("Downloading…", async () =>
    {
        if (_current is { } wallpaper)
        {
            var screen = ScreenReader.Read(this);
            _lastApply = WallpaperService.ApplyAsync(wallpaper, _settings.Target, screen, _closing.Token);
            StatusText.Text = (await _lastApply).Message;
            ShowApplied();
        }
    });

    private async Task UpdateScheduleAsync()
    {
        if (Scheduler.Current is not { } scheduler)
        {
            return;
        }

        try
        {
            ShowProblem("");
            if (!_settings.AutoChange)
            {
                await scheduler.DisableAsync();
                return;
            }

            // Count the first interval from now instead of changing the wallpaper at once.
            State.Update(state => state.LastChange ??= DateTimeOffset.Now);
            await scheduler.EnableAsync();
        }
        catch (Exception e)
        {
            AutoBox.Content = "Change every (could not be set up)";
            ToolTip.SetTip(AutoBox, e.Message);
            ShowProblem($"The automatic change could not be set up: {e.Message}");
        }
    }

    private async Task RunBusyAsync(string message, Func<Task> work)
    {
        SetBusy(true);
        StatusText.Text = message;
        try
        {
            await work();
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
        }
        catch (HttpRequestException e) when (e.HttpRequestError is HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError)
        {
            StatusText.Text = "Could not reach the wallpaper site. Check your internet connection, then try again.";
            ShowFailure(noMatch: false);
        }
        catch (SourceException e)
        {
            StatusText.Text = e.Message;
            ShowFailure(noMatch: false);
        }
        catch (Exception e)
        {
            StatusText.Text = $"Something went wrong: {e.Message}";
            ShowFailure(noMatch: false);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SaveSettings(Action change)
    {
        try
        {
            change();
            _settings.Save();
        }
        catch (Exception e)
        {
            StatusText.Text = $"Could not save settings: {e.Message}";
            ShowProblem(StatusText.Text);
        }
    }

    private void SetBusy(bool busy)
    {
        Busy.IsVisible = busy;
        RandomButton.IsEnabled = !busy;
        BackButton.IsEnabled = !busy && Neighbour(-1) is not null;
        ForwardButton.IsEnabled = !busy && Neighbour(1) is not null;
        TargetBox.IsEnabled = !busy;
        SettingsPanel.IsEnabled = !busy;
        ApplyButton.IsEnabled = !busy && _current is not null && Desktop.Current is not null;
        ToolTip.SetTip(ApplyButton, Desktop.Current is null ? "This desktop is not supported yet." : null);
    }
}
