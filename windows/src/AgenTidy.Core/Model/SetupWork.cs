namespace AgenTidy.Core;

/// <summary>What someone uses an agent for.</summary>
public enum SetupWork { Writing, Websites, Numbers, Research, Planning }

public static class SetupWorkDetails
{
    private static readonly SetupWork[] all = Enum.GetValues<SetupWork>();

    extension(SetupWork)
    {
        public static IReadOnlyList<SetupWork> AllCases => all;
    }

    extension(SetupWork work)
    {
        public string RawValue => work switch
        {
            SetupWork.Writing => "Writing",
            SetupWork.Websites => "Websites and apps",
            SetupWork.Numbers => "Spreadsheets",
            SetupWork.Research => "Research",
            _ => "Planning"
        };

        /// <summary>What Discover suggests to someone who picked this answer.</summary>
        public string SuggestedItemID => work switch
        {
            SetupWork.Writing => "plain-words",
            SetupWork.Websites => "page-check",
            SetupWork.Numbers => "chart-maker",
            SetupWork.Research => "sheet-reader",
            _ => "trip-planner"
        };
    }
}
