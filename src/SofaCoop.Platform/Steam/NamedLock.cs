using System.Runtime.InteropServices;

namespace SofaCoop.Platform.Steam;

/// <summary>
/// A trava que faz um jogo recusar a segunda cópia: um objeto do Windows com nome, segurado pela primeira.
/// Só é usada em cópia que o próprio launcher abriu, e só com o nome que a receita diz (ADR 0019).
/// </summary>
internal static partial class NamedLock
{
    private const uint DuplicateHandleAccess = 0x0040;
    private const uint QueryAccess = 0x0400;
    private const uint CloseSource = 1;
    private const uint SameAccess = 2;
    private const int HandleInformation = 51;
    private const int NameInformation = 1;
    private const int TypeInformation = 2;
    private const int TooSmall = unchecked((int)0xC0000004);

    /// <returns>Verdadeiro se achou a trava e a soltou.</returns>
    public static bool Release(int processId, string name)
    {
        var process = OpenProcess(DuplicateHandleAccess | QueryAccess, false, processId);
        if (process == 0) return false;
        try
        {
            var released = false;
            foreach (var handle in HandlesOf(process))
            {
                if (!DuplicateHandle(process, handle, GetCurrentProcess(), out var copy, 0, false, SameAccess)) continue;
                try
                {
                    // Perguntar o nome de outros tipos pode travar. O tipo, não.
                    if (Query(copy, TypeInformation) != "Mutant" || !IsNamed(Query(copy, NameInformation), name)) continue;
                }
                finally
                {
                    CloseHandle(copy);
                }

                if (!DuplicateHandle(process, handle, GetCurrentProcess(), out var taken, 0, false, CloseSource | SameAccess)) continue;
                CloseHandle(taken);
                released = true;
            }

            return released;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private static bool IsNamed(string path, string name) => path.EndsWith('\\' + name, StringComparison.Ordinal);

    private static List<nint> HandlesOf(nint process)
    {
        for (var size = 1 << 18; size <= 1 << 26; size *= 2)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQueryInformationProcess(process, HandleInformation, buffer, size, out _);
                if (status == TooSmall) continue;
                if (status != 0) return [];
                // Um contador, um reservado e itens de 40 bytes que começam pelo número.
                var count = Marshal.ReadInt64(buffer);
                return [.. Enumerable.Range(0, (int)Math.Min(count, (size - 16) / 40)).Select(i => Marshal.ReadIntPtr(buffer, 16 + (i * 40)))];
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return [];
    }

    private static string Query(nint handle, int kind)
    {
        const int size = 4096;
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (NtQueryObject(handle, kind, buffer, size, out _) != 0) return "";
            var length = Marshal.ReadInt16(buffer);
            var text = Marshal.ReadIntPtr(buffer, 8);
            return length <= 0 || text == 0 ? "" : Marshal.PtrToStringUni(text, length / 2);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int process);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateHandle(nint source, nint handle, nint target, out nint copy, uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint options);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQueryInformationProcess(nint process, int kind, nint buffer, int size, out int needed);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQueryObject(nint handle, int kind, nint buffer, int size, out int needed);
}
