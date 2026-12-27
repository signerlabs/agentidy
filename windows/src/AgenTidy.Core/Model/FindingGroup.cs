namespace AgenTidy.Core;

public enum FindingGroup { Broken, Conflict, Tidy }

public static class FindingGroupDetails
{
    private static readonly FindingGroup[] all = Enum.GetValues<FindingGroup>();

    extension(FindingGroup)
    {
        public static IReadOnlyList<FindingGroup> AllCases => all;
    }

    extension(FindingGroup group)
    {
        public string RawValue => group switch { FindingGroup.Broken => "broken", FindingGroup.Conflict => "conflict", _ => "tidy" };

        public string Title => group switch { FindingGroup.Broken => "Not working", FindingGroup.Conflict => "Conflicts", _ => "Tidy up" };

        /// <summary>Asset name of the picture on the overview tile.</summary>
        public string Art => group switch { FindingGroup.Broken => "Art/plug", FindingGroup.Conflict => "Art/bubbles", _ => "Art/plates" };
    }
}
