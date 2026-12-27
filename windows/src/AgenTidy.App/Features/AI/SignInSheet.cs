using AgenTidy.Core;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class SignInSheet : UserControl
{
    public SignInSheet()
    {
        IsTabStop = false;
        // Signing in on a new PC replaces this sheet with the offer to bring the setup over.
        Content = new SignInForm(() => App.Store.Sheet = null, () => { if (App.Store.Sheet is AppSheet.SignIn) App.Store.Sheet = null; });
    }
}
