using BepInEx.Logging;
using HarmonyLib;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch(typeof(Graphic), nameof(Graphic.OnRectTransformDimensionsChange))]
internal static class UiDimensionsPatch
{

    private static readonly Dictionary<Graphic, Rect> LocalRects = new(GraphicReferenceComparer.Instance);

    public static bool Install(ManualLogSource logger)
    {
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(UiDimensionsPatch));
            SawdiumHarmony.Instance.Patch(AccessTools.Method(typeof(PlayerScript), nameof(PlayerScript.BodyWeaponChanged)),
                postfix: new HarmonyMethod(typeof(UiDimensionsPatch), nameof(RefreshWeaponMenu)));

            logger.LogInfo("[UI dimensions] guards unchanged local geometry while parent transforms move.");
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning($"[UI dimensions] optimization unavailable; Unity implementation retained: {exception}");
            Uninstall();
            return false;
        }
    }

    public static void ClearCache() => LocalRects.Clear();

    public static void Uninstall()
    {
        try
        {
            SawdiumHarmony.Unpatch(typeof(UiDimensionsPatch));
        }
        catch
        {
        }

        LocalRects.Clear();
    }

    [HarmonyPrefix]
    private static bool DimensionsChangedPrefix(Graphic __instance)
    {
        Rect current = __instance.GetComponentInParent<Mask>() != null
            ? __instance.GetPixelAdjustedRect()
            : __instance.rectTransform.rect;
        if (LocalRects.TryGetValue(__instance, out Rect previous) &&
            previous.x == current.x &&
            previous.y == current.y &&
            previous.width == current.width &&
            previous.height == current.height)
        {
            return false;
        }

        LocalRects[__instance] = current;
        return true;
    }

    private static void RefreshWeaponMenu(PlayerScript __instance)
    {
        if (__instance.curWeaponMenu == null) return;
        foreach (var graphic in __instance.curWeaponMenu.GetComponentsInChildren<Graphic>(true))
            graphic.SetVerticesDirty();
    }

    private sealed class GraphicReferenceComparer : IEqualityComparer<Graphic>
    {
        public static readonly GraphicReferenceComparer Instance = new();

        public bool Equals(Graphic left, Graphic right) => ReferenceEquals(left, right);

        public int GetHashCode(Graphic graphic) => RuntimeHelpers.GetHashCode(graphic);
    }
}