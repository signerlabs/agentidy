namespace AgenTidy.App;

public static class CopyButton
{
    /// Says so once the text is on the clipboard.
    public static PillButton Make(string text, string? symbol = null)
    {
        PillButton button = null!;
        button = new PillButton("Copy", async () => { if (await Shell.CopyAsync(text)) button.Title = "Copied"; }, symbol: symbol);
        return button;
    }
}
