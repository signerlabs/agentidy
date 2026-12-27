using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace AgenTidy.App;

/// A row that opens and closes what is under it.
public sealed partial class OpenerButton : ToggleButton
{
    private readonly FrameworkElement arrow = Icons.Icon("chevron.right", 12, Palette.Secondary);

    public OpenerButton(FrameworkElement label, Action click)
    {
        Style = (Style)Application.Current.Resources["BareToggle"];
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        CornerRadius = new CornerRadius(6);
        BorderThickness = new Thickness(0);
        Content = new Row(13, label.Fill(), arrow.Pad(right: 4));
        Click += (_, _) => click();
    }

    public void Show(bool isOpen)
    {
        IsChecked = isOpen;
        AutomationProperties.SetItemStatus(this, isOpen ? "Open" : "Closed");
        Motion.Glide(Motion.Transform(arrow), 0.2, null, ("Rotation", isOpen ? 90 : 0));
    }
}
