using SkiaSharp;

namespace Chitra;

/// <summary>Crops an image around its centre and shrinks it to exactly the screen's size.</summary>
public static class ImageFitter
{
    public static byte[] Fit(byte[] image, Sources.ScreenSize screen)
    {
        using var data = SKData.CreateCopy(image);
        using var codec = SKCodec.Create(data) ?? throw new InvalidOperationException("The image could not be read.");
        using var colors = SKColorSpace.CreateSrgb();
        var format = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul, colors);
        var current = SKBitmap.Decode(codec, format) ?? throw new InvalidOperationException("The image could not be read.");
        try
        {
            if (current.Width < screen.Width || current.Height < screen.Height)
            {
                throw new InvalidOperationException("The image is smaller than the screen, so it was not used.");
            }

            // Halving first keeps very large images smooth; a single big step would skip pixels.
            while (current.Width >= screen.Width * 2 && current.Height >= screen.Height * 2)
            {
                var half = new SKSizeI(current.Width / 2, current.Height / 2);
                var smaller = Draw(current, new SKRect(0, 0, current.Width, current.Height), half, new SKSamplingOptions(SKFilterMode.Linear));
                current.Dispose();
                current = smaller;
            }

            var scale = Math.Min((float)current.Width / screen.Width, (float)current.Height / screen.Height);
            var width = screen.Width * scale;
            var height = screen.Height * scale;
            var crop = SKRect.Create((current.Width - width) / 2, (current.Height - height) / 2, width, height);
            using var fitted = Draw(
                current, crop, new SKSizeI(screen.Width, screen.Height), new SKSamplingOptions(SKCubicResampler.CatmullRom));
            using var png = fitted.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }
        finally
        {
            current.Dispose();
        }
    }

    private static SKBitmap Draw(SKBitmap source, SKRect from, SKSizeI size, SKSamplingOptions sampling)
    {
        var result = new SKBitmap(source.Info.WithSize(size.Width, size.Height));
        using var canvas = new SKCanvas(result);
        using var image = SKImage.FromBitmap(source);
        canvas.Clear(SKColors.Black);
        canvas.DrawImage(image, from, new SKRect(0, 0, size.Width, size.Height), sampling);
        return result;
    }
}
