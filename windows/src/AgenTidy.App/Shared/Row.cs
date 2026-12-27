using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Views in a row, centered on each other. The one marked with Fill takes the room that is left.
public sealed partial class Row : Grid
{
    private static readonly DependencyProperty FillsProperty = DependencyProperty.RegisterAttached("Fills", typeof(bool), typeof(Row), new PropertyMetadata(false));

    public static void SetFills(FrameworkElement element, bool value) => element.SetValue(FillsProperty, value);

    /// Pushes what comes after it to the end.
    public static FrameworkElement Gap => new Border().Fill();

    public Row(double spacing, params FrameworkElement?[] children)
    {
        ColumnSpacing = spacing;
        foreach (var child in children)
        {
            if (child is null) continue;
            var fills = (bool)child.GetValue(FillsProperty);
            SetColumn(child, ColumnDefinitions.Count);
            ColumnDefinitions.Add(new ColumnDefinition { Width = fills ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            if (child.VerticalAlignment == VerticalAlignment.Stretch) child.VerticalAlignment = VerticalAlignment.Center;
            Children.Add(child);
        }
    }
}
