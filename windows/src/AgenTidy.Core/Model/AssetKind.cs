namespace AgenTidy.Core;

/// <summary>The kinds of configuration AgenTidy reads.</summary>
public enum AssetKind { Rules, Skill, Mcp, Plugin }

public static class AssetKindDetails
{
    private static readonly AssetKind[] all = Enum.GetValues<AssetKind>();

    extension(AssetKind)
    {
        public static IReadOnlyList<AssetKind> AllCases => all;

        public static AssetKind? FromRawValue(string? value) => all.Where(kind => kind.RawValue == value).Select(kind => (AssetKind?)kind).FirstOrDefault();
    }

    extension(AssetKind kind)
    {
        public string RawValue => kind switch { AssetKind.Rules => "rules", AssetKind.Skill => "skill", AssetKind.Mcp => "mcp", _ => "plugin" };

        public string Name => kind switch { AssetKind.Rules => "Rules", AssetKind.Skill => "Skill", AssetKind.Mcp => "MCP server", _ => "Plugin" };

        public string PluralName => kind switch { AssetKind.Rules => "Rules", AssetKind.Skill => "Skills", AssetKind.Mcp => "MCP servers", _ => "Plugins" };

        public string Symbol => kind switch { AssetKind.Rules => "text.page", AssetKind.Skill => "wand.and.stars", AssetKind.Mcp => "powerplug", _ => "puzzlepiece.extension" };
    }
}
