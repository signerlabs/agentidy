using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class EvidenceRow : UserControl
{
    public EvidenceRow(Evidence evidence)
    {
        IsTabStop = false;
        FrameworkElement icon = evidence.Tool is { } tool ? new ToolBadge(tool, 26) : Icons.Icon("text.page", 18, Palette.Secondary);
        Content = Ui.Card(new Row(13,
            Ui.Layers(icon.Centered()).Sized(26, 26).Top(),
            Ui.Column(6, Ui.Text(evidence.Quote).Spaced(22).Selectable(), Ui.Code(evidence.Location, Palette.Secondary).Selectable()).Pad(top: 2).Fill().Top()
        ), padding: new Thickness(Metrics.Medium));
    }
}
