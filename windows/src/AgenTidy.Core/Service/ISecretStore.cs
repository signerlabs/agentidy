namespace AgenTidy.Core;

/// <summary>Keeps secrets where other users of the PC can't read them.</summary>
public interface ISecretStore
{
    string? Read(string name);
    /// <summary>False when Windows didn't take it.</summary>
    bool Save(string name, string value);
    void Delete(string name);
}
