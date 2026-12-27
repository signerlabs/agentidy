using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Says what went wrong, right where it did.
public sealed partial class Problem : UserControl
{
    public Problem(string message, string id)
    {
        IsTabStop = false;
        var label = Ui.Label("exclamationmark.circle", message, Palette.Alert);
        var text = (TextBlock)label.Children[1];
        text.Id(id);
        AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Assertive);
        Content = label;
        // Screen readers only speak it when told that it is new.
        Loaded += (_, _) => FrameworkElementAutomationPeer.FromElement(text)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
