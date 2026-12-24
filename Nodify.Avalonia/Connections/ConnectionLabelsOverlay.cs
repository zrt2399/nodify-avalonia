using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Nodify.Avalonia.Connections
{
    /// <summary>
    /// Renders text labels of realized <see cref="BaseConnection"/> instances in a dedicated layer
    /// above connection strokes when <see cref="NodifyEditor.DisplayConnectionLabelsOnTop"/> is enabled.
    /// </summary>
    public class ConnectionLabelsOverlay : Control
    {
        private readonly List<(BaseConnection Connection, ConnectionContainer? Container, Rect Bounds)> _renderedLabels = new();
        private NodifyEditor? _editor;
        private bool _isDirty = true;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionLabelsOverlay"/> class.
        /// </summary>
        public ConnectionLabelsOverlay()
        {
            IsHitTestVisible = false;
            ClipToBounds = false;
        }

        internal void MarkDirty() => _isDirty = true;

        /// <inheritdoc />
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _editor = this.FindAncestorOfType<NodifyEditor>();
            _isDirty = true;
            InvalidateVisual();
        }

        /// <inheritdoc />
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _editor = null;
            _renderedLabels.Clear();
            _isDirty = true;
            base.OnDetachedFromVisualTree(e);
        }

        /// <inheritdoc />
        protected override Size MeasureOverride(Size availableSize)
            => new Size(1d, 1d);

        private List<(BaseConnection Connection, ConnectionContainer? Container, FormattedText Text, Point Position, Rect Bounds, int ZIndex, int Order, double Opacity)> CollectLabelEntries(NodifyEditor editor)
        {
            var entries = new List<(BaseConnection Connection, ConnectionContainer? Container, FormattedText Text, Point Position, Rect Bounds, int ZIndex, int Order, double Opacity)>();
            if (editor.ConnectionsHost is not Control host)
            {
                return entries;
            }

            int order = 0;

            // Measure all labels in original connection order first (so overlap-avoidance dependencies stay deterministic),
            // then sort by ZIndex before drawing.
            foreach (var visual in host.GetVisualDescendants())
            {
                if (visual is not BaseConnection connection)
                {
                    continue;
                }

                if (!connection.IsVisible || string.IsNullOrEmpty(connection.Text))
                {
                    continue;
                }

                var container = connection.FindAncestorOfType<ConnectionContainer>();
                if (container is { IsVisible: false })
                {
                    continue;
                }

                int zIndex = Math.Max(container?.ZIndex ?? 0, connection.ZIndex);
                double opacity = connection.Opacity * (container?.Opacity ?? 1d);
                if (opacity <= 0d)
                {
                    continue;
                }

                if (connection.MeasureTextLabel() is { } label)
                {
                    var bounds = connection.ComputeTextLabelBounds(label.Text, label.Position);
                    entries.Add((connection, container, label.Text, label.Position, bounds, zIndex, order++, opacity));
                }
            }

            entries.Sort(static (a, b) =>
            {
                int cmp = a.ZIndex.CompareTo(b.ZIndex);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });

            return entries;
        }

        internal BaseConnection? GetTopmostLabelConnection(Point point)
        {
            var editor = _editor ?? this.FindAncestorOfType<NodifyEditor>();
            if (editor is not { ShouldRenderConnectionLabelsInOverlay: true })
            {
                return null;
            }

            if (_isDirty)
            {
                _renderedLabels.Clear();
                var entries = CollectLabelEntries(editor);
                for (int i = 0; i < entries.Count; i++)
                {
                    _renderedLabels.Add((entries[i].Connection, entries[i].Container, entries[i].Bounds));
                }

                _isDirty = false;
            }

            for (int i = _renderedLabels.Count - 1; i >= 0; i--)
            {
                var (connection, container, bounds) = _renderedLabels[i];
                if (!bounds.Contains(point))
                {
                    continue;
                }

                if (!connection.IsEffectivelyVisible || !connection.IsHitTestVisible)
                {
                    continue;
                }

                if (container is { IsHitTestVisible: false })
                {
                    continue;
                }

                return connection;
            }

            return null;
        }

        /// <inheritdoc />
        public override void Render(DrawingContext context)
        {
            var editor = _editor ?? this.FindAncestorOfType<NodifyEditor>();
            _renderedLabels.Clear();
            _isDirty = false;

            if (editor is not { ShouldRenderConnectionLabelsInOverlay: true })
            {
                return;
            }

            var entries = CollectLabelEntries(editor);
            if (entries.Count == 0)
            {
                return;
            }

            foreach (var (connection, container, text, position, bounds, _, _, opacity) in entries)
            {
                _renderedLabels.Add((connection, container, bounds));
                if (opacity < 1d)
                {
                    using (context.PushOpacity(opacity))
                    {
                        connection.DrawTextLabel(context, text, position);
                    }
                }
                else
                {
                    connection.DrawTextLabel(context, text, position);
                }
            }
        }
    }
}
