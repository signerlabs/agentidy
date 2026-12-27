using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Escape doesn't close it: the code is never shown again.
public sealed partial class RecoveryCodeSheet : UserControl
{
    public RecoveryCodeSheet()
    {
        IsTabStop = false;
        var code = App.Store.Cloud?.RecoveryCode ?? "";
        var text = Ui.Text(code, 26, weight: Ui.SemiBold).Selectable().Centered().Id("recovery.code");
        text.FontFamily = Fonts.Mono;
        text.TextAlignment = TextAlignment.Center;
        Content = new SheetFrame("Keep this recovery code", "If you lose this PC, it brings your setup back on a new one. It’s only shown now.",
            Ui.Card(text, padding: new Thickness(12, 22, 12, 22)),
            CopyButton.Make(code, "doc.on.doc").Id("recovery.copy"),
            [new PillButton("I Saved It", () => App.Store.Sheet = null, PillButton.Look.Primary) { IsDefault = true }.Id("recovery.done")], 480);
        Unloaded += (_, _) => { if (App.Store.Cloud is { } cloud) cloud.RecoveryCode = null; };
    }
}
