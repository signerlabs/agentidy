namespace AgenTidy.Core;

/// <summary>Keeps one secret in Windows Credential Manager.</summary>
/// <param name="Service">What it is, as Credential Manager shows it.</param>
/// <param name="Account">Whose it is: a server or a provider.</param>
public sealed record Keychain(string Service, string Account, Launch Launch)
{
    public const string SignIn = "AgenTidy sign-in";
    public const string Device = "AgenTidy device";
    public const string ApiKey = "AgenTidy API key";

    private string Name => $"{Service}: {Account}" + (Launch.Suffix.Length == 0 ? "" : $" [{Launch.Suffix}]");

    public string? Read() => Launch.Secrets.Read(Name);
    public bool Save(string value) => Launch.Secrets.Save(Name, value);
    public void Delete() => Launch.Secrets.Delete(Name);
}
