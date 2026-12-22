using BepInEx.Logging;
using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using TMPro;
using UnityEngine;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch(typeof(SceneLoader), "LateUpdate")]
internal static class WarmupFpsPatch
{
    private const int SampleCapacity = 240;
    private static readonly Harmony OverlayHarmony = new(GunsawMultiplayerPlugin.PluginGuid + ".fps");
    private static readonly float[] FrameTimes = new float[SampleCapacity];
    private static readonly float[] SortedFrameTimes = new float[SampleCapacity];
    private static Func<int?>? getProgress;
    private static int sampleCount;
    private static int nextSample;
    private static float nextRefresh;
    private static string p95 = "--";

    public static void Install(ManualLogSource logger, Func<int?> progress)
    {
        try
        {
            OverlayHarmony.CreateClassProcessor(typeof(WarmupFpsPatch)).Patch();
            getProgress = progress;
        }
        catch (Exception exception)
        {
            logger.LogWarning($"[Warmup FPS] overlay unavailable: {exception}");
        }
    }

    public static void Uninstall()
    {
        getProgress = null;
        ResetSamples();
        OverlayHarmony.UnpatchSelf();
    }

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceFpsText(IEnumerable<CodeInstruction> instructions)
    {
        var codes = instructions.ToList();
        var setter = typeof(TMP_Text).GetProperty(nameof(TMP_Text.text))!.SetMethod;
        var write = codes.Single(instruction => instruction.opcode == OpCodes.Callvirt && Equals(instruction.operand, setter));
        write.opcode = OpCodes.Call;
        write.operand = typeof(WarmupFpsPatch).GetMethod(nameof(SetFpsText), BindingFlags.Static | BindingFlags.NonPublic);
        return codes;
    }

    private static void SetFpsText(TMP_Text label, string fps)
    {
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;

        if (getProgress?.Invoke() is int progress)
        {
            ResetSamples();
            label.text = $"warming up {progress}%";
            return;
        }

        SampleFrame(Time.unscaledDeltaTime, Time.unscaledTime);
        label.text = $"{fps} | P95 {p95} FPS";
    }

    private static void ResetSamples()
    {
        sampleCount = 0;
        nextSample = 0;
        nextRefresh = 0;
        p95 = "--";
    }

    private static void SampleFrame(float frameSeconds, float now)
    {
        if (frameSeconds <= 0)
            return;

        FrameTimes[nextSample] = frameSeconds;
        nextSample = (nextSample + 1) % SampleCapacity;
        sampleCount = Math.Min(sampleCount + 1, SampleCapacity);
        if (sampleCount < 100 || now < nextRefresh)
            return;

        Array.Copy(FrameTimes, SortedFrameTimes, sampleCount);
        Array.Sort(SortedFrameTimes, 0, sampleCount);
        int rank = (int)Math.Ceiling(sampleCount * 0.95);
        p95 = (1d / SortedFrameTimes[rank - 1]).ToString("F0");
        nextRefresh = now + 0.5f;
    }
}
