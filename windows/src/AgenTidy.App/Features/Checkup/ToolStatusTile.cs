using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// One tool, however many copies of it are installed. They share a setup, so problems are counted once.
public sealed partial class ToolStatusTile : LiveView
{
    private readonly List<(FrameworkElement Name, FrameworkElement Symbol)> places = [];

    public ToolStatusTile(AITool tool)
    {
        var status = Ui.Text("", 14).OneLine();
        Follow(() => Status(tool), text => status.Text = text);
        Follow(() => Store.OpenCount(tool) == 0 && IsKnownGood(tool), isGood => status.Foreground = isGood ? Palette.Mint : Palette.OnGreen(0.78));
        var installs = Ui.Line(Metrics.Medium);
        foreach (var install in Store.Installs(tool))
        {
            var name = Ui.Text(install.Place.Name, Fonts.Detail, Palette.OnGreen(0.65));
            // Narrow windows show a symbol instead of "Terminal" and "Desktop".
            var symbol = Icons.Icon(install.Place.Symbol, Fonts.Detail, Palette.OnGreen(0.65));
            symbol.Visibility = Visibility.Collapsed;
            places.Add((name, symbol));
            installs.Children.Add(Ui.Line(5, name, symbol, Ui.Text(install.Version ?? "—", Fonts.Detail, Palette.OnGreen(0.9)))
                .Tip(install.Place.Name).Named($"{install.Place.Name} {install.Version ?? "version unknown"}"));
        }
        Content = Ui.Card(Ui.Column(9,
            new Row(13, new ToolBadge(tool, 40), Ui.Column(0, Ui.Text(tool.Name, Fonts.ItemTitle, Palette.OnGreen(), Ui.SemiBold).OneLine(), status).Fill()),
            installs
        ).Middle(), 18, new Thickness(16, 0, 16, 0), Palette.Glass(0.08));
    }

    public void ShowPlaceNames(bool shows)
    {
        foreach (var (name, symbol) in places)
        {
            name.Visibility = shows ? Visibility.Visible : Visibility.Collapsed;
            symbol.Visibility = shows ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private static bool IsKnownGood(AITool tool) => Store.IsDemo ? Store.HasSetup : Store.HasRunAICheck && Store.RuleCount(tool) > 0;

    private static string Status(AITool tool)
    {
        if (Store.OpenCount(tool) is > 0 and var count) return $"{count} to fix";
        if (IsKnownGood(tool)) return "All good";
        if (Store.IsDemo) return "Nothing set up";
        return Store.RuleCount(tool) switch { 0 => "No rules", 1 => "1 rule file", var rules => $"{rules} rule files" };
    }
}
