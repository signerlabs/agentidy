using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// The product's own icon.
public sealed partial class ToolBadge : UserControl
{
    public ToolBadge(AITool tool, double size = 20)
    {
        IsTabStop = false;
        VerticalAlignment = VerticalAlignment.Center;
        var corner = new CornerRadius(size * 0.225);
        Content = Ui.Layers(
            new Border { CornerRadius = corner, Child = Picture.Image(tool.Icon, size, size).Silent() },
            // Keeps the white Gemini tile visible on a white background.
            new Border { CornerRadius = corner, BorderBrush = Palette.Line, BorderThickness = new Thickness(0.75) }
        ).Sized(size, size);
        this.Tip(tool.Name).Named(tool.Name);
        AutomationProperties.SetAutomationControlType(this, AutomationControlType.Image);
    }
}
