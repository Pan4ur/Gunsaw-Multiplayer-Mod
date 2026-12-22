using System.Reflection.Emit;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace GunsawMultiplayer.Sawdium;

internal static class BackgroundClip
{
    public static int Left, Width, Height, Layer, TileLayer;
    public static bool FullSizeNormals;

    public static IEnumerable<CodeInstruction> Wrap(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var draw = AccessTools.Method(typeof(ScriptableRenderContext), nameof(ScriptableRenderContext.DrawRenderers),
            new[] { typeof(CullingResults), typeof(DrawingSettings).MakeByRefType(), typeof(FilteringSettings).MakeByRefType() });
        bool normals = __originalMethod.Name == "RenderNormals";
        var replacement = AccessTools.Method(typeof(BackgroundClip), normals ? nameof(DrawNormals) : nameof(Draw));
        int sites = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(draw))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
                sites++;
            }
            yield return instruction;
        }
        if (sites != (normals ? 1 : 3)) throw new InvalidOperationException("Unexpected Renderer2D draw sequence.");
    }

    private static void DrawNormals(ref ScriptableRenderContext context, CullingResults cull, ref DrawingSettings draw, ref FilteringSettings filter)
    {
        if (filter.sortingLayerRange.upperBound < TileLayer || (!FullSizeNormals && Left > 0 && Width > 0))
            context.DrawRenderers(cull, ref draw, ref filter);
        else
            Draw(ref context, cull, ref draw, ref filter);
    }

    private static void Draw(ref ScriptableRenderContext context, CullingResults cull, ref DrawingSettings draw, ref FilteringSettings filter)
    {
        var range = filter.sortingLayerRange;
        if (Width == 0 || range.lowerBound > Layer || range.upperBound < Layer)
        {
            context.DrawRenderers(cull, ref draw, ref filter);
            return;
        }
        var subset = filter;
        if (Width > 0)
        {
            subset.sortingLayerRange = new SortingLayerRange(range.lowerBound, (short)Layer);
            DrawClipped(ref context, cull, ref draw, ref subset);
        }
        if (range.upperBound <= Layer) return;
        subset.sortingLayerRange = new SortingLayerRange((short)(Layer + 1), range.upperBound);
        context.DrawRenderers(cull, ref draw, ref subset);
    }

    private static void DrawClipped(ref ScriptableRenderContext context, CullingResults cull, ref DrawingSettings draw, ref FilteringSettings subset)
    {
        var cmd = CommandBufferPool.Get();
        try
        {
            cmd.EnableScissorRect(new Rect(Left, 0, Width, Height));
            context.ExecuteCommandBuffer(cmd);
            context.DrawRenderers(cull, ref draw, ref subset);
        }
        finally
        {
            cmd.Clear();
            cmd.DisableScissorRect();
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }
    }
}
