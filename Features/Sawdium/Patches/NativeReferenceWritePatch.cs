using BepInEx.Logging;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace GunsawMultiplayer.Sawdium;

internal static unsafe class NativeReferenceWritePatch
{
    private static IntPtr slot, original, candidate;

    public static void Install(ManualLogSource log)
    {
        try
        {
            InstallValidated();
            log.LogInfo("[Native reference writes] fast path active; GC collection retained; atomic runtime pointer swap; game files unchanged.");
        }
        catch (Exception exception)
        {
            Uninstall();
            log.LogWarning($"[Native reference writes] original runtime retained: {exception.Message}");
        }
    }

    private static void InstallValidated()
    {
        if (candidate == IntPtr.Zero)
        {
            if (IntPtr.Size != 8 || Environment.OSVersion.Platform != PlatformID.Win32NT)
                throw new PlatformNotSupportedException();
            using Process process = Process.GetCurrentProcess();
            ProcessModule unity = process.Modules.Cast<ProcessModule>().Single(module => module.ModuleName.Equals("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase));
            ProcessModule mono = process.Modules.Cast<ProcessModule>().Single(module => module.ModuleName.Equals("mono-2.0-bdwgc.dll", StringComparison.OrdinalIgnoreCase));
            RequireHash(unity.FileName, "1063831A1E9AF61BCDDCB5E10EBAB71C0531567D7B0A5EDC9FA3A5C2F0E78217");
            RequireHash(mono.FileName, "3BB67C2F01F38B5C28AFBC22789ABFFCA8379DF183CD5B1518EC0D54742B26E5");
            slot = IntPtr.Add(unity.BaseAddress, 0x1a07ef8);
            original = IntPtr.Add(mono.BaseAddress, 0x118830);
            if ((slot.ToInt64() & 7) != 0 || unity.ModuleMemorySize < 0x1a07f00 || mono.ModuleMemorySize < 0x528820 ||
                VirtualQuery(slot, out MemoryRegion region, (UIntPtr)Marshal.SizeOf(typeof(MemoryRegion))) == UIntPtr.Zero ||
                region.State != 0x1000 || (region.Protect & 0xff) is not (0x04 or 0x08) || (region.Protect & 0x100) != 0)
                throw new InvalidOperationException("Runtime API slot is not an aligned writable data address.");
            if (Marshal.ReadIntPtr(slot) != original)
                throw new InvalidOperationException("Native barrier slot does not match the validated Mono export.");
            byte[] expected = { 0x4c, 0x89, 0x02, 0x83, 0x3d, 0x9e, 0x70, 0x38, 0x00, 0x00, 0x74, 0x08, 0x48, 0x8b, 0xca, 0xe9, 0x34, 0x32, 0x1f, 0x00, 0xc3 };
            var actual = new byte[expected.Length];
            Marshal.Copy(original, actual, 0, actual.Length);
            if (!actual.SequenceEqual(expected))
                throw new InvalidOperationException("Runtime write-barrier code differs from the validated implementation.");
            byte[] dirtyExpected = { 0x48, 0x8b, 0xd1, 0x4c, 0x8d, 0x0d, 0x9e, 0xcd, 0x1d, 0x00, 0x48, 0xc1, 0xea, 0x0c,
                0x81, 0xe2, 0xff, 0xff, 0x1f, 0x00, 0x44, 0x8b, 0xc2, 0x49, 0xc1, 0xe8, 0x06, 0x83, 0xe2, 0x3f,
                0x43, 0x0f, 0x0d, 0x0c, 0xc1, 0x4b, 0x8b, 0x04, 0xc1, 0x48, 0x8b, 0xc8, 0x48, 0x0f, 0xab, 0xd1,
                0xf0, 0x4b, 0x0f, 0xb1, 0x0c, 0xc1, 0x75, 0xed, 0xc3 };
            actual = new byte[dirtyExpected.Length];
            Marshal.Copy(IntPtr.Add(mono.BaseAddress, 0x30ba78), actual, 0, actual.Length);
            if (!actual.SequenceEqual(dirtyExpected))
                throw new InvalidOperationException("Runtime dirty-page function differs from the validated implementation.");
            candidate = Allocate(Build(IntPtr.Add(mono.BaseAddress, 0x49f8d8), IntPtr.Add(mono.BaseAddress, 0x4e8820)));
        }
        long before = Interlocked.CompareExchange(ref *(long*)slot, candidate.ToInt64(), original.ToInt64());
        if (before != original.ToInt64() && before != candidate.ToInt64())
            throw new InvalidOperationException("Native barrier slot changed concurrently.");
    }

    public static void Uninstall()
    {
        if (candidate != IntPtr.Zero)
            Interlocked.CompareExchange(ref *(long*)slot, original.ToInt64(), candidate.ToInt64());
    }

    internal static byte[] Build(IntPtr flag, IntPtr bitmap)
    {
        var code = new List<byte> { 0x4c, 0x39, 0x02, 0x74, 0x00, 0x4c, 0x89, 0x02, 0x48, 0xb8 };
        code.AddRange(BitConverter.GetBytes(flag.ToInt64()));
        code.AddRange(new byte[] { 0x83, 0x38, 0x00, 0x74, 0x00 });
        int branch = code.Count - 1;
        code.AddRange(new byte[] { 0x49, 0x89, 0xd0, 0x49, 0xc1, 0xe8, 0x0c, 0x41, 0x81, 0xe0, 0xff, 0xff, 0x1f, 0x00,
            0x4c, 0x89, 0xc1, 0x49, 0xc1, 0xe8, 0x06, 0x83, 0xe1, 0x3f, 0x49, 0xb9 });
        code.AddRange(BitConverter.GetBytes(bitmap.ToInt64()));
        code.AddRange(new byte[] { 0x4b, 0x0f, 0xa3, 0x0c, 0xc1, 0x72, 0x06, 0xf0, 0x4b, 0x0f, 0xab, 0x0c, 0xc1 });
        code[branch] = checked((byte)(code.Count - branch - 1));
        code[4] = checked((byte)(code.Count - 5));
        code.Add(0xc3);
        return code.ToArray();
    }

    internal static IntPtr Allocate(byte[] code)
    {
        IntPtr memory = VirtualAlloc(IntPtr.Zero, (UIntPtr)code.Length, 0x3000, 0x04);
        if (memory == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        Marshal.Copy(code, 0, memory, code.Length);
        if (!VirtualProtect(memory, (UIntPtr)code.Length, 0x20, out _) ||
            !FlushInstructionCache(GetCurrentProcess(), memory, (UIntPtr)code.Length))
            throw new System.ComponentModel.Win32Exception();
        return memory;
    }

    internal static void RequireHash(string path, string expected)
    {
        using var stream = File.OpenRead(path);
        using var sha = SHA256.Create();
        string actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        if (actual != expected) throw new InvalidOperationException("Unsupported runtime: " + Path.GetFileName(path));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint allocationType, uint protection);
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryRegion
    {
        internal IntPtr BaseAddress, AllocationBase;
        internal uint AllocationProtect;
        internal UIntPtr RegionSize;
        internal uint State, Protect, Type;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr VirtualQuery(IntPtr address, out MemoryRegion information, UIntPtr size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint protection, out uint previous);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, UIntPtr size);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
}

