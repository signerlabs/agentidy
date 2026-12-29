using System.Security.Cryptography;
using System.Text;

namespace AgenTidy.Core;

/// <summary>
/// Changes files on this PC and takes changes back. The original is saved before anything is written,
/// and a change that touches several files is made in all of them or in none.
///
/// Claude Code keeps its sign-in in `.claude.json`, next to the MCP servers. Of that file only the changed
/// lines are saved, never a copy.
/// </summary>
/// <param name="folder">One folder per change: `change.json`, a copy of every file it edited, and whatever it set aside.</param>
public sealed class FileChanger(string folder, IVariables variables)
{
    public string Folder => folder;

    // MARK: Change

    /// <exception cref="ChangeException"/>
    public SavedChange Apply(IReadOnlyList<FileAction> actions, string title, string findingID)
    {
        var id = Guid.NewGuid();
        List<SavedChange.Step> steps = [];
        Dictionary<string, byte[]> originals = [];
        List<Work> work = [];
        // Places that are taken now, and won't be when their turn comes.
        List<string> vacated = [];
        bool IsFree(string url) => !Links.IsTaken(url) || vacated.Any(place => Paths.IsIn(url, place));
        static ChangeException Differs(string url) => new(new ChangeProblem.FileChanged(url));
        static void NeedWritable(string url)
        {
            if (!IsWritable(url)) throw new ChangeException(new ChangeProblem.NotWritable(url));
        }

        foreach (var action in actions)
        {
            string Name(string url) => $"{steps.Count + 1}-{Paths.Name(url)}";
            switch (action)
            {
                case FileAction.Edit(var url, var edits):
                {
                    var file = TextFile.Read(url) ?? throw Differs(url);
                    NeedWritable(url);
                    var lines = new TextLines(file.Text);
                    if (lines.Apply(edits) is not { } undo || !IsSound(lines.Text, file.Text, url)) throw Differs(url);
                    var result = file.With(lines.Text);
                    var hasSignIn = Paths.Name(url).Equals(".claude.json", StringComparison.OrdinalIgnoreCase);
                    var name = hasSignIn ? null : Name(url);
                    if (name is not null) originals[name] = file.Data;
                    steps.Add(new SavedChange.Step.Edited(url, name, Hash(result), undo));
                    work.Add(new Work.Write(url, result));
                    break;
                }
                case FileAction.Create(var url, var text): Add(url, Encoding.UTF8.GetBytes(text)); break;
                case FileAction.CreateFile(var url, var data): Add(url, data); break;
                case FileAction.ReplaceFile(var url, var data):
                {
                    var real = Links.Resolve(url);
                    // Its sign-in would end up in the copy.
                    if (Paths.Name(real).Equals(".claude.json", StringComparison.OrdinalIgnoreCase) || Files.Read(real) is not { } old) throw Differs(url);
                    NeedWritable(real);
                    var name = Name(real);
                    originals[name] = old;
                    steps.Add(new SavedChange.Step.Replaced(real, name, Hash(data)));
                    work.Add(new Work.Write(real, data));
                    break;
                }
                case FileAction.AddLink(var url, var target):
                    if (!IsFree(url)) throw Differs(url);
                    steps.Add(new SavedChange.Step.Linked(url, target));
                    work.Add(new Work.Link(url, target));
                    break;
                case FileAction.RemoveLink(var url, var target):
                {
                    if (!LeadsTo(url, target)) throw Differs(url);
                    var name = Name(url);
                    steps.Add(new SavedChange.Step.Unlinked(url, target, name));
                    work.Add(new Work.Move(url, Paths.Join(FolderOf(id), name)));
                    vacated.Add(url);
                    break;
                }
                case FileAction.SetAside(var url):
                {
                    if (!Links.IsTaken(url)) throw Differs(url);
                    var name = Name(url);
                    steps.Add(new SavedChange.Step.SetAside(url, name));
                    work.Add(new Work.Move(url, Paths.Join(FolderOf(id), name)));
                    vacated.Add(url);
                    break;
                }
                case FileAction.SetVariable(var name, var value):
                    // The same name may stand for something else by now.
                    if (variables.Own(name) is not null || variables.Names.Contains(name)) throw Differs(name);
                    steps.Add(new SavedChange.Step.VariableSet(name, Hash(Encoding.UTF8.GetBytes(value))));
                    work.Add(new Work.SetVariable(name, value));
                    break;
            }
        }

        void Add(string url, byte[] data)
        {
            if (!IsFree(url)) throw Differs(url);
            steps.Add(new SavedChange.Step.Created(url, Hash(data)));
            work.Add(new Work.Write(url, data));
        }

        var change = new SavedChange(id, DateTimeOffset.Now, title, findingID, steps, NewFolders(work, vacated));
        try
        {
            Save(change, originals);
        }
        catch (Exception error) when (Files.IsExpected(error))
        {
            Discard(id);
            throw new ChangeException(new ChangeProblem.NoBackup());
        }
        try
        {
            Run(work);
        }
        catch (ChangeException)
        {
            // Unless something that was moved couldn't go back: then this is its only copy.
            var isEmpty = !steps.Any(step => step is SavedChange.Step.SetAside { Name: var name } && Links.IsTaken(Paths.Join(FolderOf(id), name))
                || step is SavedChange.Step.Unlinked { Name: var link } && Links.IsTaken(Paths.Join(FolderOf(id), link)));
            if (isEmpty) Discard(id);
            throw;
        }
        return change;
    }

    private void Discard(Guid id)
    {
        try
        {
            Links.Remove(FolderOf(id));
        }
        catch (Exception error) when (Files.IsExpected(error)) { }
    }

    // MARK: Undo

    /// <exception cref="ChangeException"/>
    public SavedChange Undo(SavedChange change)
    {
        List<Work> work = [];
        // Folders made for this change. They go when nothing else is in them by now.
        List<string> folders = [.. change.NewFolders];
        string Kept(string name) => Paths.Join(FolderOf(change.Id), name);
        static ChangeException Stuck(string url, string? copy = null) => new(new ChangeProblem.CannotUndo(url, copy));

        foreach (var step in change.Steps.Reverse())
        {
            var url = step.Url;
            switch (step)
            {
                case SavedChange.Step.Edited edited:
                {
                    var copy = edited.Original is { } original ? Kept(original) : null;
                    var file = TextFile.Read(url) ?? throw Stuck(url, copy);
                    if (!IsWritable(url)) throw new ChangeException(new ChangeProblem.NotWritable(url));
                    if (Hash(file.Data) == edited.Result && copy is not null && Files.Read(copy) is { } old)
                    {
                        work.Add(new Work.Write(url, old));
                        break;
                    }
                    // Something else in the file changed since. Only take back our own lines.
                    var lines = new TextLines(file.Text);
                    if (lines.Apply(edited.Undo) is null || !IsSound(lines.Text, file.Text, url)) throw Stuck(url, copy);
                    work.Add(new Work.Write(url, file.With(lines.Text)));
                    break;
                }
                case SavedChange.Step.Created created:
                    if (!Links.IsTaken(url)) break;
                    if (Files.Read(url) is not { } made || Hash(made) != created.Result) throw Stuck(url);
                    work.Add(new Work.Remove(url));
                    break;
                case SavedChange.Step.Replaced replaced:
                {
                    var copy = Kept(replaced.Original);
                    if (Files.Read(url) is not { } now || Hash(now) != replaced.Result || Files.Read(copy) is not { } old) throw Stuck(url, copy);
                    if (!IsWritable(url)) throw new ChangeException(new ChangeProblem.NotWritable(url));
                    work.Add(new Work.Write(url, old));
                    break;
                }
                case SavedChange.Step.Linked linked:
                    if (!Links.IsTaken(url)) break;
                    if (!LeadsTo(url, linked.To)) throw Stuck(url);
                    work.Add(new Work.Remove(url));
                    break;
                case SavedChange.Step.Unlinked unlinked:
                    if (LeadsTo(url, unlinked.To)) break;
                    if (Links.IsTaken(url) && !work.Any(item => item is Work.Remove && Paths.Same(item.Url, url))) throw Stuck(url);
                    work.Add(Links.IsTaken(Kept(unlinked.Name)) ? new Work.Move(Kept(unlinked.Name), url) : new Work.Link(url, unlinked.To));
                    break;
                case SavedChange.Step.SetAside aside:
                {
                    var copy = Kept(aside.Name);
                    if (!Links.IsTaken(copy)) throw Stuck(url);
                    // What took its place goes first, and that has to be all there is.
                    var leaving = work.OfType<Work.Remove>().Select(item => item.Url).ToHashSet(Paths.Comparer);
                    if (!FilesIn(url).All(leaving.Contains)) throw Stuck(url, copy);
                    work.AddRange(Enumerable.Reverse(folders).Where(folder => Paths.IsIn(folder, url)).Select(folder => new Work.Clear(folder)));
                    folders.RemoveAll(folder => Paths.IsIn(folder, url));
                    work.Add(new Work.Move(copy, url));
                    break;
                }
                case SavedChange.Step.VariableSet variable:
                    if (variables.Own(variable.Name) is not { } value) break;
                    if (Hash(Encoding.UTF8.GetBytes(value)) != variable.Result) throw Stuck(variable.Name);
                    work.Add(new Work.RemoveVariable(variable.Name));
                    break;
            }
        }
        Run([.. work, .. Enumerable.Reverse(folders).Select(folder => new Work.Clear(folder))]);
        change = change with { IsUndone = true };
        try
        {
            Save(change, []);
        }
        catch (Exception error) when (Files.IsExpected(error)) { }
        return change;
    }

    // MARK: Records

    /// <summary>Every change made so far, newest first.</summary>
    public IReadOnlyList<SavedChange> Load()
    {
        if (!Directory.Exists(folder)) return [];
        return [.. Directory.GetDirectories(folder)
            .Select(place => TextFile.Read(Paths.Join(place, "change.json")) is { } file ? SavedChange.Read(file.Text) : null)
            .OfType<SavedChange>().OrderByDescending(change => change.Date)];
    }

    /// <summary>Keeps what was found out about a change after it was made. The files it changed stay as they are.</summary>
    public void Note(SavedChange change)
    {
        try
        {
            Save(change, []);
        }
        catch (Exception error) when (Files.IsExpected(error)) { }
    }

    private string FolderOf(Guid id) => Paths.Join(folder, id.ToString().ToUpperInvariant());

    /// <summary>Rule files are private, and may hold keys. The folder is in the part of the profile that only this user can open.</summary>
    private void Save(SavedChange change, Dictionary<string, byte[]> originals)
    {
        foreach (var (name, data) in originals) Files.WriteWhole(Paths.Join(FolderOf(change.Id), name), data);
        Files.WriteWhole(Paths.Join(FolderOf(change.Id), "change.json"), Encoding.UTF8.GetBytes(change.Text));
    }

    // MARK: Writing

    private abstract record Work(string Url)
    {
        public sealed record Write(string Url, byte[] Data) : Work(Url);
        public sealed record Link(string Url, string To) : Work(Url);
        public sealed record Remove(string Url) : Work(Url);
        public sealed record Move(string Url, string To) : Work(Url);
        public sealed record MakeFolder(string Url) : Work(Url);
        /// <summary>Removes a folder when nothing is left in it.</summary>
        public sealed record Clear(string Url) : Work(Url);
        public sealed record SetVariable(string Name, string Value) : Work(Name);
        public sealed record RemoveVariable(string Name) : Work(Name);
    }

    /// <summary>The folders that aren't there yet, topmost first.</summary>
    private static List<string> NewFolders(List<Work> work, List<string> vacated)
    {
        List<string> folders = [];
        foreach (var item in work)
        {
            if (item is not (Work.Write or Work.Link)) continue;
            List<string> missing = [];
            for (var folder = Paths.Parent(item.Url); !Paths.Same(folder, Paths.Parent(folder)); folder = Paths.Parent(folder))
            {
                if (Links.IsTaken(folder) && !vacated.Any(place => Paths.IsIn(folder, place)) || folders.Contains(folder, Paths.Comparer)) break;
                missing.Insert(0, folder);
            }
            folders.AddRange(missing);
        }
        return folders;
    }

    private void Run(IReadOnlyList<Work> work)
    {
        Stack<Work> reversals = [];
        foreach (var item in work)
        {
            try
            {
                var reversal = Reversal(item);
                Run(item);
                reversals.Push(reversal);
            }
            catch (Exception error) when (Files.IsExpected(error))
            {
                foreach (var reversal in reversals)
                {
                    try
                    {
                        Run(reversal);
                    }
                    catch (Exception second) when (Files.IsExpected(second)) { }
                }
                throw new ChangeException(item is Work.Link && error is UnauthorizedAccessException ? new ChangeProblem.CannotLink(item.Url) : new ChangeProblem.NotWritable(item.Url));
            }
        }
    }

    private Work Reversal(Work item) => item switch
    {
        Work.Move move => new Work.Move(move.To, move.Url),
        Work.Clear => Links.IsTaken(item.Url) ? new Work.MakeFolder(item.Url) : new Work.Clear(item.Url),
        Work.SetVariable variable => new Work.RemoveVariable(variable.Name),
        Work.RemoveVariable variable => new Work.SetVariable(variable.Name, variables.Own(variable.Name) ?? ""),
        _ when Links.Target(item.Url) is { } target => new Work.Link(item.Url, target),
        _ when Links.IsTaken(item.Url) => new Work.Write(item.Url, File.ReadAllBytes(item.Url)),
        _ => new Work.Remove(item.Url)
    };

    private void Run(Work item)
    {
        switch (item)
        {
            case Work.Write(var url, var data): Write(url, data); break;
            case Work.Link(var url, var target):
                Directory.CreateDirectory(Paths.Parent(url));
                Links.Make(url, target);
                break;
            case Work.Remove(var url): Links.Remove(url); break;
            case Work.Move(var url, var place):
                Directory.CreateDirectory(Paths.Parent(place));
                Links.Move(url, place);
                break;
            case Work.MakeFolder(var url): Directory.CreateDirectory(url); break;
            case Work.Clear(var url):
                if (Links.IsTaken(url) && !Links.IsLink(url) && !Directory.EnumerateFileSystemEntries(url).Any()) Directory.Delete(url);
                break;
            case Work.SetVariable(var name, var value): variables.Set(name, value); break;
            case Work.RemoveVariable(var name): variables.Remove(name); break;
        }
    }

    /// <summary>The file is finished under another name first, so nobody ever reads half of it.</summary>
    private static void Write(string url, byte[] data)
    {
        if (!Links.IsTaken(url))
        {
            Files.WriteWhole(url, data);
            return;
        }
        var draft = $"{url}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(draft, data);
            for (var tries = 1; ; tries++)
            {
                try
                {
                    // Keeps the permissions and other attributes of the old file.
                    File.Replace(draft, url, null, true);
                    return;
                }
                // An agent or a virus scanner may be reading it right now.
                catch (IOException) when (tries < 6)
                {
                    Thread.Sleep(50 * tries);
                }
            }
        }
        finally
        {
            File.Delete(draft);
        }
    }

    // MARK: Looking

    /// <summary>A settings file that could be read before has to stay readable.</summary>
    private static bool IsSound(string text, string old, string url) => Paths.Extension(url) != "json" || !Json.IsSound(old) || Json.IsSound(text);

    private static string Hash(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static bool LeadsTo(string url, string target) => Links.Target(url) is { } now && Paths.Same(now.Replace('/', '\\').TrimEnd('\\'), target.Replace('/', '\\').TrimEnd('\\'));

    private static bool IsWritable(string url)
    {
        try
        {
            using var stream = new FileStream(url, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
            return true;
        }
        // Someone else is writing to it right now, which will be over in a moment.
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Everything in a folder that isn't a folder itself. For a file or a link, only that.</summary>
    private static IEnumerable<string> FilesIn(string url)
    {
        if (!Links.IsTaken(url)) return [];
        if (Links.IsLink(url) || !Directory.Exists(url)) return [url];
        return Directory.GetFileSystemEntries(url).SelectMany(FilesIn);
    }
}
