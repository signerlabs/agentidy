using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class AccountSheet : UserControl
{
    public AccountSheet()
    {
        IsTabStop = false;
        static void Close() => App.Store.Sheet = null;
        Content = new SheetFrame("Your account", App.Store.AccountEmail, Ui.Text("Keeps your backups, so you can set up another computer from them."),
            new PillButton("Sign Out", () =>
            {
                App.Store.SignOut();
                Close();
            }).Id("account.signOut"),
            [new PillButton("Done", Close, PillButton.Look.Primary) { IsDefault = true, IsCancel = true }.Id("account.done")], 480);
    }
}
