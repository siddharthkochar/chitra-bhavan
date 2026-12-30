using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Chitra.Phone;
using Chitra.Sources;

namespace Chitra;

/// <summary>What only the phone needs: its look, starting, the Back button, the keyboard and the system bars.</summary>
public partial class MainView
{
    private readonly DispatcherTimer _snackbarTimer = new();

    // Counts the pictures of an album that is still being read, while the settings are open.
    private readonly DispatcherTimer _albumTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly List<(PhotoAlbum Album, TextBlock Name, TextBlock State)> _albumRows = [];
    private bool _started;
    private bool _noMatch;
    private string? _shownProblem;
    private double _keyboard;
    private TopLevel? _top;

    partial void SetUpPhone()
    {
        _snackbarTimer.Tick += (_, _) =>
        {
            _snackbarTimer.Stop();
            Snackbar.IsVisible = false;
        };
        Loaded += async (_, _) =>
        {
            if (!_started)
            {
                _started = true;
                await StartAsync();
            }
        };
        AttachedToVisualTree += (_, _) => Attach();
        DetachedFromVisualTree += (_, _) => Detach();
        ActualThemeVariantChanged += (_, _) => Refresh();
        SizeChanged += (_, _) => Arrange();
        Sheet.SizeChanged += (_, _) => PlaceOverlays();
        SettingsToggle.IsCheckedChanged += (_, _) => OnSettingsToggled();
        _albumTimer.Tick += (_, _) => ShowAlbumStates();
        SourceBox.SelectionChanged += (_, _) => ResumeAlbums();
        Busy.PropertyChanged += (_, change) =>
        {
            if (change.Property == IsVisibleProperty)
            {
                ShowProgress(Busy.IsVisible);
            }
        };
        TagScroll.IsVisible = SizeText.IsVisible = false;
        TidyHeading();
        Refresh();
    }

    private bool UsesAlbums => _settings.SourceId == GooglePhotosSource.SourceId;

    /// <summary>Takes the phone's colours, text size and motion setting anew; all can change while the app is away.</summary>
    public void Refresh()
    {
        Material.Apply(Application.Current!, ActualThemeVariant);
        Classes.Set("motion", Platform.Animations);
        Busy.Moving = Platform.Animations;
        Arrange();
        ShowBars();
        ResumeAlbums();
    }

    /// <summary>Tries again when the app is reopened after a failed start, such as one while the phone was locked.</summary>
    public async Task RetryStartAsync()
    {
        if (_started && _current is null && !Busy.IsVisible)
        {
            await StartAsync();
        }
    }

    /// <summary>A picture of another source, or one cropped from a wide shape, is not shown again at the start.</summary>
    partial void ChooseFirst(ref Wallpaper? last)
    {
        var rule = new QualityRule(ScreenReader.Read(this));
        var state = State.Load();
        if (state.Viewed.Any(wallpaper => rule.Check(wallpaper.Width, wallpaper.Height) == Fit.Rejected))
        {
            state = State.Update(newest => newest.Viewed.RemoveAll(
                wallpaper => rule.Check(wallpaper.Width, wallpaper.Height) == Fit.Rejected));
        }

        last = last is not null && rule.Check(last.Width, last.Height) != Fit.Rejected ? last : state.Viewed.LastOrDefault();
        if (last?.SourceId != _settings.SourceId)
        {
            last = null;
        }
    }

    partial void ShowSourceExtras(IWallpaperSource source)
    {
        AlbumsLabel.IsVisible = AlbumsArea.IsVisible = source is GooglePhotosSource;
        ShowAlbums();
    }

    private void ShowAlbums()
    {
        AlbumRows.Children.Clear();
        _albumRows.Clear();
        NoAlbums.IsVisible = _settings.Albums.Count == 0;
        foreach (var (album, number) in _settings.Albums.Select((album, number) => (album, number)))
        {
            var name = new TextBlock { Text = album.Name };
            name[!TextBlock.FontSizeProperty] = this.GetResourceObservable("MdBodyLarge").ToBinding();
            var state = new TextBlock();
            state.Classes.Add("body");
            var text = new StackPanel { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            text.Children.AddRange([name, state]);
            var remove = new Button
            {
                Theme = (ControlTheme)this.FindResource("IconPlain")!,
                Content = new SymbolIcon { Data = (Geometry)this.FindResource("IconClose")! },
            };
            AutomationProperties.SetName(remove, $"Remove album {album.Name}");
            remove.Click += (_, _) => RemoveAlbum(album);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, MinHeight = 48 };
            Grid.SetColumn(remove, 1);
            row.Children.AddRange([text, remove]);
            var card = new Border { Child = row, Margin = new Thickness(0, 0, 0, 2), Padding = new Thickness(16, 8, 8, 8) };
            card.Classes.Add("card");
            if (number == 0)
            {
                card.Classes.Add("first");
            }
            else
            {
                card.CornerRadius = new CornerRadius(4);
            }

            AlbumRows.Children.Add(card);
            _albumRows.Add((album, name, state));
        }

        // Counting reads the albums' index files, so only when they can be seen.
        if (SettingsToggle.IsChecked == true)
        {
            ShowAlbumStates();
        }
    }

    private async void ShowAlbumStates()
    {
        var rows = _albumRows.ToArray();

        // Counting may have to load an index file: not on the screen's thread.
        var statuses = await Task.Run(() => rows.Select(row => WallpaperSources.Albums.Status(row.Album)).ToArray());
        foreach (var ((_, name, state), status) in rows.Zip(statuses))
        {
            name.Text = status.Name;
            var count = status.Count == 1 ? "1 picture" : $"{status.Count:N0} pictures";
            state.Text = status.Problem
                ?? (status.Reading ? $"Reading the album: {count} so far" : status.Count == 0 ? "Not read yet" : count);
            state[!TextBlock.ForegroundProperty] = this.GetResourceObservable(
                status.Problem is null ? "MdOnSurfaceVariant" : "MdError").ToBinding();
        }
    }

    private void RemoveAlbum(PhotoAlbum album)
    {
        SaveSettings(() => _settings.Albums.RemoveAll(other => other.Id == album.Id));
        WallpaperSources.Albums.Forget(album.Id);
        AlbumProblem.IsVisible = false;
        ShowAlbums();
    }

    private async void OnAddAlbumClick(object? sender, RoutedEventArgs e) => await AddAlbumAsync();

    private async void OnAlbumKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            await AddAlbumAsync();
        }
    }

    private async Task AddAlbumAsync()
    {
        var link = AlbumBox.Text?.Trim() ?? "";
        if (link.Length == 0 || !AddAlbumButton.IsEnabled)
        {
            return;
        }

        AddAlbumButton.IsEnabled = false;
        ShowAlbumMessage("Checking the link…", problem: false);
        try
        {
            var album = await Task.Run(() => WallpaperSources.Albums.CheckAsync(link, _closing.Token));
            SaveSettings(() => _settings.Albums.Add(album));
            AlbumBox.Clear();
            AlbumProblem.IsVisible = false;
            ShowAlbums();
            ResumeAlbums();
        }
        catch (SourceException e)
        {
            ShowAlbumMessage(e.Message, problem: true);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            ShowAlbumMessage("Could not reach Google Photos. Check your internet connection, then try again.", problem: true);
        }
        catch (Exception e)
        {
            ShowAlbumMessage($"The link could not be checked: {e.Message}", problem: true);
        }
        finally
        {
            AddAlbumButton.IsEnabled = true;
        }
    }

    private void ShowAlbumMessage(string message, bool problem)
    {
        AlbumProblem.Text = message;
        AlbumProblem[!TextBlock.ForegroundProperty] =
            this.GetResourceObservable(problem ? "MdError" : "MdOnSurfaceVariant").ToBinding();
        AlbumProblem.IsVisible = true;
    }

    /// <summary>Reading a large album takes a while, so it goes on in the background and is picked up again here.</summary>
    private void ResumeAlbums()
    {
        if (UsesAlbums)
        {
            _ = WallpaperSources.Albums.ResumeAsync();
        }
    }

    private async void OnSettingsToggled()
    {
        ShowBars();
        if (SettingsToggle.IsChecked == true)
        {
            ShowAlbumStates();
            _albumTimer.Start();
            return;
        }

        // With nothing on screen yet, for example right after the first album was added, start again.
        _albumTimer.Stop();
        await RetryStartAsync();
    }

    partial void ShowProblem(string message)
    {
        MainProblemText.Text = SettingsProblemText.Text = message;
        MainProblemText.IsVisible = SettingsProblemText.IsVisible = message.Length > 0;
        TidyHeading();
    }

    partial void ShowPicture(Wallpaper wallpaper, ScreenSize screen)
    {
        TitleText.IsVisible = true;
        TagScroll.IsVisible = WallpaperSources.Get(wallpaper.SourceId).HasTags;
        // Said once, not after every picture.
        if (wallpaper.SourceId == GooglePhotosSource.SourceId && WallpaperSources.Albums.Problem != _shownProblem)
        {
            _shownProblem = WallpaperSources.Albums.Problem;
            if (_shownProblem is { } problem)
            {
                ShowSnackbar(problem);
            }
        }
        SizeText.Text = $"{wallpaper.Width}\u00a0×\u00a0{wallpaper.Height}, fitted to {screen.Width}\u00a0×\u00a0{screen.Height}";
        EmptyState.IsVisible = false;
        SizeText.IsVisible = !Busy.IsVisible;
        TidyHeading();
        TagScroll.Offset = default;
        ShowBars();
        if (Platform.Animations)
        {
            _ = Enter(Preview, new Setter(ScaleTransform.ScaleXProperty, 1.06), new Setter(ScaleTransform.ScaleYProperty, 1.06));
        }
    }

    partial void ShowFailure(bool noMatch)
    {
        var message = StatusText.Text ?? "";
        if (Preview.Source is not null)
        {
            ShowSnackbar(message);
            return;
        }

        // Without an album there is nothing to try again; the settings are where one is added.
        var noAlbums = UsesAlbums && _settings.Albums.Count == 0;
        noMatch |= noAlbums;
        _noMatch = noMatch;
        EmptyText.Text = message;
        EmptyIcon.Data = (Geometry)this.FindResource(
            noMatch ? "IconNoPicture" : message.StartsWith("Could not reach", StringComparison.Ordinal) ? "IconOffline" : "IconError")!;
        RetryButton.Content = noMatch ? "Open settings" : "Try again";
        EmptyState.IsVisible = true;
    }

    partial void ShowApplied() => ShowSnackbar(StatusText.Text ?? "");

    partial void DecorateTag(Button button, string tag, bool inSettings)
    {
        var icon = new SymbolIcon
        {
            Size = 18,
            Data = (Geometry)this.FindResource(inSettings ? "IconClose" : "IconAdd")!,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };
        var text = new TextBlock
        {
            Text = tag,
            TextWrapping = TextWrapping.NoWrap,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };
        AutomationProperties.SetName(button, $"{(inSettings ? "Remove" : "Add")} {tag}");
        var content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
        content.Children.AddRange(inSettings ? [text, icon] : [icon, text]);
        button.Content = content;
        button.Theme = (ControlTheme)this.FindResource("Chip")!;
    }

    private async void OnRetryClick(object? sender, RoutedEventArgs e)
    {
        if (_noMatch)
        {
            SettingsToggle.IsChecked = true;
            return;
        }

        await RetryStartAsync();
    }

    private void OnCloseSettingsClick(object? sender, RoutedEventArgs e) => SettingsToggle.IsChecked = false;

    private void OnLessClick(object? sender, RoutedEventArgs e) => StepInterval(-1);

    private void OnMoreClick(object? sender, RoutedEventArgs e) => StepInterval(1);

    private void StepInterval(int step) => IntervalBox.Value = Math.Clamp((IntervalBox.Value ?? 1) + step, 1, 365);

    /// <summary>While something loads, the words say what; otherwise the picture's size is shown.</summary>
    private void ShowProgress(bool busy)
    {
        StatusText.IsVisible = busy;
        SizeText.IsVisible = !busy && !string.IsNullOrEmpty(SizeText.Text);
        TidyHeading();
        if (busy)
        {
            EmptyState.IsVisible = false;
            Snackbar.IsVisible = false;
        }
    }

    private void TidyHeading() => Heading.IsVisible = Heading.Children.Any(line => line.IsVisible);

    private void ShowSnackbar(string message)
    {
        SnackbarText.Text = message;
        Snackbar.IsVisible = true;
        _snackbarTimer.Stop();
        _snackbarTimer.Interval = TimeSpan.FromSeconds(message.Length > 60 ? 7 : 4);
        _snackbarTimer.Start();
        if (Platform.Animations)
        {
            _ = Enter(Snackbar, new Setter(TranslateTransform.YProperty, 24d));
        }
    }

    /// <summary>Fades a control in while it springs from the given place to its own.</summary>
    private static Task Enter(Control control, params Setter[] from)
    {
        var start = new KeyFrame { Cue = new Cue(0) };
        var end = new KeyFrame { Cue = new Cue(1) };
        start.Setters.Add(new Setter(OpacityProperty, 0d));
        end.Setters.Add(new Setter(OpacityProperty, 1d));
        foreach (var setter in from)
        {
            start.Setters.Add(setter);
            var rest = setter.Property == TranslateTransform.YProperty ? 0d : 1d;
            end.Setters.Add(new Setter(setter.Property!, rest));
        }

        var animation = new Animation
        {
            Duration = TimeSpan.FromSeconds(0.45),
            Easing = new SpringCurve { Damping = 0.8, Stiffness = 380, Seconds = 0.45 },
            Children = { start, end },
        };
        return animation.RunAsync(control);
    }

    private void Attach()
    {
        _top = TopLevel.GetTopLevel(this);
        if (_top is null)
        {
            return;
        }

        _top.BackRequested += OnSystemBack;
        if (_top.InputPane is { } keyboard)
        {
            keyboard.StateChanged += OnKeyboard;
        }

        if (_top.InsetsManager is { } insets)
        {
            // The picture goes behind the system bars; each page keeps its own controls clear of them.
            insets.DisplayEdgeToEdgePreference = true;
            insets.SafeAreaChanged += OnSafeArea;
        }

        Refresh();
    }

    private void Detach()
    {
        if (_top is null)
        {
            return;
        }

        _top.BackRequested -= OnSystemBack;
        if (_top.InputPane is { } keyboard)
        {
            keyboard.StateChanged -= OnKeyboard;
        }

        if (_top.InsetsManager is { } insets)
        {
            insets.SafeAreaChanged -= OnSafeArea;
        }
    }

    private void OnSafeArea(object? sender, SafeAreaChangedArgs e) => Arrange();

    private Thickness SafeArea => _top?.InsetsManager?.SafeAreaPadding ?? Platform.Insets;

    /// <summary>Keeps everything clear of the system bars and the keyboard.</summary>
    private void Arrange()
    {
        var safe = SafeArea;

        // Short screens get a tighter sheet.
        var compact = Bounds.Height is > 0 and < 720;
        SheetBody.Margin = new Thickness(compact ? 12 : 16);
        SheetBody.Spacing = compact ? 8 : 12;

        // With large text on a narrow screen, the words need the icon's room.
        ShuffleIcon.IsVisible = Bounds.Width == 0 || Bounds.Width / Platform.FontScale >= 330;

        TopScrim.Height = safe.Top + 72;
        BottomScrim.Height = safe.Bottom + 72;
        SettingsToggle.Margin = new Thickness(0, safe.Top + 8, 16, 0);
        Sheet.Margin = new Thickness(12, 0, 12, safe.Bottom + 8);
        if (Bounds.Height > 0)
        {
            SheetScroll.MaxHeight = Math.Max(0, Bounds.Height - safe.Top - safe.Bottom - 72);
        }

        SettingsHeader.Margin = new Thickness(0, safe.Top, 0, 0);

        // With the keyboard up, the page ends where it begins: its height does not include the navigation bar.
        SettingsPage.Margin = new Thickness(0, 0, 0, _keyboard > 0 ? _keyboard + safe.Bottom : 0);
        SettingsBody.Margin = new Thickness(16, 8, 16, (_keyboard > 0 ? 0 : safe.Bottom) + 24);
        PlaceOverlays();
    }

    /// <summary>The loading shape, the empty state and the snackbar stay above the sheet.</summary>
    private void PlaceOverlays()
    {
        var safe = SafeArea;
        var sheet = Sheet.Bounds.Height + safe.Bottom + 8;
        Stage.Margin = new Thickness(24, safe.Top + 56, 24, sheet);
        Snackbar.Margin = new Thickness(12, 0, 12, sheet + 8);
    }

    /// <summary>White bar icons over a picture, otherwise the ones that suit the theme.</summary>
    private void ShowBars()
    {
        var picture = Preview.Source is not null && SettingsToggle.IsChecked != true;
        TopScrim.IsVisible = BottomScrim.IsVisible = picture;
        var darkIcons = !picture && ActualThemeVariant != ThemeVariant.Dark;

        // Later, because Avalonia sets the bars itself when the theme changes.
        Dispatcher.UIThread.Post(() => Platform.SetBarIcons(darkIcons, darkIcons), DispatcherPriority.Background);
    }

    /// <summary>The system's Back closes the settings; on the main page it leaves the app as usual.</summary>
    private void OnSystemBack(object? sender, RoutedEventArgs e)
    {
        if (SettingsToggle.IsChecked == true)
        {
            SettingsToggle.IsChecked = false;
            e.Handled = true;
        }
    }

    /// <summary>Makes room for the keyboard, so that the field being typed in stays in sight.</summary>
    private void OnKeyboard(object? sender, InputPaneStateEventArgs e)
    {
        _keyboard = e.NewState == InputPaneState.Open ? e.EndRect.Height : 0;
        Arrange();
        Dispatcher.UIThread.Post(
            () => (_top?.FocusManager?.GetFocusedElement() as Control)?.BringIntoView(), DispatcherPriority.Background);
    }
}
