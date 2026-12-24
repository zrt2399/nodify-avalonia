using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Nodify.Avalonia.Helpers.Gestures;
using Nodify.Avalonia.Interactivity;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class NodifyEditorPanningTests
{
    private const RawInputModifiers Middle = RawInputModifiers.MiddleMouseButton;

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DragAfterWheelInput_UsesCurrentViewportAndZoom(bool panWithWheel)
    {
        var editor = new NodifyEditor { InputGestures = new EditorGestures() };
        if (panWithWheel)
        {
            editor.ActualGestures.Editor.ZoomModifierKey = KeyModifiers.Control;
            editor.ActualGestures.Editor.PanWithMouseWheel = true;
        }

        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var pointer = new Point(120, 120);
        window.MouseDown(new Point(80, 100), MouseButton.Middle, Middle);
        window.MouseMove(pointer, Middle);
        var beforeWheel = editor.ViewportLocation;
        window.MouseWheel(pointer, new Vector(0, 1), Middle);
        Dispatcher.UIThread.RunJobs();

        Assert.True(editor.IsPanning);
        Assert.NotEqual(beforeWheel, editor.ViewportLocation);
        Assert.Equal(!panWithWheel, editor.ViewportZoom > 1);

        var delta = new Point(8, 4);
        var expected = editor.ViewportLocation - delta / editor.ViewportZoom;
        window.MouseMove(pointer + delta, Middle);
        window.MouseUp(pointer + delta, MouseButton.Middle);

        Assert.Equal(expected, editor.ViewportLocation);
        Assert.False(editor.IsPanning);
    }

    [AvaloniaFact]
    public void DragInScaledParent_UsesLocalDistanceAndIgnoresLayoutMovement()
    {
        var editor = new NodifyEditor { InputGestures = new EditorGestures() };
        var parent = new Border { Child = editor, RenderTransform = new ScaleTransform(0.5, 0.5) };
        using var fixture = TestWindowFixture.Show(parent);
        var window = fixture.Window;
        var start = editor.TranslatePoint(new Point(160, 140), window)!.Value;
        var next = editor.TranslatePoint(new Point(200, 160), window)!.Value;

        window.MouseDown(start, MouseButton.Middle, Middle);
        window.MouseMove(next, Middle);
        Assert.Equal(new Point(-40, -20), editor.ViewportLocation);

        editor.RenderTransform = new TranslateTransform(18, 12);
        Dispatcher.UIThread.RunJobs();
        var end = next + new Point(5, 3);
        window.MouseMove(end, Middle);
        window.MouseUp(end, MouseButton.Middle);
        Assert.Equal(new Point(-50, -26), editor.ViewportLocation);
    }

    [AvaloniaFact]
    public void FirstPress_StartsPanningOnlyOnce()
    {
        var editor = new CountingEditor { InputGestures = new EditorGestures() };
        using var fixture = TestWindowFixture.Show(editor);
        var point = new Point(80, 100);
        fixture.Window.MouseDown(point, MouseButton.Middle, Middle);
        Assert.True(editor.IsPanning);
        fixture.Window.MouseUp(point, MouseButton.Middle);
        Assert.False(editor.IsPanning);
        Assert.Equal(1, editor.Pan.BeginCount);
    }

    [AvaloniaTheory]
    [InlineData(MouseButton.Left)]
    [InlineData(MouseButton.Middle)]
    [InlineData(MouseButton.Right)]
    public void PressAfterLostRelease_StartsFromTheNewPointerPosition(MouseButton button)
    {
        var editor = new NodifyEditor
        {
            Width = 400,
            Height = 300,
            ViewportZoom = 0.93,
            InputGestures = new EditorGestures()
        };
        editor.ActualGestures.Editor.Pan.Value = new PointerGesture(ToMouseAction(button));
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        var modifiers = ToModifiers(button);
        var first = new Point(80, 120);
        var second = new Point(250, 230);

        window.MouseDown(first, button, modifiers);
        window.MouseMove(first + new Point(30, 20), modifiers);

        // Simulate PointerReleased being lost outside the window. The next press must
        // restart the operation instead of reusing the previous pointer origin.
        window.MouseDown(second, button, modifiers);
        var before = editor.ViewportLocation;
        window.MouseMove(second + new Point(20, 10), modifiers);

        Assert.Equal(before - new Point(20 / editor.ViewportZoom, 10 / editor.ViewportZoom), editor.ViewportLocation);
        window.MouseUp(second + new Point(20, 10), button);
        Assert.False(editor.IsPanning);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RightPressAfterLostRelease_OnlyRequestsMenuForAClick(bool drag)
    {
        var editor = new NodifyEditor { InputGestures = new EditorGestures(), HasCustomContextMenu = true };
        editor.ActualGestures.Editor.Pan.Value = new PointerGesture(MouseAction.RightClick);
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        const RawInputModifiers right = RawInputModifiers.RightMouseButton;
        window.MouseDown(new Point(80, 100), MouseButton.Right, right);
        window.MouseMove(new Point(110, 120), right);
        Assert.True(editor.IsPanning);

        var click = new Point(220, 200);
        bool contextRequested = false;
        editor.ContextRequested += (_, _) => contextRequested = true;
        window.MouseDown(click, MouseButton.Right, right);
        var end = drag ? click + new Point(40, 0) : click;
        if (drag)
            window.MouseMove(end, right);
        window.MouseUp(end, MouseButton.Right);
        Assert.False(editor.IsPanning);
        Assert.Equal(!drag, contextRequested);
    }

    [AvaloniaFact]
    public void MovingWithButtonReleased_EndsLostDragAndAllowsNewPan()
    {
        var editor = new NodifyEditor { InputGestures = new EditorGestures() };
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        window.MouseDown(new Point(80, 100), MouseButton.Middle, Middle);
        window.MouseMove(new Point(110, 120), Middle);
        Assert.True(editor.IsPanning);
        var before = editor.ViewportLocation;

        var next = new Point(200, 180);
        window.MouseMove(next, RawInputModifiers.None);
        Assert.False(editor.IsPanning);
        Assert.Equal(before, editor.ViewportLocation);

        window.MouseDown(next, MouseButton.Middle, Middle);
        var delta = new Point(10, 4);
        window.MouseMove(next + delta, Middle);
        window.MouseUp(next + delta, MouseButton.Middle);
        Assert.Equal(before - delta, editor.ViewportLocation);
        Assert.False(editor.IsPanning);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PanningPreservesViewportLocationBinding(bool cancel)
    {
        var source = new NodifyEditor { ViewportLocation = new Point(50, 60) };
        var editor = new NodifyEditor();
        using var binding = editor.Bind(NodifyEditor.ViewportLocationProperty,
            source.GetObservable(NodifyEditor.ViewportLocationProperty), BindingPriority.Style);
        Assert.Equal(source.ViewportLocation, editor.ViewportLocation);

        editor.BeginPanning();
        editor.UpdatePanning(new Vector(20, 10));
        Assert.Equal(new Point(30, 50), editor.ViewportLocation);
        editor.AllowPanningCancellation = true;
        if (cancel)
            editor.CancelPanning();
        else
            editor.EndPanning();
        Assert.Equal(cancel ? source.ViewportLocation : new Point(30, 50), editor.ViewportLocation);

        source.ViewportLocation = new Point(120, 90);
        Assert.Equal(source.ViewportLocation, editor.ViewportLocation);
    }

    [AvaloniaFact]
    public void PanningAtFractionalZoom_OnlyReportsOverflowOnClippedAxes()
    {
        var editor = new NodifyEditor { Width = 400, Height = 300 };
        using var fixture = TestWindowFixture.Show(editor);
        editor.ItemsExtent = new Rect(0, 0, 200, 150);
        editor.ViewportZoom = 0.93;
        editor.ViewportLocation = new Point(-100, -66.5);

        editor.BeginPanning();
        editor.UpdatePanning(new Vector(-0.4, -0.4));
        Assert.Equal(editor.Viewport, editor.Extent);
        Assert.Equal(default, editor.Offset);

        editor.UpdatePanning(new Vector(-100, 0));
        Assert.Equal(editor.Viewport.Width + 0.4, editor.Extent.Width, 10);
        Assert.Equal(0.4, editor.Offset.X, 10);
        Assert.Equal(editor.Viewport.Height, editor.Extent.Height);

        editor.UpdatePanning(new Vector(100, 150));
        Assert.Equal(editor.Viewport.Width, editor.Extent.Width);
        Assert.True(editor.Extent.Height > editor.Viewport.Height);
        Assert.Equal(default, editor.Offset);
        editor.EndPanning();
    }

    [AvaloniaFact]
    public void ScrollExtent_IncludesDecoratorsAndConnectionsBeyondItemsExtent()
    {
        var editor = new NodifyEditor { Width = 400, Height = 300 };
        using var fixture = TestWindowFixture.Show(editor);
        editor.ItemsExtent = new Rect(0, 0, 300, 200);
        editor.ViewportLocation = new Point(0, 0);
        Assert.Equal(400, editor.Extent.Width, 1);

        // Decorator extending past ItemsExtent expands scrollbar Extent.
        editor.DecoratorsExtent = new Rect(-20, 0, 480, 200);
        Assert.True(editor.Extent.Width >= 480, $"Expected scrollbar extent >= 480, got {editor.Extent.Width}.");

        // Connection geometry extending further right also expands scrollbar Extent.
        var host = Assert.IsType<Connections.ConnectionsMultiSelector>(editor.ConnectionsHost);
        host.Template = new global::Avalonia.Controls.Templates.FuncControlTemplate<Connections.ConnectionsMultiSelector>(
            (_, _) => new global::Avalonia.Controls.Presenters.ItemsPresenter());
        var connection = new Connections.LineConnection
        {
            Source = new Point(300, 100),
            Target = new Point(560, 100),
            SourceOffset = default,
            TargetOffset = default,
            Stroke = Brushes.Purple,
            StrokeThickness = 2
        };
        editor.ConnectionTemplate = new global::Avalonia.Controls.Templates.FuncDataTemplate<Connections.LineConnection>((c, _) => c);
        editor.Connections = new[] { connection };
        host.ApplyTemplate();
        host.Measure(new Size(400, 300));
        host.Arrange(new Rect(0, 0, 400, 300));
        _ = connection.GeometryForHitTesting;
        Dispatcher.UIThread.RunJobs();

        Assert.True(editor.Extent.Width >= 580, $"Expected scrollbar extent to include connection up to 560 (+20 left decorator), got {editor.Extent.Width}.");

        // Connection text label extending past a vertical connection also expands scrollbar Extent.
        var verticalWithLabel = new Connections.LineConnection
        {
            Source = new Point(560, 40),
            Target = new Point(560, 200),
            SourceOffset = default,
            TargetOffset = default,
            Stroke = Brushes.Purple,
            StrokeThickness = 2,
            Text = "LongConnectionLabel",
            TextBackground = Brushes.Purple,
            TextPadding = new Thickness(8, 2)
        };
        editor.Connections = new[] { connection, verticalWithLabel };
        host.Measure(new Size(400, 300));
        host.Arrange(new Rect(0, 0, 400, 300));
        _ = verticalWithLabel.GeometryForHitTesting;
        Dispatcher.UIThread.RunJobs();

        var labelBounds = verticalWithLabel.GetTextLabelBounds();
        Assert.NotNull(labelBounds);
        Assert.True(labelBounds.Value.Right > 560, "Expected label to extend past x=560.");
        Assert.True(editor.Extent.Width >= labelBounds.Value.Right - (-20) - 0.5,
            $"Expected scrollbar extent to cover text label right edge {labelBounds.Value.Right}, got {editor.Extent.Width}.");

        // Hiding the labeled connection shrinks scrollbar Extent back to the remaining content.
        verticalWithLabel.IsVisible = false;
        Dispatcher.UIThread.RunJobs();
        Assert.True(editor.Extent.Width < labelBounds.Value.Right - (-20) - 0.5,
            $"Expected scrollbar extent to shrink after hiding labeled connection, got {editor.Extent.Width}.");

        // Showing it again restores scrollbar Extent.
        verticalWithLabel.IsVisible = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(editor.Extent.Width >= labelBounds.Value.Right - (-20) - 0.5,
            $"Expected scrollbar extent to restore after showing labeled connection, got {editor.Extent.Width}.");
    }

    [AvaloniaFact]
    public void NodifyCanvas_HiddenChildIsExcludedFromExtent()
    {
        var canvas = new NodifyCanvas();
        var visibleItem = new DecoratorContainer { Location = new Point(0, 0), Width = 100, Height = 50 };
        var hiddenItem = new DecoratorContainer { Location = new Point(800, 600), Width = 100, Height = 50, IsVisible = false };
        canvas.Children.Add(visibleItem);
        canvas.Children.Add(hiddenItem);

        canvas.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        canvas.Arrange(new Rect(0, 0, 1000, 1000));

        Assert.Equal(new Rect(0, 0, 100, 50), canvas.Extent);

        hiddenItem.IsVisible = true;
        canvas.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        canvas.Arrange(new Rect(0, 0, 1000, 1000));

        Assert.Equal(new Rect(0, 0, 900, 650), canvas.Extent);
    }

    [AvaloniaFact]
    public void StaleScrollOffset_DoesNotOverrideActivePanning_AndScrollsAgainAfterItEnds()
    {
        var editor = new NodifyEditor
        {
            Width = 400,
            Height = 300,
            ViewportLocation = new Point(100, 80)
        };
        using var fixture = TestWindowFixture.Show(editor);
        var scrollable = (ILogicalScrollable)editor;

        editor.BeginPanning();
        var staleOffset = scrollable.Offset;
        editor.UpdatePanning(new Vector(-30, -20));
        var expected = new Point(130, 100);

        scrollable.Offset = staleOffset;

        Assert.True(editor.IsPanning);
        Assert.Equal(expected, editor.ViewportLocation);

        editor.EndPanning();
        var beforeScroll = editor.ViewportLocation;
        scrollable.Offset = scrollable.Offset + new Vector(25, 35);

        Assert.Equal(beforeScroll + new Point(25, 35), editor.ViewportLocation);
    }

    private sealed class CountingEditor : NodifyEditor
    {
        protected override System.Type StyleKeyOverride => typeof(NodifyEditor);
        public CountingPan Pan { get; }

        public CountingEditor()
        {
            InputProcessor.Clear();
            Pan = new CountingPan(this);
            InputProcessor.AddHandler(Pan);
        }
    }

    private sealed class CountingPan(NodifyEditor editor) : EditorState.Panning(editor)
    {
        public int BeginCount { get; private set; }

        protected override void OnBegin(RoutedEventArgs e)
        {
            BeginCount++;
            base.OnBegin(e);
        }
    }

    private static MouseAction ToMouseAction(MouseButton button) => button switch
    {
        MouseButton.Left => MouseAction.LeftClick,
        MouseButton.Middle => MouseAction.MiddleClick,
        MouseButton.Right => MouseAction.RightClick,
        _ => throw new System.ArgumentOutOfRangeException(nameof(button))
    };

    private static RawInputModifiers ToModifiers(MouseButton button) => button switch
    {
        MouseButton.Left => RawInputModifiers.LeftMouseButton,
        MouseButton.Middle => RawInputModifiers.MiddleMouseButton,
        MouseButton.Right => RawInputModifiers.RightMouseButton,
        _ => RawInputModifiers.None
    };
}
