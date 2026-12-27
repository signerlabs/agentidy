namespace AgenTidy.Core;

public enum ScanStep { Tools, Rules, Skills, Mcp, Plugins }

public static class ScanStepDetails
{
    private static readonly ScanStep[] all = Enum.GetValues<ScanStep>();

    extension(ScanStep)
    {
        public static IReadOnlyList<ScanStep> AllCases => all;
    }

    extension(ScanStep step)
    {
        public string Title => step switch
        {
            ScanStep.Tools => "Agents",
            ScanStep.Rules => "Rules",
            ScanStep.Skills => "Skills",
            ScanStep.Mcp => "MCP servers",
            _ => "Plugins"
        };

        /// <summary>The kind of configuration this step looks for.</summary>
        public AssetKind? Kind => step switch
        {
            ScanStep.Rules => AssetKind.Rules,
            ScanStep.Skills => AssetKind.Skill,
            ScanStep.Mcp => AssetKind.Mcp,
            ScanStep.Plugins => AssetKind.Plugin,
            _ => null
        };
    }
}
