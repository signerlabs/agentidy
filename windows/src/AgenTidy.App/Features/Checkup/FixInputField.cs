using AgenTidy.Core;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// For a fix that needs a key only the user has.
public sealed partial class FixInputField : UserControl
{
    public FixInputField(FixInput input, string text, Action<string> changed)
    {
        IsTabStop = false;
        Content = Ui.Column(6,
            Fields.Secret(input.Name, input.Name, text, changed).Id($"fix.input.{input.Name}"),
            Ui.Text("Goes into the file below, and nowhere else.", Fonts.Detail, Palette.Secondary));
    }
}
