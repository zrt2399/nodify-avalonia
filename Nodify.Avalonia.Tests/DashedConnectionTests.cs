using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Nodify.Avalonia.Connections;
using SkiaSharp;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class DashedConnectionTests
{
    [AvaloniaFact]
    public void DashedArrow_PreservesCustomGeometryForRenderingAndHitTesting()
    {
        var connection = new DecoratedConnection
        {
            Source = new Point(16, 32),
            Target = new Point(176, 32),
            SourceOffsetMode = ConnectionOffsetMode.None,
            TargetOffsetMode = ConnectionOffsetMode.None,
            ArrowEnds = ArrowHeadEnds.Both,
            ArrowSize = new Size(16, 16),
            Spacing = 4,
            Stroke = Brushes.OrangeRed,
            Fill = Brushes.OrangeRed,
            StrokeThickness = 2
        };

        using var solid = Render(connection);
        Assert.Equal(255, solid.GetPixel(40, 12).Alpha);
        connection.StrokeDashArray = new() { 4, 3 };
        using var dashed = Render(connection);

        Assert.True(connection.GeometryForHitTesting!.StrokeContains(new Pen(Brushes.Black, 2), new Point(40, 12)));
        var samples = Enumerable.Range(30, 134).Select(x => dashed.GetPixel(x, 12).Alpha).ToArray();
        Assert.Contains((byte)255, samples);
        Assert.Contains((byte)0, samples);
        for (int x = 160; x < 180; x++)
        for (int y = 22; y < 30; y++)
            Assert.Equal(solid.GetPixel(x, y), dashed.GetPixel(x, y));
    }

    private sealed class DecoratedConnection : Connection
    {
        protected override Geometry? CreateDefiningGeometry()
        {
            var group = new GeometryGroup();
            group.Children.Add(base.CreateDefiningGeometry()!);
            group.Children.Add(new LineGeometry(new Point(30, 12), new Point(165, 12)));
            return group;
        }
    }

    [AvaloniaTheory]
    [InlineData(Stretch.None)]
    [InlineData(Stretch.Fill)]
    public void DashesOnlyAffectTheLine(Stretch stretch)
    {
        var connection = new Connection
        {
            Stretch = stretch,
            Source = new Point(16, 32),
            Target = new Point(176, 32),
            SourceOffsetMode = ConnectionOffsetMode.None,
            TargetOffsetMode = ConnectionOffsetMode.None,
            ArrowEnds = ArrowHeadEnds.Both,
            DirectionalArrowsCount = 1,
            ArrowSize = new Size(16, 16),
            Spacing = 4,
            Stroke = Brushes.OrangeRed,
            Fill = Brushes.OrangeRed,
            StrokeThickness = 2
        };

        connection.StrokeDashArray = new() { 4, 3 };
        using var dashed = Render(connection);
        connection.StrokeDashArray = null;
        using var solid = Render(connection);

        // The shaft must still have both gaps and ink.
        var samples = Enumerable.Range(44, 28).Select(x => dashed.GetPixel(x, 32).Alpha).ToArray();
        Assert.Contains((byte)0, samples);
        Assert.Contains((byte)255, samples);

        // Compare the arrow edges away from the shaft, including the middle flow arrow.
        for (int x = 0; x < dashed.Width; x++)
        for (int y = 0; y < dashed.Height; y++)
        {
            if (y is >= 30 and <= 33) continue;
            Assert.Equal(solid.GetPixel(x, y), dashed.GetPixel(x, y));
        }
    }

    [AvaloniaFact]
    public void CurvedArrowFollowsTheTargetAndDashChanges()
    {
        var connection = new Connection
        {
            Source = new Point(16, 12),
            Target = new Point(176, 48),
            SourceOffsetMode = ConnectionOffsetMode.None,
            TargetOffsetMode = ConnectionOffsetMode.None,
            ArrowEnds = ArrowHeadEnds.End,
            ArrowSize = new Size(8, 8),
            Spacing = 4,
            Stroke = Brushes.OrangeRed,
            Fill = Brushes.OrangeRed,
            StrokeThickness = 2,
            StrokeDashArray = new() { 4, 3 }
        };

        using var initial = Render(connection);
        Assert.Equal(255, initial.GetPixel(168, 50).Alpha);
        Assert.True(connection.GeometryForHitTesting!.FillContains(new Point(169, 50)));

        connection.Target = new Point(176, 28);
        connection.StrokeDashOffset = 3;
        using var moved = Render(connection);
        Assert.Equal(0, moved.GetPixel(168, 50).Alpha);
        Assert.Equal(255, moved.GetPixel(168, 30).Alpha);

        connection.ArrowEnds = ArrowHeadEnds.None;
        using var hidden = Render(connection);
        Assert.Equal(0, hidden.GetPixel(168, 30).Alpha);

        connection.ArrowEnds = ArrowHeadEnds.End;
        connection.StrokeDashArray = null;
        using var solid = Render(connection);
        Assert.Equal(solid.GetPixel(168, 30), moved.GetPixel(168, 30));
    }

    private static SKBitmap Render(BaseConnection connection)
    {
        var size = new Size(192, 64);
        connection.Measure(size);
        connection.Arrange(new Rect(size));
        using var frame = new RenderTargetBitmap(new PixelSize(192, 64));
        frame.Render(connection);
        using var stream = new MemoryStream();
        frame.Save(stream);
        return SKBitmap.Decode(stream.ToArray());
    }
}
