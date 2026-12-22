using BepInEx.Logging;
using HarmonyLib;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch]
internal static class Light2DUpdatePatch
{

    private static readonly Dictionary<Light2D, Transform> Transforms = new(LightReferenceComparer.Instance);

    public static bool Install(ManualLogSource logger)
    {
        try
        {
            var target = TargetMethod();
            SawdiumHarmony.Instance.PatchAll(typeof(Light2DUpdatePatch));
            logger.LogInfo(target.Name == "SawdiumLateUpdate"
                ? "[Light2D update] shared managed loop active; per-light Unity LateUpdate dispatch removed."
                : "[Light2D update] ordinary Unity callbacks active; shared-loop preloader is not installed.");
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning($"[Light2D update] unavailable; Unity implementation retained: {exception}");
            Uninstall();
            return false;
        }
    }

    public static void ClearCache() => Transforms.Clear();

    internal static void Forget(Light2D light) => Transforms.Remove(light);

    public static void Uninstall()
    {
        try
        {
            SawdiumHarmony.Unpatch(typeof(Light2DUpdatePatch));
        }
        catch
        {
        }

        ClearCache();
    }

    private static MethodBase TargetMethod() => AccessTools.Method(typeof(Light2D), "SawdiumLateUpdate") ??
        AccessTools.Method(typeof(Light2D), nameof(Light2D.LateUpdate));

    [HarmonyPrefix]
    private static bool LateUpdatePrefix(Light2D __instance)
    {
        Light2D.LightType lightType = __instance.lightType;
        if (lightType == Light2D.LightType.Global)
            return false;

        if (lightType != Light2D.LightType.Point || __instance.m_PreviousLightType != Light2D.LightType.Point)
            __instance.UpdateMesh(true);

        if (!Transforms.TryGetValue(__instance, out var transform))
        {
            transform = __instance.transform;
            Transforms.Add(__instance, transform);
        }

        if (lightType == Light2D.LightType.Point)
        {
            __instance.boundingSphere = new BoundingSphere(transform.position, __instance.pointLightOuterRadius);
            return false;
        }

        var max = __instance.m_LocalBounds.max;
        var min = __instance.m_LocalBounds.min;
        Vector3 offset = __instance.m_ShapeLightFalloffOffset;
        if (offset.x != 0 || offset.y != 0)
        {
            max = Vector3.Max(max, max + offset);
            min = Vector3.Min(min, min + offset);
        }
        var a = transform.TransformPoint(max);
        var b = transform.TransformPoint(min);
        var center = (a + b) * .5f;
        __instance.boundingSphere = new BoundingSphere(center, (a - center).magnitude);
        return false;
    }

    private sealed class LightReferenceComparer : IEqualityComparer<Light2D>
    {
        public static readonly LightReferenceComparer Instance = new();

        public bool Equals(Light2D? left, Light2D? right) => ReferenceEquals(left, right);

        public int GetHashCode(Light2D light) => RuntimeHelpers.GetHashCode(light);
    }
}
