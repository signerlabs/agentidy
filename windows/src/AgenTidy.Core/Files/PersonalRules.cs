using System.Text;

namespace AgenTidy.Core;

/// <summary>The file each agent reads in every project, for rules about the person rather than the work.</summary>
public sealed class PersonalRules(HomeFolder home)
{
    // Claude Code: https://code.claude.com/docs/en/memory
    // Codex: https://learn.chatgpt.com/docs/agent-configuration/agents-md
    // Antigravity: https://antigravity.google/docs/rules
    private static string[] Places(AITool tool) => tool switch
    {
        AITool.Claude => [".claude/CLAUDE.md"],
        AITool.Codex => [".codex/AGENTS.md", ".codex/AGENTS.override.md"],
        _ => [".gemini/GEMINI.md", ".gemini/AGENTS.md", ".gemini/config/AGENTS.md", ".gemini/config/GEMINI.md"]
    };

    /// <summary>Where new rules go.</summary>
    public string File(AITool tool) => home[Places(tool)[0]];

    /// <summary>True when the agent has rules in any of the places it reads.</summary>
    public bool Exist(AITool tool) => Places(tool).Any(place => !IsBlank(home[place]));

    /// <summary>Never touches a file that has something in it.</summary>
    public IReadOnlyList<FileAction> Actions(string text, ToolSet tools) =>
        [.. tools.Where(tool => !Exist(tool)).Select(FileAction (tool) =>
            home.Exists(File(tool)) ? new FileAction.ReplaceFile(File(tool), Encoding.UTF8.GetBytes(text)) : new FileAction.Create(File(tool), text))];

    /// <summary>Also true for a file that isn't there. One that can't be read counts as having something in it.</summary>
    private bool IsBlank(string file) => !home.Exists(file) || TextFile.Read(file)?.Text.IsBlank() == true;
}
