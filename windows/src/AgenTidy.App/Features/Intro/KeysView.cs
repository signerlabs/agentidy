using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using RadialGradientBrush = Microsoft.UI.Xaml.Media.RadialGradientBrush;

namespace AgenTidy.App;

/// Four keys, one per kind of configuration, with the tools around them.
public sealed partial class KeysView : LiveView
{
    /// Back to front, so nearer keys cover the ones behind.
    private static readonly AssetKind[] order = [AssetKind.Skill, AssetKind.Rules, AssetKind.Plugin, AssetKind.Mcp];
    /// Everything is placed on a square of this size, and scaled to fit.
    private const double Side = 620;

    public KeysView()
    {
        var square = new Grid { Width = Side, Height = Side };
        Follow(() => (IsScanning, Palette.IsContrast), key => square.Background = key.IsContrast ? null : Glow(key.IsScanning ? 0.34 : 0.24));
        square.Children.Add(Part(() => IsScanning && Motion.IsOn, isScanning => isScanning ? new ScanPulse() : null));
        foreach (var (kind, index) in order.Select((kind, index) => (kind, index)))
        {
            var key = new KeyView(kind, index * 0.35);
            Follow(() => IsLit(kind), key.Light);
            Follow(() => IsScanning && !Store.HasFinishedScan && Store.ScanStep.Kind == kind, key.Lift);
            square.Children.Add(key);
        }
        foreach (var tool in AITool.AllCases)
        {
            var (x, y) = tool switch { AITool.Claude => (0.17, 0.15), AITool.Codex => (0.88, 0.23), _ => (0.80, 0.86) };
            const double size = Side * 0.115;
            var holder = Part(() => Store.Stage == AppStage.Welcome || Store.FoundTools.Contains(tool), isShown => isShown ? Pop(new Picture(tool.Icon, size, size, 28, 8)) : null);
            holder.HorizontalAlignment = HorizontalAlignment.Left;
            holder.VerticalAlignment = VerticalAlignment.Top;
            square.Children.Add(holder.Pad(Side * x - size / 2, Side * y - size / 2));
        }
        Content = new Viewbox { Child = square };
        this.Named("Rules, skills, MCP servers and plugins");
        AutomationProperties.SetAutomationControlType(this, AutomationControlType.Image);
    }

    private static bool IsScanning => Store.Stage == AppStage.Scanning;

    /// All lit on the welcome screen, then dark until the scan reaches each kind. The tool icons do the same.
    private static bool IsLit(AssetKind kind) => Store.Stage switch
    {
        AppStage.Welcome => true,
        AppStage.Scanning => ScanStep.AllCases.Any(step => step.Kind == kind && (Store.HasFinishedScan || step <= Store.ScanStep)),
        _ => false
    };

    private static RadialGradientBrush Glow(double opacity) => new()
    {
        RadiusX = 0.52, RadiusY = 0.52,
        GradientStops = { new GradientStop { Color = Palette.MintColor.With(opacity), Offset = 0 }, new GradientStop { Color = Palette.MintColor.With(0), Offset = 1 } }
    };

    private static Picture Pop(Picture picture)
    {
        picture.FadeIn(0.25);
        if (!Motion.IsOn) return picture;
        var transform = Motion.Transform(picture);
        var board = new Storyboard();
        var ease = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut };
        board.Animate(transform, "ScaleX", 0.3, 1, 0.45, 0, ease);
        board.Animate(transform, "ScaleY", 0.3, 1, 0.45, 0, ease);
        picture.Loaded += (_, _) => board.Begin();
        return picture;
    }
}
