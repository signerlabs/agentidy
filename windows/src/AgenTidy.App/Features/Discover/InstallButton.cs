using AgenTidy.Core;

namespace AgenTidy.App;

public sealed partial class InstallButton : LiveView
{
    private enum Step { Ready, Installing, Installed }

    public InstallButton(CatalogItem item, PillButton.Look look) => Content = Part(
        () => Store.Installing.Contains(item.Id) ? Step.Installing : Store.InstalledTools(item).IsEmpty ? Step.Ready : Step.Installed,
        step => step switch
        {
            Step.Installing => Ui.Spinner().Pad(right: Metrics.Medium),
            // An ellipsis means the user sees what will run before anything happens.
            Step.Ready => new PillButton(item.Runs.Count == 0 ? "Install" : "Install…", () => Store.RequestInstall(item), look).Id($"discover.install.{item.Id}").Named($"Install {item.Name}"),
            _ => Ui.Label("checkmark", "Installed", look == PillButton.Look.Light ? Palette.OnGreen(0.8) : Palette.Secondary, weight: Ui.Medium).Id($"discover.installed.{item.Id}")
        });
}
