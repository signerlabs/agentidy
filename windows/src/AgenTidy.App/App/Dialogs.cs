using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Short questions and bad news, in Windows' own dialog.
public static class Dialogs
{
    private static bool isOpen;

    /// True when the user chose `action`.
    public static async Task<bool> Show(string title, string message, string? action = null, string close = "Cancel")
    {
        // Windows allows only one at a time.
        if (isOpen || App.Window.Content.XamlRoot is not { } root) return false;
        isOpen = true;
        try
        {
            var dialog = new ContentDialog
            {
                Title = title, Content = message, PrimaryButtonText = action ?? "", CloseButtonText = close,
                // Enter doesn't delete or change anything by itself.
                DefaultButton = ContentDialogButton.Close, XamlRoot = root, RequestedTheme = App.Window.Root.ActualTheme
            };
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        finally { isOpen = false; }
    }
}
