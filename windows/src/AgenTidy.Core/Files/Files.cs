namespace AgenTidy.Core;

/// <summary>Reads files without getting in the way of the agents, which may have them open.</summary>
internal static class Files
{
    /// <summary>Null when it isn't there or can't be opened.</summary>
    public static byte[]? Read(string url)
    {
        try
        {
            using var stream = new FileStream(url, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var data = new byte[stream.Length];
            stream.ReadExactly(data);
            return data;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return null;
        }
    }

    /// <summary>Null when it isn't there, or is still in the cloud and would have to be downloaded.</summary>
    public static long? Length(string url)
    {
        try
        {
            var file = new FileInfo(Links.Resolve(url));
            // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS
            return file.Exists && ((int)file.Attributes & 0x400000) == 0 ? file.Length : null;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return null;
        }
    }

    /// <summary>What looking at someone's disk can run into.</summary>
    public static bool IsExpected(Exception error) => error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException;

    /// <summary>Finishes the file under another name first, so nobody ever reads half of it.</summary>
    public static void WriteWhole(string url, byte[] data)
    {
        Directory.CreateDirectory(Paths.Parent(url));
        var draft = $"{url}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(draft, data);
            File.Move(draft, url, overwrite: true);
        }
        catch
        {
            File.Delete(draft);
            throw;
        }
    }
}
