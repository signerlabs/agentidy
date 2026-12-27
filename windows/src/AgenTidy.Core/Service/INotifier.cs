namespace AgenTidy.Core;

/// <summary>Shows Windows notifications.</summary>
public interface INotifier
{
    /// <summary>False when Windows or the user doesn't want notifications from AgenTidy.</summary>
    bool IsAllowed { get; }
    void Show(string title, string body);
}
