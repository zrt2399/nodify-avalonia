using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Nodify.Avalonia.Helpers;
using Nodify.Avalonia.Connections;
using Avalonia.Controls;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class WorkflowInteractionSettingsTests
{
    [AvaloniaTheory]
    [InlineData(false, false, 33, 47)]
    [InlineData(true, false, 33, 47)]
    [InlineData(false, true, 30, 40)]
    [InlineData(true, true, 30, 40)]
    public void Dragging_PreservesOffGridOffsetUnlessCorrectionIsEnabled(
        bool optimized, bool snap, int x, int y)
    {
        var editor = new NodifyEditor { GridCellSize = 10, EnableSnappingCorrection = snap };
        var item = new ItemContainer(editor)
        {
            Location = new Point(13, 17),
            DragTransform = new TranslateTransform()
        };
        IDraggingStrategy drag = optimized
            ? new DraggingOptimized(editor, [item])
            : new DraggingSimple(editor, [item]);
        drag.Start(default);
        drag.Update(new Vector(20, 30));
        drag.End(default);
        Assert.Equal(new Point(x, y), item.Location);
        Assert.Equal(0, item.DragTransform.X);
        Assert.Equal(0, item.DragTransform.Y);
    }

    [AvaloniaTheory]
    [InlineData(0, 0.5)]
    [InlineData(100, 0.4)]
    public void FitToScreen_ReservesSpaceOnBothSides(double margin, double expectedZoom)
    {
        var editor = new NodifyEditor { FitToScreenExtentMargin = margin };
        using var fixture = TestWindowFixture.Show(editor, width: 400, height: 300);
        editor.FitToScreen(new Rect(0, 0, 800, 200));
        Assert.Equal(expectedZoom, editor.ViewportZoom, 6);
    }

    [AvaloniaFact]
    public void ViewportConnectors_ExcludeHiddenPortsAndHiddenNodes()
    {
        var editor = new NodifyEditor();
        var port = new Connector { Width = 20, Height = 20 };
        var item = new ItemContainer(editor) { Content = port, Location = new Point(50, 50) };
        editor.Items.Add(item);
        using var fixture = TestWindowFixture.Show(editor);
        Assert.Contains(port, editor.GetConnectorsInViewport());
        port.IsVisible = false;
        Assert.Empty(editor.GetConnectorsInViewport());
        port.IsVisible = true;
        item.IsVisible = false;
        Assert.Empty(editor.GetConnectorsInViewport());
    }

    [AvaloniaFact]
    public void FitToScreen_CapsAbsoluteZoomAndIncludesDecorators()
    {
        var editor = new NodifyEditor { FitToScreenExtentMargin = 0, FitToScreenMaxZoom = 1, ViewportZoom = 0.5 };
        using var fixture = TestWindowFixture.Show(editor, width: 400, height: 300);
        editor.ItemsExtent = new Rect(0, 0, 100, 100);
        editor.DecoratorsExtent = new Rect(700, 0, 100, 100);
        editor.FitToScreen();
        Assert.Equal(0.5, editor.ViewportZoom, 6);
        editor.FitToScreen(new Rect(0, 0, 100, 100));
        Assert.Equal(1, editor.ViewportZoom, 6);
    }

    [AvaloniaFact]
    public void ConnectionSelection_ReevaluatesCachedTargetWhenPreferenceChanges()
    {
        var connection = new LineConnection();
        var wrapper = new Border { Child = connection };
        var container = new ConnectionContainer(new ConnectionsMultiSelector()) { Content = wrapper };
        using var fixture = TestWindowFixture.Show(container);
        Assert.Same(connection, container.Connection);
        container.PrioritizeBaseConnectionForSelection = false;
        Assert.NotSame(connection, container.Connection);
        Assert.NotNull(container.Connection);
        container.PrioritizeBaseConnectionForSelection = true;
        Assert.Same(connection, container.Connection);
    }

    [AvaloniaFact]
    public void MouseThreshold_FollowsOwningEditorAfterAttachment()
    {
        var editor = new NodifyEditor { MouseActionSuppressionThreshold = 22 };
        var connector = new Connector();
        editor.Items.Add(new ItemContainer(editor) { Content = connector });
        using var fixture = TestWindowFixture.Show(editor);
        Assert.Equal(22, connector.GetValue(NodifyEditor.MouseActionSuppressionThresholdProperty));
        editor.MouseActionSuppressionThreshold = 6;
        Assert.Equal(6, connector.GetValue(NodifyEditor.MouseActionSuppressionThresholdProperty));
        Assert.Equal(12, new NodifyEditor().MouseActionSuppressionThreshold);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancelConnecting_ReportsCancellationOnlyWhenAllowed(bool allowed)
    {
        var connector = new Connector { DataContext = new object(), AllowPendingConnectionCancellation = allowed };
        using var fixture = TestWindowFixture.Show(connector);
        bool? canceled = null;
        connector.PendingConnectionCompleted += (_, args) => canceled = args.Canceled;
        connector.BeginConnecting();
        Assert.True(connector.IsPendingConnection);
        connector.CancelConnecting();
        Assert.False(connector.IsPendingConnection);
        Assert.Equal(allowed, canceled);
    }

    [AvaloniaTheory]
    [InlineData(nameof(NodifyEditor.IsPanning))]
    [InlineData(nameof(NodifyEditor.IsSelecting))]
    [InlineData(nameof(NodifyEditor.IsCutting))]
    [InlineData(nameof(NodifyEditor.IsPushingItems))]
    public void ZoomDuringInteraction_HonorsLivePolicyAndMasterSwitch(string interaction)
    {
        var editor = new NodifyEditor();
        using var fixture = TestWindowFixture.Show(editor);
        StyledProperty<bool> permission;
        switch (interaction)
        {
            case nameof(NodifyEditor.IsPanning):
                editor.BeginPanning();
                permission = NodifyEditor.AllowZoomingWhilePanningProperty;
                break;
            case nameof(NodifyEditor.IsSelecting):
                editor.BeginSelecting();
                permission = NodifyEditor.AllowZoomingWhileSelectingProperty;
                break;
            case nameof(NodifyEditor.IsCutting):
                editor.BeginCutting();
                permission = NodifyEditor.AllowZoomingWhileCuttingProperty;
                break;
            case nameof(NodifyEditor.IsPushingItems):
                editor.BeginPushingItems(default, global::Avalonia.Layout.Orientation.Horizontal);
                permission = NodifyEditor.AllowZoomingWhilePushingItemsProperty;
                break;
            default:
                throw new System.ArgumentOutOfRangeException(nameof(interaction));
        }

        editor.SetValue(permission, false);
        Assert.False(editor.IsZoomingAllowed());
        editor.SetValue(permission, true);
        Assert.True(editor.IsZoomingAllowed());
        editor.DisableZooming = true;
        Assert.False(editor.IsZoomingAllowed());
    }
}
