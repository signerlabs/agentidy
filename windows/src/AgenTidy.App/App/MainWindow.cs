using System.Globalization;
using System.Runtime.InteropServices;
using AgenTidy.Core;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using Windows.UI.ViewManagement;

namespace AgenTidy.App;

public sealed partial class MainWindow : Window
{
    private const string Place = "window";

    private readonly SettingsFile settings;
    private readonly UISettings colors = new();
    private readonly AccessibilitySettings accessibility = new();
    /// Where the window is when it isn't maximized.
    private RectInt32 frame;

    public RootView Root { get; } = new();

    public MainWindow(SettingsFile settings, IReadOnlyList<string> arguments)
    {
        this.settings = settings;
        Title = "AgenTidy";
        Content = Root;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AgenTidy.ico"));
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(Root.DragArea);

#if DEBUG
        // For pictures that look the same on every PC.
        string? After(string name) => arguments.SkipWhile(argument => argument != name).Skip(1).FirstOrDefault();
        if (After("-atTheme") is { } theme) Root.RequestedTheme = theme == "dark" ? ElementTheme.Dark : ElementTheme.Light;
        Motion.IsForced = arguments.Contains("-atMotion");
        // For looking at the contrast colors without changing Windows.
        Palette.IsContrastForced = arguments.Contains("-atContrast");
        PutInPlace(After("-atSize")?.Split('x').Select(int.Parse).ToArray());
#else
        PutInPlace(null);
#endif
        Root.ActualThemeChanged += (_, _) => FollowColors();
        // Contrast themes don't always change the theme.
        colors.ColorValuesChanged += (_, _) => DispatcherQueue.TryEnqueue(() => UiContext.Guard(FollowColors));
        FollowColors();

        // Another screen can have another scale.
        Root.Loaded += (_, _) => Root.XamlRoot.Changed += (_, _) => LimitSize();
        AppWindow.Changed += (_, args) =>
        {
            if ((args.DidPositionChange || args.DidSizeChange) && Presenter is { State: OverlappedPresenterState.Restored }) frame = Now;
        };
        Closed += (_, _) => settings.Set(Place, string.Join(' ', new[] { frame.X, frame.Y, frame.Width, frame.Height, Presenter?.State == OverlappedPresenterState.Maximized ? 1 : 0 }));
        // The user may have been in Windows' Settings.
        Activated += (_, args) => { if (args.WindowActivationState != WindowActivationState.Deactivated) App.Store.Reminder.Refresh(); };
    }

    private OverlappedPresenter? Presenter => AppWindow.Presenter as OverlappedPresenter;
    private RectInt32 Now => new(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);

    /// A second start, or a click on a notification.
    public void ComeForward()
    {
        if (Presenter is { State: OverlappedPresenterState.Minimized } presenter) presenter.Restore();
        Activate();
        SetForegroundWindow(Win32Interop.GetWindowFromWindowId(AppWindow.Id));
    }

    // MARK: Size and place

    private void PutInPlace(int[]? size)
    {
        int[] saved = [.. (settings.Text(Place) ?? "").Split(' ').Select(part => int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : 0)];
        // The screen it was on last time, which sets the scale.
        if (saved is [var x, var y, _, _, _]) AppWindow.Move(new PointInt32(x, y));
        var screen = Screen;
        // With the invisible border around it.
        SizeInt32 Whole(int width, int height) => new(Scaled(width) + AppWindow.Size.Width - AppWindow.ClientSize.Width, Scaled(height) + AppWindow.Size.Height - AppWindow.ClientSize.Height);

        LimitSize();
        // Larger than the screen, only for pictures.
        if (size is not null && Presenter is { } presenter) (presenter.PreferredMaximumWidth, presenter.PreferredMaximumHeight) = (8000, 8000);
        if (size is [var wide, var tall])
        {
            AppWindow.Move(new PointInt32(screen.X, screen.Y));
            AppWindow.Resize(Whole(wide, tall));
        }
        else
        {
            var isNew = saved is not [_, _, > 0, > 0, _];
            if (isNew) AppWindow.Resize(Whole(1260, 820)); else AppWindow.Resize(new SizeInt32(saved[2], saved[3]));
            var (width, height) = (Math.Min(AppWindow.Size.Width, screen.Width), Math.Min(AppWindow.Size.Height, screen.Height));
            AppWindow.MoveAndResize(new RectInt32(
                isNew ? screen.X + (screen.Width - width) / 2 : Math.Clamp(saved[0], screen.X, screen.X + screen.Width - width),
                isNew ? screen.Y + (screen.Height - height) / 2 : Math.Clamp(saved[1], screen.Y, screen.Y + screen.Height - height),
                width, height));
        }
        frame = Now;
        if (size is null && saved is [_, _, _, _, 1]) Presenter?.Maximize();
    }

    private RectInt32 Screen => DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;

    private int Scaled(double length) => (int)Math.Round(length * GetDpiForWindow(Win32Interop.GetWindowFromWindowId(AppWindow.Id)) / 96);

    private void LimitSize()
    {
        if (Presenter is not { } presenter) return;
        // With everything enlarged on a small screen, the smallest size may not fit.
        presenter.PreferredMinimumWidth = Math.Min(Scaled(1020), Screen.Width);
        presenter.PreferredMinimumHeight = Math.Min(Scaled(700), Screen.Height);
    }

    // MARK: Colors

    private void FollowColors()
    {
        var isContrast = accessibility.HighContrast || Palette.IsContrastForced;
        Palette.Use(Root.ActualTheme, isContrast);
        var bar = AppWindow.TitleBar;
        // Windows' own colors in a contrast theme, white on the green window otherwise.
        bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = isContrast ? null : Colors.Transparent;
        bar.ButtonForegroundColor = isContrast ? null : Colors.White;
        bar.ButtonInactiveForegroundColor = isContrast ? null : Palette.Rgb(0xFFFFFF, 0.6);
        bar.ButtonHoverBackgroundColor = isContrast ? null : Palette.Rgb(0xFFFFFF, 0.14);
        bar.ButtonHoverForegroundColor = bar.ButtonPressedForegroundColor = isContrast ? null : Colors.White;
        bar.ButtonPressedBackgroundColor = isContrast ? null : Palette.Rgb(0xFFFFFF, 0.08);
    }

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial int SetForegroundWindow(nint window);
}
