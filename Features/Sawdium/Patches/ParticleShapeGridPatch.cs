using BepInEx.Logging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;

namespace GunsawMultiplayer.Sawdium;

internal static class ParticleShapeGridPatch
{
    private static readonly byte[] Original = {
        0x48, 0x8b, 0x84, 0x24, 0xc8, 0, 0, 0, 0x48, 0x8d, 0x4c, 0x24, 0x30,
        0x4c, 0x8b, 0x8c, 0x24, 0xc0, 0, 0, 0, 0x4c, 0x8b, 0xc7, 0x48, 0x8b, 0xd6,
        0x48, 0x89, 0x44, 0x24, 0x20, 0xe8, 0x9b, 0x89, 0, 0
    };
    private static readonly ParticleSystem.Particle[] fence = new ParticleSystem.Particle[1];
    private static byte[]? gridCall;
    private static IntPtr site;
    private static bool installed;
    internal static bool Installed => installed;
    private static ManualLogSource? logger;

    public static bool Install(ManualLogSource log)
    {
        if (installed) return true;
        logger = log;
        if (Environment.OSVersion.Platform != PlatformID.Win32NT || IntPtr.Size != 8 || JobsUtility.JobWorkerCount != 0) return false;
        try
        {
            if (gridCall == null)
            {
                using var process = Process.GetCurrentProcess();
                var player = process.Modules.Cast<ProcessModule>().Single(m => string.Equals(m.ModuleName, "UnityPlayer.dll", StringComparison.OrdinalIgnoreCase));
                NativeReferenceWritePatch.RequireHash(player.FileName, "1063831A1E9AF61BCDDCB5E10EBAB71C0531567D7B0A5EDC9FA3A5C2F0E78217");
                site = player.BaseAddress + 0xbb9850;
                using var stream = typeof(ParticleShapeGridPatch).Assembly.GetManifestResourceStream("Sawdium.SnowShapeGrid.x64") ?? throw new InvalidDataException("Missing particle grid");
                using var bytes = new MemoryStream();
                stream.CopyTo(bytes);
                var image = NativeCodeImage.Load(bytes.ToArray(), "SolveSnowGrid");
                byte[] setup = { 0x48, 0x8d, 0x4c, 0x24, 0x30, 0x48, 0x8b, 0xd6, 0x4c, 0x8b, 0xc7, 0x4c, 0x8d, 0x8c, 0x24, 0xc0, 0, 0, 0, 0x48, 0xb8 };
                byte[] call = { 0xff, 0xd0, 0x90, 0x90, 0x90, 0x90, 0x90, 0x90 };
                gridCall = setup.Concat(BitConverter.GetBytes(image.Entry.ToInt64())).Concat(call).ToArray();
            }
            ReplaceCall(Original, gridCall);
            installed = true;
            log.LogInfo("[Particle grid] spatial filtering active for large 2D collision queries.");
            return true;
        }
        catch (Exception e)
        {
            log.LogWarning($"[Particle grid] activation failed: {e.Message}");
            return false;
        }
    }

    public static void Uninstall()
    {
        if (!installed) return;
        try
        {
            ReplaceCall(gridCall!, Original);
            installed = false;
        }
        catch (Exception e) { logger?.LogWarning($"[Particle grid] restore failed: {e.Message}"); }
    }

    private static void ReplaceCall(byte[] expected, byte[] replacement)
    {
        if (JobsUtility.JobWorkerCount != 0 || replacement.Length != Original.Length)
            throw new InvalidOperationException("Cannot switch particle solver");
        foreach (var particles in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
            particles.GetParticles(fence, 1);
        var current = new byte[Original.Length];
        Marshal.Copy(site, current, 0, current.Length);
        if (!expected.SequenceEqual(current)) throw new InvalidOperationException("Particle solver call site changed");
        var length = (UIntPtr)current.Length;
        if (!VirtualProtect(site, length, 0x40, out uint previous)) throw new System.ComponentModel.Win32Exception();
        try
        {
            Marshal.Copy(replacement, 0, site, replacement.Length);
            if (!FlushInstructionCache(new IntPtr(-1), site, length))
            {
                Marshal.Copy(expected, 0, site, expected.Length);
                FlushInstructionCache(new IntPtr(-1), site, length);
                throw new System.ComponentModel.Win32Exception();
            }
        }
        finally
        {
            if (!VirtualProtect(site, length, previous, out _))
                logger?.LogWarning("[Particle grid] could not restore code page protection.");
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint protection, out uint previous);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, UIntPtr size);
}
