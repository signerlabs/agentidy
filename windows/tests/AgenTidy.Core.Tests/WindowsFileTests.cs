using System.Text;

namespace AgenTidy.Core.Tests;

/// <summary>What is different about files on Windows: line ends, encodings, links and variables.</summary>
public sealed class WindowsFileTests : IDisposable
{
    private readonly TemporaryHome home = new();

    public void Dispose() => home.Dispose();

    public static TheoryData<string, string> Texts => new()
    {
        { "utf-8", "\r\n" }, { "utf-8", "\n" }, { "utf-8 with mark", "\r\n" }, { "utf-16", "\r\n" }, { "utf-16 big endian", "\n" }
    };

    private static byte[] Bytes(string encoding, string text)
    {
        Encoding used = encoding switch { "utf-8" => new UTF8Encoding(false), "utf-8 with mark" => new UTF8Encoding(true), "utf-16" => new UnicodeEncoding(false, true), _ => new UnicodeEncoding(true, true) };
        return [.. used.GetPreamble(), .. used.GetBytes(text)];
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void KeepsEncodingAndLineEnds(string encoding, string ending)
    {
        var original = Bytes(encoding, "# Über mich\none\ntwo\nthree".Replace("\n", ending));
        home.Write(original, "a.md");
        var lines = TextLines.Of(TextFile.Read(home["a.md"])!.Text);
        Assert.Equal(["# Über mich", "one", "two", "three"], lines);
        var change = home.Changer.Apply([new FileAction.Edit(home["a.md"], [LineEdit.In(lines, 3, ["two"], ["2", "zwei €"])])], "", "");
        Assert.Equal(Bytes(encoding, "# Über mich\none\n2\nzwei €\nthree".Replace("\n", ending)), File.ReadAllBytes(home["a.md"]));

        // The file has changed since, so only the lines are taken back.
        File.WriteAllBytes(home["a.md"], Bytes(encoding, "new\n# Über mich\none\n2\nzwei €\nthree".Replace("\n", ending)));
        home.Changer.Undo(change);
        Assert.Equal(Bytes(encoding, "new\n# Über mich\none\ntwo\nthree".Replace("\n", ending)), File.ReadAllBytes(home["a.md"]));
    }

    [Fact]
    public void KeepsMixedLineEnds()
    {
        const string Original = "one\r\ntwo\nthree\r\nfour\n";
        home.Write(Original, "a.md");
        var change = home.Changer.Apply([new FileAction.Edit(home["a.md"], [LineEdit.In(["one", "two", "three", "four", ""], 1, ["one"], ["1"])])], "", "");
        Assert.Equal("1\r\ntwo\nthree\r\nfour\n", home.Text("a.md"));
        home.Changer.Undo(change);
        Assert.Equal(Original, home.Text("a.md"));
    }

    [Fact]
    public void LeavesFilesAloneThatAreNoText()
    {
        home.Write([0x63, 0x61, 0x66, 0xE9], "a.md");
        Assert.Null(TextFile.Read(home["a.md"]));
        Assert.Null(home.Folder.Text(home["a.md"]));
    }

    [Fact]
    public void MakesOneEditOfTwoVeryDifferentTexts()
    {
        string[] old = [.. Enumerable.Range(0, 3000).Select(number => $"old {number}")], fresh = [.. Enumerable.Range(0, 3000).Select(number => $"new {number}")];
        var text = new TextLines(string.Join("\r\n", old));
        Assert.NotNull(text.Apply(Assert.Single<LineEdit>(LineEdit.Edits(old, fresh)) is var edit ? [edit] : []));
        Assert.Equal(string.Join("\r\n", fresh), text.Text);
    }

    // MARK: Links

    /// <summary>What every user may do, with or without Developer Mode.</summary>
    [Fact]
    public void LinksFoldersWithoutPermission()
    {
        home.Write("x", "real/SKILL.md");
        Links.Make(home["link"], home["real"]);
        Assert.Equal(home["real"], Links.Target(home["link"]));
        // A junction, not a symbolic link.
        Assert.Equal(0xA0000003, ReparseTag(home["link"]));
        Assert.Equal(home["real/SKILL.md"], Links.Resolve(home["link/SKILL.md"]));
        Links.Remove(home["link"]);
        Assert.Equal("x", home.Text("real/SKILL.md"));
    }

    [Fact]
    public void SaysWhyAFileCannotBeLinked()
    {
        Assert.SkipWhen(Links.CanLinkToFiles, "Only without Developer Mode.");
        home.Write("a", "a.md");
        var problem = Assert.Throws<ChangeException>(() => home.Changer.Apply([new FileAction.Create(home["b/b.md"], "b"), new FileAction.AddLink(home["b/link.md"], home["a.md"])], "", "")).Problem;
        Assert.Equal(new ChangeProblem.CannotLink(home["b/link.md"]), problem);
        // The file that came before it is gone again.
        Assert.Null(home.Text("b/b.md"));
    }

    private static uint ReparseTag(string url)
    {
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("fsutil", ["reparsepoint", "query", url]) { RedirectStandardOutput = true, UseShellExecute = false })!;
        var text = process.StandardOutput.ReadToEnd();
        return Convert.ToUInt32(System.Text.RegularExpressions.Regex.Match(text, "0x([0-9a-f]{8})").Groups[1].Value, 16);
    }

    [Fact]
    public void MovesALinkedSkillAsideAndBack()
    {
        home.Write("---\nname: s\n---\n", "tools/s/SKILL.md");
        home.Link(".claude/skills/s", "tools/s");
        home.Program("claude");
        var before = home.Contents();
        var skill = Assert.Single(home.Scan().Skills);
        var change = home.Changer.Apply([.. SkillShelf.SettingAside(skill, home.Folder).Select(one => one.Action!)], "", "");
        Assert.False(Links.IsTaken(home[".claude/skills/s"]));
        Assert.NotNull(home.Text("tools/s/SKILL.md"));
        home.Changer.Undo(change);
        Assert.Equal(before, home.Contents());
    }

    [Fact]
    public void KeepsUsedFilesWhenAFolderCannotMove()
    {
        home.Write("a", ".claude/skills/s/SKILL.md");
        using (File.Open(home[".claude/skills/s/SKILL.md"], FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(new ChangeProblem.NotWritable(home[".claude/skills/s"]), Assert.Throws<ChangeException>(() => home.Changer.Apply([new FileAction.SetAside(home[".claude/skills/s"])], "", "")).Problem);
        }
        Assert.Equal("a", home.Text(".claude/skills/s/SKILL.md"));
        Assert.Empty(home.Changer.Load());
    }

    [Fact]
    public void DoesNotTellUpperFromLowerCase()
    {
        home.Write("a\n", "A.md");
        Assert.Throws<ChangeException>(() => home.Changer.Apply([new FileAction.Create(home["a.MD"], "b")], "", ""));
        Assert.Equal("a\n", home.Text("A.md"));
    }

    // MARK: Variables

    [Fact]
    public void SetsAVariableAndTakesItBack()
    {
        var change = home.Changer.Apply([new FileAction.SetVariable("NOTION_TOKEN", "ntn_secret")], "", "");
        Assert.Equal("ntn_secret", home.Variables.Own("notion_token"));
        Assert.DoesNotContain("ntn_secret", change.Text);
        Assert.Equal("NOTION_TOKEN in your environment variables", change.Steps[0].Shown(home.Folder));
        home.Changer.Undo(Assert.Single(home.Changer.Load()));
        Assert.Empty(home.Variables.Names);
    }

    [Fact]
    public void NeverReplacesAVariable()
    {
        home.Variables.Set("Notion_Token", "mine");
        Assert.Throws<ChangeException>(() => home.Changer.Apply([new FileAction.SetVariable("NOTION_TOKEN", "x")], "", ""));
        Assert.Equal("mine", home.Variables.Own("NOTION_TOKEN"));
        home.Variables.Remove("Notion_Token");
        // Changed since, so undoing would throw away the new one.
        var change = home.Changer.Apply([new FileAction.SetVariable("NOTION_TOKEN", "x")], "", "");
        home.Variables.Set("NOTION_TOKEN", "newer");
        Assert.Throws<ChangeException>(() => home.Changer.Undo(change));
        Assert.Equal("newer", home.Variables.Own("NOTION_TOKEN"));
    }

    [Fact]
    public void TakesAVariableBackWhenTheFileFails()
    {
        home.Write("file", "blocked");
        Assert.Throws<ChangeException>(() => home.Changer.Apply([new FileAction.SetVariable("A", "1"), new FileAction.Create(home["blocked/a.md"], "x")], "", ""));
        Assert.Empty(home.Variables.Names);
    }
}
