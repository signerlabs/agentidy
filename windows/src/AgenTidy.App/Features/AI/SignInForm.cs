using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace AgenTidy.App;

/// Email and one-time code. With sample data any address and any code will do.
public sealed partial class SignInForm : LiveView
{
    private readonly Action finish;
    private readonly TextBox emailField, codeField;
    private bool hasSentCode;
    private bool isWorking;
    private ServiceProblem? problem;

    public SignInForm(Action cancel, Action finish)
    {
        this.finish = finish;
        emailField = Fields.Text("Email", "you@example.com", "", _ => Refresh()).Id("signIn.email");
        emailField.InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.EmailSmtpAddress) } };
        codeField = Fields.Text("Code", "6-digit code", "", _ => Refresh()).Id("signIn.code");
        codeField.InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.Number) } };

        var next = new PillButton("Send Code", Advance, PillButton.Look.Primary) { IsDefault = true }.Id("signIn.continue");
        Follow(() => !isWorking && (hasSentCode ? codeField.Text.Length > 0 : emailField.Text.Contains('@')), isReady => next.IsEnabled = isReady);
        var spinner = Ui.Spinner();
        Follow(() => isWorking, isOn => spinner.Visibility = isOn ? Visibility.Visible : Visibility.Collapsed);
        var back = new PillButton("Back", GoBack).Id("signIn.back");
        var frame = new SheetFrame("", "",
            Ui.Column(Metrics.Medium,
                emailField, codeField,
                Part(() => problem, problem => problem is null ? null : new Problem(problem.Message, "signIn.problem")),
                Store.IsDemo ? Ui.Label("theatermasks", "Sample data. Any email and any code will do.", Palette.Secondary, Fonts.Detail) : null
            ),
            back, [spinner, next, new PillButton("Cancel", cancel) { IsCancel = true }], 480) { FirstField = emailField };
        Follow(() => hasSentCode, hasSent =>
        {
            frame.Show(hasSent ? "Enter your code" : "Sign in with email", hasSent ? $"We sent 6 digits to {emailField.Text}." : "We’ll email you a code. New here? This creates your account.");
            next.Title = hasSent ? "Sign In" : "Send Code";
            back.Visibility = codeField.Visibility = hasSent ? Visibility.Visible : Visibility.Collapsed;
            emailField.Visibility = hasSent ? Visibility.Collapsed : Visibility.Visible;
            (hasSent ? codeField : emailField).Focus(FocusState.Programmatic);
        });
        Content = frame;
    }

    private void GoBack()
    {
        hasSentCode = false;
        codeField.Text = "";
        problem = null;
        Refresh();
    }

    private async void Advance()
    {
        (isWorking, problem) = (true, null);
        Refresh();
        try
        {
            if (hasSentCode)
            {
                await Store.SignInAsync(emailField.Text.Trim(), codeField.Text.Trim());
                finish();
            }
            else
            {
                await Store.SendCodeAsync(emailField.Text.Trim());
                hasSentCode = true;
            }
        }
        catch (ServiceException error) { problem = error.Problem; }
        isWorking = false;
        Refresh();
    }
}
