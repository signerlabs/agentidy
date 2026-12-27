using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace AgenTidy.App;

/// The app's name, and a button when there is a new version. The rest of it moves the window.
public sealed partial class TitleBarView : LiveView
{
    public FrameworkElement DragArea { get; }

    public TitleBarView()
    {
        RequestedTheme = ElementTheme.Dark;
        var icon = new Image { Source = new BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "AgenTidy.ico"))) { DecodePixelWidth = 32 }, Width = 16, Height = 16 };
        var name = Ui.Line(9, icon.Silent(), Ui.Text("AgenTidy", 12, Palette.OnGreen(0.9)).Middle()).Pad(16);
        name.VerticalAlignment = VerticalAlignment.Center;
        DragArea = new Grid { Background = Palette.Clear, Children = { name } };

        var update = Part(() => App.Updater.Found, version => version is null ? null
            : new PillButton($"Update to {version}", App.Updater.Install, PillButton.Look.Light) { Height = 26, FontSize = 12.5, Padding = new Thickness(12, 0, 12, 0) }
                .Id("update.install").Tip("AgenTidy restarts with the new version."));
        Follow(() => App.Updater.IsInstalling, isInstalling => update.IsEnabled = !isInstalling);
        App.Updater.Changed += Refresh;

        Content = new Row(8, DragArea.Fill(),
#if DEBUG
            DemoMenu(),
#endif
            update,
            // Where Windows draws its own buttons.
            new Border().Sized(138));
        DragArea.VerticalAlignment = VerticalAlignment.Stretch;
    }

#if DEBUG
    /// Sample data is for working on the app. The app people download has no such menu.
    private static Button DemoMenu()
    {
        var menu = new MenuFlyout();
        void Add(string title, DemoScenario? scenario)
        {
            var item = new MenuFlyoutItem { Text = title }.Id($"demo.{scenario?.ToString() ?? "none"}");
            item.Click += (_, _) => Store.Start(scenario);
            menu.Items.Add(item);
        }
        Add("This PC", null);
        menu.Items.Add(new MenuFlyoutSeparator());
        foreach (var scenario in DemoScenario.AllCases) Add(scenario.Title, scenario);
        var button = new Button { Style = (Style)Application.Current.Resources["BareButton"], Content = Ui.Text("Demo", 12, Palette.OnGreen(0.8)), Padding = new Thickness(10, 4, 10, 4), Flyout = menu };
        return button.Id("demo.menu").Named("Demo");
    }
#endif
}
