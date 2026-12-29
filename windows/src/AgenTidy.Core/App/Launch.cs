using System.Security.Cryptography;
using System.Text;

namespace AgenTidy.Core;

/// <summary>
/// How AgenTidy was started, and where it keeps its own things. With `-atHome` everything moves into that
/// folder: settings, history, sign-in and variables. Nothing of the real user is touched then.
/// </summary>
public sealed class Launch
{
    private readonly IMachine machine = new NoMachine();

    public HomeFolder Home { get; }
    /// <summary>Settings, guidance and history. Only this user can open it.</summary>
    public string DataFolder { get; }
    public SettingsFile Settings { get; }
    public ISecretStore Secrets { get; }
    public IVariables Variables { get; }
    /// <summary>Sets apart what Windows keeps for another home folder. Empty for the real one.</summary>
    public string Suffix { get; } = "";
    /// <summary>`-atDevice` makes this another computer, for trying out a restore on one PC.</summary>
    public string? Device { get; }
    /// <summary>`-atServer http://127.0.0.1:8787` uses another server.</summary>
    public Uri? Server { get; }
    /// <summary>`-atProvider http://127.0.0.1:9000` uses a stand-in for the AI providers.</summary>
    public Uri? Provider { get; }
    public bool IsFastDemo { get; }
    public bool IsDailyCheck { get; }

    public Launch(IReadOnlyList<string> arguments, ISecretStore? secrets = null)
    {
        string? After(string name)
        {
            for (var index = 0; index < arguments.Count - 1; index++) if (arguments[index] == name) return arguments[index + 1];
            return null;
        }

        if (After("-atHome") is { } home)
        {
            Home = new HomeFolder(home);
            Suffix = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Home.Url.ToLowerInvariant())))[..12].ToLowerInvariant();
            DataFolder = Home["AppData/Local/SignerLabs/AgenTidy"];
            Variables = new FileVariables(Paths.Join(DataFolder, "variables.json"));
        }
        else
        {
            machine = new Machine();
            Home = new HomeFolder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), machine.IsBuiltIn);
            DataFolder = Paths.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SignerLabs/AgenTidy");
            Variables = new UserVariables();
        }
        Settings = new SettingsFile(Paths.Join(DataFolder, "settings.json"));
        Secrets = secrets ?? new CredentialStore();
        Device = After("-atDevice");
        Server = Address(After("-atServer"));
        Provider = Address(After("-atProvider"));
        IsFastDemo = arguments.Contains("-atFastDemo");
        IsDailyCheck = arguments.Contains(DailyReminder.Argument);
    }

    private static Uri? Address(string? text) => Uri.TryCreate(text, UriKind.Absolute, out var address) && address.Scheme is "http" or "https" ? address : null;

    public FileChanger Changer() => new(Paths.Join(DataFolder, "History"), Variables);

    public PCScanner Scanner() => new(Home, Variables, machine);

    /// <summary>Tells what the agents read of the files as this folder shows them, for the agents and projects a scan found.</summary>
    public LoadCounter Counter(HomeFolder home, ScanResult like) => LoadCounter.Of(home, like, Variables, machine);
}
