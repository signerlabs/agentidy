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
    /// What the ticked fixes do when they are made one after the other, once that is worked out: the
    /// share of each, with the option it was worked out for, and all of them together.
    private (Dictionary<string, (string Option, ContextEffect? Effect)> Shares, ContextEffect? Joint)? worked;
    /// Set once the fixes are made. The sheet then shows how they turned out.
    private (int Count, IReadOnlyList<ContextEffect> Effects, ChangeProblem? Problem, IReadOnlyList<ContextLoad> Before, IReadOnlyList<LoadChange> Planned)? made;
    /// Goes up each time the ticked fixes are worked out, so that only the latest answer is used.
    private int round;

    public FixAllSheet(IReadOnlyList<Finding> findings)
    {
        this.findings = [.. findings];
        opened = [.. findings.Where(finding => !finding.IsClearCut || finding.NeedsDecision || findings.Count == 1).Select(finding => finding.Id)];
        Content = Part(() => made is not null, _ => made is { } done ? new FixedStep(done.Count, done.Effects, done.Problem, done.Before, done.Planned) : Sheet());
    }

    private SheetFrame Sheet()
    {
        var isOne = findings.Count == 1;
        var fix = new PillButton("Fix", Fix, PillButton.Look.Primary) { IsDefault = true }.Id("fixAll.confirm");
        Follow(() => Included.Count, count =>
        {
            fix.IsEnabled = count > 0;
            fix.Title = isOne ? "Fix" : $"Fix {count}";
        });
        Follow(() => Key(Included, finding => $"{finding.Id}\n{OptionKey(finding)}"), _ => Work());
        return new SheetFrame(
            isOne ? "Fix this?" : $"Fix {findings.Count} things?",
            isOne ? "AgenTidy does it for you." : "AgenTidy changes the files for you. Untick what you’d rather keep.",
            Ui.Column(Metrics.Medium,
                Part(() => Lines.Count > 0, hasLines => hasLines ? Summary() : null),
                Ui.Column(14, [.. findings.SelectMany<Finding, UIElement>(finding => [Row(finding), Part(() => (IsOpen: opened.Contains(finding.Id), Option(finding)?.Id), key => key.IsOpen ? Plan(finding) : null)])])),
            Ui.Label("arrow.uturn.backward", "Undo anytime", Palette.Secondary),
            [fix, new PillButton("Cancel", () => Store.Sheet = null) { IsCancel = true }]);
    }

    private List<Finding> Included => [.. findings.Where(finding => !leftOut.Contains(finding.Id) && ReadyOption(finding) is not null)];

    /// What the agents read now, and what they would with the fixes that are ticked. Each fix on its
    /// own is added up until all of them have been worked out together.
    private IReadOnlyList<LoadChange> Lines
    {
        get
        {
            var before = Store.Loads();
            var effect = worked is { } done ? done.Joint : ContextEffect.Joining([.. Included.Select(finding => ReadyOption(finding)?.Effect).OfType<ContextEffect>()]);
            return LoadChange.Lines(Store.Shown(before), Store.Shown(before.Applying(effect?.Changes ?? [])));
        }
    }

    /// Follows the ticks, so the user sees what each fix adds or takes away.
    private Border Summary()
    {
        var chart = new LoadChart("What your agents read", Lines);
        Follow(() => LoadChart.Key(Lines), _ => chart.Show(Lines));
        var gains = Part(() => Included.Count(finding => Effect(finding)?.Gain is not null), count => count == 0 ? null
            : Ui.Ticked(count == 1 ? "1 fix lets an agent read or use something it couldn’t." : $"{count} fixes let an agent read or use something it couldn’t."));
        var basis = Live(Ui.Text("", Fonts.Detail, Palette.Secondary), () => LoadChart.Basis(Lines));
        return Ui.Card(Ui.Column(12, chart, gains, basis), padding: new Thickness(Metrics.Medium));
    }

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
        var opener = new OpenerButton(new Row(13, new KindIcon(finding.Kind), Ui.Column(2, Ui.Text(finding.Title, weight: Ui.Medium).OneLine(), detail).Fill(), Part(() => Effect(finding), SizeChange)), () =>
        {
            if (!opened.Remove(finding.Id)) opened.Add(finding.Id);
            Refresh();
        }).Id($"fixAll.row.{finding.Id}").Named($"Changes for {finding.Title}");
        Follow(() => opened.Contains(finding.Id), opener.Show);
        return new Row(10, include, opener.Fill());
    }

    /// What a fix does to what is read with every request, agent by agent.
    private StackPanel? SizeChange(ContextEffect? effect)
    {
        if (effect is null) return null;
        var changes = Store.Shown(effect.EveryRequest);
        return Ui.Line(8, [
            changes.Count > 0 ? null : Ui.Text(effect.Changes.Count == 0 ? "Same size" : "About the same size", Fonts.Detail, Palette.Secondary),
            .. changes.Select(change => Ui.Line(4, new ToolBadge(change.Tool, 16), Ui.Text(change.SignedText, Fonts.Detail, Palette.Secondary).Middle()))
        ]).Tip("Tokens read with every request. For several projects, the one where that changes most.");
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

    /// Tells the fix that is chosen for a problem from any other, with what was typed for it.
    private string OptionKey(Finding finding) => $"{Option(finding)?.Id}\n{typed.GetValueOrDefault(finding.Id, "")}";

    /// What a fix does to what the agents read: its share when it is made along with the others that
    /// are ticked, once that is worked out. Until then, what it would do alone.
    private ContextEffect? Effect(Finding finding)
    {
        if (worked is { } done && done.Shares.TryGetValue(finding.Id, out var share) && share.Option == OptionKey(finding)) return share.Effect;
        return (ReadyOption(finding) ?? Option(finding))?.Effect;
    }

    /// Works out what the ticked fixes do when they are made one after the other.
    private async void Work()
    {
        var mine = ++round;
        List<(string Finding, string Key, FixOption Option)> fixes = [.. Included.Select(finding => (finding.Id, OptionKey(finding), ReadyOption(finding)!))];
        var effects = await Store.EffectsAsync([.. fixes.Select(fix => fix.Option)]);
        // The ticks changed while this was worked out, or the fixes are made.
        if (mine != round || made is not null) return;
        Dictionary<string, (string Option, ContextEffect? Effect)> shares = [];
        foreach (var (fix, effect) in fixes.Zip(effects.Each)) shares.TryAdd(fix.Finding, (fix.Key, effect));
        worked = (shares, effects.Joint);
        Refresh();
    }

    private void Fix()
    {
        // Noted as planned is what the user saw here: each fix, made along with the others.
        List<(Finding Finding, FixOption Option)> choices = [.. Included.Select(finding => (finding, ReadyOption(finding)! with { Effect = Effect(finding) }))];
        var before = Store.Loads();
        var planned = Lines;
        var problem = Store.Fix(choices, closingSheet: false);
        if (Store.Sheet is null) return;
        // Where nothing the agents read is counted and all went well, there is nothing more to show.
        List<ContextEffect> effects = [.. choices.Select(choice => Store.MadeEffect(choice.Finding.Id)).OfType<ContextEffect>()];
        if (effects.Count == 0 && problem is null)
        {
            Store.Sheet = null;
            return;
        }
        made = (choices.Count(choice => !Store.StateOf(choice.Finding).IsOpen), effects, problem, before, planned);
        Refresh();
    }
}
