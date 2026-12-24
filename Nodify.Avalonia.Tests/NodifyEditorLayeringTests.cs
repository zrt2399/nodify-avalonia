using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Nodify.Avalonia.Connections;
using Xunit;
using ConnectionsMultiSelector = Nodify.Avalonia.Connections.ConnectionsMultiSelector;

namespace Nodify.Avalonia.Tests;

public sealed class NodifyEditorLayeringTests
{
    [AvaloniaFact]
    public void ConnectionsHost_IsBelowItemsByDefault_AndMovesOnTopWhenRequested()
    {
        var editor = new NodifyEditor
        {
            Width = 500,
            Height = 500
        };

        var window = new Window
        {
            Width = 500,
            Height = 500,
            Content = editor
        };

        try
        {
            window.Show();
            editor.ApplyTemplate();

            var host = editor.GetVisualDescendants()
                .OfType<ConnectionsMultiSelector>()
                .Single();

            Assert.False(editor.DisplayConnectionsOnTop);
            Assert.Equal(-1, host.ZIndex);

            editor.DisplayConnectionsOnTop = true;

            Assert.Equal(0, host.ZIndex);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ConnectionLabelsOverlay_IsDisabledByDefault_AndTracksLayeringWhenEnabled()
    {
        var connections = new List<string> { "First", "Second" };
        var editor = new NodifyEditor
        {
            Width = 500,
            Height = 500,
            Connections = connections,
            ConnectionTemplate = new FuncDataTemplate<string>((label, _) => new Connection
            {
                Source = new Point(20, 40),
                Target = new Point(220, 40),
                Text = label,
                Stroke = Brushes.Blue,
                Foreground = Brushes.White,
                TextBackground = Brushes.Blue
            })
        };

        var window = new Window
        {
            Width = 500,
            Height = 500,
            Content = editor
        };

        try
        {
            window.Show();
            editor.ApplyTemplate();

            var host = editor.GetVisualDescendants()
                .OfType<ConnectionsMultiSelector>()
                .Single();
            var overlay = editor.GetVisualDescendants()
                .OfType<ConnectionLabelsOverlay>()
                .Single();

            // Defaults preserve legacy per-connection inline label rendering.
            Assert.False(editor.DisplayConnectionLabelsOnTop);
            Assert.False(overlay.IsVisible);
            Assert.False(overlay.IsHitTestVisible);
            Assert.Equal(-1, overlay.ZIndex);

            var parentCanvas = Assert.IsType<Canvas>(host.Parent);
            Assert.Same(parentCanvas, overlay.Parent);
            Assert.True(parentCanvas.Children.IndexOf(overlay) > parentCanvas.Children.IndexOf(host));

            // Enabling DisplayConnectionLabelsOnTop activates the overlay above connections and below items.
            editor.DisplayConnectionLabelsOnTop = true;
            Assert.True(overlay.IsVisible);
            Assert.Equal(-1, overlay.ZIndex);

            // Force a real render pass so BaseConnection.Render and ConnectionLabelsOverlay.Render execute
            // without throwing "Visual was invalidated during the render pass".
            window.UpdateLayout();
            global::Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            global::Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            // When DisplayConnectionsOnTop is also enabled, overlay stays above connections.
            editor.DisplayConnectionsOnTop = true;
            Assert.Equal(0, host.ZIndex);
            Assert.Equal(0, overlay.ZIndex);

            // Disabling reverts cleanly back to default behavior.
            editor.DisplayConnectionLabelsOnTop = false;
            Assert.False(overlay.IsVisible);
            global::Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class RecordingConnection(List<string> measureOrder) : Connection
    {
        protected override Point GetTextPosition(FormattedText text, Point source, Point target)
        {
            if (Text != null)
            {
                measureOrder.Add(Text);
            }

            return base.GetTextPosition(text, source, target);
        }
    }

    [AvaloniaFact]
    public void ConnectionLabelsOverlay_MeasuresLabelsInOriginalOrderRegardlessOfZIndex()
    {
        var measureOrder = new List<string>();
        var first = new RecordingConnection(measureOrder)
        {
            Source = new Point(20, 40),
            Target = new Point(220, 40),
            Text = "FirstHighZ",
            ZIndex = 10,
            Stroke = Brushes.Blue,
            Foreground = Brushes.White,
            TextBackground = Brushes.Blue
        };
        var second = new RecordingConnection(measureOrder)
        {
            Source = new Point(20, 40),
            Target = new Point(220, 40),
            Text = "SecondLowZ",
            ZIndex = 0,
            Stroke = Brushes.Blue,
            Foreground = Brushes.White,
            TextBackground = Brushes.Blue
        };
        var editor = new NodifyEditor
        {
            Width = 500,
            Height = 500,
            DisplayConnectionLabelsOnTop = true,
            ConnectionTemplate = new FuncDataTemplate<RecordingConnection>((c, _) => c)
        };

        var window = new Window
        {
            Width = 500,
            Height = 500,
            Content = editor
        };

        try
        {
            window.Show();
            editor.ApplyTemplate();
            var host = editor.GetVisualDescendants().OfType<ConnectionsMultiSelector>().Single();
            host.Template = new FuncControlTemplate<ConnectionsMultiSelector>((_, _) => new ItemsPresenter());
            editor.Connections = new[] { first, second };
            host.ApplyTemplate();
            host.Measure(new Size(500, 500));
            host.Arrange(new Rect(0, 0, 500, 500));
            editor.Measure(new Size(500, 500));
            editor.Arrange(new Rect(0, 0, 500, 500));
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, editor.GetVisualDescendants().OfType<RecordingConnection>().Count());
            var overlay = editor.GetVisualDescendants().OfType<ConnectionLabelsOverlay>().Single();
            measureOrder.Clear();

            using var bitmap = new RenderTargetBitmap(new PixelSize(500, 500));
            bitmap.Render(overlay);

            Assert.Equal(new[] { "FirstHighZ", "SecondLowZ" }, measureOrder);
        }
        finally
        {
            window.Close();
        }
    }
}
