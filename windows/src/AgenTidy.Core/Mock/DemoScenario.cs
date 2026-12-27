namespace AgenTidy.Core;

/// <summary>Starting points for trying the mock. Remove together with the sample data.</summary>
public enum DemoScenario { Experienced, Newcomer, NewPC, NoTools }

public static class DemoScenarioDetails
{
    private static readonly DemoScenario[] all = Enum.GetValues<DemoScenario>();

    extension(DemoScenario)
    {
        public static IReadOnlyList<DemoScenario> AllCases => all;
    }

    extension(DemoScenario scenario)
    {
        /// <summary>What the mock scan finds.</summary>
        public IReadOnlyList<AITool> InstalledTools => scenario switch
        {
            DemoScenario.Experienced => AITool.AllCases,
            DemoScenario.NoTools => [],
            _ => [AITool.Claude, AITool.Codex]
        };

        public string Title => scenario switch
        {
            DemoScenario.Experienced => "Lots set up",
            DemoScenario.Newcomer => "New to agents",
            DemoScenario.NewPC => "New PC",
            _ => "No agents"
        };
    }
}
