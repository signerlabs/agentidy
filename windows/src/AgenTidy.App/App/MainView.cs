using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class MainView : LiveView
{
    public MainView()
    {
        // Leaves Settings when something else asks for a page.
        Follow(() => Store.Section, _ => Navigation.ShowsSettings = false);
        var page = Part(() => (Navigation.ShowsSettings, Store.Section), key => (key.ShowsSettings ? Panel(new SettingsView()) : key.Section switch
        {
            MainSection.Checkup => new CheckupView(),
            MainSection.Discover => Panel(new DiscoverView()),
            MainSection.Setup => Panel(new SetupView()),
            MainSection.History => Panel(new HistoryView()),
            _ => Panel(new BackupView())
        }).FadeIn(0.2));
        Grid.SetColumn(page, 1);
        Content = new Grid
        {
            ColumnDefinitions = { new() { Width = new GridLength(Metrics.SidebarWidth) }, new() },
            Children = { new SidebarView(), page }
        };
        Loaded += (_, _) => Navigation.Changed += Refresh;
        Unloaded += (_, _) => Navigation.Changed -= Refresh;
    }

    /// The light sheet that reading pages sit on, inside the green window.
    public static FrameworkElement Panel(UIElement content) => new Border
    {
        Child = content, Background = Palette.Panel, CornerRadius = new CornerRadius(Metrics.PanelCorner),
        BorderBrush = Palette.Edge, BorderThickness = new Thickness(1),
        Margin = new Thickness(0, 0, Metrics.PanelInset, Metrics.PanelInset)
    };
}
