using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class SidebarRow : UserControl
{
    private readonly RadioButton button;
    private readonly TextBlock label;
    private readonly TextBlock number = Ui.Text("", 13, Palette.DeepGreen, Ui.SemiBold).Centered();
    private readonly Border badge;
    private readonly string title;
    private bool isHovered;

    public bool IsSelected { get; private set; }

    public SidebarRow(string symbol, string title, string id, Action open)
    {
        this.title = title;
        IsTabStop = false;
        label = Ui.Text(title, 15, Palette.OnGreen()).OneLine();
        badge = new Border { Child = number, Background = Palette.Mint, CornerRadius = new CornerRadius(10.5), MinWidth = 24, Height = 21, Padding = new Thickness(7, 0, 7, 0), Visibility = Visibility.Collapsed };
        var icon = Icons.Icon(symbol, 17, Palette.OnGreen());
        icon.Width = 24;
        button = new RadioButton
        {
            Style = (Style)Application.Current.Resources["BareChoice"], GroupName = "sidebar", Height = 42, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 0, 10, 0), Content = new Row(11, icon, label.Fill(), badge), HorizontalAlignment = HorizontalAlignment.Stretch
        }.Id(id).Named(title);
        // A click for the page that is already open, Checked for the arrow keys.
        button.Click += (_, _) => { if (IsSelected) open(); };
        button.Checked += (_, _) => { if (!IsSelected) open(); };
        button.PointerEntered += (_, _) => { isHovered = true; Paint(); };
        button.PointerExited += (_, _) => { isHovered = false; Paint(); };
        Content = button;
        Paint();
    }

    public void Select(bool selected)
    {
        // Set first, so that Checked knows this isn't the user.
        IsSelected = selected;
        button.IsChecked = selected;
        label.FontWeight = selected ? Ui.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        Paint();
    }

    public void TakeFocus() => button.Focus(FocusState.Programmatic);

    public void Show(int count)
    {
        number.Text = count.ToString();
        badge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        button.Named(count > 0 ? $"{title}, {count} to look at" : title);
    }

    private void Paint()
    {
        button.BorderBrush = IsSelected ? Palette.Edge : Palette.Clear;
        button.Background = Palette.Glass(IsSelected ? 0.15 : isHovered ? 0.07 : 0);
        ((UIElement)button.Content).Opacity = IsSelected || Palette.IsContrast ? 1 : 0.8;
    }
}
