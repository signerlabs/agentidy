using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Shows what the first backup holds before anything is sent.
public sealed partial class BackUpSheet : LiveView
{
    private AssetKind? opened;

    public BackUpSheet()
    {
        var confirm = new PillButton("Back Up", BackUp, PillButton.Look.Primary) { IsDefault = true }.Id("backUp.confirm");
        Follow(() => Items.Count > 0 && Cloud?.IsBackingUp != true, isReady => confirm.IsEnabled = isReady);
        var spinner = Ui.Spinner();
        Follow(() => Cloud?.IsBackingUp == true, isOn => spinner.Visibility = isOn ? Visibility.Visible : Visibility.Collapsed);
        Content = new SheetFrame("Back up this setup?", "It goes to your AgenTidy account. Only computers you approve can get it.",
            Ui.Column(Metrics.Medium,
                Part(() => Cloud?.Draft, draft => draft is null ? Ui.Spinner(28).Centered()
                    : Ui.Column(Metrics.Medium, [.. AssetKind.AllCases.Where(kind => Items.Any(item => item.Kind == kind)).Select(Group), KeptBack()])),
                Ui.Label("lock.open", "Not end-to-end encrypted. AgenTidy could read it.", Palette.Secondary),
                Part(() => Cloud?.Problem, problem => problem is null ? null : new Problem(problem.Message, "backUp.problem"))
            ),
            null, [spinner, confirm, new PillButton("Cancel", () => Store.Sheet = null) { IsCancel = true }]);
        Loaded += (_, _) => _ = Store.PrepareBackupAsync();
    }

    private static CloudStore? Cloud => Store.Cloud;
    private static IReadOnlyList<BackupItem> Items => Cloud?.Draft?.Items ?? [];

    private StackPanel Group(AssetKind kind)
    {
        List<string> names = [.. Items.Where(item => item.Kind == kind).Select(item => item.Name)];
        var title = kind == AssetKind.Plugin ? "Names of plugins" : kind.PluralName;
        var opener = new OpenerButton(new Row(13, new KindIcon(kind), Ui.Text(title, weight: Ui.Medium).Fill(), Ui.Text(names.Count.ToString(), brush: Palette.Secondary)), () =>
        {
            opened = opened == kind ? null : kind;
            Refresh();
        }).Id($"backUp.kind.{kind.RawValue}").Named($"{title}, {names.Count}");
        Follow(() => opened == kind, opener.Show);
        return Ui.Column(10, opener, Part(() => opened == kind, isOpen => isOpen ? Ui.Text(names.Listed(), brush: Palette.Secondary).Pad(left: 53) : null));
    }

    /// Names of keys and private files, once each.
    private static StackPanel? KeptBack()
    {
        List<string> names = [.. Items.SelectMany(item => item.Missing).Distinct()];
        return names.Count == 0 ? null : Ui.Column(Metrics.Tiny, Ui.Label("key", "Stays on this PC", weight: Ui.Medium), Ui.Text(names.Listed(), brush: Palette.Secondary));
    }

    private static async void BackUp()
    {
        await Store.BackUpAsync();
        // The recovery code takes the place of this sheet.
        if (Store.Sheet is AppSheet.BackUp && Cloud?.Problem is null) Store.Sheet = null;
    }
}
