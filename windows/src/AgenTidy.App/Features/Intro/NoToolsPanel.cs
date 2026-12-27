using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Shown when the scan finds no agents, for example because someone only uses them in a browser.
public sealed partial class NoToolsPanel : LiveView
{
    public NoToolsPanel()
    {
        var scan = new PillButton("Scan Again", () => _ = Store.Scan(), PillButton.Look.Light, isLarge: true) { IsDefault = true }.Id("noTools.scan").Leading();
        Content = Ui.Column(Metrics.Large,
            new IntroHeading("No agents found", "Install one of these, then scan again. Agents you only use in a browser can’t be checked."),
            Ui.Column(Metrics.Small, [.. AITool.AllCases.Select(Row)]),
            scan
        );
        Loaded += (_, _) => scan.Focus(FocusState.Programmatic);
    }

    private static Border Row(AITool tool)
    {
        var get = new PillButton("Get", () => Shell.Open(tool.DownloadPage.AbsoluteUri), PillButton.Look.Glass, symbol: "arrow.up.right")
            .Named($"Get {tool.Name}").Tip(tool.DownloadPage.AbsoluteUri).Id($"noTools.get.{tool.RawValue}");
        var row = Ui.Card(new Row(13, new ToolBadge(tool, 34), Ui.Text(tool.Name, Fonts.ItemTitle, Palette.OnGreen(), Ui.SemiBold).Fill(), get), 18, new Thickness(14, 0, 11, 0), Palette.Glass(0.08));
        row.Height = 58;
        return row;
    }
}
