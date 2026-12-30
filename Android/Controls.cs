using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Chitra.Phone;

/// <summary>A Material Symbol, drawn in its own 960 box so that thin and wide ones keep their size.</summary>
public sealed class SymbolIcon : Control
{
    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<SymbolIcon, Geometry?>(nameof(Data));

    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<SymbolIcon>();

    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<SymbolIcon, double>(nameof(Size), 24);

    static SymbolIcon()
    {
        AffectsRender<SymbolIcon>(DataProperty, ForegroundProperty);
        AffectsMeasure<SymbolIcon>(SizeProperty);
    }

    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Data is { } data)
        {
            var scale = Math.Min(Bounds.Width, Bounds.Height) / 960;
            using var _ = context.PushTransform(Matrix.CreateTranslation(0, 960) * Matrix.CreateScale(scale, scale));
            context.DrawGeometry(Foreground, null, data);
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);
}

/// <summary>A spring from 0 to 1, as Material's motion tokens describe one: damping ratio and stiffness.</summary>
public sealed class SpringCurve : Easing
{
    public double Damping { get; set; } = 1;

    public double Stiffness { get; set; } = 1600;

    /// <summary>The length of the animation that uses this curve.</summary>
    public double Seconds { get; set; } = 0.25;

    /// <summary>Where a spring released at 0 towards 1 is after some seconds.</summary>
    public static double At(double seconds, double damping, double stiffness)
    {
        var frequency = Math.Sqrt(stiffness);
        if (damping >= 1)
        {
            return 1 - (Math.Exp(-frequency * seconds) * (1 + (frequency * seconds)));
        }

        var damped = frequency * Math.Sqrt(1 - (damping * damping));
        return 1 - (Math.Exp(-damping * frequency * seconds)
            * (Math.Cos(damped * seconds) + (damping * frequency / damped * Math.Sin(damped * seconds))));
    }

    public override double Ease(double progress) => progress >= 1 ? 1 : At(progress * Seconds, Damping, Stiffness);
}
