using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;
using Orux.Core;

namespace Orux.Hosting;

internal static class PrivateFiles
{
    internal const UnixFileMode DirectoryMode = (UnixFileMode)448;
    internal const UnixFileMode FileMode600 = (UnixFileMode)384;
    // Linux statx has the same fixed-width ABI on x64 and arm64.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Stat
    {
        [FieldOffset(16)] public uint Links;
        [FieldOffset(20)] public uint Owner;
        [FieldOffset(28)] public ushort Mode;
    }
    [DllImport("libc", SetLastError = true)]
    private static extern int statx(int dir, string path, int flags, uint mask, out Stat stat);
    [DllImport("libc")] private static extern uint geteuid();
    [DllImport("libc", SetLastError = true)]
    private static extern int open(string path, int flags, uint mode);
    [DllImport("libc", SetLastError = true)] private static extern int flock(int fd, int operation);

    internal static bool Check(string path, bool directory = false)
    {
        if (OperatingSystem.IsWindows())
            return CheckWindows(path, directory);
        if (statx(-100, path, 0x100, 0x7ff, out Stat stat) != 0)
        {
            if (Marshal.GetLastPInvokeError() == 2)
                return false;
            throw new IOException($"Cannot inspect {path}");
        }
        int expectedMode = directory ? 0x41c0 : 0x8180;
        if (stat.Owner != geteuid() || stat.Mode != expectedMode
            || (!directory && stat.Links != 1))
            throw new InvalidDataException(
                $"Unsafe ownership, type or permissions on {path} "
                    + $"(expected {(directory ? "0700" : "0600")})."
            );
        return true;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static bool CheckWindows(string path, bool directory)
    {
        if (!Path.Exists(path))
            return false;
        Skills.CheckPath(path);
        FileSystemSecurity acl = directory
            ? new DirectoryInfo(path).GetAccessControl()
            : new FileInfo(path).GetAccessControl();
        using var account = WindowsIdentity.GetCurrent();
        foreach (
            FileSystemAccessRule rule in acl.GetAccessRules(
                true,
                true,
                typeof(SecurityIdentifier)
            )
        )
            if (
                rule.AccessControlType == AccessControlType.Allow
                && !rule.IdentityReference.Equals(account.User)
                && rule.IdentityReference.Value is not ("S-1-5-18" or "S-1-5-32-544")
            )
                throw new InvalidDataException($"Expected a private ACL on {path}");
        return true;
    }

    internal static void DirectoryAt(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            if (Check(path, true))
                return;
            using var account = WindowsIdentity.GetCurrent();
            var acl = new DirectorySecurity();
            acl.SetAccessRuleProtection(true, false);
            acl.AddAccessRule(
                new FileSystemAccessRule(
                    account.User!,
                    FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None,
                    AccessControlType.Allow
                )
            );
            new DirectoryInfo(path).Create(acl);
            Check(path, true);
            return;
        }
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException();
        // A systemd user sandbox maps only the service UID. Root-owned system
        // directories then report the namespace overflow UID. Trust that mapping
        // only for fixed OS ancestors, never for the user's application files.
        if (statx(-100, "/", 0x100, 0x7ff, out Stat root) != 0)
            throw new IOException("Cannot inspect filesystem root");
        for (string? parent = Path.GetDirectoryName(path);
            parent != null;
            parent = Path.GetDirectoryName(parent))
        {
            if (statx(-100, parent, 0x100, 0x7ff, out Stat metadata) != 0)
            {
                if (Marshal.GetLastPInvokeError() == 2)
                    continue;
                throw new IOException($"Cannot inspect {parent}");
            }
            CheckParent(parent, metadata, root);
        }
        Directory.CreateDirectory(path, DirectoryMode);
        Skills.CheckPath(path);
        Check(path, true);
    }

    private static readonly HashSet<string> SystemParents =
        ["/", "/home", "/var", "/var/home", "/tmp", "/var/tmp"];

    private static void CheckParent(string parent, Stat metadata, Stat root)
    {
        bool systemOwner = metadata.Owner == 0 ||
            metadata.Owner == root.Owner && SystemParents.Contains(parent);
        bool trustedOwner = systemOwner || metadata.Owner == geteuid();
        bool stickyRoot = trustedOwner && (metadata.Mode & 0x200) != 0;
        if ((metadata.Mode & 0xf000) != 0x4000 || !trustedOwner ||
            (metadata.Mode & 0x12) != 0 && !stickyRoot)
            throw new InvalidDataException($"Untrusted application directory ancestor: {parent}");
    }

    internal static FileStream Create(string path) =>
        OperatingSystem.IsWindows()
            ? new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)
            : new(
                path,
                new FileStreamOptions
                {
                    Mode = FileMode.CreateNew,
                    Access = FileAccess.Write,
                    UnixCreateMode = FileMode600,
                }
            );

    internal static void Write(string path, byte[] bytes)
    {
        Check(path);
        string temporary = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (FileStream stream = Create(temporary))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            File.Move(temporary, path, true);
        }
        finally { File.Delete(temporary); }
    }

    internal static FileStream Lock(string path)
    {
        Check(path);
        if (OperatingSystem.IsWindows())
            return new FileStream(
                path,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None
            );
        // O_RDWR | O_CREAT | O_NOFOLLOW | O_CLOEXEC
        int fd = open(path, 2 | 0x40 | 0x20000 | 0x80000, 384);
        if (fd < 0)
            throw new IOException("Cannot open administration lock");
        var handle = new Microsoft.Win32.SafeHandles.SafeFileHandle(fd, true);
        if (flock(fd, 2) == 0)
            return new FileStream(handle, FileAccess.ReadWrite);
        handle.Dispose();
        throw new IOException("Cannot lock credential store");
    }
}

internal interface ICredentialStore
{
    string? Find(string id);
    void Change(Action<Dictionary<string, string>> update);
}

internal sealed class FileCredentials(string directory) : ICredentialStore
{
    private sealed record Document(int Version, Dictionary<string, string> Credentials);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };
    private string PathName => Path.Combine(directory, "auth.json");
    private Dictionary<string, string> Read()
    {
        PrivateFiles.DirectoryAt(directory);
        if (!PrivateFiles.Check(PathName))
            return [];
        Document? doc =
            JsonSerializer.Deserialize<Document>(Skills.ReadFile(PathName, 131072), Json);
        if (doc?.Version != 1 || doc.Credentials == null)
            throw new InvalidDataException("Unsupported auth.json format");
        return doc.Credentials;
    }
    internal void Protect(ProtectedValues redaction)
    {
        foreach (string value in Read().Values)
            redaction.Register(value);
    }
    public string? Find(string id) => Read().GetValueOrDefault(id);
    public void Change(Action<Dictionary<string, string>> update)
    {
        PrivateFiles.DirectoryAt(directory);
        using FileStream held = PrivateFiles.Lock(Path.Combine(directory, ".auth.lock"));
        Dictionary<string, string> values = Read();
        string previous = JsonSerializer.Serialize(values);
        update(values);
        if (JsonSerializer.Serialize(values) != previous)
        {
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new Document(1, values), Json);
            if (bytes.Length > 131072)
                throw new InvalidDataException("Credential store capacity exceeded.");
            PrivateFiles.Write(PathName, bytes);
        }
    }
    internal static string NewToken() =>
        Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
}
