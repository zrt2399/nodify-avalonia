using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Nodify.Avalonia.Connections;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class NodifyEditorAutoPanningTests
{
    private const RawInputModifiers Left = RawInputModifiers.LeftMouseButton;

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ReattachingEditorRespectsPanningSettings(bool disablePanning, bool disableAutoPanning)
    {
        var editor = new NodifyEditor { DisablePanning = disablePanning, DisableAutoPanning = disableAutoPanning };
        var host = new Border { Child = editor };
        using var fixture = TestWindowFixture.Show(host);
        var window = fixture.Window;
        host.Child = null;
        host.Child = editor;
        window.UpdateLayout();

        var edge = new Point(395, 140);
        window.MouseDown(new Point(80, 80), MouseButton.Left, Left);
        window.MouseMove(edge, Left);
        Assert.True(editor.IsSelecting);
        var before = editor.ViewportLocation;
        if (disablePanning || disableAutoPanning)
        {
            if (disablePanning)
            {
                editor.DisableAutoPanning = true;
                editor.DisableAutoPanning = false;
            }
            await Task.Delay(80);
            Assert.Equal(before, editor.ViewportLocation);
            editor.DisablePanning = editor.DisableAutoPanning = false;
        }
        await Task.Delay(80);
        Assert.True(editor.ViewportLocation.X > before.X);
        window.MouseUp(edge, MouseButton.Left);
    }

    [AvaloniaTheory]
    [InlineData(8, 140, 0, 0)]
    [InlineData(200, 8, 0, 0)]
    [InlineData(395, 140, 2, 3)]
    [InlineData(120, 298, 0, 4)]
    public async Task EdgePressAndJitterDoNotStartRubberBandOrAutoPan(int x, int y, int dx, int dy)
    {
        var editor = new NodifyEditor { ViewportZoom = 0.31 };
        var item = new ItemContainer(editor) { Location = new Point(300, 300), Width = 80, Height = 80 };
        editor.Items.Add(item);
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        item.IsSelected = true;
        var start = new Point(x, y);
        var end = start + new Point(dx, dy);
        window.MouseMove(start);
        var before = editor.ViewportLocation;
        window.MouseDown(start, MouseButton.Left, Left);
        if (end != start)
            window.MouseMove(end, Left);

        await Task.Delay(80);
        Assert.Equal(before, editor.ViewportLocation);
        Assert.Equal(default, editor.SelectedArea);
        Assert.True(item.IsSelected);
        Assert.Null(item.IsPreviewingSelection);

        window.MouseUp(end, MouseButton.Left);
        Assert.False(editor.IsSelecting);
        Assert.False(item.IsSelected);
        Assert.Equal(before, editor.ViewportLocation);
    }

    [AvaloniaFact]
    public async Task DragFromEdgeStartsAtOriginalPressAfterCrossingThreshold()
    {
        var editor = new NodifyEditor { ViewportZoom = 0.5 };
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var start = new Point(8, 140);
        window.MouseDown(start, MouseButton.Left, Left);
        var anchor = editor.MouseLocation;
        var before = editor.ViewportLocation;
        window.MouseMove(start + new Point(0, editor.MouseActionSuppressionThreshold), Left);
        await Task.Delay(60);
        Assert.Equal(before, editor.ViewportLocation);
        Assert.Equal(default, editor.SelectedArea);

        var end = start + new Point(0, editor.MouseActionSuppressionThreshold + 1);
        window.MouseMove(end, Left);
        await Task.Delay(60);
        Assert.True(editor.IsSelecting);
        Assert.True(editor.ViewportLocation.X < before.X);
        Assert.Equal(anchor, editor.SelectedArea.TopRight);
        Assert.Equal(editor.ViewportLocation + end * 2, editor.SelectedArea.BottomLeft);
        window.MouseUp(end, MouseButton.Left);
    }

    [AvaloniaTheory]
    [InlineData(391, 140, 0, 0)]
    [InlineData(392, 140, 1, 0)]
    [InlineData(8, 140, -1, 0)]
    [InlineData(435, 140, 1, 0)]
    [InlineData(-32, 330, -1, 1)]
    [InlineData(200, -30, 0, -1)]
    public async Task StationaryPointerKeepsDraggedItemsAlignedDuringAutoPan(int x, int y, int dx, int dy)
    {
        var editor = new NodifyEditor { ViewportZoom = 0.5, CanSelectMultipleItems = true };
        editor.Items.Add(new Border { Width = 100, Height = 100, Background = Brushes.Transparent });
        editor.Items.Add(new Border { Width = 100, Height = 100, Background = Brushes.Transparent });
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var first = Assert.IsType<ItemContainer>(editor.ContainerFromIndex(0));
        var second = Assert.IsType<ItemContainer>(editor.ContainerFromIndex(1));
        first.Location = new Point(120, 120);
        second.Location = new Point(260, 120);
        first.IsSelected = second.IsSelected = true;
        window.UpdateLayout();

        Point ScreenPosition(ItemContainer item) => item.TranslatePoint(default, window)!.Value;
        var start = ScreenPosition(first) + new Point(20, 20);
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left, Left);
        window.MouseMove(start + new Point(10, 0), Left);
        Assert.True(editor.IsDragging);

        var edge = new Point(x, y);
        window.MouseMove(edge, Left);
        var before = editor.ViewportLocation;
        var grabbed = ScreenPosition(first);
        var other = ScreenPosition(second);
        await Task.Delay(100);
        var pan = editor.ViewportLocation - before;
        Assert.Equal(dx, System.Math.Sign(pan.X));
        Assert.Equal(dy, System.Math.Sign(pan.Y));
        Assert.Equal(grabbed, ScreenPosition(first));
        Assert.Equal(other, ScreenPosition(second));

        var nudge = new Point(2, 1);
        window.MouseMove(edge + nudge, Left);
        Assert.Equal(grabbed + nudge, ScreenPosition(first));
        window.MouseUp(edge + nudge, MouseButton.Left);
        var stopped = editor.ViewportLocation;
        await Task.Delay(50);
        Assert.False(editor.IsDragging);
        Assert.Equal(stopped, editor.ViewportLocation);
        Assert.Equal(grabbed + nudge, ScreenPosition(first));
        Assert.Equal(other + nudge, ScreenPosition(second));
    }

    [AvaloniaTheory]
    [InlineData(391, 140, 0, 0)]
    [InlineData(392, 140, 1, 0)]
    [InlineData(8, 140, -1, 0)]
    [InlineData(435, 140, 1, 0)]
    [InlineData(-32, 330, -1, 1)]
    [InlineData(200, -30, 0, -1)]
    public async Task RubberBandTracksStationaryPointerDuringAutoPan(int x, int y, int dx, int dy)
    {
        var editor = new NodifyEditor { ViewportZoom = 0.5, EnableRealtimeSelection = true, DisableAutoPanning = true };
        // The item starts just beyond the pointer and enters the selection only through panning.
        var item = new ItemContainer(editor)
        {
            Location = dy < 0 ? new Point(280, y * 2 - 35) : new Point(dx < 0 ? x * 2 - 35 : x * 2 + 5, 180),
            Width = 30, Height = 30
        };
        editor.Items.Add(item);
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var start = new Point(100, 60);
        window.MouseDown(start, MouseButton.Left, Left);
        Assert.True(editor.IsSelecting);
        var anchor = editor.MouseLocation;
        var edge = new Point(x, y);
        window.MouseMove(edge, Left);
        var before = editor.ViewportLocation;
        Assert.False(item.IsPreviewingSelection);

        editor.DisableAutoPanning = false;
        await Task.Delay(100);
        var pan = editor.ViewportLocation - before;
        Assert.Equal(dx, System.Math.Sign(pan.X));
        Assert.Equal(dy, System.Math.Sign(pan.Y));
        var end = editor.ViewportLocation + edge * 2;
        Assert.Equal(new Rect(anchor, end).Normalize(), editor.SelectedArea);
        Assert.Equal(dx != 0 || dy != 0, item.IsPreviewingSelection);

        window.MouseUp(edge, MouseButton.Left);
        Assert.False(editor.IsSelecting);
        Assert.Equal(dx != 0 || dy != 0, item.IsSelected);
        var stopped = editor.ViewportLocation;
        await Task.Delay(50);
        Assert.Equal(stopped, editor.ViewportLocation);
    }

    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task CancelOrCaptureLossStopsAutoPanOutsideEditor(bool dragItem, bool cancel)
    {
        var editor = new NodifyEditor();
        var origin = new Point(100, 100);
        var item = new ItemContainer(editor)
        {
            Location = origin, Width = 50, Height = 50, Background = Brushes.Transparent
        };
        editor.Items.Add(item);
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        IPointer? pointer = null;
        Control owner = dragItem ? item : editor;
        owner.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);
        var start = dragItem ? origin + new Point(20, 20) : new Point(40, 40);
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left, Left);
        window.MouseMove(start + new Point(10, 0), Left);
        Assert.NotNull(pointer);
        Assert.Same(owner, pointer.Captured);
        var outside = new Point(430, 140);
        window.MouseMove(outside, Left);
        Assert.True(dragItem ? editor.IsDragging : editor.IsSelecting);
        var before = editor.ViewportLocation;
        await Task.Delay(80);
        Assert.True(editor.ViewportLocation.X > before.X);

        if (cancel)
        {
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            Assert.Equal(origin, item.Location);
            if (!dragItem)
                Assert.False(item.IsSelected);
        }
        else
        {
            pointer.Capture(null);
        }

        Assert.False(editor.IsDragging);
        Assert.False(editor.IsSelecting);
        var stopped = editor.ViewportLocation;
        await Task.Delay(50);
        Assert.Equal(stopped, editor.ViewportLocation);
        window.MouseUp(outside, MouseButton.Left);
    }

    [AvaloniaTheory]
    [InlineData(391, 140, 0, 0)]
    [InlineData(392, 140, 1, 0)]
    [InlineData(8, 140, -1, 0)]
    [InlineData(435, 140, 1, 0)]
    [InlineData(-32, 330, -1, 1)]
    [InlineData(200, -30, 0, -1)]
    public async Task PendingConnectionTracksStationaryPointerDuringAutoPan(int x, int y, int dx, int dy)
    {
        var connector = new Connector
        {
            Width = 24,
            Height = 24,
            Background = Brushes.Transparent,
            DataContext = "source-port"
        };
        var editor = new NodifyEditor { ViewportZoom = 0.5, DisableAutoPanning = true };
        var item = new ItemContainer(editor)
        {
            Location = new Point(160, 140),
            Width = 80,
            Height = 80,
            Content = connector
        };
        editor.Items.Add(item);
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var pending = editor.GetVisualDescendants().OfType<PendingConnection>().Single();

        var start = connector.TranslatePoint(new Point(12, 12), window)!.Value;
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left, Left);
        Assert.True(connector.IsPendingConnection);
        Assert.True(pending.IsVisible);

        var edge = new Point(x, y);
        window.MouseMove(edge, Left);
        var before = editor.ViewportLocation;

        editor.DisableAutoPanning = false;
        await Task.Delay(100);
        var pan = editor.ViewportLocation - before;
        Assert.Equal(dx, System.Math.Sign(pan.X));
        Assert.Equal(dy, System.Math.Sign(pan.Y));
        var expectedTarget = editor.ViewportLocation + edge * 2;
        Assert.Equal(expectedTarget.X, pending.TargetAnchor.X, 1);
        Assert.Equal(expectedTarget.Y, pending.TargetAnchor.Y, 1);

        window.MouseUp(edge, MouseButton.Left);
        Assert.False(connector.IsPendingConnection);
        Assert.False(pending.IsVisible);
        var stopped = editor.ViewportLocation;
        await Task.Delay(50);
        Assert.Equal(stopped, editor.ViewportLocation);
    }

    [AvaloniaTheory]
    [InlineData(391, 140, 0, 0)]
    [InlineData(392, 140, 1, 0)]
    [InlineData(8, 140, -1, 0)]
    [InlineData(435, 140, 1, 0)]
    [InlineData(-32, 330, -1, 1)]
    [InlineData(200, -30, 0, -1)]
    public async Task CuttingLineTracksStationaryPointerDuringAutoPanEvenAfterModifierRelease(int x, int y, int dx, int dy)
    {
        var editor = new NodifyEditor { ViewportZoom = 0.5, DisableAutoPanning = true };
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;

        var start = new Point(100, 80);
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left, Left | RawInputModifiers.Alt | RawInputModifiers.Shift);
        Assert.True(editor.IsCutting);

        // Releasing modifier keys mid-drag must not release pointer capture or cancel auto-panning.
        window.KeyRelease(Key.LeftAlt, RawInputModifiers.Shift, PhysicalKey.AltLeft, null);
        window.KeyRelease(Key.LeftShift, RawInputModifiers.None, PhysicalKey.ShiftLeft, null);
        Assert.True(editor.IsCutting);

        var edge = new Point(x, y);
        window.MouseMove(edge, Left);
        var before = editor.ViewportLocation;

        editor.DisableAutoPanning = false;
        await Task.Delay(100);
        var pan = editor.ViewportLocation - before;
        Assert.Equal(dx, System.Math.Sign(pan.X));
        Assert.Equal(dy, System.Math.Sign(pan.Y));
        var expectedEnd = editor.ViewportLocation + edge * 2;
        Assert.Equal(expectedEnd.X, editor.CuttingLineEnd.X, 1);
        Assert.Equal(expectedEnd.Y, editor.CuttingLineEnd.Y, 1);

        window.MouseUp(edge, MouseButton.Left);
        Assert.False(editor.IsCutting);
        var stopped = editor.ViewportLocation;
        await Task.Delay(50);
        Assert.Equal(stopped, editor.ViewportLocation);
    }

    [AvaloniaFact]
    public void MinimapPanel_InvalidatesAndRefreshesWhenItemLocationChanges()
    {
        var panel = new MinimapPanel { ViewportLocation = default, ViewportSize = new Size(400, 300) };
        var item = new MinimapItem { Location = new Point(20, 20), Width = 100, Height = 60 };
        panel.Children.Add(item);

        var window = new Window { Width = 400, Height = 300, Content = panel };
        try
        {
            window.Show();
            window.UpdateLayout();
            Assert.Equal(new Rect(20, 20, 100, 60), panel.ItemsExtent);

            item.Location = new Point(320, 180);
            window.UpdateLayout();

            Assert.Equal(new Rect(320, 180, 100, 60), panel.ItemsExtent);
        }
        finally
        {
            window.Close();
        }
    }
}
