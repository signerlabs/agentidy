using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>Finds out which variables an agent can see. Only reads names: values are never kept or shown.</summary>
public sealed partial class VariableFinder
{
    private readonly HashSet<string> names;
    private readonly HashSet<string> seen = new(Paths.Comparer);
    private readonly HomeFolder home;

    /// <summary>Windows doesn't tell upper from lower case here.</summary>
    public IReadOnlySet<string> Names => names;
    /// <summary>False when something in the start files of a shell may set more than can be seen from here.</summary>
    public bool SeesAll { get; private set; } = true;

    public VariableFinder(HomeFolder home, IVariables variables, IMachine machine)
    {
        this.home = home;
        names = new(variables.Names, StringComparer.OrdinalIgnoreCase);
        foreach (var documents in new[] { home["Documents"], home["OneDrive/Documents"], machine.Documents }.OfType<string>().Distinct(Paths.Comparer))
        {
            foreach (var shell in new[] { "PowerShell", "WindowsPowerShell" })
            {
                foreach (var name in new[] { "profile.ps1", "Microsoft.PowerShell_profile.ps1" }) ReadPowerShell(Paths.Join(documents, $"{shell}/{name}"));
            }
        }
        // For people who start their agents in Git Bash.
        foreach (var name in new[] { ".profile", ".bash_profile", ".bashrc" }) ReadBash(home[name]);
    }

    /// <summary>The names in a file with one `NAME=value` per line.</summary>
    public static IReadOnlySet<string> NamesIn(string text) =>
        TextLines.Of(text).Select(line => Setting().Match(line)).Where(match => match.Success).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);

    // MARK: Reading

    private string? Text(string file)
    {
        var real = Links.Resolve(file);
        if (HomeFolder.IsAway(real) || !home.Exists(real) || home.IsFolder(real) || !seen.Add(real)) return null;
        if (TextFile.Read(real) is { } text) return text.Text;
        SeesAll = false;
        return null;
    }

    private void ReadPowerShell(string file)
    {
        if (Text(file) is not { } text) return;
        foreach (var line in TextLines.Of(PowerShellComment().Replace(text, "")))
        {
            var code = line.TrimStart().Starts("#") ? "" : line;
            foreach (Match match in PowerShellName().Matches(code)) names.Add(match.Groups[1].Value);
            if (PowerShellOther().IsMatch(code) && !HarmlessPrograms().IsMatch(code) || KeyPrograms().IsMatch(code)) SeesAll = false;
        }
    }

    private void ReadBash(string file)
    {
        if (Text(file) is not { } text) return;
        foreach (var whole in TextLines.Of(text.Replace("\\\r\n", " ").Replace("\\\n", " ")))
        {
            var line = WithoutComment(whole);
            foreach (Match match in Assignment().Matches(line)) names.Add(match.Groups[1].Value);
            // export NAME, read -r NAME
            foreach (Match match in Declaration().Matches(line)) foreach (Match name in Word().Matches(match.Groups[1].Value)) names.Add(name.Value);
            if (UnclearExport().IsMatch(line) || KeyPrograms().IsMatch(line)) SeesAll = false;
            foreach (Match match in Evaluated().Matches(line)) if (!HarmlessPrograms().IsMatch(match.Groups[1].Value)) SeesAll = false;
            foreach (Match match in Sourced().Matches(line)) Follow(match.Groups[1].Value);
        }
    }

    private void Follow(string target)
    {
        if (target.Starts("<("))
        {
            if (!HarmlessPrograms().IsMatch(target)) SeesAll = false;
            return;
        }
        var path = target.Trim('"', '\'');
        if (HarmlessFiles().IsMatch(path)) return;
        var place = home.Place(path) ?? home[path];
        if (UnclearPath().IsMatch(place)) SeesAll = false; else ReadBash(place);
    }

    private static string WithoutComment(string line)
    {
        char? quote = null;
        var before = ' ';
        var isEscaped = false;
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (isEscaped) isEscaped = false;
            else if (character == '\\' && quote != '\'') isEscaped = true;
            else if (quote is not null)
            {
                if (character == quote) quote = null;
            }
            else if (character is '"' or '\'') quote = character;
            else if (character == '#' && char.IsWhiteSpace(before)) return line[..index];
            before = character;
        }
        return line;
    }

    private const RegexOptions AnyCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\A\s*(?:export\s+)?([A-Za-z_]\w*)\s*=")]
    private static partial Regex Setting();

    [GeneratedRegex("<#.*?#>", RegexOptions.Singleline)]
    private static partial Regex PowerShellComment();

    // $env:NAME = "value", [Environment]::SetEnvironmentVariable("NAME", "value"), Set-Item env:NAME "value"
    [GeneratedRegex("""(?:\$\{?env:|SetEnvironmentVariable\(\s*["']|(?:Set-Item|New-Item|Set-Content|si|ni)\s+(?:-(?:Path|LiteralPath)\s+)?["']?env:\\?)(\w+)""", AnyCase)]
    private static partial Regex PowerShellName();

    [GeneratedRegex(@"(?:^|[;{(|&])\s*\.\s+\S|\bInvoke-Expression\b|\biex\b|\bGet-Secret\b", AnyCase)]
    private static partial Regex PowerShellOther();

    [GeneratedRegex(@"\b([A-Za-z_]\w*)\+?=")]
    private static partial Regex Assignment();

    [GeneratedRegex(@"\b(?:export|typeset|declare|read|setenv)\s([^;&|]*)")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"[A-Za-z_]\w*")]
    private static partial Regex Word();

    [GeneratedRegex("""\bexport\s+(?:-\w+\s+)*["']?[$`]""")]
    private static partial Regex UnclearExport();

    [GeneratedRegex(@"\beval\b(.*)")]
    private static partial Regex Evaluated();

    [GeneratedRegex("""(?:^|[;&|({]|\bthen\b|\bdo\b|\belse\b)\s*(?:builtin\s+)?(?:source|\\?\.)\s+(<\([^)]*\)|"[^"]*"|'[^']*'|[^\s;&|)]+)""")]
    private static partial Regex Sourced();

    /// <summary>Programs that put keys into the shell without naming them here.</summary>
    [GeneratedRegex(@"\b(?:direnv|mise|rtx|op|doppler|aws|dotenv|infisical|vault|envchain|chamber|teller|sops|fnox|varlock)\b")]
    private static partial Regex KeyPrograms();

    /// <summary>Their start-up code only sets things of their own.</summary>
    [GeneratedRegex(@"\b(?:brew|starship|zoxide|fnm|nvm|pyenv|rbenv|nodenv|jenv|goenv|__conda_setup|conda|mamba|atuin|mcfly|thefuck|fzf|oh-my-posh|ssh-agent|g?dircolors|completions?)\b", AnyCase)]
    private static partial Regex HarmlessPrograms();

    [GeneratedRegex(@"nvm\.sh|completion|\.fzf|google-cloud-sdk|\.docker/|sdkman-init|\.cargo/env|\.deno/env|\.local/bin/env|conda\.sh|mamba\.sh|/etc/")]
    private static partial Regex HarmlessFiles();

    [GeneratedRegex(@"[$`*?{]")]
    private static partial Regex UnclearPath();
}
