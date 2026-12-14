using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace Orux.Tools;

// Linux openat2 and statx have the same ABI on the supported x64 and arm64 targets.
internal static class ContainedFile
{
    [StructLayout(LayoutKind.Sequential)]
    private struct OpenHow { public ulong Flags, Mode, Resolve; }

    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Stat
    {
        [FieldOffset(16)] public uint Links;
        [FieldOffset(28)] public ushort Mode;
        [FieldOffset(40)] public ulong Size;
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int syscall(
        long number,
        int directory,
        string path,
        ref OpenHow how,
        nuint size
    );
    [DllImport("libc", SetLastError = true)]
    private static extern int statx(
        int directory,
        string path,
        int flags,
        uint mask,
        out Stat stat
    );

    private static SafeFileHandle Open(int directory, string path, ulong flags, ulong resolve)
    {
        var how = new OpenHow { Flags = flags | 0x80000, Resolve = resolve }; // O_CLOEXEC
        int fd = syscall(437, directory, path, ref how, 24);
        if (fd < 0)
            throw new IOException(
             "Cannot open authorised file or directory "
                + $"(Linux errno {Marshal.GetLastPInvokeError()})."
        );
        return new SafeFileHandle(fd, ownsHandle: true);
    }

    internal static SafeFileHandle DirectoryHandle(string rootPath, string relative)
    {
        using SafeFileHandle root = Open(-100, Path.GetFullPath(rootPath), 0x210000, 4);
        if (relative != ".")
            Validate(relative);
        SafeFileHandle handle = Open(root.DangerousGetHandle().ToInt32(), relative, 0x210000, 0x0d);
        GC.KeepAlive(root);
        return handle;
    }

    internal static string ProcPath(
        SafeFileHandle handle
    ) => "/proc/self/fd/" + handle.DangerousGetHandle().ToInt32();

    internal static void Validate(string relative)
    {
        if (relative.Length is 0 or > 1024 || relative.StartsWith('/')
            || relative.Any(char.IsControl) ||
            relative.Split('/').Any(part => part is "" or "." or ".."))
            throw new InvalidDataException("Expected a workspace-relative path.");
    }

    internal static IEnumerable<(string Path, bool Directory)> Walk(
        string root,
        CancellationToken token
    )
    {
        var todo = new Stack<string>();
        todo.Push(".");
        int visited = 0;
        while (todo.TryPop(out string? relative))
        {
            using SafeFileHandle directory = DirectoryHandle(root, relative);
            foreach (string entry in Directory.EnumerateFileSystemEntries(ProcPath(directory)))
            {
                token.ThrowIfCancellationRequested();
                if (++visited > 512)
                    throw new InvalidDataException("workspace_tree_limit");
                string name = Path.GetFileName(entry);
                string path = relative == "." ? name : relative + "/" + name;
                Validate(path);
                bool isDirectory = CheckEntry(directory, name);
                if (isDirectory)
                    todo.Push(path);
                yield return (path, isDirectory);
            }
        }
    }

    private static bool CheckEntry(SafeFileHandle directory, string name)
    {
        if (statx(
            directory.DangerousGetHandle().ToInt32(),
            name,
            0x100,
            0x7ff,
            out Stat stat
        ) != 0)
            throw new IOException("Workspace entry changed.");
        int kind = stat.Mode & 0xf000;
        if (kind != 0x4000 && (kind != 0x8000 || stat.Links != 1))
            throw new InvalidDataException("Unsupported workspace link or file type.");
        return kind == 0x4000;
    }

    internal static void CopyTree(string root, string destination, CancellationToken token)
    {
        Directory.CreateDirectory(destination);
        int remaining = 4 * 1024 * 1024;
        foreach ((string Path, bool Directory) entry in Walk(root, token))
        {
            string target = Path.Combine(destination, entry.Path);
            if (entry.Directory)
                Directory.CreateDirectory(target);
            else
            {
                byte[] bytes = Read(root, entry.Path, Math.Min(remaining, 1024 * 1024));
                remaining -= bytes.Length;
                File.WriteAllBytes(target, bytes);
            }
        }
    }

    internal static byte[] Read(string directory, string relative, int maximum)
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException();
        Validate(relative);
        using SafeFileHandle root = Open(
            -100,
            Path.GetFullPath(directory),
            0x210000,
            4
        ); // O_PATH|O_DIRECTORY, RESOLVE_NO_SYMLINKS
        using SafeFileHandle handle = Open(
            root.DangerousGetHandle().ToInt32(),
            relative,
            0x200000,
            0x0d
        ); // BENEATH|NO_SYMLINKS|NO_XDEV
        GC.KeepAlive(root);
        int fd = handle.DangerousGetHandle().ToInt32();
        if (statx(
            fd,
            "",
            0x1000,
            0x7ff,
            out Stat stat
        ) != 0 || (stat.Mode & 0xf000) != 0x8000 || stat.Links != 1 || stat.Size > (ulong)maximum)
            throw new InvalidDataException("Expected a bounded, singly linked regular file.");
        // Opening a FIFO or a device can block or cause side effects. Inspect the inode first.
        using FileStream stream = File.OpenRead("/proc/self/fd/" + fd);
        GC.KeepAlive(handle);
        byte[] bytes = new byte[(int)stat.Size];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
            throw new InvalidDataException("File changed during read.");
        return bytes;
    }
}
