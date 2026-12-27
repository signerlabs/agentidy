using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.Text;

namespace AgenTidy.App;

/// One change on the timeline.
public sealed partial class HistoryRow : UserControl
{
    public HistoryRow(HistoryEntry entry, bool isLast)
    {
        IsTabStop = false;
        var icon = Icons.Disc(entry.Symbol, 38, entry.IsUndone ? Palette.Fill : Palette.Tint, entry.IsUndone ? Palette.Secondary : Palette.OnTint).Top();
        var line = isLast ? null : new Border { Width = 2, CornerRadius = new CornerRadius(1), Background = Palette.Line, HorizontalAlignment = HorizontalAlignment.Center }.Pad(top: 44, bottom: 6);
        if (line is not null) line.VerticalAlignment = VerticalAlignment.Stretch;
        var timeline = Ui.Layers(icon, line);

        var title = Ui.Text(entry.Title, Fonts.ItemTitle, entry.IsUndone ? Palette.Secondary : Palette.Text, Ui.SemiBold);
        if (entry.IsUndone) title.TextDecorations = TextDecorations.Strikethrough;
        var files = Ui.Text(entry.Files.Count > 3 ? $"{entry.Files.Count} files" : entry.Files.Listed(), Fonts.Detail, Palette.Secondary).OneLine();
        FrameworkElement action = entry.IsUndone ? Ui.Text("Undone", brush: Palette.Secondary)
            : new PillButton("Undo", () => App.Store.Undo(entry)).Id("history.undo").Named($"Undo {entry.Title}");
        action.HorizontalAlignment = HorizontalAlignment.Right;

        Content = new Grid
        {
            ColumnSpacing = 18,
            ColumnDefinitions = { new() { Width = GridLength.Auto }, new(), new() { Width = GridLength.Auto }, new() { Width = new GridLength(80) } },
            Children = { timeline, At(1, Ui.Column(3, title, files).Pad(top: 1, bottom: 30)), At(2, Beside(Ui.Text(entry.Date.Brief(), brush: Palette.Secondary))), At(3, Beside(action)) }
        };
    }

    /// Level with the icon.
    private static Grid Beside(FrameworkElement view)
    {
        view.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Layers(view).Sized(height: 38).Top();
    }

    private static FrameworkElement At(int column, FrameworkElement view)
    {
        Grid.SetColumn(view, column);
        return view;
    }
}
