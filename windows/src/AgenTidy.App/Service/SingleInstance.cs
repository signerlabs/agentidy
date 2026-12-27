using System.Runtime.InteropServices;
using Microsoft.Windows.AppLifecycle;

namespace AgenTidy.App;

/// One window per data folder. A second start brings the first one forward and ends.
public static unsafe partial class SingleInstance
{
    /// Raised on a background thread.
    public static event Action? StartedAgain;

    /// True when this start was handed over.
    public static bool HandOver(string key)
    {
        AppInstance first;
        try { first = AppInstance.FindOrRegisterForKey(key); }
        catch (Exception error) when (error is COMException or InvalidOperationException)
        {
            Log.Write($"single instance: {error.Message}");
            return false;
        }
        if (first.IsCurrent)
        {
            first.Activated += (_, _) => StartedAgain?.Invoke();
            return false;
        }
        var arguments = AppInstance.GetCurrent().GetActivatedEventArgs();
        // Only the program the user just started may let another one come to the front.
        AllowSetForegroundWindow(first.ProcessId);
        using var done = new ManualResetEvent(false);
        _ = Task.Run(() =>
        {
            try { first.RedirectActivationToAsync(arguments).AsTask().Wait(TimeSpan.FromSeconds(10)); }
            catch (AggregateException error) { Log.Write($"single instance: {error.InnerException?.Message}"); }
            finally { done.Set(); }
        });
        // This thread belongs to the interface, so it has to wait in a way that keeps COM going.
        var handle = done.SafeWaitHandle.DangerousGetHandle();
        CoWaitForMultipleObjects(0, 15_000, 1, &handle, out _);
        return true;
    }

    [LibraryImport("user32.dll")]
    private static partial int AllowSetForegroundWindow(uint process);

    [LibraryImport("ole32.dll")]
    private static partial int CoWaitForMultipleObjects(uint flags, uint timeout, uint count, nint* handles, out uint index);
}
