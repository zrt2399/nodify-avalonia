using System.Linq;
using Avalonia;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nodify.Avalonia.Connections;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class PendingConnectionTests
{
    [AvaloniaFact]
    public void ReplacingPreviewTemplate_OnlyDisplayedPreviewHandlesDrag()
    {
        var source = new Connector { DataContext = new object() };
        var editor = new NodifyEditor { Items = { source } };
        using var fixture = TestWindowFixture.Show(editor);
        PendingConnection Preview() => editor.GetVisualDescendants().OfType<PendingConnection>().Single();
        var original = Preview();

        editor.PendingConnectionTemplate = new FuncDataTemplate<object>((_, _) => new PendingConnection());
        Dispatcher.UIThread.RunJobs();
        var current = Preview();
        Assert.False(original.IsAttachedToVisualTree());

        var point = new Point(270, 180);
        source.BeginConnecting();
        source.UpdatePendingConnection(point);

        Assert.True(current.IsVisible);
        Assert.Equal(point, current.TargetAnchor);
        Assert.False(original.IsVisible);
        source.CancelConnecting();
        Assert.False(current.IsVisible);
    }
}
