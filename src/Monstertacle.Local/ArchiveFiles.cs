using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Monstertacle.Local;

/// <summary>Reads fixed files from an operator-sealed, offline archive. No locks or markers are created.</summary>
internal sealed class ArchiveFiles
{
    private readonly string directory;

    internal ArchiveFiles(string root, string id)
    {
        if (!Path.IsPathFullyQualified(root) || !IsIdentifier(id)) throw new InvalidDataException();
        if (OperatingSystem.IsWindows() && Path.GetPathRoot(root)?.Length != 3) throw new InvalidDataException();
        directory = Path.Combine(Path.GetFullPath(root), id);
        for (var entry = new DirectoryInfo(directory); entry is not null; entry = entry.Parent)
            if (!entry.Exists || (entry.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
    }

    internal static bool IsIdentifier(string id) => id.Length is >= 1 and <= 96 &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');

    internal byte[] Read(string file, int maximum)
    {
        string path = Path.Combine(directory, file);
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
            throw new InvalidDataException();
        using var handle = OperatingSystem.IsLinux() ? LinuxArchiveFile.Open(path) : File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var input = new FileStream(handle, FileAccess.Read);
        long length = input.Length;
        if (length > maximum) throw new InvalidDataException();
        byte[] bytes = new byte[checked((int)length)];
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1) throw new InvalidDataException();
        return bytes;
    }

    internal JsonElement Record(string file, int maximum = 131072) => ArchiveProof.Json(Read(file, maximum));
}

internal static class LinuxArchiveFile
{
    private const int NoFollowNonblockingCloseOnExec = 0x20000 | 0x800 | 0x80000;
    private const int EmptyPath = 0x1000;
    private const uint FileType = 1;

    // Linux statx has the same 256-byte UAPI layout on all supported Linux targets.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Statx
    {
        [FieldOffset(0)] internal uint Mask;
        [FieldOffset(28)] internal ushort Mode;
    }

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int OpenFile([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    private static extern int Inspect(int fd, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, uint mask, out Statx stat);

    internal static SafeFileHandle Open(string path)
    {
        int fd = OpenFile(path, NoFollowNonblockingCloseOnExec);
        if (fd < 0) throw new IOException("The archive file is unavailable.");
        var handle = new SafeFileHandle(fd, ownsHandle: true);
        if (Inspect(fd, "", EmptyPath, FileType, out var stat) == 0 && (stat.Mask & FileType) != 0 && (stat.Mode & 0xF000) == 0x8000)
            return handle;
        handle.Dispose();
        throw new InvalidDataException("A regular archive file is required.");
    }
}
