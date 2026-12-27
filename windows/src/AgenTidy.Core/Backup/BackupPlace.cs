using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Where rules and skills may stand. A backup someone has tampered with must not reach anything else
/// in the home folder, such as a shell profile, a startup item or the settings of an agent.
/// Every path here has forward slashes.
/// </summary>
public static partial class BackupPlace
{
    public static bool IsSkill(string path) => Skill().IsMatch(path) && path.Split('/').All(IsName);

    /// <summary>Rules may be anywhere, because one file can pull in another. They are always plain text.</summary>
    public static bool IsRules(string path)
    {
        var parts = path.Split('/');
        if (parts.Length < 2 || parts[0] != "~" || parts[1].ToLowerInvariant() is "library" or "appdata" || !Text().IsMatch(parts[^1])) return false;
        return parts.Skip(1).All(part => IsName(part) && (part[0] != '.' || part is ".claude" or ".codex" or ".gemini" or ".agents"));
    }

    /// <summary>These end up in a terminal, so they may only add a marketplace and install a plugin.</summary>
    public static bool IsInstall(string commands) => commands.Length > 0 && commands.Split('\n').All(line => Install().IsMatch(line));

    /// <summary>A file inside of a skill.</summary>
    public static bool IsInside(string path) => path.Length > 0 && path.Split('/').All(IsName);

    /// <summary>
    /// False for what Windows reads in another way: "..", a drive, a stream, a device such as "nul", and
    /// a dot or a blank at the end, which it drops.
    /// </summary>
    private static bool IsName(string name) => name.Length > 0 && name[^1] is not ('.' or ' ') && !name.Any(character => character < ' ' || @"\:*?""<>|".Contains(character)) && !Device().IsMatch(name);

    [GeneratedRegex(@"\A~/(?:\.claude|\.codex|\.gemini/config|\.agents)/skills/(?!\.)[^/]+\z")]
    private static partial Regex Skill();

    [GeneratedRegex(@".\.(?:md|markdown|mdc|txt)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Text();

    [GeneratedRegex(@"\A(?:claude|codex|agy) plugin (?:marketplace add [\w.\-]+/[\w.\-]+|(?:install|add) [\w.\-]+(?:@[\w.\-]+)?)\z")]
    private static partial Regex Install();

    [GeneratedRegex(@"\A(?:con|prn|aux|nul|com\d|lpt\d|conin\$|conout\$)(?:\..*)?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Device();
}
