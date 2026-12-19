using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Nodify.Avalonia.EditorStates;
using Nodify.Avalonia.Helpers;
using Nodify.Avalonia.Helpers.Gestures;

namespace Nodify.Avalonia.Interactivity
{
    public static partial class ContainerState
    {
        internal sealed class Dragging : InputElementStateStack<ItemContainer>.DragState
        {
            private readonly Point _initial;
            private readonly Point _firstMove;
            private Point _current;

            // Set only via explicit cancel/end paths; a capture-loss exit counts as a non-canceled end, not a cancellation.
            public bool Canceled { get; private set; } = false;

            protected override bool CanCancel => Element.Editor.AllowDraggingCancellation;

            protected override bool IsToggle => Element.EnableToggledDraggingMode;

            protected override InputGesture DragGesture => Element.ActualGestures.ItemContainer.Drag;

            protected override InputGesture? CancelGesture => Element.ActualGestures.ItemContainer.CancelAction;

            public Dragging(InputElementStateStack<ItemContainer> stack, Point pressPosition, Point firstMove) : base(stack)
            {
                PositionElement = Element.Editor;
                _initial = pressPosition;
                _current = pressPosition;
                _firstMove = firstMove;
            }

            protected override void OnBegin(RoutedEventArgs e)
            {
                Element.SetCurrentValue(ItemContainer.IsSelectedProperty, true);
                Element.IsPreviewingLocation = true;
                Element.RaiseEvent(new VectorEventArgs
                {
                    Vector = new Vector(_initial.X, _initial.Y),
                    RoutedEvent = ItemContainer.DragStartedEvent
                });
                Element.Editor.DragAutoPanned += MoveTo;
                // The move that crossed the threshold was handled by the previous state.
                MoveTo(_firstMove);
            }

            // Read the current event position so deltas aren't one event behind the captured container input.
            protected override void OnMouseMove(PointerEventArgs e)
                => MoveTo(Element.Editor.GetLocationInsideEditor(e));

            private void MoveTo(Point position)
            {
                if (position == _current)
                    return;

                var delta = position - _current;
                _current = position;
                Element.RaiseEvent(new VectorEventArgs
                {
                    Vector = new Vector(delta.X, delta.Y),
                    RoutedEvent = ItemContainer.DragDeltaEvent
                });
            }

            protected override void OnEnd(RoutedEventArgs e)
            {
                if (e is PointerReleasedEventArgs release)
                    MoveTo(Element.Editor.GetLocationInsideEditor(release));

                RaiseDragCompleted(canceled: false);
                base.OnEnd(e);  // pops the dragging state → SelectingState.Enter runs
            }

            protected override void OnCancel(RoutedEventArgs e)
            {
                RaiseDragCompleted(canceled: true);
                base.OnCancel(e);
            }

            private void RaiseDragCompleted(bool canceled)
            {
                Element.Editor.DragAutoPanned -= MoveTo;
                Canceled = canceled;
                Element.IsPreviewingLocation = false;
                var delta = _current - _initial;
                Element.RaiseEvent(new DragCompletedEventArgs
                {
                    Vector = new Vector(delta.X, delta.Y),
                    Canceled = canceled,
                    RoutedEvent = ItemContainer.DragCompletedEvent
                });
            }
        }
    }
}
