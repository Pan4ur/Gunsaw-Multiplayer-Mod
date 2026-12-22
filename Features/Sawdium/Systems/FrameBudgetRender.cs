using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;

namespace GunsawMultiplayer.Sawdium;

internal sealed partial class FrameBudgetProbe
{
    private static FrameBudgetProbe? renderCapture;
    private static readonly MethodInfo[] RenderCalls =
    {
        AccessTools.Method(typeof(ScriptableRenderContext), nameof(ScriptableRenderContext.Cull), new[] { typeof(ScriptableCullingParameters).MakeByRefType() }),
        AccessTools.Method(typeof(ScriptableRenderer), nameof(ScriptableRenderer.Setup)),
        AccessTools.Method(typeof(ScriptableRenderer), nameof(ScriptableRenderer.Execute)),
        AccessTools.Method(typeof(ScriptableRenderContext), nameof(ScriptableRenderContext.Submit))
    };
    private static readonly string[] WrapperNames = { nameof(MeasuredCull), nameof(MeasuredSetup), nameof(MeasuredExecute), nameof(MeasuredSubmit) };
    private static readonly MethodInfo ExecuteCommand = AccessTools.Method(typeof(ScriptableRenderContext),
        nameof(ScriptableRenderContext.ExecuteCommandBuffer), new[] { typeof(CommandBuffer) });
    private bool renderHooks;

    private void InstallRenderHooks()
    {
        renderHooks = true;
        renderCapture = this;
        Harmony harmony = SawdiumHarmony.Instance;
        MethodInfo camera = AccessTools.Method(typeof(UniversalRenderPipeline), "RenderSingleCamera",
            new[] { typeof(ScriptableRenderContext), typeof(CameraData), typeof(bool) });
        (MethodInfo Method, string Prefix)[] methods =
        {
            (camera, nameof(BeginCamera)),
            (AccessTools.Method(typeof(Render2DLightingPass), "Execute"), nameof(BeginLighting)),
            (AccessTools.Method(typeof(PostProcessPass), "Execute"), nameof(BeginPostprocess)),
            (AccessTools.Method(typeof(FinalBlitPass), "Execute"), nameof(BeginBlit)),
            (AccessTools.Method(typeof(UniversalRenderPipeline), "UpdateVolumeFramework"), nameof(BeginVolumes))
        };
        foreach (var entry in methods)
        {
            if (entry.Method == null || entry.Method.GetMethodBody() == null)
                throw new InvalidOperationException($"Missing managed render timing target for {entry.Prefix}.");
            harmony.Patch(entry.Method,
                prefix: new HarmonyMethod(typeof(FrameBudgetProbe), entry.Prefix),
                finalizer: new HarmonyMethod(typeof(FrameBudgetProbe), nameof(EndManagedRender)),
                transpiler: entry.Method == camera ? new HarmonyMethod(typeof(FrameBudgetProbe), nameof(MeasureCameraCalls)) { priority = Priority.Last } : null);
        }
    }

    private void UninstallRenderHooks()
    {
        if (!renderHooks)
            return;
        renderCapture = null;
        try
        {
            SawdiumHarmony.Unpatch(typeof(FrameBudgetProbe));
        }
        finally
        {
            renderHooks = false;
        }
    }

    private static void BeginCamera(out int __state)
    {
        BeginManagedRender(15, out __state);
        if (__state != 0 && renderCapture?.depths[15] == 1)
            renderCapture.Enter(24);
    }
    private static void BeginLighting(out int __state) => BeginManagedRender(20, out __state);
    private static void BeginPostprocess(out int __state) => BeginManagedRender(21, out __state);
    private static void BeginBlit(out int __state) => BeginManagedRender(22, out __state);
    private static void BeginVolumes(out int __state) => BeginManagedRender(23, out __state);

    private static void BeginManagedRender(int stage, out int __state)
    {
        __state = 0;
        FrameBudgetProbe? capture = renderCapture;
        if (capture == null || !capture.active || !capture.open)
            return;
        __state = stage + 1;
        capture.Enter(stage);
    }

    private static void EndManagedRender(int __state)
    {
        if (__state > 0)
        {
            FrameBudgetProbe? capture = renderCapture;
            if (__state == 16 && capture?.depths[15] == 1)
                for (int stage = 24; stage <= 28; stage++)
                    capture.Leave(stage);
            capture?.Leave(__state - 1);
        }
    }

    private static IEnumerable<CodeInstruction> MeasureCameraCalls(IEnumerable<CodeInstruction> instructions)
    {
        int[] counts = new int[RenderCalls.Length];
        int commandCount = 0;
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(ExecuteCommand))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(FrameBudgetProbe), nameof(MeasuredCommandBuffer));
                commandCount++;
            }
            for (int index = 0; index < RenderCalls.Length; index++)
            {
                if (RenderCalls[index] == null || !instruction.Calls(RenderCalls[index]))
                    continue;
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(FrameBudgetProbe), WrapperNames[index]);
                counts[index]++;
                break;
            }
            yield return instruction;
        }
        if (counts.Any(count => count != 1) || commandCount != 2)
            throw new InvalidOperationException($"RenderSingleCamera expected one Cull/Setup/Execute/Submit and two command buffers; found {string.Join("/", counts)}, buffers={commandCount}.");
    }

    private static FrameBudgetProbe? CameraCapture => renderCapture?.depths[15] == 1 ? renderCapture : null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CullingResults MeasuredCull(ref ScriptableRenderContext context, ref ScriptableCullingParameters parameters)
    {
        FrameBudgetProbe? capture = CameraCapture;
        capture?.Leave(24);
        capture?.Enter(16);
        try { return context.Cull(ref parameters); }
        finally { capture?.Leave(16); capture?.Enter(25); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MeasuredSetup(ScriptableRenderer renderer, ScriptableRenderContext context, ref RenderingData data)
    {
        FrameBudgetProbe? capture = CameraCapture;
        capture?.Leave(25);
        capture?.Enter(17);
        try { renderer.Setup(context, ref data); }
        finally { capture?.Leave(17); capture?.Enter(26); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MeasuredExecute(ScriptableRenderer renderer, ScriptableRenderContext context, ref RenderingData data)
    {
        FrameBudgetProbe? capture = CameraCapture;
        capture?.Leave(26);
        capture?.Enter(18);
        try { renderer.Execute(context, ref data); }
        finally { capture?.Leave(18); capture?.Enter(27); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MeasuredSubmit(ref ScriptableRenderContext context)
    {
        FrameBudgetProbe? capture = CameraCapture;
        capture?.Leave(27);
        capture?.Enter(19);
        try { context.Submit(); }
        finally { capture?.Leave(19); capture?.Enter(28); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MeasuredCommandBuffer(ref ScriptableRenderContext context, CommandBuffer commandBuffer)
    {
        FrameBudgetProbe? capture = CameraCapture;
        int stage = capture?.depths[24] > 0 ? 29 : 30;
        capture?.Enter(stage);
        try { context.ExecuteCommandBuffer(commandBuffer); }
        finally { capture?.Leave(stage); }
    }
}
