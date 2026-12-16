using System;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Nodify.Avalonia.Connections;
using Nodify.Avalonia.Interactivity;
using Xunit;

namespace Nodify.Avalonia.Tests;

[CollectionDefinition(nameof(ToggledInteractionTests), DisableParallelization = true)]
public sealed class ToggledInteractionCollection;

[Collection(nameof(ToggledInteractionTests))]
public sealed class ToggledInteractionTests : IDisposable
{
    private const RawInputModifiers Left = RawInputModifiers.LeftMouseButton;
    private const RawInputModifiers Middle = RawInputModifiers.MiddleMouseButton;
    private static readonly Point Start = new(40, 40);
    private static readonly Point End = new(220, 160);

    private readonly bool _select = NodifyEditor.EnableToggledSelectingMode;
    private readonly bool _pan = NodifyEditor.EnableToggledPanningMode;
    private readonly bool _cut = NodifyEditor.EnableToggledCuttingMode;
    private readonly bool _push = NodifyEditor.EnableToggledPushingItemsMode;
    private readonly bool _drag = ContainerState.EnableToggledDraggingMode;
    private readonly bool _connect = Connector.EnableStickyConnections;

    public void Dispose()
    {
        NodifyEditor.EnableToggledSelectingMode = _select;
        NodifyEditor.EnableToggledPanningMode = _pan;
        NodifyEditor.EnableToggledCuttingMode = _cut;
        NodifyEditor.EnableToggledPushingItemsMode = _push;
        ContainerState.EnableToggledDraggingMode = _drag;
        Connector.EnableStickyConnections = _connect;
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selecting_FirstReleaseFollowsMode_SecondClickCommits(bool toggle)
    {
        NodifyEditor.EnableToggledSelectingMode = toggle;
        var editor = CreateEditor();
        var item = AddItem(editor, new Point(90, 80));
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var pointer = PressLeft(window, editor, Start);
        Assert.True(editor.IsSelecting);
        if (toggle)
        {
            window.MouseUp(Start, MouseButton.Left);
            Assert.True(editor.IsSelecting);
            Assert.Same(editor, pointer.Captured);
            window.MouseMove(End);
            Assert.Equal(new Rect(Start, End), editor.SelectedArea);
            window.MouseDown(End, MouseButton.Left, Left);
        }
        else
        {
            window.MouseMove(End, Left);
        }

        window.MouseUp(End, MouseButton.Left);
        Assert.False(editor.IsSelecting);
        Assert.True(item.IsSelected);
        Assert.Null(pointer.Captured);
    }

    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void Dragging_FirstThresholdMovePreservesTheFullPointerOffset(
        bool toggle, bool smallMotion, bool directContainer)
    {
        ContainerState.EnableToggledDraggingMode = toggle;
        var editor = CreateEditor();
        if (directContainer)
            editor.Items.Add(new ItemContainer(editor) { Width = 80, Height = 80, Background = Brushes.Transparent });
        else
            editor.Items.Add(new Border { Width = 80, Height = 80, Background = Brushes.Transparent });

        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var item = Assert.IsType<ItemContainer>(editor.ContainerFromIndex(0));
        var origin = item.Location;
        window.MouseDown(Start, MouseButton.Left, Left);
        if (smallMotion)
        {
            window.MouseMove(Start + new Point(1, 1), Left);
            Assert.False(editor.IsDragging);
        }

        var firstMove = new Point(65, 60);
        window.MouseMove(firstMove, Left);
        Assert.True(editor.IsDragging);
        Assert.Equal(origin + (firstMove - Start), directContainer ? item.Location : item.PreviewLocation);
        if (toggle)
            window.MouseUp(firstMove, MouseButton.Left);

        // The final position may arrive only with the release.
        if (toggle)
            ClickLeft(window, End);
        else
            window.MouseUp(End, MouseButton.Left);

        Assert.False(editor.IsDragging);
        Assert.Equal(origin + (End - Start), item.Location);
    }

    [AvaloniaFact]
    public void Selecting_SecondClickAtSamePointEndsToggleMode()
    {
        NodifyEditor.EnableToggledSelectingMode = true;
        var editor = CreateEditor();
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;

        var pointer = PressLeft(window, editor, Start);
        window.MouseUp(Start, MouseButton.Left);
        Assert.True(editor.IsSelecting);
        ClickLeft(window, Start);

        Assert.False(editor.IsSelecting);
        Assert.Equal(default, editor.SelectedArea);
        Assert.Null(pointer.Captured);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Selecting_ReleaseUpdatesAreaWithoutMoveEvent(bool toggle)
    {
        NodifyEditor.EnableToggledSelectingMode = toggle;
        var editor = CreateEditor();
        var item = AddItem(editor, new Point(100, 100));
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;

        window.MouseDown(Start, MouseButton.Left, Left);
        if (toggle)
        {
            window.MouseUp(Start, MouseButton.Left);
            Assert.True(editor.IsSelecting);
            window.MouseDown(End, MouseButton.Left, Left);
        }
        window.MouseUp(End, MouseButton.Left);

        Assert.False(editor.IsSelecting);
        Assert.True(item.IsSelected);
    }

    [AvaloniaFact]
    public void Selecting_MiddleButtonPan_DoesNotFinishSelection()
    {
        NodifyEditor.EnableToggledSelectingMode = true;
        var editor = CreateEditor();
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        ClickLeft(window, Start);
        var middle = new Point(180, 140);
        window.MouseMove(middle);
        window.MouseDown(middle, MouseButton.Middle, Middle);
        window.MouseMove(End, Middle);
        Assert.True(editor.IsPanning);
        window.MouseUp(End, MouseButton.Middle);
        Assert.False(editor.IsPanning);
        Assert.True(editor.IsSelecting);
        Assert.Equal(new Point(-40, -20), editor.ViewportLocation);
        window.MouseMove(End + new Point(10, 5));
        Assert.Equal(new Rect(Start, middle + new Point(10, 5)), editor.SelectedArea);
        ClickLeft(window, End);
        Assert.False(editor.IsSelecting);
    }

    [AvaloniaFact]
    public void Selecting_EscapeRestoresSelectionAndReleasesMouse()
    {
        NodifyEditor.EnableToggledSelectingMode = true;
        var editor = CreateEditor();
        var item = AddItem(editor, new Point(270, 90));
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        item.IsSelected = true;
        var pointer = PressLeft(window, editor, Start);
        window.MouseUp(Start, MouseButton.Left);
        window.MouseMove(End);
        Assert.True(editor.IsSelecting);
        Escape(window);
        Assert.False(editor.IsSelecting);
        Assert.True(item.IsSelected);
        Assert.Null(pointer.Captured);
    }

    [AvaloniaFact]
    public void Selecting_SecondReleaseCommitsEvenIfModifiersChange()
    {
        NodifyEditor.EnableToggledSelectingMode = true;
        var editor = CreateEditor();
        var item = AddItem(editor, new Point(90, 80));
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var pointer = PressLeft(window, editor, Start);
        window.MouseUp(Start, MouseButton.Left);
        Assert.True(editor.IsSelecting);
        Assert.Same(editor, pointer.Captured);

        window.MouseMove(End);
        window.MouseDown(End, MouseButton.Left, Left);
        Assert.True(editor.IsSelecting);
        const RawInputModifiers keys = RawInputModifiers.Shift | RawInputModifiers.Control;
        window.KeyPress(Key.LeftShift, RawInputModifiers.Shift, PhysicalKey.ShiftLeft, null);
        window.KeyPress(Key.LeftCtrl, keys, PhysicalKey.ControlLeft, null);
        window.MouseUp(End, MouseButton.Left, keys);
        window.KeyRelease(Key.LeftCtrl, RawInputModifiers.Shift, PhysicalKey.ControlLeft, null);
        window.KeyRelease(Key.LeftShift, RawInputModifiers.None, PhysicalKey.ShiftLeft, null);

        Assert.False(editor.IsSelecting);
        Assert.True(item.IsSelected);
        Assert.Null(pointer.Captured);
    }

    [AvaloniaFact]
    public void Selecting_EscapeBeforeSecondReleaseRestoresSelection()
    {
        NodifyEditor.EnableToggledSelectingMode = true;
        var editor = CreateEditor();
        var previous = AddItem(editor, new Point(270, 90));
        var inside = AddItem(editor, new Point(90, 80));
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        previous.IsSelected = true;
        var pointer = PressLeft(window, editor, Start);
        window.MouseUp(Start, MouseButton.Left);
        Assert.True(editor.IsSelecting);
        window.MouseMove(End);
        window.MouseDown(End, MouseButton.Left, Left);
        Assert.True(editor.IsSelecting);

        Escape(window);

        Assert.False(editor.IsSelecting);
        Assert.Null(pointer.Captured);
        window.MouseUp(End, MouseButton.Left);
        Assert.True(previous.IsSelected);
        Assert.False(inside.IsSelected);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selecting_UnexpectedCaptureLoss_EndsWithoutReclaimingMouse(bool transfer)
    {
        NodifyEditor.EnableToggledSelectingMode = true;
        var editor = CreateEditor();
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var pointer = PressLeft(window, editor, Start);
        window.MouseUp(Start, MouseButton.Left);
        Assert.True(editor.IsSelecting);
        pointer.Capture(transfer ? window : null);
        Assert.False(editor.IsSelecting);
        Assert.Same(transfer ? window : null, pointer.Captured);
        pointer.Capture(null);
    }

    [AvaloniaFact]
    public void Panning_MovesWithNoButtonDown_StopsOnSecondClick()
    {
        NodifyEditor.EnableToggledPanningMode = true;
        var editor = CreateEditor();
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        window.MouseDown(Start, MouseButton.Middle, Middle);
        window.MouseUp(Start, MouseButton.Middle);
        Assert.True(editor.IsPanning);
        window.MouseMove(End);
        Assert.Equal(Start - End, editor.ViewportLocation);
        window.MouseDown(End, MouseButton.Middle, Middle);
        window.MouseUp(End, MouseButton.Middle);
        Assert.False(editor.IsPanning);
        window.MouseMove(Start);
        Assert.Equal(Start - End, editor.ViewportLocation);
    }

    [AvaloniaFact]
    public void Cutting_LineFollowsMouseUntilSecondGesture()
    {
        NodifyEditor.EnableToggledCuttingMode = true;
        const RawInputModifiers keys = RawInputModifiers.Alt | RawInputModifiers.Shift;
        var editor = CreateEditor();
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        ClickLeft(window, Start, keys);
        Assert.True(editor.IsCutting);
        window.MouseMove(End);
        Assert.Equal(End, editor.CuttingLineEnd);
        ClickLeft(window, End, keys);
        Assert.False(editor.IsCutting);
    }

    [AvaloniaFact]
    public void PushingItems_MovesItemsBetweenClicks()
    {
        NodifyEditor.EnableToggledPushingItemsMode = true;
        const RawInputModifiers keys = RawInputModifiers.Control | RawInputModifiers.Shift;
        var editor = CreateEditor();
        var item = AddItem(editor, new Point(100, 100));
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        ClickLeft(window, Start, keys);
        window.MouseMove(new Point(55, 40));
        Assert.True(editor.IsPushingItems);
        window.MouseMove(new Point(90, 40));
        ClickLeft(window, new Point(90, 40), keys);
        Assert.False(editor.IsPushingItems);
        Assert.True(item.Location.X > 100);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dragging_AfterThreshold_ContinuesUntilSecondClickOrEscape(bool cancel)
    {
        ContainerState.EnableToggledDraggingMode = true;
        var editor = CreateEditor();
        var item = AddItem(editor, new Point(30, 30));
        var origin = item.Location;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var pointer = PressLeft(window, item, Start);
        var threshold = new Point(65, 60);
        window.MouseMove(threshold, Left);
        Assert.True(editor.IsDragging);
        window.MouseUp(threshold, MouseButton.Left);
        Assert.True(editor.IsDragging);
        Assert.Same(item, pointer.Captured);
        window.MouseMove(End);
        if (cancel)
            Escape(window);
        else
            ClickLeft(window, End);

        Assert.False(editor.IsDragging);
        Assert.False(editor.IsSelecting);
        Assert.Null(pointer.Captured);
        Assert.Equal(cancel, item.Location == origin);
    }

    [AvaloniaFact]
    public void Selecting_DetachingTheEditor_ReleasesMouse()
    {
        NodifyEditor.EnableToggledSelectingMode = true;
        var editor = CreateEditor();
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var pointer = PressLeft(window, editor, Start);
        window.MouseUp(Start, MouseButton.Left);
        Assert.Same(editor, pointer.Captured);
        window.Content = null;
        Assert.False(editor.IsSelecting);
        Assert.NotSame(editor, pointer.Captured);
    }

    [AvaloniaFact]
    public void Selecting_CaptureLossBeforeFirstRelease_EndsSelection()
    {
        NodifyEditor.EnableToggledSelectingMode = true;
        var editor = CreateEditor();
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var pointer = PressLeft(window, editor, Start);
        Assert.True(editor.IsSelecting);
        pointer.Capture(null);
        Assert.False(editor.IsSelecting);
        Assert.Null(pointer.Captured);
        window.MouseUp(Start, MouseButton.Left);
        Assert.False(editor.IsSelecting);
    }

    [AvaloniaFact]
    public void Panning_RightClickWithMenu_EndsWithoutOpeningMenu()
    {
        NodifyEditor.EnableToggledPanningMode = true;
        var editor = CreateEditor();
        editor.HasCustomContextMenu = true;
        var menuRequested = false;
        editor.ContextRequested += (_, _) => menuRequested = true;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        window.MouseDown(Start, MouseButton.Right, RawInputModifiers.RightMouseButton);
        window.MouseUp(Start, MouseButton.Right);
        Assert.True(editor.IsPanning);
        window.MouseMove(End);
        window.MouseDown(End, MouseButton.Right, RawInputModifiers.RightMouseButton);
        window.MouseUp(End, MouseButton.Right);
        Assert.False(editor.IsPanning);
        Assert.False(menuRequested);
        Assert.Equal(Start - End, editor.ViewportLocation);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dragging_CustomTransform_IsPreservedWhenMoving(bool translate)
    {
        ContainerState.EnableToggledDraggingMode = true;
        var editor = CreateEditor();
        var item = AddItem(editor, new Point(30, 30));
        Transform transform = translate ? new TranslateTransform() : new ScaleTransform(1.1, 1.1);
        item.RenderTransform = transform;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        window.MouseDown(Start, MouseButton.Left, Left);
        var threshold = new Point(65, 60);
        window.MouseMove(threshold, Left);
        window.MouseUp(threshold, MouseButton.Left);
        window.MouseMove(End);
        Assert.True(editor.IsDragging);
        Assert.Same(transform, item.RenderTransform);
        if (transform is TranslateTransform translation)
        {
            Assert.Equal(0, translation.X);
            Assert.Equal(0, translation.Y);
        }
        ClickLeft(window, End);
        Assert.Same(transform, item.RenderTransform);
        Assert.False(editor.IsDragging);
        Assert.True(item.Location.X > 30);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Dragging_GeneratedContainer_PreviewsUntilCommitOrCancel(bool toggle, bool cancel)
    {
        ContainerState.EnableToggledDraggingMode = toggle;
        var editor = CreateEditor();
        editor.Items.Add(new Border { Width = 80, Height = 80, Background = Brushes.Transparent });
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var item = Assert.IsType<ItemContainer>(editor.ContainerFromIndex(0));
        var translation = Assert.IsType<TranslateTransform>(item.RenderTransform);
        var origin = item.Location;
        var pointer = PressLeft(window, item, Start);
        var threshold = new Point(65, 60);
        window.MouseMove(threshold, Left);
        Assert.True(editor.IsDragging);
        if (toggle)
            window.MouseUp(threshold, MouseButton.Left);

        window.MouseMove(End, toggle ? RawInputModifiers.None : Left);
        Assert.Equal(origin, item.Location);
        var preview = origin + new Vector(translation.X, translation.Y);
        Assert.True(preview.X > origin.X && preview.Y > origin.Y);
        if (cancel)
            Escape(window);
        else if (toggle)
            ClickLeft(window, End);
        else
            window.MouseUp(End, MouseButton.Left);

        Assert.False(editor.IsDragging);
        Assert.Null(pointer.Captured);
        Assert.Equal(cancel ? origin : preview, item.Location);
        Assert.Equal(0, translation.X);
        Assert.Equal(0, translation.Y);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void StickyConnection_PreviewTracksMouseUntilCompletionOrEscape(bool cancel)
    {
        Connector.EnableStickyConnections = true;
        var editor = CreateEditor();
        var source = new Connector { Width = 24, Height = 24, DataContext = new object() };
        var target = new Connector { Width = 24, Height = 24, DataContext = new object() };
        AddItem(editor, new Point(30, 30)).Content = source;
        AddItem(editor, new Point(230, 160)).Content = target;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var start = source.TranslatePoint(new Point(12, 12), window)!.Value;
        var end = target.TranslatePoint(new Point(12, 12), window)!.Value;
        var preview = editor.GetVisualDescendants().OfType<PendingConnection>().Single();
        object? connected = null;
        bool? canceled = null;
        source.PendingConnectionCompleted += (_, e) =>
        {
            connected = e.TargetConnector;
            canceled = e.Canceled;
        };
        var pointer = PressLeft(window, source, start);
        Assert.True(source.IsPendingConnection);
        window.MouseUp(start, MouseButton.Left);
        Assert.True(source.IsPendingConnection);
        Assert.Same(source, pointer.Captured);
        window.MouseMove(end);
        Assert.True(preview.IsVisible);
        Assert.Equal(end, preview.TargetAnchor);
        window.KeyPress(Key.LeftShift, RawInputModifiers.Shift, PhysicalKey.ShiftLeft, null);
        window.KeyRelease(Key.LeftShift, RawInputModifiers.None, PhysicalKey.ShiftLeft, null);
        Assert.True(source.IsPendingConnection);
        Assert.Same(source, pointer.Captured);
        if (cancel)
            Escape(window);
        else
            ClickLeft(window, end);

        Assert.False(source.IsPendingConnection);
        Assert.False(preview.IsVisible);
        Assert.Equal(cancel, canceled);
        Assert.Same(cancel ? null : target.DataContext, connected);
        Assert.Null(pointer.Captured);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void StickyConnection_RejectedStartDoesNotSwallowCanvasClick(bool rejectByCommand)
    {
        Connector.EnableStickyConnections = true;
        var editor = CreateEditor();
        var source = new Connector { Width = 24, Height = 24, DataContext = new object() };
        if (rejectByCommand)
            editor.ConnectionStartedCommand = new DenyConnectionCommand();
        else
            source.PendingConnectionStarted += (_, e) => e.Canceled = true;

        int started = 0, dragged = 0, completed = 0;
        source.PendingConnectionStarted += (_, _) => started++;
        source.PendingConnectionDrag += (_, _) => dragged++;
        source.PendingConnectionCompleted += (_, _) => completed++;
        AddItem(editor, new Point(30, 30)).Content = source;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var start = source.TranslatePoint(new Point(12, 12), window)!.Value;
        var pointer = PressLeft(window, source, start);

        Assert.Equal(1, started);
        window.MouseMove(start + new Point(3, 1), Left);
        window.MouseUp(start, MouseButton.Left);
        Assert.False(source.IsPendingConnection);
        Assert.Null(pointer.Captured);
        Assert.Equal(0, dragged);
        Assert.Equal(0, completed);

        window.MouseMove(End);
        window.MouseDown(End, MouseButton.Left, Left);
        Assert.True(editor.IsSelecting);
        window.MouseUp(End, MouseButton.Left);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void StickyConnection_ProgrammaticCompletionReleasesMouse(bool cancel)
    {
        Connector.EnableStickyConnections = true;
        var editor = CreateEditor();
        var source = new Connector { Width = 24, Height = 24, DataContext = new object() };
        int completed = 0;
        source.PendingConnectionCompleted += (_, e) =>
        {
            completed++;
            Assert.Equal(cancel, e.Canceled);
        };
        AddItem(editor, new Point(30, 30)).Content = source;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var start = source.TranslatePoint(new Point(12, 12), window)!.Value;
        var pointer = PressLeft(window, source, start);
        window.MouseUp(start, MouseButton.Left);
        Assert.True(source.IsPendingConnection);
        Assert.Same(source, pointer.Captured);

        if (cancel)
            source.CancelConnecting();
        else
            source.EndConnecting();

        Assert.False(source.IsPendingConnection);
        Assert.Null(pointer.Captured);
        Assert.Equal(1, completed);
        window.MouseMove(End);
        window.MouseDown(End, MouseButton.Left, Left);
        Assert.True(editor.IsSelecting);
        window.MouseUp(End, MouseButton.Left);
    }

    [AvaloniaFact]
    public void StickyConnection_CanceledDuringReleaseDoesNotRestoreCapture()
    {
        Connector.EnableStickyConnections = true;
        var editor = CreateEditor();
        var source = new Connector { Width = 24, Height = 24, DataContext = new object() };
        AddItem(editor, new Point(30, 30)).Content = source;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var start = source.TranslatePoint(new Point(12, 12), window)!.Value;
        source.AddHandler(InputElement.PointerReleasedEvent, (_, _) => source.CancelConnecting(), handledEventsToo: true);
        var pointer = PressLeft(window, source, start);
        Assert.True(source.IsPendingConnection);
        window.MouseUp(start, MouseButton.Left);

        Assert.False(source.IsPendingConnection);
        Assert.Null(pointer.Captured);
    }

    [AvaloniaFact]
    public void StickyConnection_KeyboardCanRestartAfterProgrammaticCancel()
    {
        Connector.EnableStickyConnections = true;
        var editor = CreateEditor();
        var source = new Connector { Width = 24, Height = 24, DataContext = new object() };
        AddItem(editor, new Point(30, 30)).Content = source;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        Assert.True(source.Focus());
        void Connect()
        {
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        }

        Connect();
        Assert.True(source.IsPendingConnection);
        source.CancelConnecting();
        Assert.False(source.IsPendingConnection);
        Connect();
        Assert.True(source.IsPendingConnection);
        Escape(window);
        Assert.False(source.IsPendingConnection);
    }

    private static NodifyEditor CreateEditor() => new()
    {
        InputGestures = new EditorGestures(),
        CanSelectMultipleItems = true
    };

    private static ItemContainer AddItem(NodifyEditor editor, Point location)
    {
        var item = new ItemContainer(editor)
        {
            Location = location, Width = 50, Height = 50, Background = Brushes.Transparent
        };
        editor.Items.Add(item);
        return item;
    }

    private static IPointer PressLeft(Window window, Control owner, Point position)
    {
        IPointer? pointer = null;
        owner.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);
        window.MouseDown(position, MouseButton.Left, Left);
        Assert.NotNull(pointer);
        return pointer;
    }

    private static void ClickLeft(Window window, Point position, RawInputModifiers keys = RawInputModifiers.None)
    {
        window.MouseDown(position, MouseButton.Left, keys | Left);
        window.MouseUp(position, MouseButton.Left, keys);
    }

    private static void Escape(Window window)
    {
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
    }

    private sealed class DenyConnectionCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => false;

        public void Execute(object? parameter) => throw new InvalidOperationException("The connection must be rejected.");
    }
}
