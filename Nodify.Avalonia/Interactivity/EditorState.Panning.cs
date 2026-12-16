using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Nodify.Avalonia.Helpers;
using Nodify.Avalonia.Helpers.Gestures;

namespace Nodify.Avalonia.Interactivity
{
    public static partial class EditorState
    {
        /// <summary>
        /// Handles panning of the <see cref="NodifyEditor"/> viewport by dragging with the configured pan gesture.
        /// </summary>
        public class Panning : DragState<NodifyEditor>
        {
            private Point _previousPosition;
            private MouseButton _draggedButton;

            /// <inheritdoc />
            protected override InputGesture DragGesture => Element.ActualGestures.Editor.Pan;

            /// <inheritdoc />
            protected override InputGesture? CancelGesture => Element.ActualGestures.Editor.CancelAction;

            /// <inheritdoc />
            protected override bool CanBegin => IsPanningAllowed();

            /// <inheritdoc />
            protected override bool CanCancel => NodifyEditor.AllowPanningCancellation;

            /// <inheritdoc />
            protected override bool IsToggle => NodifyEditor.EnableToggledPanningMode;

            /// <inheritdoc />
            protected override bool HasContextMenu => Element.HasContextMenu;

            /// <summary>Initializes a new instance of <see cref="Panning"/>.</summary>
            public Panning(NodifyEditor editor) : base(editor)
            {
            }

            /// <inheritdoc />
            protected override void OnBegin(RoutedEventArgs e)
            {
                Element.BeginPanning();

                if (e is PointerPressedEventArgs pressed)
                {
                    _previousPosition = pressed.GetPosition(null);
                    _draggedButton = IsToggle ? MouseButton.None : pressed.GetChangedButton();
                }
            }

            /// <inheritdoc />
            protected override void OnMouseDown(PointerPressedEventArgs e)
            {
                // DragState also dispatches the first press here, before calling OnBegin.
                // Only restart if a previous press is still waiting for its release.
                if (_draggedButton != MouseButton.None && !IsToggle && DragGesture.Matches(e.Source, e))
                {
                    RestartDrag(e);
                }

                base.OnMouseDown(e);
            }

            /// <inheritdoc />
            protected override void OnMouseMove(PointerEventArgs e)
            {
                var point = e.GetCurrentPoint(null);
                var released = _draggedButton switch
                {
                    MouseButton.Left => !point.Properties.IsLeftButtonPressed,
                    MouseButton.Middle => !point.Properties.IsMiddleButtonPressed,
                    MouseButton.Right => !point.Properties.IsRightButtonPressed,
                    _ => false
                };

                if (released)
                {
                    e.Pointer.Capture(null);
                    return;
                }

                // Map both positions through the current transform so layout shifts cancel
                // out. Apply only this move's delta to preserve intervening wheel input.
                var previous = _previousPosition;
                _previousPosition = point.Position;
                if (TopLevel.GetTopLevel(Element)?.TransformToVisual(Element) is { } toEditor)
                {
                    var delta = point.Position.Transform(toEditor) - previous.Transform(toEditor);
                    Element.UpdatePanning(delta / Element.ViewportZoom);
                }

                if (_draggedButton != MouseButton.None)
                    e.Handled = true;
            }

            /// <inheritdoc />
            protected override void OnEnd(RoutedEventArgs e)
            {
                _draggedButton = MouseButton.None;
                Element.EndPanning();
            }

            /// <inheritdoc />
            protected override void OnCancel(RoutedEventArgs e)
            {
                _draggedButton = MouseButton.None;
                Element.CancelPanning();
            }

            private bool IsPanningAllowed()
                => !Element.DisablePanning
                    && (NodifyEditor.AllowPanningWhileSelecting || !Element.IsSelecting)
                    && (NodifyEditor.AllowPanningWhileCutting || !Element.IsCutting)
                    && (NodifyEditor.AllowPanningWhilePushingItems || !Element.IsPushingItems);
        }

        /// <summary>
        /// Handles panning of the <see cref="NodifyEditor"/> viewport using the mouse wheel with
        /// an optional modifier key.
        /// </summary>
        public class PanningWithMouseWheel : InputElementState<NodifyEditor>
        {
            /// <summary>Initializes a new instance of <see cref="PanningWithMouseWheel"/>.</summary>
            public PanningWithMouseWheel(NodifyEditor editor) : base(editor)
            {
            }

            /// <inheritdoc />
            protected override void OnMouseWheel(PointerWheelEventArgs e)
            {
                var gestures = Element.ActualGestures.Editor;

                if (gestures.PanWithMouseWheel && e.KeyModifiers == gestures.PanHorizontalModifierKey)
                {
                    double offset = System.Math.Sign(e.Delta.Y) * PointerHelper.PointerWheelDeltaForOneLine / 2d / Element.ViewportZoom;
                    Element.UpdatePanning(new Vector(offset, 0d));
                    e.Handled = true;
                }
                else if (gestures.PanWithMouseWheel && e.KeyModifiers == gestures.PanVerticalModifierKey)
                {
                    double offset = System.Math.Sign(e.Delta.Y) * PointerHelper.PointerWheelDeltaForOneLine / 2d / Element.ViewportZoom;
                    Element.UpdatePanning(new Vector(0d, offset));
                    e.Handled = true;
                }
            }
        }
    }
}
