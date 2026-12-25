using System.Runtime.InteropServices;

namespace NexoClips;

internal static class MediaSpace
{
    internal const long Margin = 64L * 1024 * 1024;

    internal static long EncodedBytes(Profile p, double seconds)
        => (long)Math.Ceiling((p.Rate * 125000d * 1.10 + (p.Mic > 0 && p.Desktop > 0 ? 72000 : p.Mic > 0 || p.Desktop > 0 ? 24000 : 0)) * seconds);

    internal static long AudioWorkBytes(Profile p, double seconds)
        => (long)Math.Ceiling(((p.Mic > 0 ? 192000 : 0) + (p.Desktop > 0 ? 384000 : 0)) * seconds);

    static string Drive(string path) => Path.GetPathRoot(Path.GetFullPath(path))!;

    [DllImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetDiskFreeSpace(string directory, out ulong toCaller, out ulong total, out ulong free);

    internal static long Available(string path)
    {
        var drive = Drive(path);
        if (!GetDiskFreeSpace(drive, out ulong available, out _, out _))
            throw new IOException(Local("No se pudo consultar el espacio de almacenamiento.", "Could not read the available storage space."),
                new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
        return (long)Math.Min(available, long.MaxValue);
    }

    internal static bool Fits(long available, long needed) => available >= Margin && needed <= available - Margin;

    internal static void Require(string output, long bytes, string? temporary = null, long temporaryBytes = 0)
    {
        if (temporary != null && string.Equals(Drive(output), Drive(temporary), StringComparison.OrdinalIgnoreCase))
            bytes += temporaryBytes;
        else if (temporary != null && !Fits(Available(temporary), temporaryBytes))
            throw new IOException(Local("Espacio insuficiente en la unidad de archivos temporales.", "Not enough space on the temporary files drive."));
        if (!Fits(Available(output), bytes))
            throw new IOException(Local("Espacio insuficiente para guardar el archivo. Libera espacio o elige otra carpeta.", "Not enough space to save the file. Free some space or choose another folder."));
    }
}
