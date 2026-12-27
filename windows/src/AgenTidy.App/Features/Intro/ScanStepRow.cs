using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;

namespace AgenTidy.App;

public sealed partial class ScanStepRow : UserControl
{
    public ScanStepRow(ScanStep step, bool isDone, bool isCurrent, int count)
    {
        IsTabStop = false;
        FrameworkElement mark = isDone ? Icons.Disc("checkmark", 22, Palette.Mint, Palette.DeepGreen)
            : isCurrent ? Ui.Spinner(20)
            : new Ellipse { Width = 21, Height = 21, Stroke = Palette.OnGreen(0.35), StrokeThickness = 1.5 };
        var title = Ui.Text(step.Title, 20, Palette.OnGreen(isDone || isCurrent ? 1 : 0.5), Ui.Medium);
        MaxWidth = 380;
        HorizontalAlignment = HorizontalAlignment.Left;
        Content = new Row(Metrics.Medium, Ui.Layers(mark).Sized(24, 24), title.Fill(), isDone ? Ui.Text(count.ToString(), 20, Palette.OnGreen(), Ui.Bold) : null) { Width = 380, Height = 28 };
    }
}
