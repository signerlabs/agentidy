namespace AgenTidy.Core;

/// <summary>One installed copy of a tool. A desktop app brings its own copy, which updates separately from the one in the terminal.</summary>
/// <param name="Version">Null when the app doesn't say which version it carries.</param>
public sealed record ToolInstall(InstallPlace Place, string? Version)
{
    public InstallPlace Id => Place;
}

public enum InstallPlace { Terminal, Desktop }

public static class InstallPlaceDetails
{
    extension(InstallPlace place)
    {
        public string Name => place == InstallPlace.Terminal ? "Terminal" : "Desktop";

        public string Symbol => place == InstallPlace.Terminal ? "terminal" : "macwindow";
    }
}
