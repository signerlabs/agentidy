using System.Collections.Concurrent;

namespace AgenTidy.Core.Tests;

/// <summary>Runs a test the way an app with a window does: everything comes back to one thread.</summary>
public static class OneThread
{
    private sealed class Queue : SynchronizationContext
    {
        public BlockingCollection<(SendOrPostCallback Work, object? State)> Items { get; } = [];
        public override void Post(SendOrPostCallback d, object? state) => Items.Add((d, state));
    }

    public static void Run(Func<Action<Action>, Task> test)
    {
        var before = SynchronizationContext.Current;
        var queue = new Queue();
        SynchronizationContext.SetSynchronizationContext(queue);
        try
        {
            var task = test(work => queue.Post(_ => work(), null));
            while (!task.IsCompleted) if (queue.Items.TryTake(out var item, 50)) item.Work(item.State);
            task.GetAwaiter().GetResult();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }
    }
}
