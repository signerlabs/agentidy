using System.Globalization;
using System.Reflection;
using AgenTidy.Core;
using Microsoft.UI.Dispatching;
using Velopack;

namespace AgenTidy.App;

/// Looks for a newer AgenTidy, and installs it when the user says so.
public sealed class Updater
{
    private const string Allowed = "checks for updates", Checked = "checked for updates";

    private readonly SettingsFile settings;
    /// Null in a debug build, and in a copy that wasn't installed: those can't replace themselves.
    private readonly UpdateManager? manager;
    private readonly DispatcherQueue queue = DispatcherQueue.GetForCurrentThread();
    private readonly DispatcherQueueTimer timer;
    private UpdateInfo? update;

    public static string Version { get; } = typeof(Updater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";

    /// Where a released copy looks. Set by the release script.
    private static string BuiltFeed => typeof(Updater).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(data => data.Key == "UpdateFeed").Value!;

    public event Action? Changed;

    /// The version that can be installed.
    public string? Found => update?.TargetFullRelease.Version.ToString();
    public bool IsInstalling { get; private set; }
    public bool IsChecking { get; private set; }
    public bool CanCheck => manager is not null && !IsChecking && !IsInstalling;
    /// What the last look came to, for the settings.
    public string Status { get; private set; } = "";

    /// Whether it looks by itself, once a day.
    public bool ChecksByItself
    {
        get => settings.Flag(Allowed) ?? true;
        set
        {
            settings.Set(Allowed, value);
            CheckIfDue();
            Changed?.Invoke();
        }
    }

    public Updater(SettingsFile settings, IReadOnlyList<string> arguments)
    {
        this.settings = settings;
        timer = queue.CreateTimer();
#if DEBUG
        const bool isDebug = true;
#else
        const bool isDebug = false;
#endif
        var place = arguments.ToList().IndexOf("-atUpdateFeed");
        try
        {
            var found = isDebug ? null : new UpdateManager(place >= 0 && place + 1 < arguments.Count ? arguments[place + 1] : BuiltFeed);
            if (found?.IsInstalled == true) manager = found; else Status = isDebug ? "Updates are off in a debug build." : "This copy wasn’t installed, so it can’t update itself.";
        }
        catch (Exception error) when (Log.CanGoOnAfter(error)) { Status = "This copy can’t update itself."; }
        // Not in the way of starting up.
        timer.Interval = TimeSpan.FromSeconds(10);
        timer.Tick += (_, _) =>
        {
            timer.Interval = TimeSpan.FromHours(1);
            CheckIfDue();
        };
        if (manager is not null) timer.Start();
    }

    private void CheckIfDue()
    {
        var last = DateTimeOffset.TryParse(settings.Text(Checked), CultureInfo.InvariantCulture, out var date) ? date : default;
        if (ChecksByItself && DateTimeOffset.Now - last is { TotalDays: >= 1 } or { Ticks: < 0 }) Check();
    }

    public async void Check()
    {
        if (!CanCheck) return;
        Show("Checking…", isChecking: true);
        try
        {
            update = await manager!.CheckForUpdatesAsync();
            settings.Set(Checked, DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture));
            Show(Found is null ? "You have the latest version." : $"Version {Found} is ready to install.");
        }
        catch (Exception error) when (Log.CanGoOnAfter(error)) { Show("Couldn’t look for updates. Check your connection and try again."); }
    }

    /// Downloads the new version, then starts it in place of this one.
    public async void Install()
    {
        if (manager is null || update is null || IsInstalling) return;
        IsInstalling = true;
        Show("Downloading…");
        try
        {
            await manager.DownloadUpdatesAsync(update, percent => queue.TryEnqueue(() => { if (IsInstalling) Show($"Downloading… {percent}%"); }));
            manager.ApplyUpdatesAndRestart(update);
        }
        catch (Exception error) when (Log.CanGoOnAfter(error))
        {
            IsInstalling = false;
            Show("The update didn’t install. Try again.");
        }
    }

    private void Show(string status, bool isChecking = false)
    {
        (Status, IsChecking) = (status, isChecking);
        Changed?.Invoke();
    }
}
