namespace AgenTidy.Core;

public enum MainSection { Checkup, Discover, Setup, History, Backup }

public static class MainSectionDetails
{
    private static readonly MainSection[] all = Enum.GetValues<MainSection>();

    extension(MainSection)
    {
        public static IReadOnlyList<MainSection> AllCases => all;

        /// <summary>Discover is hidden for now. Turn this on to bring back every way into it.</summary>
        public static bool ShowsDiscover => false;

        public static IReadOnlyList<MainSection> Visible => [.. all.Where(section => MainSection.ShowsDiscover || section != MainSection.Discover)];
    }

    extension(MainSection section)
    {
        public string RawValue => section.ToString().ToLowerInvariant();

        public string Title => section switch
        {
            MainSection.Checkup => "Checkup",
            MainSection.Discover => "Discover",
            MainSection.Setup => "My Setup",
            MainSection.History => "History",
            _ => "Backup"
        };

        public string Symbol => section switch
        {
            MainSection.Checkup => "checklist",
            MainSection.Discover => "square.grid.2x2",
            MainSection.Setup => "slider.horizontal.3",
            MainSection.History => "clock.arrow.circlepath",
            _ => "icloud"
        };
    }
}
