using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace Chitra.Phone;

/// <summary>
/// Material 3 colour roles and type sizes as application resources. Which tone each role takes, and the fallback colours,
/// are those of Google's material-components-android (color/res/values/tokens.xml and values-v31/tokens.xml).
/// </summary>
public static class Material
{
    private enum Palette
    {
        Primary,
        Secondary,
        Tertiary,
        Neutral,
        NeutralVariant,
        Error,
    }

    /// <summary>The names Android gives the palettes of the colours it takes from the wallpaper.</summary>
    private static readonly Dictionary<Palette, string> SystemNames = new()
    {
        [Palette.Primary] = "accent1",
        [Palette.Secondary] = "accent2",
        [Palette.Tertiary] = "accent3",
        [Palette.Neutral] = "neutral1",
        [Palette.NeutralVariant] = "neutral2",
    };

    private static readonly int[] Tones = [0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95, 99, 100];

    /// <summary>Used where the phone offers no colours of its own (Android 11), and always for errors.</summary>
    private static readonly Dictionary<Palette, uint[]> Baseline = new()
    {
        [Palette.Primary] = [0x000000, 0x21005D, 0x381E72, 0x4F378B, 0x6750A4, 0x7F67BE, 0x9A82DB, 0xB69DF8, 0xD0BCFF, 0xEADDFF, 0xF6EDFF, 0xFFFBFE, 0xFFFFFF],
        [Palette.Secondary] = [0x000000, 0x1D192B, 0x332D41, 0x4A4458, 0x625B71, 0x7A7289, 0x958DA5, 0xB0A7C0, 0xCCC2DC, 0xE8DEF8, 0xF6EDFF, 0xFFFBFE, 0xFFFFFF],
        [Palette.Tertiary] = [0x000000, 0x31111D, 0x492532, 0x633B48, 0x7D5260, 0x986977, 0xB58392, 0xD29DAC, 0xEFB8C8, 0xFFD8E4, 0xFFECF1, 0xFFFBFA, 0xFFFFFF],
        [Palette.Neutral] = [0x000000, 0x1D1B20, 0x322F35, 0x48464C, 0x605D64, 0x79767D, 0x938F96, 0xAEA9B1, 0xCAC5CD, 0xE6E0E9, 0xF5EFF7, 0xFFFBFF, 0xFFFFFF],
        [Palette.NeutralVariant] = [0x000000, 0x1D1A22, 0x322F37, 0x49454F, 0x605D66, 0x79747E, 0x938F99, 0xAEA9B4, 0xCAC4D0, 0xE7E0EC, 0xF5EEFA, 0xFFFBFE, 0xFFFFFF],
        [Palette.Error] = [0x000000, 0x410E0B, 0x601410, 0x8C1D18, 0xB3261E, 0xDC362E, 0xE46962, 0xEC928E, 0xF2B8B5, 0xF9DEDC, 0xFCEEEE, 0xFFFBF9, 0xFFFFFF],
    };

    /// <summary>Each role: its palette and its tone in light and in dark.</summary>
    private static readonly (string Role, Palette Palette, int Light, int Dark)[] Roles =
    [
        ("Primary", Palette.Primary, 40, 80),
        ("OnPrimary", Palette.Primary, 100, 20),
        ("PrimaryContainer", Palette.Primary, 90, 30),
        ("OnPrimaryContainer", Palette.Primary, 10, 90),
        ("Secondary", Palette.Secondary, 40, 80),
        ("OnSecondary", Palette.Secondary, 100, 20),
        ("SecondaryContainer", Palette.Secondary, 90, 30),
        ("OnSecondaryContainer", Palette.Secondary, 10, 90),
        ("Tertiary", Palette.Tertiary, 40, 80),
        ("OnTertiary", Palette.Tertiary, 100, 20),
        ("Surface", Palette.NeutralVariant, 98, 6),
        ("SurfaceBright", Palette.NeutralVariant, 98, 24),
        ("SurfaceContainerLow", Palette.NeutralVariant, 96, 10),
        ("SurfaceContainer", Palette.NeutralVariant, 94, 12),
        ("SurfaceContainerHigh", Palette.NeutralVariant, 92, 17),
        ("SurfaceContainerHighest", Palette.NeutralVariant, 90, 22),
        ("OnSurface", Palette.Neutral, 10, 90),
        ("OnSurfaceVariant", Palette.NeutralVariant, 30, 80),
        ("Outline", Palette.NeutralVariant, 50, 60),
        ("OutlineVariant", Palette.NeutralVariant, 80, 30),
        ("InverseSurface", Palette.Neutral, 20, 90),
        ("InverseOnSurface", Palette.Neutral, 95, 20),
        ("Error", Palette.Error, 40, 80),
    ];

    /// <summary>Material's type scale: the role's name and its size.</summary>
    private static readonly (string Name, double Size)[] Type =
    [
        ("HeadlineLarge", 32), ("HeadlineSmall", 24), ("TitleMedium", 16), ("BodyLarge", 16), ("BodyMedium", 14),
        ("LabelLarge", 14), ("LabelMedium", 12),
    ];

    /// <summary>Sets every role as a resource, such as MdPrimary, and every text size, such as MdBodyLarge.</summary>
    public static void Apply(Application application, ThemeVariant theme)
    {
        var dark = theme == ThemeVariant.Dark;
        foreach (var (role, palette, light, darkTone) in Roles)
        {
            application.Resources["Md" + role] = new SolidColorBrush(Tone(palette, dark ? darkTone : light));
        }

        // A disabled control: Material shows its container at 12% and its content at 38% of the text colour.
        var text = ((SolidColorBrush)application.Resources["MdOnSurface"]!).Color;
        application.Resources["MdDisabledContainer"] = new SolidColorBrush(text, 0.12);
        application.Resources["MdDisabledContent"] = new SolidColorBrush(text, 0.38);

        foreach (var (name, size) in Type)
        {
            application.Resources["Md" + name] = size * Platform.FontScale;
        }
    }

    private static Color Tone(Palette palette, int tone)
    {
        var index = Array.IndexOf(Tones, tone);
        if (index >= 0)
        {
            return Step(palette, index);
        }

        // Android has no step for the in-between surfaces. Material takes tone 40 and sets the wanted lightness.
        return WithLightness(Step(palette, Array.IndexOf(Tones, 40)), tone);
    }

    private static Color Step(Palette palette, int index)
    {
        // Android counts the other way round: 0 is white and 1000 is black.
        var system = SystemNames.TryGetValue(palette, out var name)
            ? Platform.SystemColor($"system_{name}_{(100 - Tones[index]) * 10}")
            : null;
        return Color.FromUInt32(0xFF000000 | (system ?? Baseline[palette][index]));
    }

    /// <summary>The same colour at another CIELAB lightness, 0 to 100.</summary>
    private static Color WithLightness(Color color, double lightness)
    {
        static double Linear(byte value)
        {
            var v = value / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        static byte Encode(double v) =>
            (byte)Math.Round(255 * Math.Clamp(v <= 0.0031308 ? v * 12.92 : (1.055 * Math.Pow(v, 1 / 2.4)) - 0.055, 0, 1));

        static double F(double t) => t > 216.0 / 24389 ? Math.Cbrt(t) : ((24389.0 / 27 * t) + 16) / 116;

        static double Back(double f) => f * f * f > 216.0 / 24389 ? f * f * f : ((116 * f) - 16) / (24389.0 / 27);

        var (r, g, b) = (Linear(color.R), Linear(color.G), Linear(color.B));
        var x = F(((0.4124 * r) + (0.3576 * g) + (0.1805 * b)) / 0.95047);
        var y = F((0.2126 * r) + (0.7152 * g) + (0.0722 * b));
        var z = F(((0.0193 * r) + (0.1192 * g) + (0.9505 * b)) / 1.08883);
        var (greenRed, blueYellow) = (x - y, y - z);
        var newY = (lightness + 16) / 116;
        var (cx, cy, cz) = (Back(newY + greenRed) * 0.95047, Back(newY), Back(newY - blueYellow) * 1.08883);
        return Color.FromRgb(
            Encode((3.2406 * cx) - (1.5372 * cy) - (0.4986 * cz)),
            Encode((-0.9689 * cx) + (1.8758 * cy) + (0.0415 * cz)),
            Encode((0.0557 * cx) - (0.2040 * cy) + (1.0570 * cz)));
    }
}
