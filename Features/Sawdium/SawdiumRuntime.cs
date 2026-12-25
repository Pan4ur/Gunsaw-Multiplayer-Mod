using BepInEx.Logging;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GunsawMultiplayer.Sawdium;

internal sealed class SawdiumRuntime : MonoBehaviour
{
    private ManualLogSource Logger = null!;
    private bool running, originalTextures, optimizeSky;
    private UniversalRenderPipelineAsset? configuredAsset;
    private bool originalDynamicBatching;
    private float nextAttempt;
    private Coroutine? pendingSceneWorkCoroutine;
    private Coroutine? pendingSkyWork;
    private int sceneWarmupPercent;
    private DynamicAtlasSystem? dynamicAtlas;
    private ParallaxMeshSystem? parallaxMesh;
    private LiveRenderingSystem? liveRendering;
    private JobWorkerSystem? jobWorkers;
    private DistantSawAudio? distantSawAudio;
    private readonly DistanceChecks distanceChecks = new();
    private WorkerTrialSettings? workerTrialKey;
    private bool cachedParallel;

    public void Initialize(ManualLogSource log, bool preferOriginalTextures, bool enabled, bool sky)
    {
        Logger = log;
        originalTextures = preferOriginalTextures;
        optimizeSky = sky;
        SetActive(enabled);
    }

    public void SetActive(bool value)
    {
        if (value == running)
        {
            enabled = value;
            return;
        }
        if (!value)
        {
            StopPerformance();
            return;
        }
        running = enabled = true;
        try { StartPerformance(); }
        catch (Exception error)
        {
            StopPerformance();
            Logger.LogWarning($"[Sawdium] Startup failed: {error}");
        }
    }

    public void SetSky(bool value)
    {
        if (value == optimizeSky) return;
        optimizeSky = value;
        if (!running || liveRendering == null) return;
        StopSkyWork();
        liveRendering.RestoreSky();
        if (value) pendingSkyWork = StartCoroutine(liveRendering.EnableSky(SceneManager.GetActiveScene()));
    }

    private void StopSkyWork()
    {
        if (pendingSkyWork == null) return;
        StopCoroutine(pendingSkyWork);
        pendingSkyWork = null;
    }

    private void StartPerformance()
    {
        NativeReferenceWritePatch.Install(Logger);
        NativeCircleGeometryPatch.InstallSimulationGuard(Logger);
        dynamicAtlas = new DynamicAtlasSystem(Logger, secondaryOnly: originalTextures);
        parallaxMesh = new ParallaxMeshSystem(Logger, preserveSecondaryTextures: originalTextures);
        liveRendering = new LiveRenderingSystem(Logger);
        jobWorkers = new JobWorkerSystem();
        ParticleShapeGridPatch.Install(Logger);
        UiDimensionsPatch.Install(Logger);
        UiColorPatch.Install(Logger);
        PhysicsStatePatch.Install(Logger);
        Light2DCullingPatch.Install(Logger);
        Light2DUpdatePatch.Install(Logger);
        LimbBatchPatch.Install(Logger);
        SplineValidationPatch.Install(Logger);
        SortingLayerCopyPatch.Install(Logger);
        RainParticleCollisionPatch.Install(Logger);
        SpriteAtlasAssignmentPatch.Install(Logger);
        SceneManager.sceneLoaded += OnSceneLoaded;
        RenderPipelineManager.beginFrameRendering += OnBeginFrameRendering;
        RenderPipelineManager.beginCameraRendering += NpcPosePatch.BeforeCamera;
        RenderPipelineManager.beginCameraRendering += LimbBatchPatch.Begin;
        RenderPipelineManager.beginCameraRendering += parallaxMesh.Scenery.BeforeCamera;
        ToggleableLampSystem.SetIndexedLookups(true);
        NpcPosePatch.Install(Logger);
        Logger.LogInfo($"[Sawdium] Enabled; rendering threads={SystemInfo.renderingThreadingMode}; graphics API={SystemInfo.graphicsDeviceType}.");
        TryApply();
        ScheduleSceneWork(SceneManager.GetActiveScene());
    }

    private void Update()
    {
        distanceChecks.Tick();
        parallaxMesh?.Tick();
        dynamicAtlas?.Tick(SceneManager.GetActiveScene());
        if (configuredAsset != null || Time.unscaledTime < nextAttempt)
            return;

        nextAttempt = Time.unscaledTime + 0.25f;
        TryApply();
    }

    private void LateUpdate() => distantSawAudio?.Tick();

    private void OnDestroy() => StopPerformance();

    private void StopPerformance()
    {
        if (!running) return;
        running = enabled = false;
        StopSkyWork();
        if (pendingSceneWorkCoroutine != null) StopCoroutine(pendingSceneWorkCoroutine);
        pendingSceneWorkCoroutine = null;
        RenderPipelineManager.beginCameraRendering -= NpcPosePatch.BeforeCamera;
        NpcPosePatch.Restore();
        RenderPipelineManager.beginCameraRendering -= LimbBatchPatch.Begin;
        LimbBatchPatch.Restore();
        if (parallaxMesh != null)
        {
            RenderPipelineManager.beginCameraRendering -= parallaxMesh.Scenery.BeforeCamera;
            parallaxMesh.Scenery.Restore();
        }
        ToggleableLampSystem.SetIndexedLookups(false);
        distanceChecks.Dispose();
        distantSawAudio?.Dispose();
        distantSawAudio = null;
        NativeCircleGeometryPatch.Uninstall();
        NativeCircleGeometryPatch.UninstallSimulationGuard();
        NativeReferenceWritePatch.Uninstall();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        RenderPipelineManager.beginFrameRendering -= OnBeginFrameRendering;
        liveRendering?.Dispose();
        liveRendering = null;
        LutDirectStudy.RemovePatches();
        parallaxMesh?.Dispose();
        parallaxMesh = null;
        dynamicAtlas?.Dispose();
        dynamicAtlas = null;
        ParticleShapeGridPatch.Uninstall();
        if (!ParticleShapeGridPatch.Installed) jobWorkers?.Dispose();
        jobWorkers = null;
        workerTrialKey = null;
        RainParticleCollisionPatch.Uninstall();
        SpriteAtlasAssignmentPatch.Uninstall();
        Light2DUpdatePatch.Uninstall();
        SawdiumHarmony.Unpatch(typeof(NpcPosePatch));
        NpcPosePatch.Clear();
        LimbBatchPatch.Uninstall();
        SawdiumHarmony.Unpatch(typeof(SplineValidationPatch));
        SortingLayerCopyPatch.Uninstall();
        Light2DCullingPatch.Uninstall();
        UiColorPatch.Uninstall();
        PhysicsStatePatch.Uninstall();
        UiDimensionsPatch.Uninstall();

        if (configuredAsset != null)
            configuredAsset.supportsDynamicBatching = originalDynamicBatching;
        configuredAsset = null;
        Logger.LogInfo("[Sawdium] Disabled.");
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        NpcPosePatch.Clear();
        LimbBatchPatch.Clear();
        ToggleableLampSystem.InvalidateRuntimeLookups();
        Light2DUpdatePatch.ClearCache();
        UiColorPatch.ResetTint();
        UiDimensionsPatch.ClearCache();
        ScheduleSceneWork(scene);
    }

    private void OnBeginFrameRendering(ScriptableRenderContext context, Camera[] cameras)
    {
        dynamicAtlas?.SyncMaterials();
        parallaxMesh?.SyncMaterials();
    }

    private void ScheduleSceneWork(Scene scene)
    {
        StopSkyWork();
        RestoreSingleThread();
        distanceChecks.Dispose();
        distantSawAudio?.Dispose();
        distantSawAudio = null;
        NativeCircleGeometryPatch.Uninstall();
        if (pendingSceneWorkCoroutine != null)
            StopCoroutine(pendingSceneWorkCoroutine);

        liveRendering?.ResetScene();
        parallaxMesh?.Dispose();
        dynamicAtlas?.ResetScene();
        sceneWarmupPercent = 0;
        pendingSceneWorkCoroutine = StartCoroutine(QueueSceneWorkAfterSettle(scene));
    }

    internal int? GetWarmupPercent() => pendingSceneWorkCoroutine != null && isActiveAndEnabled
        ? sceneWarmupPercent + (dynamicAtlas?.BuildProgress ?? 0) * 85 / 100
        : null;

    private IEnumerator QueueSceneWorkAfterSettle(Scene scene)
    {
        while (scene.IsValid() && scene.isLoaded && SceneLoader.main && SceneLoader.main.isLoading)
            yield return null;
        yield return null;
        yield return null;
        if (!GameManager.main || LevelEditor.main)
        {
            pendingSceneWorkCoroutine = null;
            yield break;
        }
        if (scene.IsValid() && scene.isLoaded)
        {
            sceneWarmupPercent = 5;
            if (dynamicAtlas != null)
                yield return dynamicAtlas.Rebuild(scene);
            if (scene.IsValid() && scene.isLoaded && parallaxMesh != null)
                yield return parallaxMesh.Rebuild(scene);
            if (scene.IsValid() && scene.isLoaded)
            {
                sceneWarmupPercent = 12;
                NativeCircleGeometryPatch.Install(Logger);
                if (isActiveAndEnabled)
                {
                    try
                    {
                        Logger.LogInfo($"[Distance checks] scheduled={distanceChecks.Collect(scene)}");
                    }
                    catch (Exception error)
                    {
                        distanceChecks.Dispose();
                        Logger.LogWarning($"[Distance checks] using game callbacks: {error.Message}");
                    }
                }
                distantSawAudio = DistantSawAudio.Create();
                sceneWarmupPercent = 14;
                if (liveRendering != null && parallaxMesh != null)
                {
                    yield return liveRendering.Enable(scene, parallaxMesh);
                    if (optimizeSky) pendingSkyWork = StartCoroutine(liveRendering.EnableSky(scene));
                }
                if (jobWorkers?.CanTrial == true && PlayerScript.player && GameManager.main)
                    yield return MeasureWorkers(scene);
            }
        }
        pendingSceneWorkCoroutine = null;
    }

    private void RestoreSingleThread()
    {
        if (jobWorkers?.Parallel == true && jobWorkers.Select(0))
            ParticleShapeGridPatch.Install(Logger);
    }

    private bool TryParallel()
    {
        if (jobWorkers?.CanTrial != true) return false;
        ParticleShapeGridPatch.Uninstall();
        if (ParticleShapeGridPatch.Installed) return false;
        if (jobWorkers.Select(4)) return true;
        ParticleShapeGridPatch.Install(Logger);
        return false;
    }

    private WorkerTrialSettings GetWorkerTrialKey(Scene scene) => new(scene, optimizeSky);

    private IEnumerator MeasureWorkers(Scene scene)
    {
        var key = GetWorkerTrialKey(scene);
        if (workerTrialKey == key)
        {
            if (!cachedParallel || TryParallel())
            {
                Logger.LogInfo($"[Job workers] Reused selection for '{scene.name}': {(cachedParallel ? 4 : 0)}.");
                yield break;
            }
            workerTrialKey = null;
        }
        yield return new WaitForSecondsRealtime(1f);
        int sampleCount = Mathf.Clamp(Mathf.RoundToInt(1f / Time.unscaledDeltaTime), 60, 300);
        var frames = new float[sampleCount];
        var mean = new float[3];
        var p95 = new float[3];
        for (int pass = 0; pass < 3; pass++)
        {
            if (pass == 1 && !TryParallel()) yield break;
            if (pass == 2) RestoreSingleThread();
            for (int i = -24; i < frames.Length; i++)
            {
                yield return null;
                if (!isActiveAndEnabled || !Application.isFocused || !GameManager.main || GameManager.main.paused ||
                    Time.timeScale != 1f || Time.unscaledDeltaTime > .1f)
                {
                    RestoreSingleThread();
                    yield break;
                }
                if (i >= 0) frames[i] = Time.unscaledDeltaTime * 1000f;
            }
            mean[pass] = frames.Average();
            Array.Sort(frames);
            p95[pass] = frames[Mathf.CeilToInt(sampleCount * .95f) - 1];
        }
        bool faster = JobWorkerSystem.Faster(mean[0], mean[1], mean[2], p95[0], p95[1], p95[2]);
        bool parallel = faster && TryParallel();
        if (JobWorkerSystem.Stable(mean[0], mean[2]) && (!faster || parallel) && key.Equals(GetWorkerTrialKey(scene)))
        {
            workerTrialKey = key;
            cachedParallel = parallel;
        }
        Logger.LogInfo($"[Job workers] 0/4/0 mean ms={mean[0]:F3}/{mean[1]:F3}/{mean[2]:F3}, p95={p95[0]:F3}/{p95[1]:F3}/{p95[2]:F3}, selected={(parallel ? 4 : 0)}");
    }

    private void TryApply()
    {
        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset)
            return;

        configuredAsset = asset;
        originalDynamicBatching = asset.supportsDynamicBatching;
        asset.supportsDynamicBatching = true;
        Logger.LogInfo("[Rendering] dynamic batching enabled.");
    }

    private sealed record WorkerTrialSettings
    {
        public string Scene { get; }
        public string Level { get; }
        public int Quality { get; }
        public int Width { get; }
        public int Height { get; }
        public int VSync { get; }
        public int FrameRate { get; }
        public bool Sky { get; }

        public WorkerTrialSettings(Scene scene, bool sky)
        {
            Scene = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
            Level = scene.name == "LevelLoader" && SceneLoader.main ? SceneLoader.main.levelEditString : "";
            Quality = QualitySettings.GetQualityLevel();
            Width = Screen.width;
            Height = Screen.height;
            VSync = QualitySettings.vSyncCount;
            FrameRate = Application.targetFrameRate;
            Sky = sky;
        }
    }
}
