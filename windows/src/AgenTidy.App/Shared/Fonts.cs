using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// The same scale as on the Mac.
public static class Fonts
{
    public const double Hero = 46;
    public const double PageTitle = 32;
    public const double SectionTitle = 21;
    public const double ItemTitle = 16;
    public const double Reading = 17;
    public const double Content = 15;
    public const double Detail = 13;
    public const double Code = 13.5;

    /// Windows 11 has a cut of its font for large sizes. Windows 10 has neither.
    public static FontFamily Display { get; } = new("Segoe UI Variable Display, Segoe UI");
    public static FontFamily Mono { get; } = new("Cascadia Mono, Consolas");
    public static FontFamily Symbols { get; } = new("Segoe Fluent Icons, Segoe MDL2 Assets");
}
