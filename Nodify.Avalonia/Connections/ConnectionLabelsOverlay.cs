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
        private NodifyEditor? _editor;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionLabelsOverlay"/> class.
        /// </summary>
        public ConnectionLabelsOverlay()
        {
            IsHitTestVisible = false;
            ClipToBounds = false;
        }

        /// <inheritdoc />
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _editor = this.FindAncestorOfType<NodifyEditor>();
            InvalidateVisual();
        }

        /// <inheritdoc />
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _editor = null;
            base.OnDetachedFromVisualTree(e);
        }

        /// <inheritdoc />
        protected override Size MeasureOverride(Size availableSize)
            => new Size(1d, 1d);

        /// <inheritdoc />
        public override void Render(DrawingContext context)
        {
            var editor = _editor ?? this.FindAncestorOfType<NodifyEditor>();
            if (editor is not { ShouldRenderConnectionLabelsInOverlay: true } || editor.ConnectionsHost is not Control host)
            {
                return;
            }

            var entries = new List<(BaseConnection Connection, FormattedText Text, Point Position, int ZIndex, int Order, double Opacity)>();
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
                    entries.Add((connection, label.Text, label.Position, zIndex, order++, opacity));
                }
            }

            if (entries.Count == 0)
            {
                return;
            }

            entries.Sort(static (a, b) =>
            {
                int cmp = a.ZIndex.CompareTo(b.ZIndex);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });

            foreach (var (connection, text, position, _, _, opacity) in entries)
            {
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
