namespace AgenTidy.Core;

/// <summary>The environment variables that programs started from now on get.</summary>
public interface IVariables
{
    /// <summary>Every name that is set, for this user or for everyone.</summary>
    IReadOnlySet<string> Names { get; }
    /// <summary>The value this user has set. Null when there is none.</summary>
    string? Own(string name);
    void Set(string name, string value);
    void Remove(string name);
}
