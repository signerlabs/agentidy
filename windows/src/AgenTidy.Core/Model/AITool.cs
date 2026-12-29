namespace AgenTidy.Core;

/// <summary>The agents the first release looks at.</summary>
public enum AITool { Claude, Codex, Gemini }

public static class AIToolDetails
{
    private static readonly AITool[] all = Enum.GetValues<AITool>();

    extension(AITool)
    {
        public static IReadOnlyList<AITool> AllCases => all;

        public static AITool? FromRawValue(string value) => all.Where(tool => tool.RawValue == value).Select(tool => (AITool?)tool).FirstOrDefault();
    }

    extension(AITool tool)
    {
        /// <summary>What it is called in files and on the server.</summary>
        public string RawValue => tool switch { AITool.Claude => "claude", AITool.Codex => "codex", _ => "gemini" };

        public string Name => tool switch { AITool.Claude => "Claude Code", AITool.Codex => "Codex", _ => "Gemini" };

        /// <summary>The maker's own page for installing it.</summary>
        public Uri DownloadPage => new(tool switch
        {
            AITool.Claude => "https://code.claude.com/docs/en/quickstart",
            AITool.Codex => "https://developers.openai.com/codex/quickstart",
            _ => "https://antigravity.google/download"
        });

        /// <summary>Whose key lets the maker of its models count the tokens.</summary>
        public APIProvider Provider => tool switch { AITool.Claude => APIProvider.Claude, AITool.Codex => APIProvider.OpenAI, _ => APIProvider.Gemini };

        /// <summary>Asset name of the product's own icon.</summary>
        public string Icon => $"Tools/{tool.RawValue}";
    }
}
