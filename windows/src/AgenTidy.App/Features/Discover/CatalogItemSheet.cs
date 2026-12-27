using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class CatalogItemSheet : LiveView
{
    private readonly CatalogItem item;
    private ToolSet chosen;

    public CatalogItemSheet(CatalogItem item)
    {
        this.item = item;
        var isInstalled = !Store.InstalledTools(item).IsEmpty;
        chosen = isInstalled ? Store.InstalledTools(item) : ToolSet.Of(item.Tools.Where(CanInstall));
        static void Close() => Store.Sheet = null;

        var install = new PillButton("Install", () => _ = Store.Install(item, chosen), PillButton.Look.Primary) { IsDefault = true }.Id("item.install");
        Follow(() => chosen.IsEmpty, isEmpty => install.IsEnabled = !isEmpty);
        Content = new SheetFrame(item.Name, item.Summary,
            Ui.Column(Metrics.Large,
                item.Reason is null ? null : Ui.Label("sparkles", item.Reason, Palette.Link),
                Ui.Column(6, [Title(isInstalled ? "Installed in" : "Install in"), .. AITool.AllCases.Select(tool => Tick(tool, isInstalled))]),
                Ui.Column(Metrics.Small, [
                    Title("What it can do on this PC"),
                    .. item.Runs.Count == 0
                        ? new UIElement[] { Ui.Text("It’s only text for your agent to follow. It doesn’t run any program by itself.") }
                        : [.. item.Access.Select(access => Ui.Label("arrow.turn.down.right", access)), Ui.Text("It runs this command:").Pad(top: 2), .. item.Runs.Select(RestoreRow.Command)]
                ]),
                Ui.Text($"{item.Kind.Name} by {item.Publisher}. Version {item.Version}, {item.License} license.", Fonts.Detail, Palette.Secondary)),
            isInstalled ? new PillButton("Remove", () => Store.Uninstall(item), isDestructive: true).Id("item.remove") : null,
            isInstalled ? [new PillButton("Done", Close, PillButton.Look.Primary) { IsDefault = true, IsCancel = true }] : [install, new PillButton("Cancel", Close) { IsCancel = true }]);
    }

    private static TextBlock Title(string text) => Ui.Heading(text, Fonts.ItemTitle, weight: Ui.SemiBold);

    private CheckBox Tick(AITool tool, bool isInstalled)
    {
        var note = !item.Tools.Contains(tool) ? "Not supported" : !Store.FoundTools.Contains(tool) ? "Not on this PC" : null;
        var tick = Fields.Tick(Ui.Line(Metrics.Small, new ToolBadge(tool, 26), Ui.Text(tool.Name).Middle(), note is null ? null : Ui.Text(note, brush: Palette.Secondary).Middle()), tool.Name, chosen.Contains(tool), isOn =>
        {
            chosen = isOn ? chosen.With([tool]) : chosen.Without([tool]);
            Refresh();
        }).Id($"item.tool.{tool.RawValue}");
        tick.IsEnabled = !isInstalled && CanInstall(tool);
        return tick;
    }

    private bool CanInstall(AITool tool) => item.Tools.Contains(tool) && Store.FoundTools.Contains(tool);
}
