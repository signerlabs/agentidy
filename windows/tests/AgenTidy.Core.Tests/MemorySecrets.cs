namespace AgenTidy.Core.Tests;

/// <summary>Stands in for Credential Manager.</summary>
public sealed class MemorySecrets : ISecretStore
{
    public Dictionary<string, string> Values { get; } = [];
    public string? Read(string name) => Values.GetValueOrDefault(name);
    public bool Save(string name, string value)
    {
        Values[name] = value;
        return true;
    }
    public void Delete(string name) => Values.Remove(name);
}
