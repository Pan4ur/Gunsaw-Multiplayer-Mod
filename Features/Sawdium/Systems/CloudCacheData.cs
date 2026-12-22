using System.ComponentModel;
using System.Runtime.InteropServices;

namespace GunsawMultiplayer.Sawdium;

internal static class CloudCacheData
{
    public const int LatticeWidth = 1024, LatticeHeight = 128;
    public const int WinnersWidth = 512, WinnersHeight = 768;
    private const uint SearchSystem32 = 0x800;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private unsafe delegate int Generate(int vendor, int device, byte* a, byte* b, byte* winners);

    public static unsafe (byte[] A, byte[] B, byte[] Winners) Build(byte[] library, int vendor, int device)
    {
        string path = Path.Combine(Path.GetTempPath(), $"Sawdium.CloudCache.{Guid.NewGuid():N}.dll");
        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file) file.Write(library, 0, library.Length);
            IntPtr module = LoadLibraryEx(path, IntPtr.Zero, SearchSystem32);
            if (module == IntPtr.Zero) throw new Win32Exception();
            try
            {
                IntPtr entry = GetProcAddress(module, "GenerateCloudCache");
                if (entry == IntPtr.Zero) throw new Win32Exception();
                var generate = Marshal.GetDelegateForFunctionPointer<Generate>(entry);
                var a = new byte[LatticeWidth * LatticeHeight * 16];
                var b = new byte[a.Length];
                var winners = new byte[WinnersWidth * WinnersHeight * 16];
                fixed (byte* aData = a, bData = b, winnerData = winners)
                {
                    int result = generate(vendor, device, aData, bData, winnerData);
                    if (result < 0) throw new InvalidOperationException($"Direct3D cloud cache generation failed (0x{result:X8}).");
                }
                return (a, b, winners);
            }
            finally { FreeLibrary(module); }
        }
        finally { File.Delete(path); }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryEx(string path, IntPtr reserved, uint flags);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool FreeLibrary(IntPtr module);
}
