using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class SidebarStatusRow : UserControl
{
    public SidebarStatusRow(string symbol, string title, string? detail)
    {
        IsTabStop = false;
        var icon = Icons.Icon(symbol, 17, Palette.Mint);
        icon.Width = 24;
        var row = new Border
        {
            Height = 48, Padding = new Thickness(11, 0, 11, 0), CornerRadius = new CornerRadius(8), Background = Palette.Glass(0),
            Child = new Row(11, icon, Ui.Column(1,
                Ui.Text(title, 14, Palette.OnGreen(), Ui.Medium).OneLine(),
                detail is null ? null : Ui.Text(detail, 12, Palette.OnGreen(0.7)).OneLine()
            ).Fill())
        };
        row.PointerEntered += (_, _) => row.Background = Palette.Glass(0.07);
        row.PointerExited += (_, _) => row.Background = Palette.Glass(0);
        Content = row;
    }
}
