using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine.Rendering;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch]
internal static class Light2DCullingPatch
{
    private static readonly Comparison<Light2D> LightOrderComparison = CompareLightOrder;
    private static readonly Plane[] CullingPlanes = new Plane[16];
    private static ManualLogSource? log;
    private static Light2D[] cachedLights = Array.Empty<Light2D>();
    private static int[] cachedLightLayers = Array.Empty<int>();
    private static bool lightCacheDirty = true;
    private static bool fallbackLogged;

    public static bool Install(ManualLogSource logger)
    {
        log = logger;
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(Light2DCullingPatch));
            lightCacheDirty = true;
            fallbackLogged = false;
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning($"[Light2D culling] unavailable; Unity implementation retained: {exception}");
            Uninstall();
            return false;
        }
    }

    public static void Uninstall()
    {
        try
        {
            SawdiumHarmony.Unpatch(typeof(Light2DCullingPatch));
        }
        catch
        {
        }

        cachedLights = Array.Empty<Light2D>();
        cachedLightLayers = Array.Empty<int>();
        lightCacheDirty = true;
        fallbackLogged = false;
    }

    [HarmonyPatch(typeof(Light2DCullResult), nameof(Light2DCullResult.SetupCulling))]
    [HarmonyPrefix]
    private static bool SetupCullingPrefix(Light2DCullResult __instance, ref ScriptableCullingParameters cullingParameters, Camera camera)
    {
        try
        {
            List<Light2D> visibleLights = __instance.m_VisibleLights;
            List<Light2D> lights = Light2DManager.lights;
            EnsureLightLayerCache(lights);
            int planeCount = cullingParameters.cullingPlaneCount;
            if (planeCount > CullingPlanes.Length)
                return true;

            for (int i = 0; i < planeCount; i++)
                CullingPlanes[i] = cullingParameters.GetCullingPlane(i);

            visibleLights.Clear();
            int cullingMask = camera.cullingMask;
            for (int i = 0; i < lights.Count; i++)
            {
                Light2D light = lights[i];
                if (light == null || (cullingMask & (1 << cachedLightLayers[i])) == 0)
                    continue;

                if (light.lightType == Light2D.LightType.Global)
                {
                    visibleLights.Add(light);
                    continue;
                }

                BoundingSphere bounds = light.boundingSphere;
                Vector3 position = bounds.position;
                bool outside = false;
                for (int j = 0; j < planeCount; j++)
                {
                    Plane plane = CullingPlanes[j];
                    if (Vector3.Dot(position, plane.normal) + plane.distance < -bounds.radius)
                    {
                        outside = true;
                        break;
                    }
                }

                if (!outside)
                    visibleLights.Add(light);
            }

            if (visibleLights.Count > 1)
                visibleLights.Sort(LightOrderComparison);
            return false;
        }
        catch (Exception exception)
        {
            if (!fallbackLogged)
            {
                fallbackLogged = true;
                log?.LogWarning($"[Light2D culling] runtime fallback to Unity implementation: {exception}");
            }
            return true;
        }
    }

    private static int CompareLightOrder(Light2D left, Light2D right) => left.lightOrder - right.lightOrder;

    [HarmonyPatch(typeof(Light2DManager), nameof(Light2DManager.RegisterLight))]
    [HarmonyPostfix]
    private static void LightRegistered() => lightCacheDirty = true;

    [HarmonyPatch(typeof(Light2DManager), nameof(Light2DManager.DeregisterLight))]
    [HarmonyPostfix]
    private static void LightDeregistered(Light2D __0)
    {
        lightCacheDirty = true;
        Light2DUpdatePatch.Forget(__0);
    }

    private static void EnsureLightLayerCache(List<Light2D> lights)
    {
        if (!lightCacheDirty)
            return;

        cachedLights = lights.ToArray();
        cachedLightLayers = new int[cachedLights.Length];
        for (int i = 0; i < cachedLights.Length; i++)
        {
            Light2D light = cachedLights[i];
            cachedLightLayers[i] = light == null ? 0 : light.gameObject.layer;
        }
        lightCacheDirty = false;
    }
}
