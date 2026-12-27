using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace AgenTidy.App;

/// A radio button, or a tick when others can be chosen as well. The whole card can be clicked.
public sealed partial class FixOptionRow : UserControl
{
    private readonly Border card;
    private readonly ToggleButton button;

    public FixOptionRow(FixOption option, string group, bool isLocked, bool isOneOfSeveral, Action choose)
    {
        IsTabStop = false;
        var title = Ui.Text(option.Title, weight: Ui.Medium);
        button = isOneOfSeveral ? new CheckBox { Content = title } : new RadioButton { Content = title, GroupName = group };
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.MinWidth = 0;
        button.Margin = new Thickness(0, 4, 0, 4);
        button.Padding = new Thickness(10, 7, 0, 5);
        button.IsEnabled = !isLocked;
        button.Id($"finding.option.{option.Id}").Named(option.Title);
        button.Click += (_, _) => choose();
        card = Ui.Card(button, padding: new Thickness(Metrics.Medium, 6, Metrics.Medium, 6));
        card.Tapped += (_, args) =>
        {
            if (args.Handled || isLocked) return;
            button.Focus(FocusState.Pointer);
            choose();
        };
        button.Tapped += (_, args) => args.Handled = true;
        // The arrow keys check a radio button without a click.
        if (!isOneOfSeveral) button.Checked += (_, _) => { if (button.FocusState == FocusState.Keyboard) choose(); };
        Content = card;
    }

    public void Show(bool isChosen)
    {
        button.IsChecked = isChosen;
        card.Background = isChosen ? Palette.TintFill : Palette.Card;
    }
}
