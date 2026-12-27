using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// The big title on the green screens, with a sentence or two under it.
public sealed partial class IntroHeading : UserControl
{
    public IntroHeading(string title, string subtitle)
    {
        IsTabStop = false;
        var text = Ui.Text(subtitle, Fonts.Reading, Palette.OnGreen(0.82)).Spaced(26);
        text.MaxWidth = 440;
        Content = Ui.Column(12, Ui.Heading(title, Fonts.Hero, Palette.OnGreen()), text.Leading());
    }
}
