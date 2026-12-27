using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace AgenTidy.Core;

/// <summary>
/// Links to files and folders. Folders get a junction, which every user may make. A link to a file needs
/// Developer Mode or an administrator.
/// </summary>
public static partial class Links
{
    // MARK: Looking

    /// <summary>Where a link leads, as it says itself. Null for anything else.</summary>
    public static string? Target(string url)
    {
        try
        {
            var attributes = File.GetAttributes(url);
            if (!attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            FileSystemInfo info = attributes.HasFlag(FileAttributes.Directory) ? new DirectoryInfo(url) : new FileInfo(url);
            var target = info.LinkTarget;
            return target is { Length: > 3 } ? target.TrimEnd('\\') : target;
        }
        catch (Exception error) when (Files.IsExpected(error))
        {
            return null;
        }
    }

    public static bool IsLink(string url) => Target(url) is not null;

    /// <summary>Also true for a link that leads nowhere.</summary>
    public static bool IsTaken(string url)
    {
        try
        {
            _ = File.GetAttributes(url);
            return true;
        }
        catch (Exception error) when (Files.IsExpected(error))
        {
            return false;
        }
    }

    /// <summary>Follows every link in the path, also in the folders above. What isn't there stays as it is.</summary>
    public static string Resolve(string url)
    {
        var path = Paths.Full(url) ?? url;
        // As many as Windows follows itself.
        for (var hops = 0; hops < 63; hops++)
        {
            if (FirstLink(path) is not { } link) return path;
            var rest = path[link.Url.Length..].TrimStart('\\');
            var target = Paths.Full(Path.IsPathRooted(link.Target) ? link.Target : Paths.Join(Paths.Parent(link.Url), link.Target));
            if (target is null) return path;
            path = rest.Length == 0 ? target : Paths.Join(target, rest);
        }
        return path;
    }

    private static (string Url, string Target)? FirstLink(string path)
    {
        var root = Path.GetPathRoot(path)?.Length ?? 0;
        for (var end = root; end < path.Length;)
        {
            end = path.IndexOf('\\', Math.Min(end + 1, path.Length));
            if (end < 0) end = path.Length;
            var part = path[..end];
            if (!IsTaken(part)) return null;
            if (Target(part) is { } target) return (part, target);
        }
        return null;
    }

    /// <summary>False for a link that leads nowhere.</summary>
    public static bool Exists(string url) => IsTaken(url) && (!IsLink(url) || Resolve(url) is var real && IsTaken(real) && !IsLink(real));

    public static bool IsFolder(string url)
    {
        try
        {
            return Exists(url) && File.GetAttributes(Resolve(url)).HasFlag(FileAttributes.Directory);
        }
        catch (Exception error) when (Files.IsExpected(error))
        {
            return false;
        }
    }

    // MARK: Making

    /// <summary>Throws a <see cref="UnauthorizedAccessException"/> when Windows doesn't let this user link to a file.</summary>
    public static void Make(string url, string target)
    {
        var real = Path.IsPathRooted(target) ? target : Paths.Join(Paths.Parent(url), target);
        if (IsFolder(real)) MakeFolderLink(url, Paths.Full(real) ?? real); else MakeFileLink(url, target);
    }

    private static void MakeFileLink(string url, string target)
    {
        try
        {
            File.CreateSymbolicLink(url, target);
        }
        // ERROR_PRIVILEGE_NOT_HELD
        catch (IOException error) when ((error.HResult & 0xFFFF) == 1314)
        {
            throw new UnauthorizedAccessException(error.Message, error);
        }
    }

    private static readonly Lazy<bool> canLinkToFiles = new(() =>
    {
        var folder = Directory.CreateTempSubdirectory("agentidy-");
        try
        {
            File.CreateSymbolicLink(Path.Combine(folder.FullName, "link"), "file");
            return true;
        }
        catch (Exception error) when (Files.IsExpected(error))
        {
            return false;
        }
        finally
        {
            folder.Delete(true);
        }
    });

    /// <summary>Whether Windows lets this user make links to files. Tried once, in the folder for temporary files.</summary>
    public static bool CanLinkToFiles => canLinkToFiles.Value;

    private static void MakeFolderLink(string url, string target)
    {
        // A junction can't lead to another computer.
        if (target.Starts(@"\\"))
        {
            Directory.CreateSymbolicLink(url, target);
            return;
        }
        Directory.CreateDirectory(url);
        try
        {
            SetJunction(url, target);
        }
        catch
        {
            Directory.Delete(url);
            throw;
        }
    }

    /// <summary>https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/ntifs/ns-ntifs-_reparse_data_buffer</summary>
    private static void SetJunction(string url, string target)
    {
        byte[] real = Encoding.Unicode.GetBytes(@"\??\" + target), shown = Encoding.Unicode.GetBytes(target);
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer))
        {
            writer.Write(0xA0000003);
            writer.Write((ushort)(8 + real.Length + 2 + shown.Length + 2));
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)real.Length);
            writer.Write((ushort)(real.Length + 2));
            writer.Write((ushort)shown.Length);
            writer.Write(real);
            writer.Write((ushort)0);
            writer.Write(shown);
            writer.Write((ushort)0);
        }
        var data = buffer.ToArray();
        // GENERIC_WRITE, any sharing, OPEN_EXISTING, the folder itself and not what it leads to.
        using var folder = CreateFile(url, 0x40000000, 7, 0, 3, 0x02200000, 0);
        if (folder.IsInvalid || !DeviceIoControl(folder, 0x000900A4, data, data.Length, 0, 0, out _, 0)) throw new IOException(url, new Win32Exception());
    }

    // MARK: Moving

    /// <summary>Moves a file, a folder or a link itself, whatever it leads to.</summary>
    public static void Move(string url, string place)
    {
        if (MoveFileEx(Long(url), Long(place), 0)) return;
        // ERROR_NOT_SAME_DEVICE
        if (Marshal.GetLastPInvokeError() != 17) throw new IOException(url, new Win32Exception());
        try
        {
            Copy(url, place);
        }
        catch
        {
            Remove(place);
            throw;
        }
        Remove(url);
    }

    private static void Copy(string url, string place)
    {
        if (Target(url) is { } target)
        {
            // To the same place, although this link is somewhere else now.
            Make(place, Path.IsPathRooted(target) ? target : Paths.Full(Paths.Join(Paths.Parent(url), target)) ?? target);
            return;
        }
        if (!File.GetAttributes(url).HasFlag(FileAttributes.Directory))
        {
            File.Copy(url, place);
            return;
        }
        Directory.CreateDirectory(place);
        foreach (var child in Directory.GetFileSystemEntries(url)) Copy(child, Paths.Join(place, Paths.Name(child)));
    }

    /// <summary>Removes a file, a folder or a link itself, and never what a link leads to.</summary>
    public static void Remove(string url)
    {
        if (!IsTaken(url)) return;
        var attributes = File.GetAttributes(url);
        if (attributes.HasFlag(FileAttributes.Directory))
        {
            if (!IsLink(url)) foreach (var child in Directory.GetFileSystemEntries(url)) Remove(child);
            Directory.Delete(url);
        }
        else
        {
            if (attributes.HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(url, attributes & ~FileAttributes.ReadOnly);
            File.Delete(url);
        }
    }

    /// <summary>For paths with more than 260 characters.</summary>
    private static string Long(string path) => path.Length < 248 || path.Starts(@"\\") ? path : @"\\?\" + path;

    [LibraryImport("kernel32", EntryPoint = "MoveFileExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MoveFileEx(string from, string to, uint flags);

    [LibraryImport("kernel32", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint sharing, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, nint output, int outputSize, out int returned, nint overlapped);
}
