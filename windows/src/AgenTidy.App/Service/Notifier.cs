using System.Runtime.InteropServices;
using AgenTidy.Core;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace AgenTidy.App;

/// Windows' notifications. Clicking one opens the app.
public sealed class Notifier : INotifier
{
    private readonly bool isRegistered;

    /// Raised on a background thread.
    public event Action? Clicked;

    public Notifier()
    {
        try
        {
            if (!AppNotificationManager.IsSupported())
            {
                Log.Write("notifications: not supported here");
                return;
            }
            var manager = AppNotificationManager.Default;
            // Has to be there before registering, or the click that started the app is lost.
            manager.NotificationInvoked += (_, _) => Clicked?.Invoke();
            manager.Register("AgenTidy", new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "AgenTidy.ico")));
            isRegistered = true;
        }
        catch (Exception error) when (IsExpected(error)) { Log.Write($"notifications: {error.Message}"); }
    }

    public bool IsAllowed
    {
        get
        {
            try { return isRegistered && AppNotificationManager.Default.Setting == AppNotificationSetting.Enabled; }
            catch (Exception error) when (IsExpected(error)) { return false; }
        }
    }

    public void Show(string title, string body)
    {
        try { AppNotificationManager.Default.Show(new AppNotificationBuilder().AddText(title).AddText(body).BuildNotification()); }
        catch (Exception error) when (IsExpected(error)) { Log.Write($"notifications: {error.Message}"); }
    }

    /// For uninstalling: takes AgenTidy out of Windows' list of apps with notifications.
    public static void Forget()
    {
        try { if (AppNotificationManager.IsSupported()) AppNotificationManager.Default.UnregisterAll(); }
        catch (Exception error) when (IsExpected(error)) { Log.Write($"notifications: {error.Message}"); }
    }

    private static bool IsExpected(Exception error) => error is COMException or InvalidOperationException or ArgumentException or TypeInitializationException or DllNotFoundException;
}
