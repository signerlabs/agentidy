using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class RestoreTodoRow : UserControl
{
    public RestoreTodoRow(RestoreTodo todo)
    {
        IsTabStop = false;
        var icon = Ui.Layers(Icons.Icon(todo.Symbol, 18, Palette.Link).Centered()).Sized(26, 22).Top();
        FrameworkElement? action = todo.Link is { } link ? new PillButton("Get", () => Shell.Open(link.AbsoluteUri)).Tip(link.AbsoluteUri).Id($"restore.get.{todo.Id}")
            : todo.Command is { } command ? CopyButton.Make(command).Id($"restore.copy.{todo.Id}")
            : null;
        Content = new Row(13, icon, Ui.Column(5,
            Ui.Text(todo.Title, weight: Ui.Medium),
            Ui.Text(todo.Detail, brush: Palette.Secondary),
            todo.Command is null ? null : RestoreRow.Command(todo.Command)
        ).Fill().Top(), action?.Top());
    }
}
