using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace AgenTidy.App;

/// An answer on the green window. Works for one choice or several.
public sealed partial class ChoicePill : ToggleButton
{
    private readonly string title;
    private bool isHovered;

    public ChoicePill(string title, Action choose)
    {
        this.title = title;
        Style = (Style)Application.Current.Resources["BareToggle"];
        Height = 42;
        this.RoundEnds(radius => CornerRadius = radius);
        BorderBrush = Palette.Edge;
        BorderThickness = new Thickness(1);
        Click += (_, _) => choose();
        PointerEntered += (_, _) => { isHovered = true; Paint(); };
        PointerExited += (_, _) => { isHovered = false; Paint(); };
        this.Id($"firstSetup.{title}").Named(title);
    }

    public void Show(bool isOn)
    {
        IsChecked = isOn;
        var brush = isOn ? Palette.DeepGreen : Palette.OnGreen();
        Content = Ui.Line(7, isOn ? Icons.Icon("checkmark", 14, brush) : null, Ui.Text(title, 16, brush, Ui.Medium).Middle()).Centered().Pad(16, 0, 16);
        Paint();
    }

    private void Paint() => Background = IsChecked == true ? Palette.Mint : Palette.Glass(isHovered ? 0.19 : 0.11);
}
