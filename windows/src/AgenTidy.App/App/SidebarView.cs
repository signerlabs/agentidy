using AgenTidy.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class SidebarView : LiveView
{
    private readonly List<SidebarRow> rows = [];

    public SidebarView()
    {
        RequestedTheme = ElementTheme.Dark;
        var settings = new SidebarRow("gearshape", "Settings", "sidebar.settings", () => Navigation.ShowsSettings = true);
        rows.Add(settings);
        var pages = Part(() => Key(Store.VisibleSections, section => section), _ =>
        {
            rows.RemoveAll(row => row != settings);
            return Ui.Column(3, [.. Store.VisibleSections.Select(Row)]);
        });
        var account = new Button { Style = (Style)Application.Current.Resources["BareButton"], HorizontalAlignment = HorizontalAlignment.Stretch, CornerRadius = new CornerRadius(8) }.Id("sidebar.account");
        account.Click += (_, _) => Store.Sheet = Store.IsSignedIn ? new AppSheet.Account() : new AppSheet.SignIn();
        Follow(() => Store.AccountEmail, email =>
        {
            // Once signed in, the email says enough.
            account.Content = new SidebarStatusRow("person.crop.circle", email ?? "Sign In", email is null ? "For backup" : null);
            account.Named(email ?? "Sign In, for backup").Tip(email);
        });
        Follow(() => Navigation.ShowsSettings, settings.Select);
        var bottom = Ui.Column(3, account, settings);
        bottom.VerticalAlignment = VerticalAlignment.Bottom;
        Content = Ui.Layers(pages, bottom).Pad(12, 6, 12, 12);
        Loaded += (_, _) =>
        {
            Navigation.Changed += Refresh;
            Navigation.FocusLost += TakeFocus;
            TakeFocus();
        };
        Unloaded += (_, _) =>
        {
            Navigation.Changed -= Refresh;
            Navigation.FocusLost -= TakeFocus;
        };
    }

    /// Later, when the page that was asked for is the open one.
    private void TakeFocus() => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => rows.FirstOrDefault(row => row.IsSelected)?.TakeFocus());

    private SidebarRow Row(MainSection section)
    {
        var row = new SidebarRow(section.Symbol, section.Title, $"sidebar.{section.RawValue}", () => Open(section));
        Follow(() => Store.Section == section && !Navigation.ShowsSettings, row.Select);
        Follow(() => Count(section), row.Show);
        rows.Add(row);
        return row;
    }

    private static int Count(MainSection section) => section switch
    {
        MainSection.Checkup => Store.OpenProblems.Count,
        MainSection.Backup => Store.Cloud?.Waiting.Count ?? 0,
        _ => 0
    };

    /// Clicking Checkup while reviewing goes back to the overview.
    public static void Open(MainSection section)
    {
        if (section == MainSection.Checkup && Store.Section == MainSection.Checkup && !Navigation.ShowsSettings) Store.CloseReview();
        Navigation.ShowsSettings = false;
        Store.Section = section;
    }
}
