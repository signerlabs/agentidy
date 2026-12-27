namespace AgenTidy.Core.Tests;

/// <summary>A setup with one problem, that is found, fixed, looked at again and put back.</summary>
public abstract class SetupTest : IDisposable
{
    protected readonly TemporaryHome home = new();

    public void Dispose()
    {
        home.Dispose();
        GC.SuppressFinalize(this);
    }

    protected ScanResult Scan() => home.Scan();
    protected IReadOnlyList<Finding> Findings() => Scan().Findings;
    protected string[] Titles() => [.. Findings().Select(finding => finding.Title)];
    protected Finding Only() => Assert.Single(Findings());

    /// <summary>The lines on screen. The mark for the key never gets there.</summary>
    protected static string[] Shown(Finding finding, int option)
    {
        string[] lines = [.. finding.Options[option].Changes.SelectMany(change => change.Lines).Select(line => line.Text)];
        Assert.DoesNotContain(lines, line => line.Contains(FixInput.Mark));
        return lines;
    }

    /// <summary>Makes the change, checks that the problem is gone, and puts everything back as it was.</summary>
    protected void FixAndUndo(Finding finding, Action check, int option = 0, string value = "")
    {
        var before = home.Contents();
        var variables = home.Variables.Names;
        var change = home.Changer.Apply(finding.Options[option].Filled(value).Actions, finding.Title, finding.Id);
        check();
        Assert.DoesNotContain(Findings(), one => one.Id == finding.Id);
        home.Changer.Undo(change);
        Assert.Equal(before, home.Contents());
        Assert.Equal(variables.Order(), home.Variables.Names.Order());
        Assert.Contains(Findings(), one => one.Id == finding.Id);
    }
}
