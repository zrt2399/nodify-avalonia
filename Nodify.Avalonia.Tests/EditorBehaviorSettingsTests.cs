using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class EditorBehaviorSettingsTests
{
    [AvaloniaFact]
    public void CancelPanning_OnlyRestoresTheEditorThatAllowsCancellation()
    {
        var reversible = new NodifyEditor { AllowPanningCancellation = true };
        var committed = new NodifyEditor { AllowPanningCancellation = false };
        var start = new Point(50, 60);
        foreach (var editor in new[] { reversible, committed })
        {
            editor.ViewportLocation = start;
            editor.BeginPanning();
            editor.UpdatePanning(new Vector(20, 10));
            Assert.Equal(new Point(30, 50), editor.ViewportLocation);
            editor.CancelPanning();
            Assert.False(editor.IsPanning);
        }

        Assert.Equal(start, reversible.ViewportLocation);
        Assert.Equal(new Point(30, 50), committed.ViewportLocation);
    }

    [AvaloniaFact]
    public void ScrollIncrement_UpdatesOnlyItsOwnScrollViewerAndScalesWithZoom()
    {
        var editor = new NodifyEditor { ViewportZoom = 0.5 };
        var other = new NodifyEditor();
        int changes = 0;
        int unrelatedChanges = 0;
        editor.ScrollInvalidated += (_, _) => changes++;
        other.ScrollInvalidated += (_, _) => unrelatedChanges++;

        editor.ScrollIncrement = 24;
        Assert.Equal(new Size(48, 48), editor.ScrollSize);
        Assert.Equal(1, changes);
        Assert.Equal(0, unrelatedChanges);
        Assert.Equal(new Size(60, 60), other.ScrollSize);

        editor.ClearValue(NodifyEditor.ScrollIncrementProperty);
        Assert.Equal(new Size(120, 120), editor.ScrollSize);
        Assert.Equal(2, changes);
    }

    [AvaloniaFact]
    public void RenderingThresholds_ReevaluateExistingItemsWithoutAnotherZoomOrCollectionChange()
    {
        var editor = new NodifyEditor
        {
            Width = 400,
            Height = 300,
            ItemsSource = new ObservableCollection<object> { new(), new() },
            ViewportZoom = 0.2,
            OptimizeRenderingMinimumContainers = 3,
            OptimizeRenderingZoomOutPercent = 0.3
        };
        using var fixture = TestWindowFixture.Show(editor, afterShow: _ => editor.ApplyTemplate());
        Assert.Null(editor.ItemsHost.CacheMode);

        editor.OptimizeRenderingMinimumContainers = 2;
        Assert.Equal(5d, Assert.IsType<BitmapCache>(editor.ItemsHost.CacheMode).RenderAtScale, 12);
        editor.OptimizeRenderingZoomOutPercent = 0.1;
        Assert.Null(editor.ItemsHost.CacheMode);
        editor.OptimizeRenderingZoomOutPercent = 0.3;
        Assert.IsType<BitmapCache>(editor.ItemsHost.CacheMode);
        editor.OptimizeRenderingMinimumContainers = 3;
        Assert.Null(editor.ItemsHost.CacheMode);
    }
}
