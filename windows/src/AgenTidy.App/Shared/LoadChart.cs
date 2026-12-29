using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// What agents read before and after a change: one line for each agent and each time it reads.
public sealed partial class LoadChart : UserControl
{
    private const string RequestHelp = "A request is each time an agent calls its model. One conversation makes many.";

    private readonly string afterTitle;
    private readonly Grid grid = new()
    {
        ColumnSpacing = 12, RowSpacing = 8,
        ColumnDefinitions = { new() { Width = GridLength.Auto }, new() { Width = GridLength.Auto }, new(), new() { Width = GridLength.Auto } }
    };
    /// How long the bars of each line are, so that they move from there when the numbers change.
    private Dictionary<string, (double Before, double After)> shares = [];

    /// With many lines, only the ones that change most are there until the user asks for the rest.
    private readonly Button all;
    private IReadOnlyList<LoadChange> lines = [];
    private bool showsAll;

    /// `afterTitle` is what the second bar is called: "After" for a plan, "Now" once it is done.
    public LoadChart(string? title, IReadOnlyList<LoadChange> lines, string afterTitle = "After")
    {
        IsTabStop = false;
        this.afterTitle = afterTitle;
        var top = new Row(14, title is null ? null : Ui.Text(title, weight: Ui.SemiBold), Row.Gap, Legend("Before", Palette.Faint), Legend(afterTitle, Palette.Tint));
        all = Ui.TextButton("Show fewer", Palette.Tint, () =>
        {
            showsAll = !showsAll;
            Show(this.lines);
        }).Id("loadChart.all");
        all.HorizontalAlignment = HorizontalAlignment.Left;
        Content = Ui.Column(12, top, grid, all);
        Show(lines);
    }

    /// Draws other numbers in place.
    public void Show(IReadOnlyList<LoadChange> lines)
    {
        this.lines = lines;
        var shown = showsAll ? lines : LoadChange.Largest(lines);
        all.Visibility = lines.Count > LoadChange.MostShown ? Visibility.Visible : Visibility.Collapsed;
        all.Retitle(showsAll ? "Show fewer" : $"Show all {lines.Count} lines");
        // One scale for all the lines, so the bars can be compared with each other.
        var largest = (double)lines.Select(line => Math.Max(line.Before.Tokens, line.After.Tokens)).Append(1).Max();
        Dictionary<string, (double Before, double After)> last = shares;
        shares = [];
        grid.Children.Clear();
        grid.RowDefinitions.Clear();
        foreach (var line in shown)
        {
            var row = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var share = (Before: line.Before.Tokens / largest, After: line.After.Tokens / largest);
            (double Before, double After)? old = last.TryGetValue(line.Id, out var was) ? was : null;
            shares[line.Id] = share;

            // Once for each agent.
            if (ReferenceEquals(shown.First(one => one.After.Tool == line.After.Tool), line)) Add(new ToolBadge(line.After.Tool, 20).Silent(), row, 0);
            // Read out as the whole line. The bars and numbers beside it say the same.
            var title = Ui.Text(line.After.Scope.Title).Tip(RequestHelp)
                .Named($"{line.After.Tool.Name}, {line.After.Scope.Title}: {line.Before.Text} tokens before, {line.After.Text} {afterTitle.ToLowerInvariant()}");
            title.MaxWidth = 240;
            Add(title, row, 1);
            Add(Ui.Column(3,
                new LoadBar(share.Before, Palette.Faint, 6, old?.Before),
                // Paler for what isn't in every request.
                new LoadBar(share.After, Palette.Tint, 6, old?.After) { Opacity = line.After.Scope is LoadScope.WhenUsed ? 0.45 : 1 }), row, 2);
            var numbers = Ui.Line(5,
                Ui.Text(line.Before.Text, brush: Palette.Secondary).Silent(),
                Icons.Icon("arrow.right", 10, Palette.Faint),
                Ui.Text(line.After.Text, weight: Ui.Medium).Silent());
            numbers.HorizontalAlignment = HorizontalAlignment.Right;
            Add(numbers, row, 3);
        }
    }

    private void Add(FrameworkElement view, int row, int column)
    {
        Grid.SetRow(view, row);
        Grid.SetColumn(view, column);
        grid.Children.Add(view.Middle());
    }

    private static StackPanel Legend(string title, Brush color) => Ui.Line(6,
        new Border { Width = 14, Height = 6, CornerRadius = new CornerRadius(3), Background = color, VerticalAlignment = VerticalAlignment.Center },
        Ui.Text(title, Fonts.Detail, Palette.Secondary).Silent());

    /// Differs whenever the chart would. Lists don't compare by what is in them.
    public static string Key(IReadOnlyList<LoadChange> lines) => string.Join('\n', lines.Select(line => $"{line.Id} {line.Before.Text} {line.After.Text}"));

    /// Where the numbers come from, in a sentence to put under the chart.
    public static string Basis(IReadOnlyList<LoadChange> lines)
    {
        List<AITool> tools = [.. AITool.AllCases.Where(tool => lines.Any(line => line.After.Tool == tool))];
        List<AITool> estimated = [.. tools.Where(tool => lines.Any(line => line.After.Tool == tool && line.After.IsEstimate))];
        List<AITool> counted = [.. tools.Except(estimated)];
        var makers = counted.Select(tool => tool.Provider.Company).Listed();
        if (estimated.Count == 0) return $"In tokens, counted by {makers}.";
        var basis = counted.Count == 0
            ? "In tokens, estimated on this PC from your rules and skills."
            : $"In tokens. {counted.Select(tool => tool.Name).Listed()} is counted by {makers}. ~ is an estimate made on this PC.";
        // How close an estimate comes was measured against the makers' own counts, where they could be had.
        var unmeasured = estimated.Where(tool => !TokenEstimate.IsChecked(tool)).Select(tool => tool.Name).Listed();
        var margin = $"An estimate is usually within {TokenEstimate.Margin}% of the maker’s own count.";
        if (unmeasured.Length == 0) return $"{basis} {margin}";
        if (unmeasured == estimated.Select(tool => tool.Name).Listed()) return $"{basis} How close that comes for {unmeasured} hasn’t been measured yet.";
        return $"{basis} {margin} For {unmeasured} that hasn’t been measured yet.";
    }
}
