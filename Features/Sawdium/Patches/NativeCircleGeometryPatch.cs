using BepInEx.Logging;
using HarmonyLib;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.LowLevel;

namespace GunsawMultiplayer.Sawdium;

internal static unsafe class NativeCircleGeometryPatch
{
    private static readonly List<Entry> Entries = new();
    private static IntPtr unity, original, originalTable, table, state, nativeEntries;
    private static NativeCodeImage? image;
    private static byte[]? originalTableBytes;
    private static bool markersInstalled;
    private static bool simulationGuardInstalled;
    private static ManualLogSource? log;
    public static bool BatchEnabled = true;
    private static IntPtr prepareBatch, pendingEntries;
    private static NativeCodeImage? batchImage;
    private static NativeCodeImage? cleanupImage;
    private sealed class Marker { }
    private sealed class Entry
    {
        internal readonly CircleCollider2D Collider;
        internal readonly IntPtr Native, Slot;
        internal Entry(CircleCollider2D collider, IntPtr native, IntPtr slot) { Collider = collider; Native = native; Slot = slot; }
    }

    public static bool Install(ManualLogSource logger)
    {
        Uninstall();
        log = logger;
        try
        {
            if (IntPtr.Size != 8 || Environment.OSVersion.Platform != PlatformID.Win32NT || Physics2D.jobOptions.useMultithreading) return false;
            if (!InstallSimulationGuard(logger)) return false;
            Initialize();
            RequireCode(originalTable - 8, originalTableBytes!);
            for (int index = 0; index < 4096; index++) *(IntPtr*)(nativeEntries + index * 32) = IntPtr.Zero;
            foreach (CircleCollider2D collider in UnityEngine.Object.FindObjectsOfType<CircleCollider2D>())
            {
                if (Entries.Count == 2048) break;
                if (collider.attachedRigidbody != null || collider.usedByComposite || !collider.offset.Equals(Vector2.zero) || !collider.enabled) continue;
                IntPtr native = collider.m_CachedPtr;
                if (native == IntPtr.Zero || *(IntPtr*)native != originalTable) continue;
                int index = (int)((native.ToInt64() >> 4) & 4095);
                while (*(IntPtr*)(nativeEntries + index * 32) != IntPtr.Zero) index = (index + 1) & 4095;
                IntPtr slot = nativeEntries + index * 32;
                *(IntPtr*)slot = native;
                *(IntPtr*)(slot + 8) = collider.transform.m_CachedPtr;
                *(IntPtr*)(slot + 16) = *(IntPtr*)(native + 0xd0);
                *(int*)(slot + 24) = 0;
                *(uint*)(slot + 28) = *(uint*)(native + 0x50);
                Entries.Add(new Entry(collider, native, slot));
                if (Interlocked.CompareExchange(ref *(long*)native, table.ToInt64(), originalTable.ToInt64()) != originalTable.ToInt64())
                    throw new InvalidOperationException("Circle native type changed during registration.");
            }
            if (Entries.Count == 0) return true;
            *(int*)(state + 40) = 1;
            *(int*)(state + 44) = 0;
            *(long*)(state + 48) = *(long*)(state + 56) = 0;
            *(long*)(state + 96) = 0;
            *(float*)(state + 64) = 0.0000002f;
            int placed = 0;
            PlayerLoopSystem loop = Change(PlayerLoop.GetCurrentPlayerLoop(), true, ref placed);
            if (placed != 2) throw new InvalidOperationException("Physics step and render synchronization markers are unavailable.");
            markersInstalled = true;
            PlayerLoop.SetPlayerLoop(loop);
            logger.LogInfo($"[Circle geometry] guarded {Entries.Count} static circles; full geometry restored before physics steps; contact batching={BatchEnabled}.");
            return true;
        }
        catch (Exception exception)
        {
            Uninstall();
            logger.LogWarning($"[Circle geometry] unavailable; native implementation retained: {exception}");
            return false;
        }
    }

    public static bool InstallSimulationGuard(ManualLogSource logger)
    {
        if (simulationGuardInstalled) return true;
        try
        {
            SawdiumHarmony.Instance.Patch(AccessTools.Method(typeof(PhysicsScene2D), nameof(PhysicsScene2D.Simulate), new[] { typeof(float) }),
                prefix: new HarmonyMethod(typeof(NativeCircleGeometryPatch), nameof(BeforePhysics)));
            simulationGuardInstalled = true;
            return true;
        }
        catch (Exception exception)
        {
            SawdiumHarmony.Unpatch(typeof(NativeCircleGeometryPatch));
            logger.LogWarning($"[Circle geometry] manual simulation guard unavailable: {exception.Message}");
            return false;
        }
    }

    public static void UninstallSimulationGuard()
    {
        SawdiumHarmony.Unpatch(typeof(NativeCircleGeometryPatch));
        simulationGuardInstalled = false;
    }

    public static void Uninstall()
    {
        if (state != IntPtr.Zero) { *(int*)(state + 40) = 0; *(int*)(state + 44) = 0; *(int*)(state + 92) = 0; *(IntPtr*)(state + 104) = IntPtr.Zero; }
        if (markersInstalled)
        {
            int ignored = 0;
            PlayerLoop.SetPlayerLoop(Change(PlayerLoop.GetCurrentPlayerLoop(), false, ref ignored));
            markersInstalled = false;
        }
        foreach (Entry entry in Entries)
        {
            if (entry.Collider.m_CachedPtr != entry.Native) continue;
            Interlocked.CompareExchange(ref *(long*)entry.Native, originalTable.ToInt64(), table.ToInt64());
            Flush(entry);
        }
        if (Entries.Count > 0 && state != IntPtr.Zero)
            log?.LogInfo($"[Circle geometry] restored; redundant rebuilds={*(long*)(state + 48)}; native rebuilds={*(long*)(state + 56)}; fast flushes={*(long*)(state + 96)}.");
        Entries.Clear();
    }

    private static void Initialize()
    {
        if (table != IntPtr.Zero) return;
        using Process process = Process.GetCurrentProcess();
        ProcessModule module = process.Modules.Cast<ProcessModule>().Single(item => item.ModuleName.Equals("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase));
        NativeReferenceWritePatch.RequireHash(module.FileName, "1063831A1E9AF61BCDDCB5E10EBAB71C0531567D7B0A5EDC9FA3A5C2F0E78217");
        unity = module.BaseAddress;
        original = unity + 0xbe1690;
        originalTable = unity + 0x16dc248;
        if (module.ModuleMemorySize < 0x16dc248 + 320 || *(IntPtr*)(originalTable + 0x110) != original)
            throw new InvalidOperationException("Unexpected circle native method table.");
        RequireCode(unity + 0xbe1690, new byte[] { 0x48, 0x89, 0x5c, 0x24, 0x08, 0x48, 0x89, 0x74, 0x24, 0x10, 0x57, 0x48, 0x83, 0xec, 0x20 });
        RequireCode(unity + 0xbd9770, new byte[] { 0x48, 0x8b, 0xc4, 0x48, 0x89, 0x58, 0x18, 0x48, 0x89, 0x78, 0x20, 0x48, 0x89, 0x50, 0x10, 0x55 });
        RequireCode(unity + 0x7d8320, new byte[] { 0x48, 0x89, 0x5c, 0x24, 0x08, 0x48, 0x89, 0x74, 0x24, 0x10, 0x57, 0x48, 0x83, 0xec, 0x70 });
        RequireCode(unity + 0xbc64db, new byte[] { 0xff, 0x90, 0x10, 0x01, 0x00, 0x00 });
        using Stream stream = typeof(NativeCircleGeometryPatch).Assembly.GetManifestResourceStream("Sawdium.CircleGeometry.x64") ?? throw new InvalidDataException("Native circle implementation is missing.");
        using var content = new MemoryStream();
        stream.CopyTo(content);
        image = NativeCodeImage.Load(content.ToArray(), "Dispatch");
        batchImage = NativeCodeImage.Load(content.ToArray(), "Prepare");
        prepareBatch = batchImage.Entry;
        cleanupImage = NativeCodeImage.Load(content.ToArray(), "Cleanup");
        state = Marshal.AllocHGlobal(136);
        Marshal.Copy(new byte[136], 0, state, 136);
        nativeEntries = Marshal.AllocHGlobal(4096 * 32);
        pendingEntries = Marshal.AllocHGlobal(2048 * 8);
        *(IntPtr*)(state + 72) = Marshal.AllocHGlobal(4096);
        *(IntPtr*)(state + 80) = Marshal.AllocHGlobal(64 * 8);
        *(IntPtr*)(state + 112) = unity + 0xbda800;
        *(IntPtr*)(state + 120) = BuildFastCleanup();
        *(IntPtr*)(state + 128) = Marshal.AllocHGlobal(64 * 8);
        *(IntPtr*)state = original;
        *(IntPtr*)(state + 8) = unity + 0xbd9770;
        *(IntPtr*)(state + 16) = unity + 0x7d8320;
        *(IntPtr*)(state + 24) = unity + 0xbc64e1;
        *(IntPtr*)(state + 32) = nativeEntries;
        *(long*)(state + 40) = 0;
        var code = new List<byte> { 0x49, 0xb8 };
        code.AddRange(BitConverter.GetBytes(state.ToInt64()));
        code.AddRange(new byte[] { 0x48, 0xb8 });
        code.AddRange(BitConverter.GetBytes(image.Entry.ToInt64()));
        code.AddRange(new byte[] { 0xff, 0xe0 });
        IntPtr callback = NativeReferenceWritePatch.Allocate(code.ToArray());
        IntPtr allocation = Marshal.AllocHGlobal(328);
        var bytes = new byte[328];
        Marshal.Copy(originalTable - 8, bytes, 0, bytes.Length);
        originalTableBytes = bytes;
        Marshal.Copy(bytes, 0, allocation, bytes.Length);
        *(IntPtr*)(allocation + 8 + 0x110) = callback;
        var cleanupCode = new List<byte> { 0x49, 0xb9 };
        cleanupCode.AddRange(BitConverter.GetBytes(state.ToInt64()));
        cleanupCode.AddRange(new byte[] { 0x48, 0xb8 });
        cleanupCode.AddRange(BitConverter.GetBytes(cleanupImage.Entry.ToInt64()));
        cleanupCode.AddRange(new byte[] { 0xff, 0xe0 });
        *(IntPtr*)(allocation + 8 + 0x108) = NativeReferenceWritePatch.Allocate(cleanupCode.ToArray());
        table = allocation + 8;
    }

    private static IntPtr BuildFastCleanup()
    {
        byte[] prologue = { 0x48, 0x89, 0x5c, 0x24, 0x10, 0x48, 0x89, 0x6c, 0x24, 0x18, 0x57, 0x41, 0x56, 0x41, 0x57, 0x48, 0x83, 0xec, 0x20, 0x45, 0x33, 0xff, 0x45, 0x0f, 0xb6, 0xf0, 0x8b, 0xea, 0x48, 0x8b, 0xf9 };
        RequireCode(unity + 0xbda800, prologue);
        RequireCode(unity + 0xbda8c0, new byte[] { 0x48, 0x8b, 0x47, 0x58, 0x48, 0x8b, 0x08, 0x8b, 0x47, 0x68, 0x83, 0xe8, 0x01, 0x48, 0x63, 0xd8 });
        if (*(IntPtr*)(originalTable + 0x108) != unity + 0xbda800) throw new InvalidOperationException("Unexpected collider cleanup callback.");
        var code = new List<byte>(prologue);
        code.AddRange(new byte[] { 0x48, 0x89, 0x74, 0x24, 0x40, 0x48, 0xb8 });
        code.AddRange(BitConverter.GetBytes((unity + 0xbda8c0).ToInt64()));
        code.AddRange(new byte[] { 0xff, 0xe0 });
        byte[] memory = new byte[128];
        code.CopyTo(memory);
        byte[] unwind = { 1, 36, 10, 0, 36, 0x64, 8, 0, 19, 0x32, 15, 0xf0, 13, 0xe0, 11, 0x70, 10, 0x54, 10, 0, 5, 0x34, 9, 0 };
        unwind.CopyTo(memory, 64);
        BitConverter.GetBytes(0u).CopyTo(memory, 96);
        BitConverter.GetBytes((uint)code.Count).CopyTo(memory, 100);
        BitConverter.GetBytes(64u).CopyTo(memory, 104);
        IntPtr address = NativeReferenceWritePatch.Allocate(memory);
        if (!RtlAddFunctionTable(address + 96, 1, (ulong)address.ToInt64())) throw new InvalidOperationException("Cleanup unwind registration failed.");
        return address;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool RtlAddFunctionTable(IntPtr table, uint count, ulong imageBase);

    private static void RequireCode(IntPtr address, byte[] expected)
    {
        var actual = new byte[expected.Length];
        Marshal.Copy(address, actual, 0, actual.Length);
        if (!actual.SequenceEqual(expected)) throw new InvalidOperationException("Native circle implementation was modified.");
    }

    private static void BeginRenderSync()
    {
        if (Physics2D.simulationMode != SimulationMode2D.FixedUpdate) { BeforePhysics(); return; }
        *(int*)(state + 44) = 1;
    }
    private static void EndRenderSync() => *(int*)(state + 44) = 0;
    private static void BeforePhysics()
    {
        if (state == IntPtr.Zero) return;
        *(int*)(state + 44) = 0;
        int count = 0;
        if (BatchEnabled && !Physics2D.jobOptions.useMultithreading)
        {
            foreach (Entry entry in Entries)
                if (*(int*)(entry.Slot + 24) != 0 && entry.Collider.m_CachedPtr == entry.Native) ((IntPtr*)pendingEntries)[count++] = entry.Slot;
            if (count > 0)
            {
                *(int*)(state + 88) = 1;
                ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, void>)prepareBatch)(state, pendingEntries, count);
            }
        }
        try
        {
            foreach (Entry entry in Entries)
                if (*(int*)(entry.Slot + 24) != 0 && entry.Collider.m_CachedPtr == entry.Native) Flush(entry);
        }
        finally { *(int*)(state + 92) = 0; *(IntPtr*)(state + 104) = IntPtr.Zero; }
    }

    private static void Flush(Entry entry)
    {
        if (*(int*)(entry.Slot + 24) == 0) return;
        *(int*)(entry.Slot + 24) = 0;
        IntPtr target = *(IntPtr*)(*(IntPtr*)entry.Native + 0x110);
        ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)target)(entry.Native, IntPtr.Zero);
    }

    private static PlayerLoopSystem Change(PlayerLoopSystem loop, bool add, ref int placed)
    {
        if (loop.subSystemList == null) return loop;
        var children = new List<PlayerLoopSystem>();
        foreach (PlayerLoopSystem child in loop.subSystemList)
        {
            if (child.type == typeof(Marker)) continue;
            bool render = child.type == typeof(UnityEngine.PlayerLoop.PreUpdate.Physics2DUpdate);
            bool physics = child.type == typeof(UnityEngine.PlayerLoop.FixedUpdate.Physics2DFixedUpdate);
            if (add && (render || physics))
            {
                children.Add(new PlayerLoopSystem { type = typeof(Marker), updateDelegate = render ? BeginRenderSync : BeforePhysics });
                placed++;
            }
            children.Add(Change(child, add, ref placed));
            if (add && render) children.Add(new PlayerLoopSystem { type = typeof(Marker), updateDelegate = EndRenderSync });
        }
        loop.subSystemList = children.ToArray();
        return loop;
    }
}
