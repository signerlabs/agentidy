using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Asks to be let in, then waits for the other computer. The recovery code is the other way.
public sealed partial class ApprovalStep : LiveView
{
    private readonly Action finish;
    private readonly TextBox code;
    private ServiceProblem? problem;
    private bool isWorking;
    private bool wasTurnedDown;

    public ApprovalStep(string source, Action finish)
    {
        this.finish = finish;
        code = Fields.Text("Recovery code", "Recovery code", "", _ => Refresh()).Id("approval.code");
        var use = new PillButton("Use Code", Recover, PillButton.Look.Primary) { IsDefault = true }.Id("approval.useCode");
        Follow(() => !isWorking && !string.IsNullOrWhiteSpace(code.Text), isReady => use.IsEnabled = isReady);
        var spinner = Ui.Spinner();
        Follow(() => isWorking, isOn => spinner.Visibility = isOn ? Visibility.Visible : Visibility.Collapsed);
        var frame = new SheetFrame("", "",
            Ui.Column(Metrics.Medium,
                Part(() => wasTurnedDown, isDown => isDown
                    ? new PillButton("Ask Again", async () => await Ask()).Leading().Id("approval.askAgain")
                    : Ui.Card(Ui.Line(12, Ui.Spinner(), Ui.Text($"Waiting for {source}…", brush: Palette.Secondary)).Centered(), padding: new Thickness(Metrics.Medium))),
                Ui.Column(10, Ui.Text("Don’t have it anymore?", weight: Ui.Medium), code),
                Part(() => problem, problem => problem is null ? null
                    : new Problem(problem is ServiceProblem.BadCode ? "That code isn’t right. Check it and try again." : problem.Message, "approval.problem"))
            ),
            null, [spinner, use, new PillButton("Cancel", () => Store.Sheet = null) { IsCancel = true }], 480) { FirstField = code };
        Follow(() => wasTurnedDown, isDown => frame.Show(
            isDown ? $"{source} said no" : $"Approve this PC on {source}",
            isDown ? "Ask again, or use your recovery code." : "Open AgenTidy there and click Allow. This page goes on by itself."));
        Content = frame;
        WhileShown(Wait);
    }

    private async Task Wait(CancellationToken gone)
    {
        await Ask();
        while (true)
        {
            await Task.Delay(TimeSpan.FromSeconds(Store.IsDemo ? 0.6 : 4), gone);
            if (Store.Cloud is not { } cloud) continue;
            await cloud.LoadAsync();
            gone.ThrowIfCancellationRequested();
            if (cloud.Status is not { } status) continue;
            if (status.Device == BackupStatus.Standing.Approved || !status.NeedsApproval)
            {
                finish();
                return;
            }
            if (status.Device == BackupStatus.Standing.Unknown && problem is null) wasTurnedDown = true;
            Refresh();
        }
    }

    private async Task Ask()
    {
        try
        {
            await (Store.Cloud?.AskForApprovalAsync() ?? Task.CompletedTask);
            wasTurnedDown = false;
        }
        catch (ServiceException error) { problem = error.Problem; }
        Refresh();
    }

    private async void Recover()
    {
        (isWorking, problem) = (true, null);
        Refresh();
        try { await (Store.Cloud?.RecoverAsync(code.Text) ?? Task.CompletedTask); }
        catch (ServiceException error) { problem = error.Problem; }
        isWorking = false;
        Refresh();
    }
}
