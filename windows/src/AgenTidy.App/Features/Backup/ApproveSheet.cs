using AgenTidy.Core;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Another computer is signed in to this account and wants the setup.
public sealed partial class ApproveSheet : UserControl
{
    private readonly BackupStatus.Request request;

    public ApproveSheet(BackupStatus.Request request)
    {
        this.request = request;
        IsTabStop = false;
        // No default button: Enter must not let anyone in by accident.
        Content = new SheetFrame($"Let “{request.Name}” have your setup?", $"It asked {request.AskedAt.AsDate().Ago()}. Only allow it if you’re setting it up yourself.", null,
            new PillButton("Don’t Allow", () => Answer(false), isDestructive: true).Id("approve.deny"),
            [
                new PillButton("Allow", () => Answer(true), PillButton.Look.Primary).Id("approve.allow"),
                new PillButton("Later", () =>
                {
                    App.Store.Cloud?.PutOff(request);
                    App.Store.Sheet = null;
                }) { IsCancel = true }.Id("approve.later")
            ], 480);
    }

    private void Answer(bool allow)
    {
        var cloud = App.Store.Cloud;
        App.Store.Sheet = null;
        _ = cloud?.AnswerAsync(request, allow);
    }
}
