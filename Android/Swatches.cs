using Avalonia.Data.Converters;
using Avalonia.Media;
using Chitra.Sources;

namespace Chitra.Phone;

/// <summary>Turns a colour's name, as the list of colours holds it, into the swatch that shows it.</summary>
public static class Swatches
{
    private static readonly Dictionary<string, Color> Colors = WallpaperSources.All
        .SelectMany(source => source.Colors)
        .DistinctBy(color => color.Name)
        .ToDictionary(color => color.Name, color => Color.Parse("#" + color.Key));

    /// <summary>"Any colour" has no one colour, so it shows all of them around.</summary>
    private static readonly IBrush Any = new ConicGradientBrush
    {
        GradientStops =
        [
            new GradientStop(Color.Parse("#E5484D"), 0), new GradientStop(Color.Parse("#F5D90A"), 0.25),
            new GradientStop(Color.Parse("#30A46C"), 0.5), new GradientStop(Color.Parse("#0091FF"), 0.75),
            new GradientStop(Color.Parse("#E5484D"), 1),
        ],
    };

    public static FuncValueConverter<object?, IBrush> Fill { get; } = new(name =>
        Colors.TryGetValue(name as string ?? "", out var color) ? new SolidColorBrush(color) : Any);

    /// <summary>Black or white, whichever can be read on the swatch.</summary>
    public static FuncValueConverter<object?, IBrush> Ink { get; } = new(name =>
    {
        var light = !Colors.TryGetValue(name as string ?? "", out var color)
            || (0.299 * color.R) + (0.587 * color.G) + (0.114 * color.B) > 140;
        return light ? Brushes.Black : Brushes.White;
    });
}
