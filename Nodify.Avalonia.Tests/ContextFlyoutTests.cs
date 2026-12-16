using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Nodify.Avalonia.Connections;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class ContextFlyoutTests
{
    [AvaloniaTheory]
    [InlineData("node")]
    [InlineData("connector")]
    [InlineData("editor")]
    public void RightClickRequestsTargetFlyoutOnceWithoutPanning(string target)
    {
        var editor = new NodifyEditor { InputGestures = new EditorGestures() };
        var menu = new MenuFlyout { Items = { new MenuItem { Header = "Action" } } };
        var point = new Point(50, 50);
        Control control = editor;
        if (target != "editor")
        {
            var item = new ItemContainer(editor) { Width = 100, Height = 100, Background = Brushes.Transparent };
            editor.Items.Add(item);
            control = item;
            if (target == "connector")
            {
                var connector = new Connector { Width = 40, Height = 40, Background = Brushes.Black };
                item.Content = connector;
                control = connector;
            }
        }
        var requests = 0;
        control.ContextRequested += (_, e) =>
        {
            requests++;
            e.Handled = true;
        };
        control.ContextFlyout = menu;
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        if (control is Connector)
            point = control.TranslatePoint(new Rect(control.Bounds.Size).Center, window)!.Value;
        window.MouseDown(point, MouseButton.Right, RawInputModifiers.RightMouseButton);
        if (target != "editor")
            Assert.False(editor.IsPanning);
        window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, requests);
        Assert.False(editor.IsPanning);
    }

    [AvaloniaFact]
    public void RightDragPansWithoutOpeningEditorFlyout()
    {
        var menu = new MenuFlyout { Items = { new MenuItem { Header = "Action" } } };
        var editor = new NodifyEditor { ContextFlyout = menu, InputGestures = new EditorGestures() };
        using var fixture = TestWindowFixture.Show(editor);
        var window = fixture.Window;
        window.MouseDown(new Point(50, 50), MouseButton.Right, RawInputModifiers.RightMouseButton);
        window.MouseMove(new Point(120, 50), RawInputModifiers.RightMouseButton);
        window.MouseUp(new Point(120, 50), MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.False(menu.IsOpen);
        Assert.NotEqual(default, editor.ViewportLocation);
    }
}
