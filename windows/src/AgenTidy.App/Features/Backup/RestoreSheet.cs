using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Brings a backup to this PC: let in, choose, restore, then what is left to do.
public sealed partial class RestoreSheet : LiveView
{
    private enum Phase { Loading, Approval, Choose, Working, Done }

    /// Null for the newest one.
    private readonly BackupStatus.Saved? chosenBackup;
    private readonly HashSet<string> chosen = [];
    private readonly Dictionary<string, Dictionary<string, string>> keys = [];
    private Phase phase = Phase.Loading;
    private RestorePlan? plan;
    private IReadOnlyList<RestoreTodo> todos = [];
    private string? problem;

    public RestoreSheet(BackupStatus.Saved? backup)
    {
        chosenBackup = backup;
        Content = Part(() => (phase, Problem: phase == Phase.Loading ? problem : null), key => key.phase switch
        {
            Phase.Loading => Waiting("Getting your setup…"),
            Phase.Approval => new ApprovalStep(Backup?.Device ?? "your other computer", () => { phase = Phase.Loading; Load(); }),
            Phase.Choose => Choose(),
            Phase.Working => Waiting("Restoring…"),
            _ => Done()
        });
        Load();
    }

    private BackupStatus.Saved? Backup => chosenBackup ?? Store.Cloud?.Latest;
    private IReadOnlyList<RestoreEntry> Entries => plan?.Entries ?? [];

    // MARK: Loading

    private Grid Waiting(string title)
    {
        var text = Ui.Text(problem ?? "").Id("restore.problem");
        text.TextAlignment = TextAlignment.Center;
        return Ui.Layers((problem is null
            ? Ui.Column(Metrics.Medium, Ui.Spinner(32).Centered(), Ui.Text(title, Fonts.SectionTitle, weight: Ui.SemiBold))
            : Ui.Column(Metrics.Medium, text, Ui.Line(Metrics.Small,
                new PillButton("Try Again", Load, PillButton.Look.Primary) { IsDefault = true }.Id("restore.retry"),
                new PillButton("Cancel", () => Store.Sheet = null) { IsCancel = true }).Centered())
        ).Centered().Pad(28, 28, 28, 28)).Sized(580, 260);
    }

    private async void Load()
    {
        problem = null;
        Refresh();
        if (Store.Cloud is not { } cloud) return;
        await cloud.LoadAsync();
        if (cloud.Problem is { } failure) problem = failure.Message;
        else if (cloud.NeedsApproval) phase = Phase.Approval;
        else if (Backup is not { } backup) problem = "There’s no backup in your account yet.";
        else
        {
            try
            {
                plan = await Store.RestorePlanAsync(backup);
                chosen.Clear();
                chosen.UnionWith(Entries.Where(entry => entry.CanRestore && entry.State == RestoreEntry.Standing.New).Select(entry => entry.Id));
                phase = Phase.Choose;
            }
            catch (ServiceException error)
            {
                if (error.Problem is ServiceProblem.NotApproved) phase = Phase.Approval; else problem = error.Problem.Message;
            }
        }
        Refresh();
    }

    // MARK: Choosing

    private SheetFrame Choose()
    {
        var canRestore = Entries.Any(entry => entry.CanRestore);
        int same = Entries.Count(entry => entry.State == RestoreEntry.Standing.Same), plugins = Entries.Count(entry => entry.Item.Kind == AssetKind.Plugin && entry.State == RestoreEntry.Standing.New);
        var confirm = new PillButton("Continue", Restore, PillButton.Look.Primary) { IsDefault = true }.Id("restore.confirm");
        Follow(() => chosen.Count, count =>
        {
            confirm.IsEnabled = count > 0 || !canRestore;
            if (canRestore) confirm.Title = $"Restore {count}";
        });
        return new SheetFrame(canRestore ? "Restore your setup?" : "Nothing to restore",
            Backup is { } backup ? $"From {backup.Device}, {backup.Date.Full()}. What’s already on this PC stays unless you tick it." : null,
            Ui.Column(Metrics.Medium,
                Group(AssetKind.Rules), Group(AssetKind.Skill),
                Group(AssetKind.Mcp, "These run on this PC. Leave out what you don’t recognize."),
                same == 0 ? null : Ui.Label("checkmark", same == 1 ? "1 is already here" : $"{same} are already here", Palette.Secondary),
                plugins == 0 ? null : Ui.Label("puzzlepiece.extension", plugins == 1 ? "1 plugin comes after this, from its own maker" : $"{plugins} plugins come after this, from their own makers", Palette.Secondary),
                problem is null ? null : new Problem(problem, "restore.problem")
            ),
            Ui.Label("arrow.uturn.backward", "Undo anytime", Palette.Secondary),
            [confirm, new PillButton("Not Now", () => Store.Sheet = null) { IsCancel = true }]);
    }

    private StackPanel? Group(AssetKind kind, string? detail = null)
    {
        List<RestoreEntry> entries = [.. Entries.Where(entry => entry.Item.Kind == kind && entry.CanRestore)];
        return entries.Count == 0 ? null : Ui.Column(12, [
            Ui.Column(2, Ui.Heading(kind.PluralName, Fonts.ItemTitle, weight: Ui.SemiBold), detail is null ? null : Ui.Text(detail, brush: Palette.Secondary)),
            .. entries.Select(entry =>
            {
                if (!keys.TryGetValue(entry.Id, out var typed)) keys[entry.Id] = typed = [];
                return new RestoreRow(entry, chosen.Contains(entry.Id), typed, isOn =>
                {
                    if (isOn) chosen.Add(entry.Id); else chosen.Remove(entry.Id);
                    Refresh();
                });
            })]).Pad(bottom: Metrics.Small);
    }

    private async void Restore()
    {
        if (plan is null || Backup is not { } backup) return;
        problem = null;
        phase = Phase.Working;
        Refresh();
        // Long enough to see that something happens.
        await Task.Delay(600);
        try
        {
            todos = Store.Restore(plan, chosen, keys, backup);
            phase = Phase.Done;
        }
        catch (ChangeException error)
        {
            problem = $"{error.Problem.Title}. {error.Problem.Message}";
            phase = Phase.Choose;
        }
        Refresh();
    }

    // MARK: Done

    private SheetFrame Done() => new("Your setup is here", $"{Agents} should use it from your next conversation. You can undo this in History.",
        todos.Count == 0 ? null : Ui.Column(Metrics.Medium, [Ui.Heading("Still to do", Fonts.ItemTitle, weight: Ui.SemiBold), .. todos.Select(todo => new RestoreTodoRow(todo))]),
        null, [new PillButton("Done", Store.FinishRestore, PillButton.Look.Primary) { IsDefault = true, IsCancel = true }.Id("restore.done")]);

    /// The ones that got something, and are here to use it.
    private string Agents
    {
        get
        {
            var restored = ToolSet.Of(Entries.Where(entry => chosen.Contains(entry.Id) && entry.HasAgent).SelectMany(entry => entry.Item.Agents));
            return restored.IsEmpty ? "Your agents" : restored.Select(tool => tool.Name).Listed();
        }
    }
}
