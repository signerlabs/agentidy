using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Shows everything that would change, then changes it all with one click.
public sealed partial class FixAllSheet : LiveView
{
    /// Stays as it was when the sheet opened: the user agrees to what is on screen.
    private readonly IReadOnlyList<Finding> findings;
    private readonly HashSet<string> leftOut = [];
    /// The ones whose changes are shown.
    private readonly HashSet<string> opened;
    /// Where there is more than one way to fix it, and the first isn't the one the user wants.
    private readonly Dictionary<string, string> chosen = [];
    /// What the user typed where a fix needs it. Without it that one stays as it is.
    private readonly Dictionary<string, string> typed = [];

    public FixAllSheet(IReadOnlyList<Finding> findings)
    {
        this.findings = [.. findings];
        opened = [.. findings.Where(finding => !finding.IsClearCut || finding.NeedsDecision || findings.Count == 1).Select(finding => finding.Id)];
        var isOne = findings.Count == 1;
        var fix = new PillButton("Fix", () => Store.Fix([.. Included.Select(finding => (finding, ReadyOption(finding)!))]), PillButton.Look.Primary) { IsDefault = true }.Id("fixAll.confirm");
        Follow(() => Included.Count, count =>
        {
            fix.IsEnabled = count > 0;
            fix.Title = isOne ? "Fix" : $"Fix {count}";
        });
        Content = new SheetFrame(
            isOne ? "Fix this?" : $"Fix {findings.Count} things?",
            isOne ? "AgenTidy does it for you." : "AgenTidy changes the files for you. Untick what you’d rather keep.",
            Ui.Column(14, [.. findings.SelectMany<Finding, UIElement>(finding => [Row(finding), Part(() => (IsOpen: opened.Contains(finding.Id), Option(finding)?.Id), key => key.IsOpen ? Plan(finding) : null)])]),
            Ui.Label("arrow.uturn.backward", "Undo anytime", Palette.Secondary),
            [fix, new PillButton("Cancel", () => Store.Sheet = null) { IsCancel = true }]);
    }

    private List<Finding> Included => [.. findings.Where(finding => !leftOut.Contains(finding.Id) && ReadyOption(finding) is not null)];

    private Row Row(Finding finding)
    {
        CheckBox? include = null;
        if (findings.Count > 1)
        {
            include = new CheckBox { MinWidth = 0, Padding = new Thickness(0) }.Id($"fixAll.include.{finding.Id}").Named(finding.Title);
            include.Click += (_, _) =>
            {
                if (include.IsChecked == true) leftOut.Remove(finding.Id); else leftOut.Add(finding.Id);
                Refresh();
            };
            Follow(() => ReadyOption(finding) is not null, isReady => include.IsEnabled = isReady);
            Follow(() => Included.Contains(finding), isIncluded => include.IsChecked = isIncluded);
        }
        var detail = Live(Ui.Text("", brush: Palette.Secondary).OneLine(), () => Option(finding)?.Title ?? "");
        var opener = new OpenerButton(new Row(13, new KindIcon(finding.Kind), Ui.Column(2, Ui.Text(finding.Title, weight: Ui.Medium).OneLine(), detail).Fill()), () =>
        {
            if (!opened.Remove(finding.Id)) opened.Add(finding.Id);
            Refresh();
        }).Id($"fixAll.row.{finding.Id}").Named($"Changes for {finding.Title}");
        Follow(() => opened.Contains(finding.Id), opener.Show);
        return new Row(10, include, opener.Fill());
    }

    private StackPanel Plan(Finding finding)
    {
        var option = Option(finding);
        return Ui.Column(10, [
            .. finding.NeedsDecision ? finding.Options.Select(each =>
            {
                var row = new FixOptionRow(each, $"fix all {finding.Id}", isLocked: false, isOneOfSeveral: false, () =>
                {
                    chosen[finding.Id] = each.Id;
                    Refresh();
                });
                row.Show(each.Id == option?.Id);
                return row;
            }) : [],
            option?.Input is { } input ? new FixInputField(input, typed.GetValueOrDefault(finding.Id, ""), text =>
            {
                typed[finding.Id] = text;
                Refresh();
            }) : null,
            .. (option?.Changes ?? []).Select(change => new DiffView(change))]);
    }

    private FixOption? Option(Finding finding) => finding.Options.FirstOrDefault(option => option.Id == chosen.GetValueOrDefault(finding.Id)) ?? finding.Options.FirstOrDefault();

    private FixOption? ReadyOption(Finding finding)
    {
        if (Option(finding) is not { Input: not null } option) return Option(finding);
        var text = typed.GetValueOrDefault(finding.Id, "");
        return string.IsNullOrWhiteSpace(text) ? null : option.Filled(text);
    }
}
