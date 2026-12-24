using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Nodify.Avalonia
{
    /// <summary>
    /// Represents a single node inside a <see cref="Minimap"/>.
    /// </summary>
    public class MinimapItem : ContentControl
    {
        /// <summary>
        /// Gets or sets the location of this <see cref="MinimapItem"/> inside the <see cref="Minimap"/>.
        /// </summary>
        public static readonly StyledProperty<Point> LocationProperty =
            ItemContainer.LocationProperty.AddOwner<MinimapItem>(
                new StyledPropertyMetadata<Point>(default, BindingMode.TwoWay));

        /// <summary>
        /// Gets or sets the location of this <see cref="MinimapItem"/> in graph space.
        /// </summary>
        public Point Location
        {
            get => (Point)GetValue(LocationProperty);
            set => SetValue(LocationProperty, value);
        }

        static MinimapItem()
        {
            // Invalidate MinimapPanel's measure & arrange when Location changes.
            // MinimapItem's logical Parent is Minimap (ItemsControl), while its visual parent is MinimapPanel.
            LocationProperty.Changed.AddClassHandler<MinimapItem>(static (item, _) =>
            {
                if (item.GetVisualParent() is Layoutable visualParent)
                {
                    visualParent.InvalidateMeasure();
                    visualParent.InvalidateArrange();
                }
                else if (item.Parent is Layoutable logicalParent)
                {
                    logicalParent.InvalidateMeasure();
                }
            });
        }
    }
}
