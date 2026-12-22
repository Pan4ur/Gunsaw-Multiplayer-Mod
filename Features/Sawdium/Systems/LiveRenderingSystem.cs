using BepInEx.Logging;
using HarmonyLib;
using System.Collections;
using Stopwatch = System.Diagnostics.Stopwatch;
using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GunsawMultiplayer.Sawdium;

internal sealed class LiveRenderingSystem : IDisposable
{
    internal const string StockCloud = "Shader Graphs/CloudShader";
    internal const string OptimizedCloud = "Sawdium/CloudCache";
    private const string ResourcePrefix = "Sawdium.Rendering.";
    private readonly ManualLogSource log;
    private readonly Dictionary<Renderer, (Material Original, Material Optimized)> clouds = new();
    private readonly List<MovingTileMesh> tiles = new();
    private readonly List<(MeshRenderer Target, SpriteRenderer Source)> transparentTiles = new();
    private readonly HashSet<MeshRenderer> culled = new();
    private readonly Plane[] cameraPlanes = new Plane[6];
    private readonly Plane[] localPlanes = new Plane[6];
    private static LiveRenderingSystem? active;
    private CloudOcclusion? occlusion;
    private AssetBundle? cloudsBundle, pointsBundle;
    private PointLightRendering? lights;
    private Texture2D? latticeA, latticeB, winners;
    private Task<(byte[] A, byte[] B, byte[] Winners)>? cloudCache;
    private bool keepSelection, planarCamera;
    private bool incompatibleCloud;

    public LiveRenderingSystem(ManualLogSource log) => this.log = log;

    public void ReleaseFallback()
    {
        if (active != this || !incompatibleCloud) return;
        ResetScene();
        log.LogInfo("[Sawdium render] Restored stock rendering after negligible presentation waits with stock clouds.");
    }

    public IEnumerator Enable(Scene scene, ParallaxMeshSystem parallax)
    {
        if (!Camera.main || !GameManager.main || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 ||
            !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat) || FindCloudRenderers(scene).Length == 0)
            yield break;

        if (!PreparePointLights())
            yield break;
        yield return parallax.CollectRenderTiles(tiles, transparentTiles);

        try
        {
            active = this;
            var harmony = SawdiumHarmony.Instance;
            var type = typeof(LiveRenderingSystem);
            harmony.Patch(AccessTools.Method(typeof(Renderer2D), "Setup"),
                postfix: new HarmonyMethod(type, nameof(AfterRendererSetup)));
            var lighting = AccessTools.TypeByName("UnityEngine.Experimental.Rendering.Universal.RendererLighting");
            harmony.Patch(AccessTools.Method(lighting, "DrawPointLight"),
                prefix: new HarmonyMethod(type, nameof(SelectPointLight)));
            LutDirectStudy.Install(log);
            RenderPipelineManager.beginFrameRendering += BeginFrame;
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
            log.LogInfo($"[Sawdium render] Enabled in {scene.name}; tiles={tiles.Count}; point lights={lights != null}; threading={SystemInfo.renderingThreadingMode}.");
        }
        catch (Exception error)
        {
            ResetScene();
            log.LogWarning($"[Sawdium render] Startup failed: {error}");
        }
    }

    private static Renderer[] FindCloudRenderers(Scene scene) => Resources.FindObjectsOfTypeAll<Renderer>().Where(renderer =>
        renderer.gameObject.scene == scene && renderer.gameObject.activeInHierarchy && renderer.enabled &&
        renderer.sharedMaterial && renderer.sharedMaterial.shader && renderer.sharedMaterial.shader.name == StockCloud).ToArray();

    public IEnumerator EnableSky(Scene scene)
    {
        if (active != this) yield break;
        var cloudRenderers = FindCloudRenderers(scene);
        if (cloudRenderers.Length == 0) yield break;
        if (!incompatibleCloud && !latticeA)
        {
            int vendor = SystemInfo.graphicsDeviceVendorID, device = SystemInfo.graphicsDeviceID;
            var generation = cloudCache ??= Task.Run(() =>
            {
                var timer = Stopwatch.StartNew();
                var data = CloudCacheData.Build(ReadResource("cloud-cache"), vendor, device);
                log.LogInfo($"[Cloud cache] Generated on the current GPU in {timer.Elapsed.TotalMilliseconds:F1} ms.");
                return data;
            });
            while (!generation.IsCompleted) yield return null;
        }
        if (active != this || !cloudRenderers[0] || !cloudRenderers[0].sharedMaterial) yield break;
        var shader = PrepareCloudShader(cloudRenderers[0].sharedMaterial);

        CloudOcclusion? candidate = null;
        if (shader && cloudRenderers.Length == 1 && cloudRenderers[0] && Camera.main && SystemInfo.supportsAsyncGPUReadback)
            yield return CloudOcclusion.Find(cloudRenderers[0], Array.Empty<Material>(), typeof(Renderer2D), log, result => candidate = result);
        if (active != this) yield break;

        try
        {
            if (shader)
            {
                foreach (var renderer in cloudRenderers)
                {
                    if (!renderer || !renderer.sharedMaterial || renderer.sharedMaterial.shader.name != StockCloud) continue;
                    var original = renderer.sharedMaterial;
                    var optimized = new Material(original);
                    clouds.Add(renderer, (original, optimized));
                    SetCloud(optimized, shader!);
                    renderer.sharedMaterial = optimized;
                    candidate?.Tints.Add(optimized, optimized.GetColor("_Color"));
                }
            }
            if (candidate != null && clouds.Count > 0)
            {
                occlusion = candidate;
                occlusion.Enabled = true;
                occlusion.IncludeTiles(tiles);
                var harmony = SawdiumHarmony.Instance;
                var lighting = AccessTools.TypeByName("UnityEngine.Experimental.Rendering.Universal.RendererLighting");
                harmony.Patch(AccessTools.Method(typeof(Render2DLightingPass), "DrawLayerBatches"),
                    transpiler: new HarmonyMethod(typeof(BackgroundClip), nameof(BackgroundClip.Wrap)));
                harmony.Patch(AccessTools.Method(lighting, "RenderNormals"),
                    transpiler: new HarmonyMethod(typeof(BackgroundClip), nameof(BackgroundClip.Wrap)));
            }
            log.LogInfo($"[Sawdium sky] Enabled in {scene.name}; clouds={clouds.Count}; cloud occlusion={occlusion != null}.");
        }
        catch (Exception error)
        {
            RestoreSky();
            log.LogWarning($"[Sawdium sky] Startup failed: {error}");
        }
    }

    private void SetCloud(Material material, Shader shader)
    {
        material.shader = shader;
        material.SetTexture("_CloudCacheA", latticeA);
        material.SetTexture("_CloudCacheB", latticeB);
        material.SetTexture("_CloudCacheW", winners);
    }

    private bool MatchesCloud(Material stock, Shader shader)
    {
        var candidate = new Material(stock);
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(128, 128, 0, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, true);
        try
        {
            SetCloud(candidate, shader);
            var reference = Render(stock);
            var actual = Render(candidate);
            bool matches = reference.Any(pixel => pixel != reference[0]) && reference.SequenceEqual(actual);
            log.LogInfo($"[Cloud cache] Pixel comparison passed={matches}.");
            return matches;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
            Object.Destroy(candidate);
        }

        uint[] Render(Material material)
        {
            RenderTexture.active = target;
            GL.Clear(false, true, Color.clear);
            Graphics.Blit(Texture2D.whiteTexture, target, material, 0);
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
            return pixels.GetRawTextureData<uint>().ToArray();
        }
    }

    private Shader? PrepareCloudShader(Material stock)
    {
        if (incompatibleCloud) return null;
        try
        {
            cloudsBundle = AssetBundle.LoadFromMemory(ReadResource("cloud-shader"));
            if (!cloudsBundle) throw new InvalidOperationException("The cloud bundle could not load.");
            var cloud = cloudsBundle.LoadAsset<Shader>("Assets/Sprite-Lit-NoMask.shader");
            if (!cloud || !cloud.isSupported || cloud.name != OptimizedCloud)
                throw new InvalidOperationException("The embedded cloud shader is unsupported.");
            if (!latticeA)
            {
                var data = cloudCache!.GetAwaiter().GetResult();
                latticeA = CreateLattice(data.A, CloudCacheData.LatticeWidth, CloudCacheData.LatticeHeight);
                latticeB = CreateLattice(data.B, CloudCacheData.LatticeWidth, CloudCacheData.LatticeHeight);
                winners = CreateLattice(data.Winners, CloudCacheData.WinnersWidth, CloudCacheData.WinnersHeight);
            }
            if (!MatchesCloud(stock, cloud)) throw new InvalidOperationException("The cloud shader differs from stock.");
            return cloud;
        }
        catch (Exception error)
        {
            incompatibleCloud = true;
            RestoreSky();
            DestroyLattices();
            log.LogWarning($"[Cloud cache] Using the stock shader: {error.Message}");
            return null;
        }
        finally { cloudCache = null; }
    }

    private bool PreparePointLights()
    {
        try
        {
            pointsBundle = AssetBundle.LoadFromMemory(ReadResource("point-light-shader"));
            if (!pointsBundle) throw new InvalidOperationException("The point light bundle could not load.");
            lights = new PointLightRendering(pointsBundle);
            return true;
        }
        catch (Exception error)
        {
            ResetScene();
            log.LogWarning($"[Sawdium render] Embedded rendering assets could not initialize: {error.Message}");
            return false;
        }
    }

    private static byte[] ReadResource(string name)
    {
        using var resource = typeof(LiveRenderingSystem).Assembly.GetManifestResourceStream(ResourcePrefix + name)
            ?? throw new InvalidOperationException($"Missing rendering resource {name}.");
        using var bytes = new BinaryReader(resource);
        return bytes.ReadBytes(checked((int)resource.Length));
    }

    private static Texture2D CreateLattice(byte[] bytes, int width, int height)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
        try
        {
            texture.LoadRawTextureData(bytes);
            texture.Apply(false, true);
            return texture;
        }
        catch
        {
            Object.Destroy(texture);
            throw;
        }
    }

    private static void AfterRendererSetup(object __instance, ref RenderingData renderingData)
    {
        if (active == null) return;
        active.planarCamera = PointLightRendering.IsAxisAligned(renderingData.cameraData);
        if (active.occlusion is { } occlusion)
        {
            occlusion.Apply(__instance, ref renderingData);
            BackgroundClip.Left = occlusion.Left;
            int visible = occlusion.Right - occlusion.Left;
            BackgroundClip.Width = visible <= 0 ? -1 : visible == renderingData.cameraData.cameraTargetDescriptor.width ? 0 : visible;
            BackgroundClip.Height = renderingData.cameraData.cameraTargetDescriptor.height;
            BackgroundClip.Layer = occlusion.CloudLayer;
            BackgroundClip.TileLayer = occlusion.TileLayer;
            BackgroundClip.FullSizeNormals = occlusion.FullSizeNormals;
        }
    }

    private static void SelectPointLight(Light2D light, ref Material material)
    {
        if (active != null && active.planarCamera) active.lights?.Select(light, ref material, true);
    }

    private void BeginFrame(ScriptableRenderContext context, Camera[] cameras)
    {
        keepSelection = cameras.Length == 1 && cameras[0] == Camera.main && cameras[0].orthographic;
        foreach (var (target, source) in transparentTiles)
        {
            bool eligible = target && source && source.color.a == 0f && target.enabled &&
                target.sharedMaterial && target.sharedMaterial.shader.name == CloudOcclusion.DefaultLitSprite;
            if (eligible && !target.forceRenderingOff)
            {
                target.forceRenderingOff = true;
                culled.Add(target);
            }
            else if (!eligible && culled.Remove(target) && target)
                target.forceRenderingOff = false;
        }
        if (!keepSelection) RestoreTiles();
    }

    private void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != Camera.main || !camera.orthographic) return;
        GeometryUtility.CalculateFrustumPlanes(camera, cameraPlanes);
        foreach (var tile in tiles)
        {
            if (!tile.Target || !tile.Target.enabled || tile.Target.forceRenderingOff || !tile.Target.gameObject.activeInHierarchy ||
                !GeometryUtility.TestPlanesAABB(cameraPlanes, tile.Target.bounds)) continue;
            var mesh = tile.Filter.sharedMesh;
            if (mesh != tile.Full && mesh != tile.Partial) continue;
            var material = tile.Target.sharedMaterial;
            if (!material || material.shader.name != CloudOcclusion.DefaultLitSprite)
            {
                tile.Restore();
                continue;
            }
            var transpose = tile.Filter.transform.localToWorldMatrix.transpose;
            for (int i = 0; i < localPlanes.Length; ++i)
            {
                var world = cameraPlanes[i];
                var local = transpose * new Vector4(world.normal.x, world.normal.y, world.normal.z, world.distance);
                localPlanes[i] = new Plane { normal = new Vector3(local.x, local.y, local.z), distance = local.w };
            }
            tile.Apply(localPlanes);
        }
    }

    private void EndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!keepSelection && camera == Camera.main) RestoreTiles();
    }

    private void RestoreTiles()
    {
        foreach (var tile in tiles) tile.Restore();
    }

    public void Dispose()
    {
        ResetScene();
        DestroyLattices();
    }

    public void ResetScene()
    {
        if (active == this)
        {
            active = null;
            LutDirectStudy.Uninstall();
            RenderPipelineManager.beginFrameRendering -= BeginFrame;
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            SawdiumHarmony.Unpatch(typeof(LiveRenderingSystem));
        }
        RestoreSky();
        foreach (var target in culled)
            if (target) target.forceRenderingOff = false;
        culled.Clear();
        transparentTiles.Clear();
        RestoreTiles();
        foreach (var tile in tiles) Object.Destroy(tile.Partial);
        tiles.Clear();
        lights?.Dispose();
        lights = null;
        if (pointsBundle != null) pointsBundle.Unload(true);
        pointsBundle = null;
    }

    public void RestoreSky()
    {
        occlusion?.ApplyCutoff(0);
        if (occlusion != null) SawdiumHarmony.Unpatch(typeof(BackgroundClip));
        occlusion = null;
        foreach (var pair in clouds)
        {
            if (pair.Key && pair.Key.sharedMaterial == pair.Value.Optimized)
                pair.Key.sharedMaterial = pair.Value.Original;
            Object.Destroy(pair.Value.Optimized);
        }
        clouds.Clear();
        if (cloudsBundle != null) cloudsBundle.Unload(true);
        cloudsBundle = null;
    }

    private void DestroyLattices()
    {
        Object.Destroy(latticeA);
        Object.Destroy(latticeB);
        Object.Destroy(winners);
        latticeA = latticeB = winners = null;
    }
}
