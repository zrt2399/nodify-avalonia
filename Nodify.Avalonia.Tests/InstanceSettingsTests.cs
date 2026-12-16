using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Headless.XUnit;
using Nodify.Avalonia.Connections;
using Xunit;

namespace Nodify.Avalonia.Tests;

public sealed class InstanceSettingsTests
{
    [AvaloniaFact]
    public void AutoFocusFirstElement() =>
        CheckSetting(new NodifyEditor(), new NodifyEditor(), NodifyEditor.AutoFocusFirstElementProperty,
            x => x.AutoFocusFirstElement, (x, value) => x.AutoFocusFirstElement = value, true, false);

    [AvaloniaFact]
    public void AutoPanOnNodeFocus() =>
        CheckSetting(new NodifyEditor(), new NodifyEditor(), NodifyEditor.AutoPanOnNodeFocusProperty,
            x => x.AutoPanOnNodeFocus, (x, value) => x.AutoPanOnNodeFocus = value, true, false);

    [AvaloniaFact]
    public void EnableSnappingCorrection() =>
        CheckSetting(new NodifyEditor(), new NodifyEditor(), NodifyEditor.EnableSnappingCorrectionProperty,
            x => x.EnableSnappingCorrection, (x, value) => x.EnableSnappingCorrection = value, true, false);

    [AvaloniaFact]
    public void FitToScreenExtentMargin() =>
        CheckSetting(new NodifyEditor(), new NodifyEditor(), NodifyEditor.FitToScreenExtentMarginProperty,
            x => x.FitToScreenExtentMargin, (x, value) => x.FitToScreenExtentMargin = value, 30d, 20d);

    [AvaloniaFact]
    public void PendingConnectionHotKeysDisplayMode() =>
        CheckSetting(new PendingConnection(), new PendingConnection(), PendingConnection.HotKeysDisplayModeProperty,
            x => x.HotKeysDisplayMode, (x, value) => x.HotKeysDisplayMode = value,
            HotKeysDisplayMode.Keyboard, HotKeysDisplayMode.All);

    private static void CheckSetting<TControl, TValue>(TControl first, TControl other, StyledProperty<TValue> property,
        Func<TControl, TValue> read, Action<TControl, TValue> write, TValue original, TValue configured)
        where TControl : AvaloniaObject
    {
        Assert.Equal(original, read(first));
        var changes = new List<TValue>();
        first.PropertyChanged += (_, args) =>
        {
            if (args.Property == property)
                changes.Add(read(first));
        };

        write(first, configured);
        Assert.Equal(configured, first.GetValue(property));
        Assert.Equal(configured, read(first));
        Assert.Equal(original, read(other));
        Assert.Equal(configured, Assert.Single(changes));

        other.SetValue(property, configured);
        first.ClearValue(property);
        Assert.Equal(original, read(first));
        Assert.Equal(configured, read(other));
        Assert.Equal(new[] { configured, original }, changes);
    }

    [AvaloniaFact]
    public void NavigationLayers_RespondToChangesAfterTemplateApplication()
    {
        var editor = new NodifyEditor { AutoFocusFirstElement = false };
        using var fixture = TestWindowFixture.Show(editor);
        Assert.Contains(editor, layer => layer is ConnectionsMultiSelector);
        Assert.DoesNotContain(editor, layer => layer is DecoratorsControl);
        editor.AutoRegisterConnectionsLayer = false;
        editor.AutoRegisterDecoratorsLayer = true;
        Assert.DoesNotContain(editor, layer => layer is ConnectionsMultiSelector);
        Assert.Contains(editor, layer => layer is DecoratorsControl);
    }
}
