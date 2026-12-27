using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AgenTidy.Core;
using Windows.ApplicationModel.DataTransfer;

namespace AgenTidy.App;

/// What the app asks of Windows.
public static class Shell
{
    /// Opens a web page or a page of Windows' Settings.
    public static void Open(string address)
    {
        try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose(); }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException) { Log.Write($"could not open {address}: {error.Message}"); }
    }

    /// Shows a file in File Explorer.
    public static void Reveal(string path)
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        try { Process.Start(explorer, $"/select,\"{path}\"")?.Dispose(); }
        catch (Win32Exception error) { Log.Write($"could not show a file: {error.Message}"); }
    }

    /// False when another program kept the clipboard to itself.
    public static async Task<bool> CopyAsync(string text)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                var package = new DataPackage();
                package.SetText(text);
                Clipboard.SetContent(package);
                Clipboard.Flush();
                return true;
            }
            catch (COMException) { await Task.Delay(150); }
        }
        return false;
    }
}
