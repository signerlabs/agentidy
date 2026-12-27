namespace AgenTidy.Core;

public enum DailyTaskState { None, On, Off }

/// <summary>One entry in Windows Task Scheduler that starts AgenTidy every day.</summary>
public interface IDailyTask
{
    /// <summary>`Off` when it is there and the user turned it off in Task Scheduler.</summary>
    DailyTaskState State { get; }
    void Save(string program, string arguments);
    void Delete();
}
