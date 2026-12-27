using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// What the account keeps of this PC's setup, and which computers may get it.
public sealed partial class BackupView : LiveView
{
    private enum Page { SignedOut, Loading, Failed, Locked, Empty, Overview }

    public BackupView()
    {
        Content = Part(() => Shown, page => page switch
        {
            Page.SignedOut => new EmptyPage("Art/cloud", "Take your setup to your next PC",
                "Sign in to back up your rules, skills, MCP servers and list of plugins. On a new PC you get them back in a minute.",
                new PillButton("Sign In", () => Store.Sheet = new AppSheet.SignIn(), PillButton.Look.Primary, isLarge: true).Id("backup.signIn")),
            Page.Loading => Ui.Spinner(32).Centered(),
            Page.Failed => new EmptyPage("Art/cloud", "Can’t get your backups", Cloud?.Problem?.Message ?? "",
                new PillButton("Try Again", () => _ = Store.CheckCloudAsync(), PillButton.Look.Primary, isLarge: true).Id("backup.retry")),
            Page.Locked => new EmptyPage("Art/cloud", "Your setup is waiting",
                $"It was saved from {Cloud?.Latest?.Device ?? "another computer"}. Approve this PC there, or use your recovery code, and it’s yours.",
                Ui.Column(Metrics.Medium,
                    new PillButton("Continue…", () => Store.Sheet = new AppSheet.Restore(null), PillButton.Look.Primary, isLarge: true).Centered().Id("backup.approve"),
                    Ui.TextButton("Start over without it…", Palette.Secondary, Delete).Centered().Id("backup.startOver"),
                    ProblemLine())),
            Page.Empty => new EmptyPage("Art/cloud", "Back up your setup",
                "Your rules, skills, MCP servers and list of plugins, ready for your next PC. Keys and passwords stay here.",
                Ui.Column(Metrics.Medium,
                    new PillButton("Back Up…", () => Store.Sheet = new AppSheet.BackUp(), PillButton.Look.Primary, isLarge: true).Centered().Id("backup.start"),
                    ProblemLine())),
            _ => Overview()
        });
        WhileShown(Watch);
    }

    private static CloudStore? Cloud => Store.Cloud;

    private static Page Shown => Cloud switch
    {
        null => Page.SignedOut,
        { Status: null, Problem: null } => Page.Loading,
        { Status: null } => Page.Failed,
        { Status.NeedsApproval: true } => Page.Locked,
        { Status.Backups.Count: 0 } => Page.Empty,
        _ => Page.Overview
    };

    /// Someone may be waiting at another computer right now.
    private static async Task Watch(CancellationToken gone)
    {
        string? account = null;
        while (true)
        {
            if (Store.AccountEmail != account)
            {
                account = Store.AccountEmail;
                await Store.PrepareBackupAsync();
            }
            if (Store.IsSignedIn) await Store.CheckCloudAsync();
            await Task.Delay(TimeSpan.FromSeconds(Store.IsSignedIn ? 10 : 1), gone);
        }
    }

    // MARK: With backups

    private Grid Overview()
    {
        var now = new PillButton("Back Up Now", () => _ = Store.BackUpAsync()).Id("backup.now");
        Follow(() => Cloud?.Freshness == BackupFreshness.Current, isCurrent => now.Use(isCurrent ? PillButton.Look.Quiet : PillButton.Look.Primary));
        Follow(() => Cloud?.IsBackingUp == true, isBusy => now.IsEnabled = !isBusy);
        var spinner = Part(() => Cloud?.IsBackingUp == true, isBusy => isBusy ? Ui.Spinner() : null);
        var header = new PageHeader("Backup", Live(Ui.Text("", brush: Palette.Secondary), () => Cloud?.Freshness switch
        {
            BackupFreshness.Current => "Everything on this PC is backed up.",
            BackupFreshness.Changed => "Your setup has changed since the last backup.",
            _ => "This PC isn’t backed up yet."
        }), new Row(Metrics.Medium, spinner, now));

        var scroll = Ui.Scroll(Ui.Column(34,
            ProblemLine(),
            Part(() => Key(Cloud?.Waiting ?? [], request => request.Id), _ => Cloud?.Waiting is not { Count: > 0 } waiting ? null : Section("Wants your setup", [.. waiting.Select(RequestRow)])),
            Part(() => Key(Cloud?.Status?.Backups ?? [], backup => backup.Id), _ => Section("Backups", [.. (Cloud?.Status?.Backups ?? []).Select(BackupRow)])),
            Part(() => Key(Cloud?.Status?.Devices ?? [], computer => computer), _ => Section("Computers", [.. (Cloud?.Status?.Devices ?? []).Select(ComputerRow)])),
            Section("If you lose every computer", new Row(Metrics.Medium,
                Ui.Text("Only your recovery code brings your setup back then.", brush: Palette.Secondary).Fill(),
                new PillButton("New Code…", ReplaceCode).Id("backup.newCode"))),
            new Row(Metrics.Medium,
                Ui.Text("Stored on Cloudflare for your account. Not end-to-end encrypted: AgenTidy could read it. Keys and passwords we spot are taken out before it leaves your PC.", brush: Palette.Secondary).Spaced(22).Fill().Top(),
                new PillButton("Delete All…", Delete, isDestructive: true).Id("backup.delete").Top())
        ).Pad(Metrics.Page, Metrics.Small, Metrics.Page, Metrics.Page));
        Grid.SetRow(scroll, 1);
        return new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { header, scroll } };
    }

    private ContentControl ProblemLine() => Part(() => Cloud?.Problem, problem => problem is null ? null : new Problem(problem.Message, "backup.problem"));

    private static StackPanel Section(string title, params UIElement[] content) => Ui.Column(12, [Ui.Heading(title, Fonts.SectionTitle, weight: Ui.SemiBold), .. content]);

    private static Border RequestRow(BackupStatus.Request request) => Card(68, Palette.TintFill, new Row(Metrics.Small,
        Symbol("laptopcomputer.and.arrow.down"),
        Ui.Text(request.Name, Fonts.ItemTitle, weight: Ui.SemiBold).OneLine().Fill(),
        new PillButton("Review…", () => Store.Sheet = new AppSheet.Approve(request), PillButton.Look.Primary).Id($"backup.review.{request.Id}")));

    private static Border BackupRow(BackupStatus.Saved backup) => Card(68, Palette.Card, new Row(Metrics.Medium,
        Ui.Column(3, Ui.Text(backup.Date.Full(), Fonts.ItemTitle, weight: Ui.SemiBold), Ui.Text($"{backup.Device} · {backup.Contents}", brush: Palette.Secondary).OneLine()).Fill(),
        new PillButton("Restore…", () => Store.Sheet = new AppSheet.Restore(backup)).Id(backup.Id == Cloud?.Latest?.Id ? "backup.restore" : $"backup.restore.{backup.Id}")));

    private static Border ComputerRow(BackupStatus.Computer computer) => Card(60, Palette.Card, new Row(Metrics.Medium,
        Symbol("desktopcomputer"),
        new Row(Metrics.Medium, Ui.Text(computer.Name, Fonts.ItemTitle, weight: Ui.SemiBold).OneLine(), computer.IsCurrent ? new Tag("This PC", Palette.MintColor) : null).Leading().Fill(),
        new PillButton("Remove…", () => Remove(computer)).Id($"backup.remove.{computer.Id}")));

    private static FrameworkElement Symbol(string name)
    {
        var icon = Icons.Icon(name, 22, Palette.Link);
        icon.Width = 40;
        return icon;
    }

    private static Border Card(double height, Brush background, UIElement content)
    {
        var card = Ui.Card(content, padding: new Thickness(18, 0, 18, 0), background: background);
        card.Height = height;
        return card;
    }

    // MARK: Asking first

    private static async void Delete()
    {
        if (await Dialogs.Show("Delete every backup in your account?", "This can’t be undone. Nothing on your computers changes.", "Delete All") && Cloud is { } cloud) await cloud.DeleteEverythingAsync();
    }

    private static async void ReplaceCode()
    {
        if (!await Dialogs.Show("Get a new recovery code?", "The old one stops working.", "New Code") || Cloud is not { } cloud) return;
        await cloud.MakeRecoveryCodeAsync();
        if (cloud.RecoveryCode is not null) Store.Sheet = new AppSheet.RecoveryCode();
    }

    private static async void Remove(BackupStatus.Computer computer)
    {
        var message = Cloud?.Status?.Devices.Count == 1
            ? "It’s the only one left. After this, only your recovery code opens your backups."
            : "It can’t get your backups anymore until you approve it again. The files on it stay.";
        if (await Dialogs.Show($"Remove {computer.Name}?", message, "Remove") && Cloud is { } cloud) await cloud.RemoveAsync(computer);
    }
}
