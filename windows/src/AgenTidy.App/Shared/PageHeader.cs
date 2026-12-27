using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class PageHeader : UserControl
{
    public PageHeader(string title, FrameworkElement? subtitle, FrameworkElement? accessory = null)
    {
        IsTabStop = false;
        Content = new Row(Metrics.Medium,
            Ui.Column(Metrics.Tiny, Ui.Heading(title, Fonts.PageTitle), subtitle).Fill().Top(),
            accessory?.Top()
        ).Pad(Metrics.Page, 24, Metrics.Page, Metrics.Medium);
    }

    public PageHeader(string title, string? subtitle = null, FrameworkElement? accessory = null) : this(title, subtitle is null ? null : Ui.Text(subtitle, brush: Palette.Secondary), accessory) { }
}
