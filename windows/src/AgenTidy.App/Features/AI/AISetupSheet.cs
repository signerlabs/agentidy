using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Asks for the key to check with, then shows exactly what will be sent.
public sealed partial class AISetupSheet : UserControl
{
    public AISetupSheet()
    {
        IsTabStop = false;
        Content = new APIKeyForm(() => App.Store.Sheet = null, () => Content = new AIConfirmStep());
    }
}
