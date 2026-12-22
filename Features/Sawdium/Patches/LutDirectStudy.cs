using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;

namespace GunsawMultiplayer.Sawdium;

internal static class LutDirectStudy
{
    private static bool installed, enabled, valid;
    private static RenderTexture? cached;
    private static readonly Vector4[] last = new Vector4[16];
    private static readonly Vector4[] current = new Vector4[16];
    private static readonly Texture2D[] curves = new Texture2D[8];
    private static readonly uint[] updates = new uint[8];
    private static ColorGradingLutPass? owner;
    private static ColorGradingLutPass? skipped;
    private static Camera? camera;
    private static int lutId;
    private static bool Finish(ColorGradingLutPass __instance)
    {
        if (!ReferenceEquals(skipped,__instance)) return true;
        skipped=null;
        return false;
    }
    private static void Bind(PostProcessPass __instance, ref RenderingData renderingData, out RenderTargetHandle __state)
    {
        __state = __instance.m_InternalLut;
        if (skipped != null && ReferenceEquals(camera,renderingData.cameraData.camera) && __state.id == lutId)
            __instance.m_InternalLut = new RenderTargetHandle(new RenderTargetIdentifier(cached));
    }
    private static void Restore(PostProcessPass __instance, RenderTargetHandle __state) => __instance.m_InternalLut = __state;
    public static void Install(ManualLogSource log)
    {
        if (!installed)
        {
            var harmony = SawdiumHarmony.Instance;
            try
            {
                harmony.Patch(AccessTools.Method(typeof(ColorGradingLutPass), "Execute"),
                    prefix: new HarmonyMethod(typeof(LutDirectStudy), nameof(Before)),
                    postfix: new HarmonyMethod(typeof(LutDirectStudy), nameof(After)));
                harmony.Patch(AccessTools.Method(typeof(ColorGradingLutPass), "OnFinishCameraStackRendering"),
                    prefix: new HarmonyMethod(typeof(LutDirectStudy), nameof(Finish)));
                harmony.Patch(AccessTools.Method(typeof(PostProcessPass), "Execute"),
                    prefix: new HarmonyMethod(typeof(LutDirectStudy), nameof(Bind)),
                    finalizer: new HarmonyMethod(typeof(LutDirectStudy), nameof(Restore)));
                installed = true;
            }
            catch
            {
                SawdiumHarmony.Unpatch(typeof(LutDirectStudy));
                throw;
            }
        }
        enabled = true;
    }
    public static void Uninstall()
    {
        enabled = false;
        valid = false;
    }
    public static void RemovePatches()
    {
        Uninstall();
        SawdiumHarmony.Unpatch(typeof(LutDirectStudy));
        if (cached) UnityEngine.Object.Destroy(cached);
        cached = null;
        owner = skipped = null;
        camera = null;
        installed = false;
    }

    private static bool Curve(int index, TextureCurve curve)
    {
        var texture = curve.GetTexture();
        uint version = texture.updateCount;
        bool same = ReferenceEquals(texture,curves[index]) && updates[index] == version;
        curves[index] = texture;
        updates[index] = version;
        return same;
    }
    private static bool Before(ColorGradingLutPass __instance, ScriptableRenderContext context, ref RenderingData renderingData, out bool __state)
    {
        __state = false;
        skipped = null;
        if (!enabled || renderingData.cameraData.xr.enabled || (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) == 0) return true;
        var stack = VolumeManager.instance.stack;
        var color = stack.GetComponent<ColorAdjustments>();
        var mix = stack.GetComponent<ChannelMixer>();
        var white = stack.GetComponent<WhiteBalance>();
        var smh = stack.GetComponent<ShadowsMidtonesHighlights>();
        var lgg = stack.GetComponent<LiftGammaGain>();
        var split = stack.GetComponent<SplitToning>();
        var c = stack.GetComponent<ColorCurves>();
        var data = renderingData.postProcessingData;
        bool hdr = data.gradingMode == ColorGradingMode.HighDynamicRange;
        var format = hdr ? __instance.m_HdrLutFormat : __instance.m_LdrLutFormat;
        int size = data.lutSize;
        current[0] = new Vector4(color.hueShift.value / 360f, color.saturation.value / 100f + 1f, color.contrast.value / 100f + 1f, hdr ? (int)stack.GetComponent<Tonemapping>().mode.value : -1);
        current[1] = color.colorFilter.value;
        current[2] = new Vector4(mix.redOutRedIn.value,mix.redOutGreenIn.value,mix.redOutBlueIn.value,white.temperature.value);
        current[3] = new Vector4(mix.greenOutRedIn.value,mix.greenOutGreenIn.value,mix.greenOutBlueIn.value,white.tint.value);
        current[4] = new Vector4(mix.blueOutRedIn.value,mix.blueOutGreenIn.value,mix.blueOutBlueIn.value,split.balance.value);
        current[5] = smh.shadows.value;
        current[6] = smh.midtones.value;
        current[7] = smh.highlights.value;
        current[8] = new Vector4(smh.shadowsStart.value,smh.shadowsEnd.value,smh.highlightsStart.value,smh.highlightsEnd.value);
        current[9] = lgg.lift.value;
        current[10] = lgg.gamma.value;
        current[11] = lgg.gain.value;
        current[12] = split.shadows.value;
        current[13] = split.highlights.value;
        current[14] = new Vector4(size,(int)format,(int)QualitySettings.activeColorSpace,hdr?1:0);
        bool same = valid && ReferenceEquals(owner,__instance);
        for (int i = 0; i < 15; i++) { same &= last[i].Equals(current[i]); last[i] = current[i]; }
        same &= Curve(0,c.master.value);
        same &= Curve(1,c.red.value);
        same &= Curve(2,c.green.value);
        same &= Curve(3,c.blue.value);
        same &= Curve(4,c.hueVsHue.value);
        same &= Curve(5,c.hueVsSat.value);
        same &= Curve(6,c.lumVsSat.value);
        same &= Curve(7,c.satVsSat.value);
        owner = __instance;
        var desc = new RenderTextureDescriptor(size*size,size,format,0);
        if (!cached || cached!.graphicsFormat != format || cached.height != size)
        {
            if (cached) UnityEngine.Object.Destroy(cached);
            cached = new RenderTexture(desc) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            same = false;
        }
        if (!cached.IsCreated()) { same = false; if (!cached.Create()) { valid=false; return true; } }
        if (!same) { valid=false; __state=true; return true; }
        skipped = __instance;
        camera = renderingData.cameraData.camera;
        lutId = __instance.m_InternalLut.id;
        return false;
    }
    private static void After(ColorGradingLutPass __instance, ScriptableRenderContext context, bool __state)
    {
        if (!__state) return;
        var cmd = CommandBufferPool.Get();
        cmd.CopyTexture(__instance.m_InternalLut.Identifier(),cached);
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
        valid=true;
    }
}

