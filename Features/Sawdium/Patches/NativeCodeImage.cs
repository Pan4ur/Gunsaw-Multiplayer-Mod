using System.Runtime.InteropServices;

namespace GunsawMultiplayer.Sawdium;

internal sealed class NativeCodeImage
{
    internal readonly IntPtr Address;
    internal readonly IntPtr Entry;

    private NativeCodeImage(IntPtr address, IntPtr entry) { Address = address; Entry = entry; }

    internal static NativeCodeImage Load(byte[] file, string export)
    {
        if (file.Length > 1024 * 1024 || U16(file, 0) != 0x5a4d) throw new InvalidDataException("Invalid native image.");
        int pe = checked((int)U32(file, 0x3c));
        if (U32(file, pe) != 0x4550 || U16(file, pe + 4) != 0x8664) throw new InvalidDataException("Expected x64 native image.");
        int optional = checked(pe + 24);
        if (U16(file, optional) != 0x20b || U32(file, optional + 16) != 0 || U32(file, optional + 108) < 15)
            throw new InvalidDataException("Unexpected native image entry point.");
        foreach (int directory in new[] { 1, 5, 9, 10, 13, 14 })
            if (U32(file, optional + 112 + directory * 8) != 0 || U32(file, optional + 116 + directory * 8) != 0)
                throw new InvalidDataException("Native image requires loader initialization.");
        int length = checked((int)U32(file, optional + 56));
        if (length < 4096 || length > 1024 * 1024) throw new InvalidDataException("Invalid native image size.");
        byte[] mapped = new byte[length];
        int sections = U16(file, pe + 6);
        if (sections == 0 || sections > 32) throw new InvalidDataException("Invalid native sections.");
        int sectionTable = checked(optional + U16(file, pe + 20));
        var executable = new List<(int Start, int End)>();
        for (int index = 0; index < sections; index++)
        {
            int section = checked(sectionTable + index * 40);
            int virtualSize = checked((int)U32(file, section + 8));
            int rva = checked((int)U32(file, section + 12));
            int size = checked((int)U32(file, section + 16));
            int raw = checked((int)U32(file, section + 20));
            Range(mapped, rva, Math.Max(size, virtualSize));
            Range(file, raw, size);
            Buffer.BlockCopy(file, raw, mapped, rva, size);
            if ((U32(file, section + 36) & 0x20000000) != 0) executable.Add((rva, checked(rva + Math.Max(size, virtualSize))));
        }
        int exports = checked((int)U32(file, optional + 112));
        int names = checked((int)U32(mapped, exports + 32));
        int ordinals = checked((int)U32(mapped, exports + 36));
        int functions = checked((int)U32(mapped, exports + 28));
        int nameCount = checked((int)U32(mapped, exports + 24));
        int functionCount = checked((int)U32(mapped, exports + 20));
        if (nameCount > 1024 || functionCount > 1024) throw new InvalidDataException("Unexpected native exports.");
        int entry = 0;
        for (int index = 0; index < nameCount; index++)
        {
            int name = checked((int)U32(mapped, names + index * 4));
            int end = name;
            while (end < mapped.Length && mapped[end] != 0 && end - name <= 128) end++;
            Range(mapped, name, end - name + 1);
            if (System.Text.Encoding.ASCII.GetString(mapped, name, end - name) != export) continue;
            int ordinal = U16(mapped, ordinals + index * 2);
            if (ordinal >= functionCount) throw new InvalidDataException("Invalid native export ordinal.");
            entry = checked((int)U32(mapped, functions + ordinal * 4));
        }
        if (!executable.Any(section => entry >= section.Start && entry < section.End)) throw new InvalidDataException("Native export is not executable.");
        int unwind = checked((int)U32(file, optional + 112 + 3 * 8));
        int unwindLength = checked((int)U32(file, optional + 116 + 3 * 8));
        Range(mapped, unwind, unwindLength);
        if (unwind == 0 || unwindLength == 0 || unwindLength % 12 != 0) throw new InvalidDataException("Native unwind metadata is missing.");
        for (int offset = unwind; offset < unwind + unwindLength; offset += 12)
        {
            int begin = checked((int)U32(mapped, offset)), end = checked((int)U32(mapped, offset + 4));
            int information = checked((int)U32(mapped, offset + 8));
            if (!executable.Any(section => begin >= section.Start && end <= section.End && begin < end)) throw new InvalidDataException("Invalid native unwind range.");
            Range(mapped, information, 4);
            int flags = mapped[information] >> 3;
            if ((mapped[information] & 7) != 1 || (flags != 0 && flags != 4)) throw new InvalidDataException("Unsupported native unwind record.");
            int codes = mapped[information + 2];
            Range(mapped, information, 4 + ((codes + 1) & ~1) * 2 + (flags == 4 ? 12 : 0));
            if (flags == 4)
            {
                int chain = information + 4 + ((codes + 1) & ~1) * 2;
                int chainBegin = checked((int)U32(mapped, chain)), chainEnd = checked((int)U32(mapped, chain + 4));
                if (!executable.Any(section => chainBegin >= section.Start && chainEnd <= section.End && chainBegin < chainEnd)) throw new InvalidDataException("Invalid native unwind chain.");
                Range(mapped, checked((int)U32(mapped, chain + 8)), 4);
            }
        }
        IntPtr address = NativeReferenceWritePatch.Allocate(mapped);
        if (!RtlAddFunctionTable(address + unwind, (uint)(unwindLength / 12), (ulong)address.ToInt64()))
            throw new InvalidOperationException("Native unwind registration failed.");
        return new NativeCodeImage(address, address + entry);
    }

    private static ushort U16(byte[] data, int offset) { Range(data, offset, 2); return BitConverter.ToUInt16(data, offset); }
    private static uint U32(byte[] data, int offset) { Range(data, offset, 4); return BitConverter.ToUInt32(data, offset); }
    private static void Range(byte[] data, int offset, int count)
    {
        if (offset < 0 || count < 0 || offset > data.Length - count) throw new InvalidDataException("Native image range is outside the image.");
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool RtlAddFunctionTable(IntPtr table, uint count, ulong imageBase);
}
