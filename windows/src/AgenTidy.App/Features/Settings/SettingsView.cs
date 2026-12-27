using System.Runtime.InteropServices;
using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class SettingsView : LiveView
{
    private readonly ToggleSwitch reminder;
    private string? reminderProblem;

    public SettingsView()
    {
        reminder = Fields.Switch("Check once a day", isOn => { if (isOn != Store.Reminder.IsOn) Remind(isOn); }).Id("settings.reminders");
        Follow(() => Store.Reminder.IsOn, isOn => reminder.IsOn = isOn);
        var updates = Fields.Switch("Check for updates automatically", isOn => { if (isOn != App.Updater.ChecksByItself) App.Updater.ChecksByItself = isOn; }).Id("settings.updates");
        updates.IsOn = App.Updater.ChecksByItself;
        var check = new PillButton("Check for Updates", App.Updater.Check).Id("settings.checkForUpdates");
        Follow(() => App.Updater.CanCheck, canCheck => check.IsEnabled = canCheck);
        var install = Part(() => App.Updater.Found, version => version is null ? null
            : new PillButton("Install and Restart", App.Updater.Install, PillButton.Look.Primary).Id("settings.installUpdate"));
        Follow(() => App.Updater.IsInstalling, isInstalling => install.IsEnabled = !isInstalling);

        var page = Ui.Column(30,
            Section("Reminders",
                Item("Check once a day", Ui.Text("Tells you when something in your setup breaks, or your agents’ makers change how it should be written.", brush: Palette.Secondary), reminder),
                Part(() => reminderProblem, problem => problem is null ? null : new Row(Metrics.Medium,
                    new Problem(problem, "settings.reminderProblem").Fill(),
                    !Store.Reminder.IsBlocked && Store.Reminder.Notifier?.IsAllowed != false ? null
                        : new PillButton("Open Windows Settings", () => Shell.Open("ms-settings:notifications")).Id("settings.openNotifications")))),
            Section("API keys", [
                .. APIProvider.AllCases.Select(provider => Item(provider.Name, Part(() => Store.SavedKeys.Contains(provider), isSaved => isSaved
                    ? new PillButton("Remove", () => Store.RemoveKey(provider)).Id($"settings.removeKey.{provider.RawValue}").Named($"Remove the {provider.Name} key")
                    : Ui.Text("None", brush: Palette.Secondary).Middle()))),
                new Row(Metrics.Medium,
                    Ui.Text("Kept in Windows Credential Manager on this PC. Used for AI checks, straight from this PC to the provider.", brush: Palette.Secondary).Fill(),
                    new PillButton("Add Key…", () => App.Window.Root.Show(new APIKeyForm(CloseSheet, CloseSheet))) { IsEnabled = !Store.IsDemo }.Id("settings.addKey"))
            ]),
            Section("Updates",
                Item("Check for updates automatically", updates),
                Item($"AgenTidy {Updater.Version}", Live(Ui.Text("", brush: Palette.Secondary), () => App.Updater.Status), Ui.Line(Metrics.Small, install, check)))
        ).Pad(Metrics.Page, Metrics.Small, Metrics.Page, Metrics.Page);
        page.MaxWidth = 760;
        page.HorizontalAlignment = HorizontalAlignment.Left;
        var scroll = Ui.Scroll(page);
        Grid.SetRow(scroll, 1);
        Content = new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { new PageHeader("Settings"), scroll } };
        Loaded += (_, _) => App.Updater.Changed += Refresh;
        Unloaded += (_, _) => App.Updater.Changed -= Refresh;
    }

    private static void CloseSheet() => App.Window.Root.Show(null);

    private static StackPanel Section(string title, params UIElement[] content) => Ui.Column(10, [Ui.Heading(title, Fonts.SectionTitle, weight: Ui.SemiBold), .. content]);

    private static Border Item(string title, FrameworkElement control) => Item(title, null, control);

    private static Border Item(string title, TextBlock? detail, FrameworkElement control)
    {
        var card = Ui.Card(new Row(Metrics.Medium, Ui.Column(2, Ui.Text(title, weight: Ui.Medium), detail).Fill(), control), padding: new Thickness(18, 12, 14, 12));
        card.MinHeight = 60;
        return card;
    }

    private async void Remind(bool isOn)
    {
        reminderProblem = null;
        try
        {
            if (!isOn) await Store.Reminder.TurnOffAsync();
            else if (!await Store.Reminder.TurnOnAsync(App.Program)) reminderProblem = "Allow notifications for AgenTidy in Windows Settings first.";
        }
        catch (Exception error) when (error is COMException or IOException or UnauthorizedAccessException)
        {
            Log.Write($"reminder: {error.Message}");
            reminderProblem = "Windows didn’t let AgenTidy do that. Try again.";
        }
        // It may be as it was.
        reminder.IsOn = Store.Reminder.IsOn;
        Refresh();
    }
}
