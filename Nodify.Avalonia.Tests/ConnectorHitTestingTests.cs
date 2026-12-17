using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Nodify.Avalonia.Connections;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class ConnectorHitTestingTests
{
    [AvaloniaFact]
    public void HitTest_UsesConnectorLocalCoordinatesBelowTranslatedAndScaledAncestors()
    {
        var connector = new Connector
        {
            Width = 20,
            Height = 20
        };
        Canvas.SetLeft(connector, 30);
        Canvas.SetTop(connector, 40);

        var scaledCanvas = new Canvas
        {
            Width = 200,
            Height = 200,
            RenderTransform = new ScaleTransform(2, 2),
            Children = { connector }
        };

        var translatedCanvas = new Canvas
        {
            Width = 400,
            Height = 300,
            RenderTransform = new TranslateTransform(100, 50),
            Children = { scaledCanvas }
        };

        var window = new Window
        {
            Width = 500,
            Height = 400,
            Content = translatedCanvas
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Point? globalCenter = connector.TranslatePoint(new Point(10, 10), window);
            Assert.True(globalCenter.HasValue, "Could not translate the connector center to the test window.");

            Assert.True(connector.HitTest(new Point(10, 10)));
            Assert.False(connector.HitTest(new Point(110, 110)));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(1.59)]
    [InlineData(2.0)]
    public void ConnectionHitTest_UsesLocalCoordinatesUnderZoomAndPan(double zoom)
    {
        var connection = new LineConnection
        {
            Source = new Point(20, 40),
            Target = new Point(220, 40),
            Stroke = Brushes.DodgerBlue,
            StrokeThickness = 2,
            OutlineBrush = Brushes.Transparent,
            OutlineThickness = 2
        };

        var canvas = new Canvas
        {
            Width = 400,
            Height = 300,
            RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative),
            RenderTransform = new MatrixTransform(Matrix.CreateTranslation(-10, -5) * Matrix.CreateScale(zoom, zoom)),
            Children = { connection }
        };

        var window = new Window
        {
            Width = 800,
            Height = 600,
            Content = canvas
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            // ICustomHitTest.HitTest receives local coordinates; zoomed/panned empty space must not hit the line.
            Assert.True(connection.HitTest(new Point(120, 40)));
            Assert.False(connection.HitTest(new Point(120, 120)));
            Assert.False(connection.HitTest(new Point(120 * zoom, 40 * zoom)));
        }
        finally
        {
            window.Close();
        }
    }
}
