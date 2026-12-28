namespace Chitra.Sources;

public readonly record struct ScreenSize(int Width, int Height)
{
    public double Aspect => (double)Width / Height;
}

public enum Fit
{
    Rejected,
    NeedsWideCrop,
    Good,
}

/// <summary>
/// Decides from an image's original size whether it is good enough for the screen. An image at least as large as
/// the screen fills every pixel without being enlarged, which is the best quality the screen can show.
/// </summary>
public sealed record QualityRule(ScreenSize Screen)
{
    public const double GoodCropLoss = 0.15;
    private const double MaximumCropLoss = 0.30;

    /// <summary>The share of the image that is cut off to give it the screen's shape.</summary>
    public static double CropLoss(double imageAspect, double screenAspect) =>
        1 - Math.Min(imageAspect, screenAspect) / Math.Max(imageAspect, screenAspect);

    public Fit Check(int width, int height)
    {
        if (width < Screen.Width || height < Screen.Height)
        {
            return Fit.Rejected;
        }

        return CropLoss((double)width / height, Screen.Aspect) switch
        {
            <= GoodCropLoss => Fit.Good,
            <= MaximumCropLoss => Fit.NeedsWideCrop,
            _ => Fit.Rejected,
        };
    }
}
