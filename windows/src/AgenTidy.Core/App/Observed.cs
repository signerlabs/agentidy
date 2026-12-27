using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AgenTidy.Core;

/// <summary>Tells the interface about every change, and once more when a round of changes is over.</summary>
/// <param name="post">Runs something later, on the thread of the interface.</param>
public abstract class Observed(Action<Action> post) : ObservableObject
{
    private bool isAnnounced;

    /// <summary>Raised once after any number of changes. What is worked out from the properties is up to date then.</summary>
    public event Action? Changed;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        Announce();
    }

    protected void Announce()
    {
        if (isAnnounced) return;
        isAnnounced = true;
        post(() =>
        {
            isAnnounced = false;
            Changed?.Invoke();
        });
    }
}
