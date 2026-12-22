using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine.Rendering.Universal;

namespace GunsawMultiplayer.Sawdium;

internal sealed class PointLightRendering : IDisposable
{
    private const string StockPointLight = "Hidden/Light2D-Point";
    private const string AdditivePointLight = "USE_ADDITIVE_BLENDING";
    private readonly Shader earlyOut;
    private readonly Shader planar;
    private readonly Dictionary<(Material, Shader), Material> variants = new();

    public PointLightRendering(AssetBundle bundle)
    {
        earlyOut = bundle.LoadAsset<Shader>("Assets/Sprite-Lit-NoMask.shader");
        planar = bundle.LoadAsset<Shader>("Assets/Sprite-Lit-AlphaNormals.shader");
        if (!earlyOut || earlyOut.name != "Sawdium/PointLight" || !earlyOut.isSupported ||
            !planar || planar.name != "Sawdium/PointLightPlanar" || !planar.isSupported)
            throw new InvalidOperationException("The point light shader bundle is unsupported.");
    }

    public static bool IsAxisAligned(CameraData camera)
    {
        var view = camera.GetViewMatrix();
        return camera.camera.orthographic && view.m02 == 0f && view.m12 == 0f && Mathf.Abs(view.m22) == 1f;
    }

    public bool Select(Light2D light, ref Material material, bool usePlanar)
    {
        if (!material || material.shader.name != StockPointLight ||
            !material.IsKeywordEnabled(AdditivePointLight) || light.lightCookieSprite != null ||
            (light.shadowsEnabled && light.shadowIntensity > 0f) || light.normalMapQuality != Light2D.NormalMapQuality.Accurate ||
            !(light.normalMapDistance > 0f) || !(light.pointLightOuterRadius > light.pointLightInnerRadius))
            return false;

        var shader = usePlanar ? planar : earlyOut;
        var key = (material, shader);
        if (!variants.TryGetValue(key, out var candidate))
        {
            var keywords = material.shaderKeywords;
            candidate = new Material(material) { shader = shader, hideFlags = HideFlags.HideAndDontSave };
            candidate.CopyPropertiesFromMaterial(material);
            candidate.shaderKeywords = keywords;
            variants.Add(key, candidate);
        }
        material = candidate;
        return true;
    }

    public void Dispose()
    {
        foreach (var material in variants.Values) UnityEngine.Object.Destroy(material);
        variants.Clear();
    }
}
