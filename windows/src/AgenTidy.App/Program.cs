using AgenTidy.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace AgenTidy.App;

public static class Program
{
    public static Launch Launch { get; private set; } = null!;

    [STAThread]
    private static int Main(string[] arguments)
    {
        // First of all: Setup and the updater start the app with arguments of their own and expect it to end at once.
        VelopackApp.Build().OnBeforeUninstallFastCallback(_ => CleanUp()).Run();
        WinRT.ComWrappersSupport.InitializeComWrappers();

        Launch = new Launch(arguments);
        Log.Open(Path.Combine(Launch.DataFolder, "logs"));
        // Once a day Windows starts the app without a window.
        if (Launch.IsDailyCheck) return Check();
        if (SingleInstance.HandOver("AgenTidy" + Launch.Suffix)) return 0;

        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(new UiContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App(arguments);
        });
        return 0;
    }

    private static int Check()
    {
        try
        {
            Task.Run(() => DailyCheck.RunAsync(Launch, new Notifier())).Wait(TimeSpan.FromMinutes(2));
            return 0;
        }
        catch (AggregateException error) when (Log.CanGoOnAfter(error)) { return 1; }
    }

    /// Nothing may start or name an app that is gone. Settings and history stay, for installing it again.
    private static void CleanUp()
    {
        try
        {
            Launch = new Launch([]);
            Log.Open(Path.Combine(Launch.DataFolder, "logs"));
            new DailyReminder(Launch).TurnOffAsync().Wait(TimeSpan.FromSeconds(10));
        }
        catch (Exception error) when (Log.CanGoOnAfter(error)) { }
        Notifier.Forget();
    }
}
