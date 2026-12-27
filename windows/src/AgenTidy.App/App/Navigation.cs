namespace AgenTidy.App;

/// Settings is a page here, where the Mac has a window of its own for it.
public static class Navigation
{
    public static event Action? Changed;
    /// What had the focus is gone. It goes to the open page's row in the sidebar.
    public static event Action? FocusLost;

    public static void FocusSidebar() => FocusLost?.Invoke();

    public static bool ShowsSettings
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke();
        }
    }
}
