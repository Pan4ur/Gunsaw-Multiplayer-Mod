using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering.Universal;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch(typeof(Render2DLightingPass), "CopyCameraSortingLayerRenderTexture")]
internal static class SortingLayerCopyPatch
{
    public static bool Install(ManualLogSource log)
    {
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(SortingLayerCopyPatch));
            log.LogInfo("[2D sorting layer] Scene-color copy returns its command buffer to the pool.");
            return true;
        }
        catch (Exception exception)
        {
            Uninstall();
            log.LogWarning($"[2D sorting layer] Command-buffer pooling unavailable: {exception.Message}");
            return false;
        }
    }

    public static void Uninstall() => SawdiumHarmony.Unpatch(typeof(SortingLayerCopyPatch));

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReturnBuffer(IEnumerable<CodeInstruction> instructions, System.Reflection.MethodBase __originalMethod)
    {
        var get = AccessTools.Method(typeof(CommandBufferPool), nameof(CommandBufferPool.Get), Type.EmptyTypes);
        var release = AccessTools.Method(typeof(CommandBufferPool), nameof(CommandBufferPool.Release), new[] { typeof(CommandBuffer) });
        var execute = AccessTools.Method(typeof(ScriptableRenderContext), nameof(ScriptableRenderContext.ExecuteCommandBuffer), new[] { typeof(CommandBuffer) });
        var code = instructions.ToList();
        var body = __originalMethod.GetMethodBody();
        if (body == null || body.LocalVariables.Count == 0 ||
            body.LocalVariables[0].LocalType != typeof(CommandBuffer) ||
            body.ExceptionHandlingClauses.Count != 0 ||
            code.Count < 5 || !code[0].Calls(get) || code[1].opcode != OpCodes.Stloc_0 ||
            code[code.Count - 3].opcode != OpCodes.Ldloc_0 ||
            !code[code.Count - 2].Calls(execute) || code[code.Count - 1].opcode != OpCodes.Ret ||
            code.Count(instruction => instruction.opcode == OpCodes.Ret) != 1 ||
            code.Any(instruction => instruction.Calls(release)))
            throw new InvalidOperationException("Unexpected scene-color copy method body.");

        var site = code[code.Count - 2];
        site.opcode = OpCodes.Call;
        site.operand = AccessTools.Method(typeof(SortingLayerCopyPatch), nameof(ExecuteAndRelease));
        return code;
    }

    private static void ExecuteAndRelease(ref ScriptableRenderContext context, CommandBuffer buffer)
    {
        try
        {
            context.ExecuteCommandBuffer(buffer);
        }
        finally
        {
            CommandBufferPool.Release(buffer);
        }
    }
}
