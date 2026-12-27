using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AgenTidy.App;

public sealed partial class RootView : LiveView
{
    private readonly SheetHost sheets = new();
    private readonly ContentControl stage;

    /// What the window can be moved by.
    public FrameworkElement DragArea { get; }

    public RootView()
    {
        var titleBar = new TitleBarView();
        DragArea = titleBar.DragArea;
        stage = Part(() => Store.Stage switch
        {
            AppStage.FirstSetup => AppStage.FirstSetup,
            AppStage.Main => AppStage.Main,
            _ => AppStage.Welcome
        }, value => (value switch
        {
            AppStage.FirstSetup => (FrameworkElement)new FirstSetupView(),
            AppStage.Main => new MainView(),
            _ => new IntroView()
        }).FadeIn(delay: 0.1));
        var page = new Grid
        {
            RowDefinitions = { new() { Height = new GridLength(Metrics.TitleBar) }, new() },
            Children = { titleBar, stage }
        };
        Grid.SetRow(stage, 1);
        Content = Ui.Layers(new Backdrop(), page, sheets);

        Follow(() => Store.Sheet, sheet => sheets.Show(sheet is null ? null : View(sheet)));
        Follow(() => Store.AccountEmail, _ => LookAtAccount());
        Follow(() => Store.ChangeProblem, problem => { if (problem is not null) Tell(problem); });
        AddShortcuts();
        KeyDown += (_, args) => args.Handled = Press(args.Key);
    }

    private static FrameworkElement View(AppSheet sheet) => sheet switch
    {
        AppSheet.AISetup => new AISetupSheet(),
        AppSheet.SignIn => new SignInSheet(),
        AppSheet.Account => new AccountSheet(),
        AppSheet.FixAll => new FixAllSheet(Store.OpenProblems),
        AppSheet.ForCatalogItem item => new CatalogItemSheet(item.Item),
        AppSheet.BackUp => new BackUpSheet(),
        AppSheet.RecoveryCode => new RecoveryCodeSheet(),
        AppSheet.Restore restore => new RestoreSheet(restore.Backup),
        AppSheet.Approve approve => new ApproveSheet(approve.Request),
        _ => throw new ArgumentOutOfRangeException(nameof(sheet))
    };

    /// A sheet that belongs to one page, not to the store.
    public void Show(FrameworkElement? sheet) => sheets.Show(sheet);

    private static async void LookAtAccount()
    {
        await Store.CheckCloudAsync();
        if (Store.UsesNetwork) await Store.RefreshGuidanceAsync();
    }

    private static async void Tell(ChangeProblem problem)
    {
        var reason = problem is ChangeProblem.SomeLeft some ? some.Because : problem;
        var copy = (problem as ChangeProblem.CannotUndo)?.Copy;
        var action = reason is ChangeProblem.FileChanged ? "Scan Again" : copy is not null ? "Show Original" : null;
        var isAccepted = await Dialogs.Show(problem.Title, problem.Message, action, "OK");
        Store.ChangeProblem = null;
        if (!isAccepted) return;
        if (copy is not null) Shell.Reveal(copy); else _ = Store.Scan();
    }

    // MARK: Keyboard

    private void AddShortcuts()
    {
        // The hints would show up as a tooltip over the whole window.
        KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        Add(VirtualKey.R, VirtualKeyModifiers.Control, () => _ = Store.Scan());
        Add(VirtualKey.F5, VirtualKeyModifiers.None, () => _ = Store.Scan());
        for (var index = 0; index < 5; index++)
        {
            var place = index;
            Add(VirtualKey.Number1 + index, VirtualKeyModifiers.Control, () =>
            {
                if (Store.Stage == AppStage.Main && Store.VisibleSections.ElementAtOrDefault(place) is var section && place < Store.VisibleSections.Count)
                {
                    SidebarView.Open(section);
                    Navigation.FocusSidebar();
                }
            });
        }
    }

    private void Add(VirtualKey key, VirtualKeyModifiers modifiers, Action action)
    {
        var shortcut = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        shortcut.Invoked += (_, args) =>
        {
            args.Handled = true;
            if (!sheets.IsOpen) action();
        };
        KeyboardAccelerators.Add(shortcut);
    }

    /// Enter and Escape press the buttons that are marked for them, in the sheet if there is one.
    public bool Press(VirtualKey key)
    {
        if (key is not (VirtualKey.Enter or VirtualKey.Escape)) return false;
        var button = PillButton.Inside(sheets.IsOpen ? sheets : stage).FirstOrDefault(button => key == VirtualKey.Enter ? button.IsDefault : button.IsCancel);
        if (button is not { IsEnabled: true }) return false;
        button.Press();
        return true;
    }
}
