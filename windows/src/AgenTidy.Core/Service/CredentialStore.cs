using System.Runtime.InteropServices;
using System.Text;

namespace AgenTidy.Core;

/// <summary>Windows Credential Manager. What is kept there stays on this PC.</summary>
public sealed partial class CredentialStore : ISecretStore
{
    private const uint Generic = 1, LocalMachine = 2;

    public string? Read(string name)
    {
        if (!CredRead(name, Generic, 0, out var place)) return null;
        try
        {
            var credential = Marshal.PtrToStructure<Credential>(place);
            var data = new byte[credential.BlobSize];
            if (data.Length > 0) Marshal.Copy(credential.Blob, data, 0, data.Length);
            return Encoding.UTF8.GetString(data);
        }
        finally
        {
            CredFree(place);
        }
    }

    public bool Save(string name, string value)
    {
        var data = Encoding.UTF8.GetBytes(value);
        nint target = Marshal.StringToCoTaskMemUni(name), user = Marshal.StringToCoTaskMemUni("AgenTidy"), blob = Marshal.AllocCoTaskMem(Math.Max(data.Length, 1));
        try
        {
            Marshal.Copy(data, 0, blob, data.Length);
            var credential = new Credential { Type = Generic, TargetName = target, UserName = user, Blob = blob, BlobSize = (uint)data.Length, Persist = LocalMachine };
            return CredWrite(in credential, 0);
        }
        finally
        {
            Marshal.FreeCoTaskMem(target);
            Marshal.FreeCoTaskMem(user);
            Marshal.FreeCoTaskMem(blob);
        }
    }

    public void Delete(string name) => CredDelete(name, Generic, 0);

    [StructLayout(LayoutKind.Sequential)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public nint TargetName;
        public nint Comment;
        public long LastWritten;
        public uint BlobSize;
        public nint Blob;
        public uint Persist;
        public uint AttributeCount;
        public nint Attributes;
        public nint TargetAlias;
        public nint UserName;
    }

    [LibraryImport("advapi32", EntryPoint = "CredReadW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredRead(string name, uint type, uint flags, out nint credential);

    [LibraryImport("advapi32", EntryPoint = "CredWriteW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredWrite(in Credential credential, uint flags);

    [LibraryImport("advapi32", EntryPoint = "CredDeleteW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredDelete(string name, uint type, uint flags);

    [LibraryImport("advapi32")]
    private static partial void CredFree(nint credential);
}
