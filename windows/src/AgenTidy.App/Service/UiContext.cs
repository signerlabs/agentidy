using Microsoft.UI.Dispatching;

namespace AgenTidy.App;

/// Runs what comes after an await on the thread of the window. WinUI's own one ends the app without a word
/// when something fails there.
public sealed class UiContext(DispatcherQueue queue) : SynchronizationContext
{
    public override void Post(SendOrPostCallback callback, object? state) => queue.TryEnqueue(() => Guard(() => callback(state)));

    public override void Send(SendOrPostCallback callback, object? state)
    {
        if (!queue.HasThreadAccess) throw new NotSupportedException();
        callback(state);
    }

    public override SynchronizationContext CreateCopy() => new UiContext(queue);

    public static void Guard(Action action)
    {
        try { action(); } catch (Exception error) when (Log.CanGoOnAfter(error)) { }
    }
}
