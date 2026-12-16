using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Nodify.Avalonia.Extensions;
using Nodify.Avalonia.Helpers.Gestures;
using static Nodify.Avalonia.Helpers.SelectionHelper;

namespace Nodify.Avalonia.Interactivity
{
    public static partial class EditorState
    {
        /// <summary>
        /// Handles rubber-band selection in the <see cref="NodifyEditor"/>.
        /// </summary>
        public class Selecting : DragState<NodifyEditor>
        {
            private Point _pressPosition;

            /// <inheritdoc />
            protected override InputGesture DragGesture => Element.ActualGestures.Editor.Selection.Select;

            /// <inheritdoc />
            protected override InputGesture? CancelGesture => Element.ActualGestures.Editor.Selection.Cancel;

            /// <inheritdoc />
            protected override bool CanBegin => Element.CanSelectMultipleItems && !Element.IsPanning && !Element.IsCutting && !Element.IsPushingItems;

            /// <inheritdoc />
            protected override bool CanCancel => NodifyEditor.AllowSelectionCancellation;

            /// <inheritdoc />
            protected override bool IsToggle => NodifyEditor.EnableToggledSelectingMode;

            /// <inheritdoc />
            protected override bool HasContextMenu => Element.HasContextMenu;

            /// <summary>Initializes a new instance of <see cref="Selecting"/>.</summary>
            public Selecting(NodifyEditor editor) : base(editor)
            {
            }

            /// <inheritdoc />
            protected override void OnBegin(RoutedEventArgs e)
            {
                // Keep the click transaction and its original graph anchor. Measure pointer
                // travel in window DIPs so zoom and viewport movement cannot start a drag.
                _pressPosition = e is PointerEventArgs pointer ? pointer.GetPosition(null) : default;
                Element.BeginSelecting(Element.MouseLocation, GetSelectionType(e));
            }

            /// <inheritdoc />
            protected override void OnMouseMove(PointerEventArgs e)
                => UpdateSelection(e);

            private void UpdateSelection(PointerEventArgs e)
            {
                if (!Element.IsDraggingSelection)
                {
                    double threshold = NodifyEditor.MouseActionSuppressionThreshold;
                    if (e.GetPosition(null).VectorSubtract(_pressPosition).SquaredLength <= threshold * threshold)
                        return;

                    Element.IsDraggingSelection = true;
                }

                Element.UpdateSelection(Element.MouseLocation);
            }

            /// <inheritdoc />
            protected override void OnEnd(RoutedEventArgs e)
            {
                // A release can arrive at a new position without an intervening move.
                if (e is PointerReleasedEventArgs release)
                    UpdateSelection(release);

                Element.EndSelecting();
            }

            /// <inheritdoc />
            protected override void OnCancel(RoutedEventArgs e)
            {
                Element.CancelSelecting();
            }

            private SelectionType GetSelectionType(RoutedEventArgs e)
            {
                var selection = Element.ActualGestures.Editor.Selection;
                if (selection.Append.Matches(e.Source, e))
                {
                    return SelectionType.Append;
                }

                if (selection.Invert.Matches(e.Source, e))
                {
                    return SelectionType.Invert;
                }

                if (selection.Remove.Matches(e.Source, e))
                {
                    return SelectionType.Remove;
                }

                return SelectionType.Replace;
            }
        }
    }
}
