using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

public sealed partial class CatalogIcon : UserControl
{
    private static readonly Brush white = new SolidColorBrush(Microsoft.UI.Colors.White);

    public CatalogIcon(CatalogItem item, double size = 46)
    {
        IsTabStop = false;
        Content = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.26),
            Background = new SolidColorBrush(Palette.Rgb(item.Category switch
            {
                CatalogCategory.Writing => 0xE8830Cu,
                CatalogCategory.Design => 0xE0366Du,
                CatalogCategory.Data => 0x1E93A6u,
                CatalogCategory.Code => 0x5552CFu,
                _ => 0x1B72E0u
            })),
            Child = Icons.Icon(item.Kind.Symbol, size * 0.45, white).Centered()
        };
        this.Silent();
    }
}
