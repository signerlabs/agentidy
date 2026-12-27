namespace AgenTidy.Core;

/// <summary>Runs AgenTidy for a moment once a day, without a window, to see whether something needs the user.</summary>
public sealed class DailyReminder(Launch launch, IDailyTask? task = null)
{
    /// <summary>The argument Task Scheduler starts the app with.</summary>
    public const string Argument = "--daily-check";

    private const string Program = "daily check program";

    private readonly IDailyTask task = task ?? new WindowsDailyTask("AgenTidy daily check" + (launch.Suffix.Length == 0 ? "" : " " + launch.Suffix));
    private DailyTaskState? state;

    /// <summary>Set by the app, which knows how to show notifications.</summary>
    public INotifier? Notifier { get; set; }

    private DailyTaskState State => state ??= task.State;

    public bool IsOn => State == DailyTaskState.On;
    /// <summary>The user turned it off in Task Scheduler, or turned off notifications for AgenTidy.</summary>
    public bool IsBlocked => State == DailyTaskState.Off || IsOn && Notifier is { IsAllowed: false };

    /// <summary>Asks Windows again, as the user may have changed something there.</summary>
    public void Refresh() => state = null;

    /// <summary>False when Windows or the user doesn't want notifications from AgenTidy.</summary>
    /// <param name="program">The one that keeps its place when AgenTidy is updated.</param>
    public async Task<bool> TurnOnAsync(string program)
    {
        if (Notifier is { IsAllowed: false }) return false;
        await Task.Run(() => task.Save(program, Arguments));
        launch.Settings.Set(Program, program);
        state = null;
        return true;
    }

    public async Task TurnOffAsync()
    {
        await Task.Run(task.Delete);
        launch.Settings.Set(Program, (string?)null);
        state = null;
    }

    /// <summary>AgenTidy may have been installed somewhere else since.</summary>
    public async Task RenewAfterUpdateAsync(string program)
    {
        if (launch.Settings.Text(Program) is not { } old || Paths.Same(old, program)) return;
        try
        {
            if (await Task.Run(() => task.State) == DailyTaskState.On) await TurnOnAsync(program);
        }
        catch (Exception error) when (error is IOException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { }
    }

    private string Arguments => launch.Suffix.Length == 0 ? Argument : $"{Argument} -atHome \"{launch.Home.Url}\"";
}
