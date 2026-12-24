using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nodify.Avalonia.Helpers;
using System;

namespace Nodify.Avalonia;

public partial class NodifyEditor : ILogicalScrollable
{
    /// <summary>
    /// The number of units scrolled per logical scroll step. Divided by
    /// <see cref="ViewportZoom"/> before use so the step is stable regardless of zoom.
    /// </summary>
    public static readonly StyledProperty<double> ScrollIncrementProperty =
        AvaloniaProperty.Register<NodifyEditor, double>(nameof(ScrollIncrement), 60d);

    public double ScrollIncrement
    {
        get => GetValue(ScrollIncrementProperty);
        set => SetValue(ScrollIncrementProperty, value);
    }

    private double _extentWidth;
    private double _extentHeight;
    private double _horizontalOffset;
    private double _verticalOffset;

    // Guards against re-entrant scrollbar updates while a programmatic scroll is in progress.
    private bool _isScrolling;
    private bool _isUpdatingScrollbars;
    private bool _scrollbarsUpdatePending;

    private Point? _viewportLocationBeforeScrolling;

    public Size Extent => new Size(_extentWidth, _extentHeight);
    public Size Viewport => ViewportSize;

    public Vector Offset
    {
        get => new Vector(_horizontalOffset, _verticalOffset);
        set
        {
            // Ignore infinite values (e.g. sent by ScrollViewer on initial layout when the
            // extent is not yet known).
            if (double.IsInfinity(value.X) || double.IsInfinity(value.Y))
                return;

            // ScrollContentPresenter applies Viewport before Extent. During zoom-out it can
            // write back an offset clamped to the old extent before reading our new offset.
            if (_isUpdatingScrollbars)
                return;

            // While the editor owns a panning operation, ScrollViewer can complete a layout
            // pass with the offset from the previous viewport. That is a stale synchronization
            // value, not a new scroll request; accepting it would overwrite the active drag.
            if (IsPanning)
                return;

            _horizontalOffset = value.X;
            _verticalOffset = value.Y;
            UpdateViewportLocationOnScroll();
        }
    }

    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public bool IsLogicalScrollEnabled => true;
    public Size ScrollSize => new Size(ScrollIncrement / ViewportZoom, ScrollIncrement / ViewportZoom);
    public Size PageScrollSize => ViewportSize;

    public event EventHandler? ScrollInvalidated;

    public void RaiseScrollInvalidated(EventArgs e) => ScrollInvalidated?.Invoke(this, e);

    /// <remarks>
    /// Returns false: the editor manages viewport position independently, so it does not
    /// auto-scroll to bring a child into view.
    /// </remarks>
    public bool BringIntoView(Control target, Rect targetRect) => false;

    public Control? GetControlInDirection(NavigationDirection direction, Control? from) => null;

    internal void ScheduleScrollbarsUpdate()
    {
        if (_scrollbarsUpdatePending || _isScrolling || !this.IsAttachedToVisualTree())
            return;

        _scrollbarsUpdatePending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _scrollbarsUpdatePending = false;
            UpdateScrollbars();
        }, DispatcherPriority.Loaded);
    }

    // The _isScrolling guard prevents re-entry while a programmatic scroll updates ViewportLocation.
    private void UpdateScrollbars()
    {
        if (_isScrolling)
            return;

        _viewportLocationBeforeScrolling = null;

        var (extent, offset) = ScrollingMath.ComputeScrollbars(GetContentExtent(), ViewportLocation, ViewportSize);
        _extentWidth = extent.Width;
        _extentHeight = extent.Height;
        _horizontalOffset = offset.X;
        _verticalOffset = offset.Y;

        _isUpdatingScrollbars = true;
        try
        {
            RaiseScrollInvalidated(EventArgs.Empty);
        }
        finally
        {
            _isUpdatingScrollbars = false;
        }
    }

    private void UpdateViewportLocationOnScroll()
    {
        if (!_viewportLocationBeforeScrolling.HasValue)
            _viewportLocationBeforeScrolling = ViewportLocation;

        _isScrolling = true;

        SetCurrentValue(ViewportLocationProperty, ScrollingMath.ComputeViewportLocationOnScroll(
            GetContentExtent(),
            _viewportLocationBeforeScrolling.Value,
            new Vector(_horizontalOffset, _verticalOffset)));

        // Clear the re-entrancy guard BEFORE raising invalidation so a synchronous
        // re-entry into Offset.set (should a listener raise one) starts cleanly.
        _isScrolling = false;
        RaiseScrollInvalidated(EventArgs.Empty);
    }
}
