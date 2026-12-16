using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class NodifyEditorRenderingOptimizationTests
{
    [AvaloniaFact]
    public void RenderingOptimization_BelowItemThreshold_DoesNotCache()
    {
        var editor = CreateEditor(new ObservableCollection<object> { new() }, minimumContainers: 2);
        using var fixture = TestWindowFixture.Show(editor, afterShow: _ => editor.ApplyTemplate());

        Assert.Null(editor.ItemsHost.CacheMode);
    }

    [AvaloniaFact]
    public void RenderingOptimization_ZoomedOutAtThreshold_UsesInverseZoomScale()
    {
        var items = new ObservableCollection<object> { new() };
        var editor = CreateEditor(items, minimumContainers: 2);
        using var fixture = TestWindowFixture.Show(editor, afterShow: _ => editor.ApplyTemplate());

        items.Add(new object());
        Dispatcher.UIThread.RunJobs();

        var cache = Assert.IsType<BitmapCache>(editor.ItemsHost.CacheMode);
        Assert.Equal(5d, cache.RenderAtScale, 12);
    }

    [AvaloniaFact]
    public void RenderingOptimization_DisabledOrZoomedIn_ClearsCache()
    {
        var editor = CreateEditor(new ObservableCollection<object> { new() }, minimumContainers: 1);
        using var fixture = TestWindowFixture.Show(editor, afterShow: _ => editor.ApplyTemplate());

        Assert.IsType<BitmapCache>(editor.ItemsHost.CacheMode);

        editor.ViewportZoom = 1;
        Assert.Null(editor.ItemsHost.CacheMode);

        editor.ViewportZoom = 0.2;
        Assert.IsType<BitmapCache>(editor.ItemsHost.CacheMode);

        editor.EnableRenderingContainersOptimizations = false;
        Assert.Null(editor.ItemsHost.CacheMode);
    }

    private static NodifyEditor CreateEditor(ObservableCollection<object> items, uint minimumContainers)
        => new()
        {
            Width = 400,
            Height = 300,
            ItemsSource = items,
            ViewportZoom = 0.2,
            OptimizeRenderingMinimumContainers = minimumContainers
        };
}
