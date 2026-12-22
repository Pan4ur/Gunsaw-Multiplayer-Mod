using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.U2D;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch(typeof(SpriteShapeController), "ValidateSpline")]
internal static class SplineValidationPatch
{
    public static void Install(ManualLogSource log)
    {
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(SplineValidationPatch));
        }
        catch (Exception error)
        {
            log.LogWarning($"[SpriteShape] using original spline validation: {error.Message}");
        }
    }

    [HarmonyPrefix]
    private static bool Validate(SpriteShapeController __instance, ref bool __result)
    {
        var spline = __instance.spline;
        int count = spline.GetPointCount();
        if (count < 2) return true;
        var previous = spline.GetPosition(0);
        for (int i = 1; i < count; i++)
        {
            var current = spline.GetPosition(i);
            float x = previous.x - current.x;
            float y = previous.y - current.y;
            float z = previous.z - current.z;
            if (x * x + y * y + z * z < .001f) return true;
            previous = current;
        }
        __result = true;
        return false;
    }
}
