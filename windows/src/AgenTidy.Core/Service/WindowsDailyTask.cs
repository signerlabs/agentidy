namespace AgenTidy.Core;

/// <summary>Uses Task Scheduler for the current user, which needs no administrator.</summary>
public sealed class WindowsDailyTask(string name) : IDailyTask
{
    // https://learn.microsoft.com/en-us/windows/win32/taskschd/task-scheduler-objects
    private const int StartProgram = 0, Daily = 2, CreateOrUpdate = 6, InteractiveToken = 3;

    private static dynamic Folder(out dynamic service)
    {
        service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!)!;
        service.Connect();
        return service.GetFolder(@"\");
    }

    public DailyTaskState State
    {
        get
        {
            try
            {
                return (bool)Folder(out _).GetTask(name).Enabled ? DailyTaskState.On : DailyTaskState.Off;
            }
            // It isn't there, or Task Scheduler doesn't run.
            catch (Exception error) when (error is IOException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
            {
                return DailyTaskState.None;
            }
        }
    }

    public void Save(string program, string arguments)
    {
        var folder = Folder(out var service);
        var task = service.NewTask(0);
        task.RegistrationInfo.Description = "Looks once a day whether something in your agents’ setup needs you.";
        task.Principal.LogonType = InteractiveToken;
        task.Settings.StartWhenAvailable = true;
        task.Settings.DisallowStartIfOnBatteries = false;
        task.Settings.StopIfGoingOnBatteries = false;
        task.Settings.ExecutionTimeLimit = "PT10M";
        var trigger = task.Triggers.Create(Daily);
        trigger.StartBoundary = DateTime.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "T11:00:00";
        trigger.DaysInterval = 1;
        var action = task.Actions.Create(StartProgram);
        action.Path = program;
        action.Arguments = arguments;
        folder.RegisterTaskDefinition(name, task, CreateOrUpdate, null, null, InteractiveToken, null);
    }

    public void Delete() => Folder(out _).DeleteTask(name, 0);
}
