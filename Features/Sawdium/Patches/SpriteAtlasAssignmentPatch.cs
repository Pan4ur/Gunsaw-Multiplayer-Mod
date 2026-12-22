using BepInEx.Logging;
using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.UI;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch]
internal static class SpriteAtlasAssignmentPatch
{
    private static readonly Dictionary<MethodInfo, MethodInfo> Setters = new()
    {
        [AccessTools.PropertySetter(typeof(SpriteRenderer), nameof(SpriteRenderer.sprite))] = Method(nameof(SetSprite)),
        [AccessTools.PropertySetter(typeof(Image), nameof(Image.sprite))] = Method(nameof(SetImageSprite))
    };

    private static MethodInfo Method(string name) => AccessTools.Method(typeof(SpriteAtlasAssignmentPatch), name);

    public static void Install(ManualLogSource logger)
    {
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(SpriteAtlasAssignmentPatch));
        }
        catch (Exception exception)
        {
            logger.LogWarning($"[Sprite atlas] could not patch scripted sprite assignments: {exception}");
            Uninstall();
        }
    }

    public static void Uninstall() => SawdiumHarmony.Unpatch(typeof(SpriteAtlasAssignmentPatch));

    private static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
    {
        AccessTools.Method(typeof(BarrelDamageShow), nameof(BarrelDamageShow.LateUpdate)),
        AccessTools.Method(typeof(FacialExpression), nameof(FacialExpression.Update)),
        AccessTools.Method(typeof(PlayerScript), nameof(PlayerScript.Update)),
        AccessTools.Method(typeof(BodyWepPickup), nameof(BodyWepPickup.Update)),
        AccessTools.Method(typeof(WeaponBackShow), nameof(WeaponBackShow.WepChanged))
    };

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> RewriteSpriteAssignments(IEnumerable<CodeInstruction> instructions)
    {
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.operand is MethodInfo setter && instruction.Calls(setter) &&
                Setters.TryGetValue(setter, out var replacement))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            yield return instruction;
        }
    }

    private static void SetSprite(SpriteRenderer renderer, Sprite? sprite)
    {
        Sprite? mapped = DynamicAtlasSystem.MapSprite(renderer, sprite);
        if (renderer.sprite != mapped)
            renderer.sprite = mapped;
    }

    private static void SetImageSprite(Image image, Sprite? sprite)
    {
        Sprite? mapped = DynamicAtlasSystem.MapSprite(image, sprite);
        if (image.sprite != mapped)
            image.sprite = mapped;
    }
}
