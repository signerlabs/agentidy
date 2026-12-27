using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// One thing from a backup: what it is, where it goes, and for an MCP server the whole command.
public sealed partial class RestoreRow : UserControl
{
    /// <param name="keys">What the user types in, by the names of the keys.</param>
    public RestoreRow(RestoreEntry entry, bool isOn, Dictionary<string, string> keys, Action<bool> choose)
    {
        IsTabStop = false;
        var fields = entry.Item.Kind != AssetKind.Mcp || entry.Keys.Count == 0 ? null : Ui.Column(6, [.. entry.Keys.Select(name =>
            Fields.Secret(name, $"{name}, or leave it for later", keys.GetValueOrDefault(name, ""), text => keys[name] = text).Id($"restore.key.{name}"))]);
        void Show(bool isChosen) { if (fields is not null) fields.Visibility = isChosen ? Visibility.Visible : Visibility.Collapsed; }
        Show(isOn);
        var tick = Fields.Tick(null, entry.Item.Name, isOn, isChosen =>
        {
            Show(isChosen);
            choose(isChosen);
        }).Id($"restore.include.{entry.Item.Name}").Pad(top: -5);

        var name = new Row(Metrics.Small, [Ui.Text(entry.Item.Name, weight: Ui.Medium).OneLine(), .. entry.Item.Agents.Select(tool => new ToolBadge(tool, 20)),
            entry.State == RestoreEntry.Standing.Different ? new Tag("Replaces yours", Palette.Amber) : null]).Leading();
        Content = new Row(6, tick.Top(), (entry.Item.Kind == AssetKind.Mcp
            ? Ui.Column(6, name, Command(entry.Runs), fields)
            : Ui.Column(6, name, Ui.Code(entry.Place, Palette.Secondary).OneLine(), entry.Scripts.Count == 0 ? null : Ui.Text(Scripts(entry.Scripts), Fonts.Detail, Palette.Secondary))
        ).Fill().Top());
    }

    public static Border Command(string text) => Ui.Card(Ui.Code(text).Selectable(), 10, new Thickness(12, 9, 12, 9));

    private static string Scripts(IReadOnlyList<string> scripts) =>
        $"Has commands your agent may run: {scripts.Take(3).Listed()}{(scripts.Count > 3 ? $" and {scripts.Count - 3} more" : "")}";
}
