using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Chitra.Phone;

/// <summary>
/// Material's loading indicator: one shape that turns and springs into the next. The seven shapes, their order and the
/// timing are those of material-components-android (LoadingIndicator and MaterialShapes). There each corner is rounded
/// exactly the same way; here each shape is then read as a radius per angle, so that one can simply blend into the next.
/// </summary>
public sealed class LoadingIndicator : Control
{
    private const double ShapeMilliseconds = 650;
    private const int Angles = 180;

    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<LoadingIndicator, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<IBrush?> ContainerProperty =
        AvaloniaProperty.Register<LoadingIndicator, IBrush?>(nameof(Container));

    private static readonly double[][] Shapes =
    [
        Radii(Repeat([(0.193, 0.277, 0.053), (0.176, 0.055, 0.053)], 10, false)),
        Radii(Star(9, 0.8, 0.5, -90)),
        Radii(Repeat([(0.5, -0.009, 0.172)], 5, false)),
        Radii(Repeat([(0.961, 0.039, 0.426), (1.001, 0.428, 0), (1.0, 0.609, 1)], 2, true)),
        Radii(Star(8, 0.8, 0.15, 0)),
        Radii(Repeat([(1.237, 1.236, 0.258), (0.5, 0.918, 0.233)], 4, false)),
        Radii(Oval(0.64, -45)),
    ];

    private readonly Stopwatch _clock = new();
    private bool _framePending;

    static LoadingIndicator() => AffectsRender<LoadingIndicator>(FillProperty, ContainerProperty);

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public IBrush? Container
    {
        get => GetValue(ContainerProperty);
        set => SetValue(ContainerProperty, value);
    }

    /// <summary>False shows one still shape.</summary>
    public bool Moving { get; set; } = true;

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        context.DrawEllipse(Container, null, centre, size / 2, size / 2);

        var time = Moving ? _clock.Elapsed.TotalMilliseconds : 0;
        var number = Math.Floor(time / ShapeMilliseconds);
        var within = time - (number * ShapeMilliseconds);
        var spring = SpringCurve.At(within / 1000, 0.6, 200);
        var morph = number + spring;
        var turn = (140 * number) + (50 * within / ShapeMilliseconds) + (90 * spring);
        var index = (int)Math.Floor(morph);
        var part = morph - index;
        var from = Shapes[index % Shapes.Length];
        var to = Shapes[(index + 1) % Shapes.Length];

        // The shape takes 38 of the container's 48.
        var radius = size * 38 / 96;
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            for (var i = 0; i <= Angles; i++)
            {
                var angle = ((i * 360.0 / Angles) + turn) * Math.PI / 180;
                var length = radius * (from[i % Angles] + ((to[i % Angles] - from[i % Angles]) * part));
                var point = centre + new Point(Math.Cos(angle) * length, Math.Sin(angle) * length);
                if (i == 0)
                {
                    path.BeginFigure(point, true);
                }
                else
                {
                    path.LineTo(point);
                }
            }

            path.EndFigure(true);
        }

        context.DrawGeometry(Fill, null, geometry);
        RequestFrame();
    }

    protected override Size MeasureOverride(Size availableSize) => new(48, 48);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty)
        {
            _clock.Restart();
            InvalidateVisual();
        }
    }

    /// <summary>Draws again at the next frame, but only while it can be seen.</summary>
    private void RequestFrame()
    {
        if (_framePending || !Moving || !IsEffectivelyVisible || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _framePending = true;
        top.RequestAnimationFrame(_ =>
        {
            _framePending = false;
            InvalidateVisual();
        });
    }

    /// <summary>Repeats the corners around the centre (0.5, 0.5); mirrored, every second copy runs backwards.</summary>
    private static List<(double X, double Y, double Rounding)> Repeat(
        (double X, double Y, double Rounding)[] corners, int times, bool mirrored)
    {
        var polar = corners
            .Select(c => (Angle: Math.Atan2(c.Y - 0.5, c.X - 0.5), Length: double.Hypot(c.X - 0.5, c.Y - 0.5), c.Rounding))
            .ToArray();
        var count = mirrored ? times * 2 : times;
        var span = 2 * Math.PI / count;
        List<(double, double, double)> result = [];
        for (var i = 0; i < count; i++)
        {
            for (var j = 0; j < polar.Length; j++)
            {
                var reverse = mirrored && i % 2 != 0;
                var index = reverse ? polar.Length - 1 - j : j;
                if (reverse && index == 0)
                {
                    continue;
                }

                var corner = polar[index];
                var angle = (span * i) + (reverse ? span - corner.Angle + (2 * polar[0].Angle) : corner.Angle);
                result.Add((0.5 + (Math.Cos(angle) * corner.Length), 0.5 + (Math.Sin(angle) * corner.Length), corner.Rounding));
            }
        }

        return result;
    }

    private static List<(double X, double Y, double Rounding)> Star(int points, double inner, double rounding, double degrees) =>
        Enumerable.Range(0, points * 2).Select(i =>
        {
            var angle = (i * Math.PI / points) + (degrees * Math.PI / 180);
            var length = i % 2 == 0 ? 1 : inner;
            return (0.5 + (Math.Cos(angle) * length), 0.5 + (Math.Sin(angle) * length), rounding);
        }).ToList();

    private static List<(double X, double Y, double Rounding)> Oval(double height, double degrees) =>
        Enumerable.Range(0, Angles).Select(i =>
        {
            var angle = i * 2 * Math.PI / Angles;
            var (x, y) = (Math.Cos(angle), Math.Sin(angle) * height);
            var turn = degrees * Math.PI / 180;
            return (0.5 + (x * Math.Cos(turn)) - (y * Math.Sin(turn)), 0.5 + (x * Math.Sin(turn)) + (y * Math.Cos(turn)), 0.0);
        }).ToList();

    /// <summary>Rounds the corners, then measures the distance from the centre at each angle; the largest is 1.</summary>
    private static double[] Radii(List<(double X, double Y, double Rounding)> corners)
    {
        var count = corners.Count;
        var vertices = corners.Select(c => new Point(c.X, c.Y)).ToArray();
        var cut = new double[count];
        var half = new double[count];
        for (var i = 0; i < count; i++)
        {
            var (to, next) = Edges(vertices, i);
            half[i] = Math.Acos(Math.Clamp((to.X * next.X) + (to.Y * next.Y), -1, 1)) / 2;
            cut[i] = corners[i].Rounding / Math.Tan(half[i]);
        }

        // Two roundings on one side of the shape share that side.
        var room = Enumerable.Range(0, count).Select(i =>
        {
            var next = (i + 1) % count;
            var side = (Point)(vertices[next] - vertices[i]);
            var wanted = cut[i] + cut[next];
            return wanted > 0 ? Math.Min(1, double.Hypot(side.X, side.Y) / wanted) : 1;
        }).ToArray();

        List<Point> outline = [];
        for (var i = 0; i < count; i++)
        {
            var distance = cut[i] * Math.Min(room[i], room[(i + count - 1) % count]);
            if (distance <= 1e-9)
            {
                outline.Add(vertices[i]);
                continue;
            }

            var (to, next) = Edges(vertices, i);
            var radius = distance * Math.Tan(half[i]);
            var middle = new Point(to.X + next.X, to.Y + next.Y);
            var length = double.Hypot(middle.X, middle.Y);
            var centre = vertices[i] + (middle * (radius / Math.Sin(half[i]) / length));
            var start = vertices[i] + (to * distance) - centre;
            var end = vertices[i] + (next * distance) - centre;
            var first = Math.Atan2(start.Y, start.X);
            var sweep = Math.IEEERemainder(Math.Atan2(end.Y, end.X) - first, 2 * Math.PI);
            for (var step = 0; step <= 8; step++)
            {
                var angle = first + (sweep * step / 8);
                outline.Add(new Point(centre.X + (Math.Cos(angle) * radius), centre.Y + (Math.Sin(angle) * radius)));
            }
        }

        var middlePoint = new Point((outline.Min(p => p.X) + outline.Max(p => p.X)) / 2, (outline.Min(p => p.Y) + outline.Max(p => p.Y)) / 2);
        var radii = new double[Angles];
        for (var a = 0; a < Angles; a++)
        {
            var angle = a * 2 * Math.PI / Angles;
            var (dx, dy) = (Math.Cos(angle), Math.Sin(angle));
            for (var i = 0; i < outline.Count; i++)
            {
                var p = outline[i] - middlePoint;
                var q = outline[(i + 1) % outline.Count] - middlePoint;
                var (ex, ey) = (q.X - p.X, q.Y - p.Y);
                var cross = (dx * ey) - (dy * ex);
                if (Math.Abs(cross) < 1e-12)
                {
                    continue;
                }

                var along = ((p.X * ey) - (p.Y * ex)) / cross;
                var on = ((p.X * dy) - (p.Y * dx)) / cross;
                if (along > radii[a] && on is >= -1e-9 and <= 1 + 1e-9)
                {
                    radii[a] = along;
                }
            }
        }

        var largest = radii.Max();
        return radii.Select(r => r / largest).ToArray();
    }

    /// <summary>Unit vectors from a corner towards the one before and the one after.</summary>
    private static (Point Previous, Point Next) Edges(Point[] vertices, int i)
    {
        static Point Unit(Point p) => p / double.Hypot(p.X, p.Y);

        var before = vertices[(i + vertices.Length - 1) % vertices.Length];
        var after = vertices[(i + 1) % vertices.Length];
        return (Unit(before - vertices[i]), Unit(after - vertices[i]));
    }
}
