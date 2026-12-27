using Microsoft.Win32;

namespace AgenTidy.Core;

/// <summary>This PC as it is.</summary>
public sealed class Machine : IMachine
{
    private const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string Packages = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

    public IReadOnlyList<string> SearchFolders
    {
        get
        {
            using var own = Registry.CurrentUser.OpenSubKey("Environment");
            using var shared = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment");
            // The registry has what was added after AgenTidy started.
            return Folders([Environment.GetEnvironmentVariable("PATH"), shared?.GetValue("Path") as string, own?.GetValue("Path") as string]);
        }
    }

    /// <summary>Leaves out other computers, which could keep the scan waiting.</summary>
    internal static IReadOnlyList<string> Folders(IEnumerable<string?> paths) =>
    [
        .. paths.SelectMany(path => (path ?? "").Split(';')).Select(folder => Environment.ExpandEnvironmentVariables(folder.Trim().Trim('"')))
            .Where(folder => folder.Length > 2 && folder[1] == ':').Select(Paths.Full).OfType<string>().Append(Environment.SystemDirectory).Distinct(Paths.Comparer)
    ];

    public IReadOnlyList<string> ProgramEndings => Environment.GetEnvironmentVariable("PATHEXT") is { Length: > 0 } endings
        ? [.. endings.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(ending => ending.Starts("."))] : NoMachine.UsualEndings;

    public string? ProgramFiles => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    public string? ProgramData => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    public string? Documents => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public string? ClaudePolicy
    {
        get
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\ClaudeCode");
            return key?.GetValue("Settings") as string;
        }
    }

    public bool HasPackage(string family)
    {
        // A full name is Name_Version_Architecture_Resource_Publisher, and the family is its first and last part.
        var parts = family.Split('_');
        using var packages = Registry.CurrentUser.OpenSubKey(Packages);
        return packages?.GetSubKeyNames().Any(name =>
            name.StartsWith(parts[0] + "_", StringComparison.OrdinalIgnoreCase) && name.EndsWith("_" + parts[^1], StringComparison.OrdinalIgnoreCase)) == true;
    }

    public InstalledApp? App(string key)
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var apps = root.OpenSubKey(Uninstall);
            if (apps?.GetSubKeyNames().FirstOrDefault(name => name.StartsWith(key, StringComparison.OrdinalIgnoreCase)) is not { } found) continue;
            using var app = apps.OpenSubKey(found);
            return new(app?.GetValue("DisplayVersion") as string);
        }
        return null;
    }

    public bool IsBuiltIn(string root)
    {
        try
        {
            // Doesn't wake up or wait for anything.
            return new DriveInfo(root).DriveType == DriveType.Fixed;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
