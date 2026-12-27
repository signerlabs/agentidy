using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Picks a provider and adds a key for it, or uses the one that is saved.
public sealed partial class APIKeyForm : LiveView
{
    private readonly Action finish;
    private APIProvider provider = Store.AIProvider ?? APIProvider.Claude;
    private string key = "";
    /// The user wants another key than the saved one.
    private bool isReplacing;
    private bool isWorking;
    private ServiceProblem? problem;

    public APIKeyForm(Action cancel, Action finish)
    {
        this.finish = finish;
        List<CapsuleOption<APIProvider>> options = [.. APIProvider.AllCases.Select(provider => new CapsuleOption<APIProvider>(provider, provider.Name))];
        var picker = new CapsulePicker<APIProvider>(options, provider, "ai.provider", choice =>
        {
            (provider, key, problem, isReplacing) = (choice, "", null, false);
            Refresh();
        });
        var next = new PillButton("Continue", Advance, PillButton.Look.Primary) { IsDefault = true }.Id("ai.keyContinue");
        Follow(() => !isWorking && (HasSavedKey || key.Trim().Length > 0), isReady => next.IsEnabled = isReady);
        var spinner = Ui.Spinner();
        Follow(() => isWorking, isOn => spinner.Visibility = isOn ? Visibility.Visible : Visibility.Collapsed);

        Content = new SheetFrame(
            "Use your API key",
            "It stays in Windows Credential Manager on this PC. The provider bills you for what you use: a few cents for a small setup, a dollar or more for a large one.",
            Ui.Column(Metrics.Medium,
                picker,
                Part(() => (provider, HasSavedKey), state => state.HasSavedKey ? Saved() : Entry()),
                Part(() => provider == APIProvider.Gemini, isGemini => isGemini ? Ui.Label("info.circle", "On Google’s free tier, Google may use what you send to improve its products.", Palette.Secondary) : null),
                Part(() => problem, problem => problem is null ? null : new Problem(problem.Message, "ai.keyProblem")),
                Store.IsDemo ? Ui.Label("theatermasks", "Sample data. Don’t enter a real key.", Palette.Secondary, Fonts.Detail) : null
            ),
            null, [spinner, next, new PillButton("Cancel", cancel) { IsCancel = true }]);
    }

    private bool HasSavedKey => Store.SavedKeys.Contains(provider) && !isReplacing;

    private Border Saved()
    {
        var card = Ui.Card(new Row(Metrics.Small,
            Ui.Label("checkmark", "Saved on this PC", Palette.Link).Fill(),
            new PillButton("Replace", () => { isReplacing = true; Refresh(); }).Id("ai.keyReplace"),
            new PillButton("Remove", () => Store.RemoveKey(provider)).Id("ai.keyRemove")
        ), padding: new Thickness(14, 0, 8, 0));
        card.Height = 54;
        return card;
    }

    private StackPanel Entry()
    {
        var field = Fields.Secret($"{provider.Name} API key", $"{provider.Name} API key", key, text => { key = text; Refresh(); }).Id("ai.keyField");
        field.Loaded += (_, _) => field.Focus(FocusState.Programmatic);
        return Ui.Column(Metrics.Medium, field, Ui.WebLink($"Get a key from {provider.Company}", provider.KeyPage));
    }

    private async void Advance()
    {
        if (HasSavedKey)
        {
            Store.UseKey(provider);
            finish();
            return;
        }
        (isWorking, problem) = (true, null);
        Refresh();
        try
        {
            await Store.AddKeyAsync(key.Trim(), provider);
            key = "";
            finish();
        }
        catch (ServiceException error) { problem = error.Problem; }
        isWorking = false;
        Refresh();
    }
}
