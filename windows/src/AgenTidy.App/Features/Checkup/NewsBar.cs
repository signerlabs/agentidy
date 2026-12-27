using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// One line about something the maker of an agent changed, until the user has seen it.
public sealed partial class NewsBar : UserControl
{
    public NewsBar(Guidance.News item, int more)
    {
        IsTabStop = false;
        var read = Ui.TextButton("Read", Palette.Mint, () => Shell.Open(item.Url.AbsoluteUri), Ui.Medium).Tip(item.Url.AbsoluteUri).Id("news.read");
        var dismiss = new Button { Style = (Style)Application.Current.Resources["BareButton"], Width = 28, Height = 28, Content = Icons.Icon(more > 0 ? "chevron.right" : "xmark", 12, Palette.OnGreen(0.75)).Centered() }
            .Named(more > 0 ? "Next" : "Dismiss").Tip(more > 0 ? "Next" : "Dismiss").Id("news.dismiss");
        dismiss.Click += (_, _) => App.Store.Dismiss(item);
        var bar = Ui.Card(new Row(11,
            item.Agents.Count > 0 ? new ToolBadge(item.Agents.First(), 26) : null,
            Ui.Text(item.Title, brush: Palette.OnGreen(), weight: Ui.Medium).OneLine(),
            Ui.Text(item.Summary, brush: Palette.OnGreen(0.72)).OneLine().Tip(item.Summary).Fill(),
            read, dismiss
        ), padding: new Thickness(12, 0, 8, 0), background: Palette.Glass(0.08));
        bar.Height = 44;
        Content = bar;
    }
}
