using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace AgenTidy.Core.Tests;

public sealed class FileChangerTests : IDisposable
{
    private readonly TemporaryHome home = new();
    private FileChanger Changer => home.Changer;

    public void Dispose() => home.Dispose();

    [Fact]
    public void ChangesAFileAndPutsItBack()
    {
        const string Original = "\uFEFF# Rules\r\nUse tabs.\r\nBe brief.\r\n\r\nLast line without an ending";
        home.Write(Original, "a.md");
        File.SetAttributes(home["a.md"], FileAttributes.Hidden);
        var change = Changer.Apply([Edit("a.md", 2, ["Use tabs."], ["Use spaces.", "Two of them."])], "Spaces", "x");
        Assert.Equal(Encoding.UTF8.GetBytes("\uFEFF# Rules\r\nUse spaces.\r\nTwo of them.\r\nBe brief.\r\n\r\nLast line without an ending"), File.ReadAllBytes(home["a.md"]));
        Assert.True(File.GetAttributes(home["a.md"]).HasFlag(FileAttributes.Hidden));

        // A new start of the app only knows what is on disk.
        var saved = Assert.Single(Changer.Load());
        Assert.Equal(change.Steps.Count, saved.Steps.Count);
        Assert.Equal(change.Text, saved.Text);
        Assert.False(saved.IsUndone);
        Assert.True(Changer.Undo(saved).IsUndone);
        Assert.Equal(Encoding.UTF8.GetBytes(Original), File.ReadAllBytes(home["a.md"]));
        Assert.True(File.GetAttributes(home["a.md"]).HasFlag(FileAttributes.Hidden));
        Assert.True(Assert.Single(Changer.Load()).IsUndone);
    }

    [Fact]
    public void KeepsCopiesPrivate()
    {
        home.Write("one\n", "a.md");
        var change = Changer.Apply([Edit("a.md", 1, ["one"], ["two"])], "", "");
        var copy = Paths.Join(Paths.Join(Changer.Folder, change.Id.ToString().ToUpperInvariant()), "1-a.md");
        Assert.Equal("one\n", File.ReadAllText(copy));
        // The profile of a user is closed to everyone but administrators, and the copy inherits that.
        SecurityIdentifier[] everyone = [new(WellKnownSidType.WorldSid, null), new(WellKnownSidType.AuthenticatedUserSid, null), new(WellKnownSidType.BuiltinUsersSid, null)];
        var rules = new FileInfo(copy).GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>();
        Assert.DoesNotContain(rules, rule => everyone.Contains(rule.IdentityReference));
    }

    [Fact]
    public void LeavesAFileAloneThatHasOtherWords()
    {
        home.Write("a\nb\nc\n", "a.md");
        var action = Edit("a.md", 2, ["b"], ["B"]);
        home.Write("a\nb!\nc\n", "a.md");
        Assert.Equal(new ChangeProblem.FileChanged(home["a.md"]), Problem(() => Changer.Apply([action], "", "")));
        Assert.Equal("a\nb!\nc\n", home.Text("a.md"));
        Assert.Empty(Changer.Load());
    }

    [Fact]
    public void FindsLinesThatMoved()
    {
        home.Write("a\nsame\nb\nsame\nc\n", "a.md");
        var action = Edit("a.md", 4, ["same"], ["changed"]);
        home.Write("new\nnew\na\nsame\nb\nsame\nc\n", "a.md");
        Changer.Apply([action], "", "");
        Assert.Equal("new\nnew\na\nsame\nb\nchanged\nc\n", home.Text("a.md"));
    }

    [Fact]
    public void DoesNotGuessBetweenTwoPlaces()
    {
        const string Block = "x\nsame\ny\nz\nw\n";
        home.Write(Block, "a.md");
        var action = Edit("a.md", 2, ["same"], ["changed"]);
        home.Write("1\n2\n3\n" + Block + Block, "a.md");
        Problem(() => Changer.Apply([action], "", ""));
    }

    [Fact]
    public void ChangesEveryFileOrNone()
    {
        home.Write("a\n", "a.md");
        home.Write("b\n", "locked/b.md");
        FileAction[] actions = [Edit("a.md", 1, ["a"], ["A"]), Edit("locked/b.md", 1, ["b"], ["B"])];
        // The second file can be written to, but not replaced.
        using (File.Open(home["locked/b.md"], FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.Equal(new ChangeProblem.NotWritable(home["locked/b.md"]), Problem(() => Changer.Apply(actions, "", "")));
        }
        Assert.Equal(("a\n", "b\n"), (home.Text("a.md"), home.Text("locked/b.md")));
        Assert.Equal(["AppData", "a.md", "locked"], home.Children(""));
        Assert.Equal(["b.md"], home.Children("locked"));
        Assert.Empty(Changer.Load());
    }

    [Fact]
    public void NeverChangesAReadOnlyFile()
    {
        home.Write("a\n", "a.md");
        File.SetAttributes(home["a.md"], FileAttributes.ReadOnly);
        Assert.Equal(new ChangeProblem.NotWritable(home["a.md"]), Problem(() => Changer.Apply([Edit("a.md", 1, ["a"], ["A"])], "", "")));
        Assert.Equal("a\n", home.Text("a.md"));
    }

    [Fact]
    public void UndoKeepsWhatWasWrittenSince()
    {
        home.Write("a\nb\nc\nd\n", "a.md");
        var change = Changer.Apply([Edit("a.md", 2, ["b"], [])], "", "");
        home.Write("a\nc\nd\nmine\n", "a.md");
        Changer.Undo(change);
        Assert.Equal("a\nb\nc\nd\nmine\n", home.Text("a.md"));
    }

    [Fact]
    public void UndoStopsWhenTheSameLinesChanged()
    {
        home.Write("a\nb\nc\n", "a.md");
        var change = Changer.Apply([Edit("a.md", 2, ["b"], ["B"])], "", "");
        home.Write("a\nmine\nc\n", "a.md");
        Problem(() => Changer.Undo(change));
        Assert.Equal("a\nmine\nc\n", home.Text("a.md"));
        Assert.False(Assert.Single(Changer.Load()).IsUndone);
    }

    [Fact]
    public void UndoesTwoChangesInAnyOrder()
    {
        const string Original = "a\nb\nc\nd\ne\nf\n";
        home.Write(Original, "a.md");
        var first = Changer.Apply([Edit("a.md", 2, ["b"], [])], "", "");
        var second = Changer.Apply([Edit("a.md", 4, ["e"], ["E", "EE"])], "", "");
        Assert.Equal("a\nc\nd\nE\nEE\nf\n", home.Text("a.md"));
        Changer.Undo(first);
        Changer.Undo(second);
        Assert.Equal(Original, home.Text("a.md"));
    }

    [Fact]
    public void AddsAndRemovesLinksAndFiles()
    {
        home.Write("x", "old/skill/SKILL.md");
        home.Link("dead", "nowhere");
        var target = home["nowhere"];
        var change = Changer.Apply([new FileAction.AddLink(home["new/skill"], home["old/skill"]), new FileAction.RemoveLink(home["dead"], target), new FileAction.Create(home["made/b.txt"], "b\n")], "", "");
        Assert.Equal(("x", "b\n"), (home.Text("new/skill/SKILL.md"), home.Text("made/b.txt")));
        Assert.False(Links.IsTaken(home["dead"]));

        Changer.Undo(change);
        Assert.False(Links.IsTaken(home["new"]));
        Assert.False(Links.IsTaken(home["made"]));
        Assert.Equal(target, Links.Target(home["dead"]));
        Assert.Equal("x", home.Text("old/skill/SKILL.md"));
    }

    [Fact]
    public void UndoKeepsANewFileThatWasWrittenIn()
    {
        var change = Changer.Apply([new FileAction.Create(home["a.txt"], "ours\n")], "", "");
        home.Write("ours\nmine\n", "a.txt");
        Assert.IsType<ChangeProblem.CannotUndo>(Problem(() => Changer.Undo(change)));
        Assert.Equal("ours\nmine\n", home.Text("a.txt"));
        Assert.False(Assert.Single(Changer.Load()).IsUndone);
    }

    [Fact]
    public void NeverReplacesSomethingNew()
    {
        home.Write("mine", "a.txt");
        Problem(() => Changer.Apply([new FileAction.Create(home["a.txt"], "b")], "", ""));
        Problem(() => Changer.Apply([new FileAction.AddLink(home["a.txt"], "b")], "", ""));
        Problem(() => Changer.Apply([new FileAction.RemoveLink(home["a.txt"], "b")], "", ""));
        Assert.Equal("mine", home.Text("a.txt"));
    }

    [Fact]
    public void NeverBreaksASettingsFile()
    {
        const string Settings = "{\n  \"a\": 1,\n  \"b\": 2\n}\n";
        home.Write(Settings, "s.json");
        Problem(() => Changer.Apply([Edit("s.json", 3, ["  \"b\": 2"], [])], "", ""));
        Assert.Equal(Settings, home.Text("s.json"));
    }

    [Fact]
    public void SetsAFolderAsideAndBringsItBack()
    {
        home.Write("old", ".claude/skills/x/SKILL.md");
        home.Write("more", ".claude/skills/x/docs/a.md");
        var before = home.Contents();
        var change = Changer.Apply([new FileAction.SetAside(home[".claude/skills/x"])], "", "");
        Assert.Empty(home.Children(".claude/skills"));
        Changer.Undo(change);
        Assert.Equal(before, home.Contents());
    }

    [Fact]
    public void PutsAnotherFolderInThePlaceOfOne()
    {
        home.Write("old", ".claude/skills/x/SKILL.md");
        home.Write("more", ".claude/skills/x/docs/a.md");
        var before = home.Contents();
        var folder = home[".claude/skills/x"];
        var change = Changer.Apply([new FileAction.SetAside(folder), new FileAction.CreateFile(Paths.Join(folder, "SKILL.md"), "new"u8.ToArray()), new FileAction.CreateFile(Paths.Join(folder, "bin/run.sh"), "echo"u8.ToArray())], "", "");
        Assert.Equal("new", home.Text(".claude/skills/x/SKILL.md"));
        Assert.Equal(["SKILL.md", "bin"], home.Children(".claude/skills/x"));

        // Something of the user's own in there is never lost.
        home.Write("mine", ".claude/skills/x/mine.md");
        Assert.Equal(folder, Assert.IsType<ChangeProblem.CannotUndo>(Problem(() => Changer.Undo(change))).Url);
        Assert.Equal("mine", home.Text(".claude/skills/x/mine.md"));
        File.Delete(home[".claude/skills/x/mine.md"]);
        Changer.Undo(change);
        Assert.Equal(before, home.Contents());
    }

    [Fact]
    public void ReplacesAWholeFileAndTakesItBack()
    {
        Assert.SkipUnless(Links.CanLinkToFiles, "Needs Developer Mode.");
        home.Write("mine", "real.md");
        home.Link("linked.md", "real.md");
        var change = Changer.Apply([new FileAction.ReplaceFile(home["linked.md"], "theirs"u8.ToArray())], "", "");
        // The link stays a link.
        Assert.Equal(("theirs", "theirs"), (home.Text("real.md"), home.Text("linked.md")));
        Assert.True(Links.IsLink(home["linked.md"]));
        Changer.Undo(change);
        Assert.Equal("mine", home.Text("real.md"));
    }

    [Fact]
    public void LeavesNoEmptyFoldersBehind()
    {
        home.Write("x", "a.md");
        var before = home.Contents();
        var change = Changer.Apply([new FileAction.Create(home[".codex/deep/AGENTS.md"], "x")], "", "");
        Changer.Undo(change);
        Assert.Equal(before, home.Contents());
        Assert.DoesNotContain(".codex", home.Children(""));
    }

    [Fact]
    public void PutsEverythingBackWhenOnePartFails()
    {
        home.Write("old", ".claude/skills/x/SKILL.md");
        home.Write("file", "blocked");
        var before = home.Contents();
        Problem(() => Changer.Apply([new FileAction.SetAside(home[".claude/skills/x"]), new FileAction.Create(home["blocked/inside.md"], "x")], "", ""));
        Assert.Equal(before, home.Contents());
        Assert.Empty(Changer.Load());
    }

    private FileAction.Edit Edit(string path, int line, string[] removed, string[] added) => new(home[path], [LineEdit.In(TextLines.Of(TextFile.Read(home[path])!.Text), line, removed, added)]);

    private static ChangeProblem Problem(Action work) => Assert.Throws<ChangeException>(work).Problem;
}
