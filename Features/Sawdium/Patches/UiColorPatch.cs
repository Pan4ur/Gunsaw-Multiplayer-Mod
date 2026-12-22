using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch]
internal static class UiColorPatch
{
    private static Image? pulse;
    private static Color tint;

    public static bool Install(ManualLogSource logger)
    {
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(UiColorPatch));
            logger.LogInfo("[UI color] skips mesh invalidation when the resulting vertex Color32 is unchanged.");
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning($"[UI color] optimization unavailable; Unity implementation retained: {exception}");
            Uninstall();
            return false;
        }
    }

    public static void Uninstall()
    {
        ResetTint();
        try
        {
            SawdiumHarmony.Unpatch(typeof(UiColorPatch));
        }
        catch
        {
        }
    }

    [HarmonyPatch(typeof(Graphic), nameof(Graphic.color), MethodType.Setter)]
    [HarmonyPrefix]
    private static bool GraphicColorPrefix(Graphic __instance, Color value)
    {
        Color current = __instance.m_Color;
        if (ReferenceEquals(__instance, pulse))
        {
            var renderer = __instance.canvasRenderer;
            if (value.r == 1f && value.g == 1f && value.b == 1f && value.a < 1f &&
                renderer.GetColor().Equals(tint))
            {
                __instance.m_Color = value;
                Color next = (Color32)value;
                if (!next.Equals(tint)) renderer.SetColor(tint = next);
                return false;
            }
            ResetTint();
        }
        if (current == value) return true;
        if (value.r == 1f && value.g == 1f && value.b == 1f && value.a < 1f &&
            __instance is Image image && TryTint(image, value)) return false;
        if (!SameVertexColor(current, value)) return true;

        __instance.m_Color = value;
        return false;
    }

    private static bool TryTint(Image image, Color value)
    {
        var player = PlayerScript.player;
        if (!player || player.ammoAmountImages == null || Array.IndexOf(player.ammoAmountImages, image) < 0 ||
            image.GetType() != typeof(Image) || image.type != Image.Type.Simple || image.m_VertsDirty ||
            !image.isActiveAndEnabled || image.material != Graphic.defaultGraphicMaterial ||
            !image.canvasRenderer.GetColor().Equals(Color.white) || image.GetComponentInParent<Mask>() ||
            image.GetComponents<IMeshModifier>().Length != 0) return false;
        ResetTint();
        if (!image.m_Color.Equals(Color.white))
        {
            image.m_Color = Color.white;
            image.UpdateGeometry();
        }
        pulse = image;
        image.RegisterDirtyVerticesCallback(ResetTint);
        image.RegisterDirtyMaterialCallback(ResetTint);
        image.m_Color = value;
        image.canvasRenderer.SetColor(tint = (Color32)value);
        return true;
    }

    public static void ResetTint()
    {
        var image = pulse;
        pulse = null;
        if (image == null) return;
        image.UnregisterDirtyVerticesCallback(ResetTint);
        image.UnregisterDirtyMaterialCallback(ResetTint);
        if (image.canvasRenderer.GetColor().Equals(tint))
            image.canvasRenderer.SetColor(Color.white);
        if (!image.m_VertsDirty) image.SetVerticesDirty();
    }

    [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.color), MethodType.Setter)]
    [HarmonyPrefix]
    private static bool TmpColorPrefix(TMP_Text __instance, Color value)
    {
        Color current = __instance.m_fontColor;
        if (current == value || !SameVertexColor(current, value))
            return true;

        __instance.m_fontColor = value;
        return false;
    }

    private static bool SameVertexColor(Color left, Color right)
    {
        Color32 a = left;
        Color32 b = right;
        return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
    }
}
