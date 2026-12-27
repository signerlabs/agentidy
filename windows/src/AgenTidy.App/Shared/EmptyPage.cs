using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// A page with nothing in it yet: picture, title, a sentence or two, one button.
public sealed partial class EmptyPage : UserControl
{
    public EmptyPage(string art, string title, string message, FrameworkElement? actions = null)
    {
        IsTabStop = false;
        var text = Ui.Text(message, Fonts.Reading, Palette.Secondary).Spaced(26);
        text.TextAlignment = TextAlignment.Center;
        text.MaxWidth = 520;
        var heading = Ui.Heading(title, Fonts.PageTitle);
        heading.TextAlignment = TextAlignment.Center;
        if (actions is not null)
        {
            actions.HorizontalAlignment = HorizontalAlignment.Center;
            actions.Margin = new Thickness(0, Metrics.Small, 0, 0);
        }
        Content = Ui.Column(Metrics.Medium,
            new Picture(art, height: 170, blur: 36, drop: 14, opacity: 0.14).Pad(bottom: Metrics.Small),
            heading, text, actions
        ).Pad(Metrics.Page, Metrics.Page, Metrics.Page, Metrics.Page).Middle();
    }
}
