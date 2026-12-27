using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class DiffView : UserControl
{
    public DiffView(FileChange change)
    {
        IsTabStop = false;
        var lines = Ui.Column(0, [.. change.Lines.Select(line => new DiffLineRow(line))]);
        lines.Margin = new Thickness(0, Metrics.Small, 0, Metrics.Small);
        Content = Ui.Card(Ui.Column(0,
            Ui.Code(change.Path, Palette.Secondary).Selectable().Pad(Metrics.Medium, 11, Metrics.Medium, 11),
            new Border { Height = 1, Background = Palette.Line },
            lines
        ));
    }
}
