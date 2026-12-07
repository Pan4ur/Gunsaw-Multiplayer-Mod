using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine.U2D;

internal static class BlackoutRule
{
    private const float BlackoutGlobalLightIntensity = 0.01f;
    private static readonly Dictionary<Light2D, bool> disabledLights = new();
    private static readonly Dictionary<Light2D, float> globalLightIntensities = new();
    private static readonly Dictionary<Camera, Color> backgroundColors = new();
    private static readonly Dictionary<SpriteRenderer, Material> originalMaterials = new();
    private static readonly HashSet<SpriteRenderer> lampSprites = [];
    private static readonly Dictionary<SpriteRenderer, MaterialPropertyBlock> lampSpriteProperties = new();
    private static readonly Dictionary<ParticleSystemRenderer, Material> originalParticleMaterials = new();
    private static readonly Dictionary<Texture, Material> particleLitMaterials = new();
    private static readonly Dictionary<SpriteShapeRenderer, Material[]> originalGroundMaterials = new();
    private static readonly Dictionary<LineRenderer, Material> originalLineMaterials = new();
    private static readonly Dictionary<Collider2D, bool> chainlinkFenceCache = new();
    private static readonly string[] dismembermentEffectPrefabPaths =
    [
        "Spawnables/BloodSplashBleed",
        "Spawnables/BloodSplashGoreBleed",
        "Spawnables/GutGib",
        "Spawnables/GoreChunk",
        "Spawnables/FurTuft",
        "Spawnables/EyeGib",
        "Spawnables/BrainGib",
        "Spawnables/BrainDestroyGib"
    ];
    private static Material litMaterial;
    private static Material scarfLitMaterial;
    private static Material unlitMaterial;
    private static AssetBundle headlampBundle;
    private static Material headlampMaterial;
    private static bool triedHeadlampMaterial;
    private static readonly Vector4[] headlampShaderData = new Vector4[16];
    private static readonly Vector4[] headlampShaderSettings = new Vector4[16];
    private static readonly Vector4[] headlampShaderFaces = new Vector4[16];
    private static readonly Vector4[] headlampShaderAngles = new Vector4[16];
    private const int HeadlampBlockerLimit = 64;
    private const int HeadlampBlockerDataWidth = HeadlampBlockerLimit * 2;
    private static readonly Color[] headlampShaderBlockers = new Color[16 * HeadlampBlockerDataWidth];
    private static readonly float[] headlampShaderBlockerCounts = new float[16];
    private static readonly Color32[] headlampShaderGroundBlockers = new Color32[16 * HeadlampBlockerLimit];
    private static Texture2D headlampShaderBlockerTexture;
    private static Texture2D headlampShaderGroundBlockerTexture;
    private const int HeadlampVisibilityResolution = 192;
    private const int HeadlampVisibilityColumns = 4;
    private static Material headlampVisibilityMaterial;
    private static RenderTexture headlampVisibilityTarget;
    private static RenderTexture headlampVisibilityAtlas;
    private static Camera[] headlampCameras = new Camera[4];
    private static readonly Vector3[] headlampFrustumCorners = new Vector3[4];
    private static readonly List<Bounds> headlampCameraBounds = [];
    private static bool headlampRenderingSubscribed;
    private static int headlampRenderingFrame = -1;
    private static Material levitatorMaterial;
    private static bool applied;
    private static int appliedSceneHandle = int.MinValue;
    private static uint localSequence;
    private static HeadlampState headlampState = new();
    private static readonly HashSet<Headlamp> headlamps = [];
    private static readonly HashSet<BlackoutShadowCaster> shadowCasters = [];
    private static BodyScript localBodyWithHeadlamp;
    private static bool restrictLightApplied;
    private static bool turnOffLampsApplied;
    private static AudioClip headlampToggleSound;

    private sealed class HeadlampState
    {
        internal readonly System.Collections.Concurrent.ConcurrentQueue<HeadlampPacket> Incoming = new();
        internal readonly Dictionary<ushort, HeadlampPacket> States = new();
    }

    internal static bool IsApplied => applied;
    internal static bool UseHeadlampShader => litMaterial != null && litMaterial == headlampMaterial;
    private static bool ShouldTurnOffLamps => MultiplayerSession.TurnOffLamps || MultiplayerSession.RestrictLightEnabled;

    internal static void Tick()
    {
        HandleInput();
        if (!CanApplyBlackout())
        {
            if (applied)
                RestoreLights();

            applied = false;
            return;
        }

        ProcessHeadlampPackets();
        RegisterRespawnedLocalBody();
        UpdateRestrictLightShadows();

        var sceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        if (!applied || sceneHandle != appliedSceneHandle || turnOffLampsApplied != ShouldTurnOffLamps)
        {
            applied = true;
            appliedSceneHandle = sceneHandle;
            ApplyScene();
        }
        TickHeadlamps();
    }

    private static bool CanApplyBlackout()
    {
        if (!MultiplayerSession.IsActive || !MultiplayerSession.BlackoutEnabled || GameManager.main == null)
            return false;
        var sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        return sceneName != "LevelSelect" && sceneName != "LevelEditor";
    }

    internal static void RegisterBody(BodyScript body)
    {
        if (!CanApplyBlackout() || body == null || body.headTransform == null)
            return;

        EnsureHeadlamp(body);
        ApplyToObject(body.gameObject);
        MakeWeaponLaserBright(body.wepLaserLine);
        if (body.tails != null)
            foreach (var tail in body.tails)
                if (tail != null)
                    ApplyToObject(tail.gameObject);
        DisableLights(body.gameObject);

        var replica = NetworkAvatarManager.ReplicaForBody(body);
        var ownerId = body == PlayerScript.player?.bodyScript
            ? MultiplayerSession.LocalPeerId
            : replica?.remotePeerId ?? 0;
        if (ownerId != 0 && TryGetHeadlampState(ownerId, replica?.remotePeer, out var state))
            body.headTransform.GetComponentInChildren<Headlamp>(true)?.SetState(state.Enabled, state.Sequence);
    }

    private static void ApplyScene()
    {
        if (turnOffLampsApplied != ShouldTurnOffLamps)
        {
            RestoreMaterials();
            litMaterial = null;
        }
        turnOffLampsApplied = ShouldTurnOffLamps;

        restrictLightApplied = false;
        UpdateRestrictLightShadows();
        foreach (var body in UnityEngine.Object.FindObjectsOfType<BodyScript>())
        {
            if (body == null || body.headTransform == null)
                continue;

            var localBody = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;

            if (!body.isPlayer && body != localBody && body.GetComponentInParent<NetworkReplica>() == null)
                continue;

            EnsureHeadlamp(body);
            MakeWeaponLaserBright(body.wepLaserLine);
        }

        DimLevelLighting();
        lampSprites.Clear();
        foreach (var light in UnityEngine.Object.FindObjectsOfType<Light2D>())
        {
            if (light == null || IsLevelGlobalLight(light) || light.GetComponentInParent<Headlamp>() != null ||
                light.GetComponentInParent<FireScript>() != null)
                continue;

            var lamp = GetLevelLampRoot(light);
            if (lamp != null)
                lampSprites.UnionWith(lamp.GetComponentsInChildren<SpriteRenderer>(true));

            if (!turnOffLampsApplied && lamp != null)
            {
                if (disabledLights.TryGetValue(light, out var enabled))
                {
                    light.enabled = enabled;
                    disabledLights.Remove(light);
                }
                continue;
            }

            if (!disabledLights.ContainsKey(light))
                disabledLights.Add(light, light.enabled);

            light.enabled = false;
        }

        GetLitMaterial();
        GraffitiSystem.SetBlackoutMaterials(true);
        ApplyDismembermentEffectPrefabMaterials();
        ApplyLitMaterials();
        foreach (var scarf in UnityEngine.Object.FindObjectsOfType<ScarfPhysics>())
            ApplyScarfMaterial(scarf);
    }

    private static void UpdateRestrictLightShadows()
    {
        var enabled = MultiplayerSession.RestrictLightEnabled;
        if (enabled == restrictLightApplied)
            return;

        restrictLightApplied = enabled;

        if (!enabled)
        {
            RemoveRestrictLightShadows();
            return;
        }

        foreach (var collider in UnityEngine.Object.FindObjectsOfType<Collider2D>())
        {
            if (collider == null || collider.isTrigger || IsChainlinkFence(collider) ||
                collider.GetComponentInParent<BodyScript>() != null ||
                collider.GetComponent<BlackoutShadowCaster>() != null)
                continue;

            var bounds = collider.bounds;
            if (bounds.size.x <= 0.001f || bounds.size.y <= 0.001f)
                continue;

            var shape = GetShadowCasterShape(collider, bounds);
            var caster = collider.gameObject.AddComponent<ShadowCaster2D>();
            caster.enabled = false;
            caster.useRendererSilhouette = false;
            caster.castsShadows = true;
            caster.selfShadows = false;
            caster.m_ShapePath = shape;
            caster.m_ShapePathHash = collider.GetInstanceID();
            caster.enabled = true;
            caster.enabled = false;
            caster.enabled = true;
            var marker = collider.gameObject.AddComponent<BlackoutShadowCaster>();
            shadowCasters.Add(marker);
        }
    }

    internal static bool IsChainlinkFence(Collider2D collider)
    {
        if (collider == null)
            return false;

        if (chainlinkFenceCache.TryGetValue(collider, out var cached))
            return cached;
        for (var current = collider == null ? null : collider.transform; current != null; current = current.parent)
            if (current.name.IndexOf("chainlink", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                chainlinkFenceCache[collider] = true;
                return true;
            }

        chainlinkFenceCache[collider] = false;
        return false;
    }

    private static Vector3[] GetShadowCasterShape(Collider2D collider, Bounds bounds)
    {
        if (collider is PolygonCollider2D polygon && polygon.pathCount > 0)
            return Array.ConvertAll(polygon.GetPath(0), point => (Vector3)point);

        if (collider is EdgeCollider2D edge && edge.points.Length > 2)
            return Array.ConvertAll(edge.points, point => (Vector3)point);

        var transform = collider.transform;
        return new[]
        {
            transform.InverseTransformPoint(new Vector3(bounds.min.x, bounds.min.y, transform.position.z)),
            transform.InverseTransformPoint(new Vector3(bounds.min.x, bounds.max.y, transform.position.z)),
            transform.InverseTransformPoint(new Vector3(bounds.max.x, bounds.max.y, transform.position.z)),
            transform.InverseTransformPoint(new Vector3(bounds.max.x, bounds.min.y, transform.position.z))
        };
    }

    private static void RemoveRestrictLightShadows()
    {
        foreach (var marker in shadowCasters)
        {
            if (marker == null)
                continue;

            var caster = marker.gameObject.GetComponent<ShadowCaster2D>();
            if (caster != null)
                UnityEngine.Object.Destroy(caster);

            UnityEngine.Object.Destroy(marker);
        }
    }

    private static void EnsureHeadlamp(BodyScript body)
    {
        if (body.headTransform.GetComponentInChildren<Headlamp>(true) != null)
            return;

        var headlamp = new GameObject("MP Blackout Headlamp");
        headlamp.transform.SetParent(body.headTransform, false);
        headlamp.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        var headlampController = headlamp.AddComponent<Headlamp>();
     
        var lightObject = new GameObject("Light");
        lightObject.transform.SetParent(headlamp.transform, false);
        lightObject.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        var light = lightObject.AddComponent<Light2D>();
       
        light.enabled = false;
        light.lightType = Light2D.LightType.Point;
        light.pointLightInnerRadius = 0.4f;
        light.pointLightInnerAngle = MultiplayerSession.HeadlampAngle * (38f / 64f);
        light.pointLightOuterAngle = MultiplayerSession.HeadlampAngle;
        light.pointLightOuterRadius = MultiplayerSession.HeadlampRadius;
        light.m_ApplyToSortingLayers = Array.ConvertAll(SortingLayer.layers, layer => layer.id);
        light.intensity = 2f;
        light.color = Color.white;
        light.enabled = true;
       
        var faceLightObject = new GameObject("MP Face Light");
        faceLightObject.transform.SetParent(headlamp.transform, false);
        
        var faceLight = faceLightObject.AddComponent<Light2D>();
        faceLight.enabled = false;
        faceLight.lightType = Light2D.LightType.Point;
        faceLight.pointLightInnerRadius = 0.1f;
        faceLight.pointLightOuterRadius = 0.8f;
        faceLight.m_ApplyToSortingLayers = Array.ConvertAll(SortingLayer.layers, layer => layer.id);
        faceLight.intensity = 0.25f;
        faceLight.color = Color.white;
        faceLight.enabled = true;
     
        headlampController.Configure(light, faceLight);
        headlamps.Add(headlampController);
    }

    private static Material? GetHeadlampMaterial()
    {
        if (triedHeadlampMaterial)
            return headlampMaterial;

        triedHeadlampMaterial = true;
        
        var stream = typeof(BlackoutRule).Assembly.GetManifestResourceStream(
            $"GunsawMultiplayer.Assets.headlamp-light{(Application.platform == RuntimePlatform.OSXPlayer ? "-metal" : "")}");
        
        if (stream == null) 
            return null;

        using (stream)
        {
            var bytes = new byte[stream.Length];
            stream.Read(bytes, 0, bytes.Length);
            headlampBundle = AssetBundle.LoadFromMemory(bytes);
        }

        if (headlampBundle == null)
            return null;

        var materials = headlampBundle.LoadAllAssets<Material>();

        foreach (var material in materials)
        {
            if (material.shader == null || material.shader.name != "Gunsaw/HeadlampSprite" || !material.shader.isSupported || material.passCount < 2)
                continue;

            headlampMaterial = material;
            break;
        }

        if (headlampMaterial == null)
        {
            GunsawMultiplayerPlugin.LogInfo($"Headlamp shader is unsupported on {SystemInfo.graphicsDeviceType}; using Light2D fallback.");
            headlampBundle.Unload(true);
            headlampBundle = null;
        }

        return headlampMaterial;
    }

    private static void UpdateHeadlampShader()
    {
        if (headlampMaterial == null)
            return;

        UpdateHeadlampCameraBounds();
        var count = 0;

        foreach (var lamp in headlamps)
        {
            if (lamp == null || !lamp.WriteShaderData(headlampShaderData, headlampShaderSettings, headlampShaderFaces,
                    headlampShaderBlockers, headlampShaderBlockerCounts, headlampShaderGroundBlockers, count))
                continue;

            var coneVisible = HeadlampConeMayBeVisible(headlampShaderData[count], headlampShaderSettings[count]);
            if (!coneVisible && !HeadlampFaceMayBeVisible(headlampShaderFaces[count]))
                continue;
                
            if (!coneVisible)
            {
                headlampShaderSettings[count].x = 0f;
                headlampShaderBlockerCounts[count] = 0f;
            }
            
            var innerAngle = headlampShaderSettings[count].z * 0.5f * Mathf.Deg2Rad;
            var outerAngle = headlampShaderSettings[count].w * 0.5f * Mathf.Deg2Rad;
            headlampShaderAngles[count] = new Vector4(Mathf.Cos(innerAngle), Mathf.Cos(outerAngle), Mathf.Sin(outerAngle), 0f);
            count++;
            if (count == 16)
                break;
        }

        Shader.SetGlobalInt("_HeadlampCount", count);
        Shader.SetGlobalVectorArray("_HeadlampData", headlampShaderData);
        Shader.SetGlobalVectorArray("_HeadlampSettings", headlampShaderSettings);
        Shader.SetGlobalVectorArray("_HeadlampFaces", headlampShaderFaces);
        Shader.SetGlobalVectorArray("_HeadlampAngles", headlampShaderAngles);

        if (headlampShaderBlockerTexture == null)
            headlampShaderBlockerTexture =
                new Texture2D(HeadlampBlockerDataWidth, 16, TextureFormat.RGBAFloat, false, true)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

        headlampShaderBlockerTexture.SetPixels(headlampShaderBlockers);
        headlampShaderBlockerTexture.Apply(false, false);
        if (headlampShaderGroundBlockerTexture == null)
            headlampShaderGroundBlockerTexture = new Texture2D(HeadlampBlockerLimit, 16, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

        headlampShaderGroundBlockerTexture.SetPixels32(headlampShaderGroundBlockers);
        headlampShaderGroundBlockerTexture.Apply(false, false);
        Shader.SetGlobalFloatArray("_HeadlampBlockerCounts", headlampShaderBlockerCounts);
        Shader.SetGlobalTexture("_HeadlampGroundBlockers", headlampShaderGroundBlockerTexture);
        Shader.SetGlobalTexture("_HeadlampBlockers", headlampShaderBlockerTexture);
        UpdateHeadlampVisibility(count);
    }

    private static void UpdateHeadlampCameraBounds()
    {
        headlampCameraBounds.Clear();
        var cameraCount = Camera.allCamerasCount;
        if (headlampCameras.Length < cameraCount)
            Array.Resize(ref headlampCameras, cameraCount);
            
        cameraCount = Camera.GetAllCameras(headlampCameras);
        for (var index = 0; index < cameraCount; index++)
        {
            var camera = headlampCameras[index];
            if (camera == null || !camera.isActiveAndEnabled || camera.cullingMask == 0)
                continue;
                
            var bounds = new Bounds(camera.transform.position, Vector3.zero);
            for (var clip = 0; clip < 2; clip++)
            {
                camera.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), clip == 0 ? camera.nearClipPlane : camera.farClipPlane, Camera.MonoOrStereoscopicEye.Mono, headlampFrustumCorners);
                for (var corner = 0; corner < headlampFrustumCorners.Length; corner++)
                    bounds.Encapsulate(camera.transform.TransformPoint(headlampFrustumCorners[corner]));
            }
            headlampCameraBounds.Add(bounds);
        }
    }

    private static bool HeadlampConeMayBeVisible(Vector4 data, Vector4 settings)
    {
        if (headlampCameraBounds.Count == 0)
            return true;
            
        var direction = new Vector2(data.z, data.w).normalized;
        var sideways = new Vector2(-direction.y, direction.x);
        var forwardExtent = settings.y * 0.5f;
        var sideExtent = settings.y * Mathf.Sin(settings.w * 0.5f * Mathf.Deg2Rad);
        var center = new Vector2(data.x, data.y) + direction * forwardExtent;
        var extentX = Mathf.Abs(direction.x) * forwardExtent + Mathf.Abs(sideways.x) * sideExtent;
        var extentY = Mathf.Abs(direction.y) * forwardExtent + Mathf.Abs(sideways.y) * sideExtent;
       
        foreach (var bounds in headlampCameraBounds)
        {
            var delta = (Vector2)bounds.center - center;
            var viewExtent = (Vector2)bounds.extents + Vector2.one * 0.05f;
            
            if (Mathf.Abs(delta.x) > viewExtent.x + extentX || Mathf.Abs(delta.y) > viewExtent.y + extentY)
                continue;
                
            if (Mathf.Abs(Vector2.Dot(delta, direction)) > forwardExtent + viewExtent.x * Mathf.Abs(direction.x) + viewExtent.y * Mathf.Abs(direction.y))
                continue;
                
            if (Mathf.Abs(Vector2.Dot(delta, sideways)) > sideExtent + viewExtent.x * Mathf.Abs(sideways.x) + viewExtent.y * Mathf.Abs(sideways.y))
                continue;
                
            return true;
        }
        return false;
    }

    private static bool HeadlampFaceMayBeVisible(Vector4 face)
    {
        if (face.z <= 0f || face.w <= 0f)
            return false;
            
        if (headlampCameraBounds.Count == 0)
            return true;
            
        var position = new Vector2(face.x, face.y);
        
        foreach (var bounds in headlampCameraBounds)
        {
            var min = (Vector2)bounds.min - Vector2.one * 0.05f;
            var max = (Vector2)bounds.max + Vector2.one * 0.05f;
            var closest = new Vector2(Mathf.Clamp(position.x, min.x, max.x), Mathf.Clamp(position.y, min.y, max.y));
           
            if ((closest - position).sqrMagnitude <= face.w * face.w)
                return true;
        }
        
        return false;
    }

    private static void PrepareHeadlampRendering(Camera camera)
    {
        if (headlampRenderingFrame == Time.frameCount || !CanApplyBlackout() || !UseHeadlampShader)
            return;
            
        headlampRenderingFrame = Time.frameCount;
        UpdateHeadlampShader();
    }

    private static void PrepareHeadlampSrpRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
    {
        PrepareHeadlampRendering(camera);
    }

    private static void UpdateHeadlampVisibility(int count)
    {
        Shader.SetGlobalFloat("_HeadlampVisibilityReady", 0f);
        if (headlampMaterial.passCount < 2)
            return;

        var hasBlockers = false;
        for (var lamp = 0; lamp < count; lamp++)
            hasBlockers |= headlampShaderBlockerCounts[lamp] > 0f;
            
        if (!hasBlockers)
            return;

        if (headlampVisibilityMaterial == null)
            headlampVisibilityMaterial = new Material(headlampMaterial);
            
        if (headlampVisibilityTarget == null)
            headlampVisibilityTarget = new RenderTexture(HeadlampVisibilityResolution, HeadlampVisibilityResolution,0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false
            };
            
        if (headlampVisibilityAtlas == null)
            headlampVisibilityAtlas = new RenderTexture(HeadlampVisibilityResolution * HeadlampVisibilityColumns, HeadlampVisibilityResolution * HeadlampVisibilityColumns, 0,RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false
            };
            
        if (!headlampVisibilityTarget.IsCreated())
            headlampVisibilityTarget.Create();
            
        if (!headlampVisibilityAtlas.IsCreated())
            headlampVisibilityAtlas.Create();

        var previousTarget = RenderTexture.active;
        try
        {
            for (var lamp = 0; lamp < count; lamp++)
            {
                if (headlampShaderBlockerCounts[lamp] <= 0f)
                    continue;
                    
                headlampVisibilityMaterial.SetInt("_HeadlampMaskIndex", lamp);
                Graphics.Blit(null, headlampVisibilityTarget, headlampVisibilityMaterial, 1);
                Graphics.CopyTexture(headlampVisibilityTarget, 0, 0, 0, 0,
                    HeadlampVisibilityResolution, HeadlampVisibilityResolution,
                    headlampVisibilityAtlas, 0, 0,
                    lamp % HeadlampVisibilityColumns * HeadlampVisibilityResolution,
                    lamp / HeadlampVisibilityColumns * HeadlampVisibilityResolution);
            }
        }
        finally
        {
            RenderTexture.active = previousTarget;
        }

        Shader.SetGlobalTexture("_HeadlampVisibilityAtlas", headlampVisibilityAtlas);
        Shader.SetGlobalVector("_HeadlampVisibilityLayout", new Vector4(1f / HeadlampVisibilityColumns, 0.5f / HeadlampVisibilityResolution, HeadlampVisibilityColumns, 0f));
        Shader.SetGlobalFloat("_HeadlampVisibilityReady", 1f);
    }

    private static void ReleaseHeadlampVisibility()
    {
        Shader.SetGlobalFloat("_HeadlampVisibilityReady", 0f);
        Shader.SetGlobalTexture("_HeadlampVisibilityAtlas", null);
        if (headlampVisibilityTarget != null)
        {
            headlampVisibilityTarget.Release();
            UnityEngine.Object.Destroy(headlampVisibilityTarget);
            headlampVisibilityTarget = null;
        }
        if (headlampVisibilityAtlas != null)
        {
            headlampVisibilityAtlas.Release();
            UnityEngine.Object.Destroy(headlampVisibilityAtlas);
            headlampVisibilityAtlas = null;
        }
        if (headlampVisibilityMaterial != null)
        {
            UnityEngine.Object.Destroy(headlampVisibilityMaterial);
            headlampVisibilityMaterial = null;
        }
    }

    internal static Material GetLitMaterial()
    {
        if (litMaterial != null)
            return litMaterial;

        var customMaterial = ShouldTurnOffLamps ? GetHeadlampMaterial() : null;

        if (customMaterial != null)
        {
            litMaterial = customMaterial;
            return litMaterial;
        }

        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (renderer == null || renderer.sharedMaterial == null || renderer.sharedMaterial.shader == null)
                continue;

            if (!renderer.sharedMaterial.shader.name.Contains("Sprite-Lit"))
                continue;

            litMaterial = renderer.sharedMaterial;
            return litMaterial;
        }

        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
        if (shader != null)
            litMaterial = new Material(shader);

        return litMaterial;
    }

    private static void ApplyLitMaterials()
    {
        var material = GetLitMaterial();
        if (material == null)
            return;

        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>())
            ApplyToNewSpriteRenderer(renderer);

        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<SpriteShapeRenderer>())
        {
            if (renderer == null || originalGroundMaterials.ContainsKey(renderer))
                continue;

            var original = renderer.sharedMaterials;
            originalGroundMaterials.Add(renderer, original);

            if (original.Length == 0)
            {
                renderer.sharedMaterial = new Material(material);
                continue;
            }

            var replacements = new Material[original.Length];
            for (var index = 0; index < replacements.Length; index++)
                replacements[index] = new Material(material);
            renderer.sharedMaterials = replacements;
        }

        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<ParticleSystemRenderer>())
            ApplyToNewParticleRenderer(renderer);

        var localLevitator = PlayerScript.player == null ? null : PlayerScript.player.levitLine;
        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<LineRenderer>())
        {
            if (renderer == null || renderer != localLevitator &&
                renderer.gameObject.name.IndexOf("Levit", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            if (originalLineMaterials.ContainsKey(renderer))
                continue;

            originalLineMaterials.Add(renderer, renderer.sharedMaterial);

            if (levitatorMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ??
                             Shader.Find("Sprites/Default");
                if (shader != null)
                    levitatorMaterial = new Material(shader);
            }

            if (levitatorMaterial != null)
                renderer.sharedMaterial = levitatorMaterial;
        }
    }

    internal static void RegisterFire(FireScript fire)
    {
        if (!applied || fire == null || fire.GetComponentInChildren<BlackoutFireLight>(true) != null)
            return;

        var lightObject = new GameObject("MP Blackout Fire Light");
        lightObject.transform.SetParent(fire.transform, false);
        lightObject.AddComponent<BlackoutFireLight>();
        var light = lightObject.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.pointLightInnerRadius = 0.25f;
        light.pointLightOuterRadius = 3.5f;

        var sortingLayerField = typeof(Light2D).GetField("m_ApplyToSortingLayers",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (sortingLayerField != null)
            sortingLayerField.SetValue(light, System.Array.ConvertAll(SortingLayer.layers, layer => layer.id));

        light.intensity = 0.8f;
        light.color = new Color(1f, 0.36f, 0.12f);
    }

    internal static void ApplyToObject(GameObject gameObject)
    {
        if (!applied || gameObject == null)
            return;

        foreach (var r in gameObject.GetComponentsInChildren<SpriteRenderer>(true))
            ApplyToNewSpriteRenderer(r);

        foreach (var r in gameObject.GetComponentsInChildren<ParticleSystemRenderer>(true))
            ApplyToNewParticleRenderer(r);
    }

    private static void DisableLights(GameObject gameObject)
    {
        if (gameObject == null)
            return;

        foreach (var light in gameObject.GetComponentsInChildren<Light2D>(true))
        {
            if (light == null || light.GetComponentInParent<Headlamp>() != null ||
                light.GetComponentInParent<FireScript>() != null)
                continue;

            if (!disabledLights.ContainsKey(light))
                disabledLights.Add(light, light.enabled);

            light.enabled = false;
        }
    }

    private static void DimLevelLighting()
    {
        foreach (var loader in UnityEngine.Object.FindObjectsOfType<LevelLoader>())
        {
            var light = loader == null ? null : loader.globalLight;
            if (light == null)
                continue;
            if (!globalLightIntensities.ContainsKey(light))
                globalLightIntensities.Add(light, light.intensity);
            light.enabled = true;
            light.intensity = BlackoutGlobalLightIntensity;
        }

        foreach (var camera in Camera.allCameras)
        {
            if (camera == null)
                continue;
            if (!backgroundColors.ContainsKey(camera))
                backgroundColors.Add(camera, camera.backgroundColor);
            var color = backgroundColors[camera];
            camera.backgroundColor = new Color(color.r * BlackoutGlobalLightIntensity,
                color.g * BlackoutGlobalLightIntensity, color.b * BlackoutGlobalLightIntensity, color.a);
        }
    }

    private static bool IsLevelGlobalLight(Light2D light)
    {
        var loader = light == null ? null : light.GetComponentInParent<LevelLoader>();
        return loader != null && loader.globalLight == light;
    }

    private static Component GetLevelLampRoot(Light2D light)
    {
        Component root = light.GetComponentInParent<ToggleableLampRuntime>();
        if (root == null)
            root = light.GetComponentInParent<ColorLampTag>();
        if (root != null)
            return root;

        return light.CompareTag("Lamp") || light.name.StartsWith("Lamp (") ||
               light.GetComponentsInChildren<Collider2D>(true).Any(collider => collider.CompareTag("Lamp") || collider.name.StartsWith("Lamp ("))
            ? light : null;
    }

    private static void ApplyToNewSpriteRenderer(SpriteRenderer renderer)
    {
        if (!applied || renderer == null || litMaterial == null || renderer.GetComponent<GraffitiMaterialMarker>() != null ||
            renderer.name.StartsWith("HotPlate", StringComparison.OrdinalIgnoreCase) || originalMaterials.ContainsKey(renderer))
            return;

        if (lampSprites.Contains(renderer))
        {
            if (!turnOffLampsApplied)
                return;

            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            lampSpriteProperties.Add(renderer, properties);
        }

        originalMaterials.Add(renderer, renderer.sharedMaterial);
        renderer.sharedMaterial = litMaterial;
        BindSpriteTexture(renderer);
    }

    internal static void MakeAlwaysBright(GameObject gameObject)
    {
        if (!applied)
            return;
            
        if (gameObject == null)
            return;
            
        if (gameObject.GetComponent<AlwaysBrightVisualMarker>() == null)
            gameObject.AddComponent<AlwaysBrightVisualMarker>();
            
        var material = GetUnlitMaterial();
        if (material == null)
            return;

        foreach (var renderer in gameObject.GetComponentsInChildren<SpriteRenderer>(true))
            if (renderer != null)
                renderer.sharedMaterial = material;

        foreach (var renderer in gameObject.GetComponentsInChildren<LineRenderer>(true))
            if (renderer != null)
                renderer.sharedMaterial = material;

        foreach (var renderer in gameObject.GetComponentsInChildren<ParticleSystemRenderer>(true))
            if (renderer != null)
                renderer.sharedMaterial = material;
    }

    internal static void MakeInstantiatedEffectBright(GameObject prefab, Vector2 position)
    {
        if (!applied)
            return;
        if (prefab == null)
            return;
        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<Renderer>())
        {
            if (renderer == null)
                continue;
            var root = renderer.transform.root;
            if (root == null || !root.name.StartsWith(prefab.name, StringComparison.Ordinal) ||
                ((Vector2)root.position - position).sqrMagnitude > 4f)
                continue;
            MakeAlwaysBright(root.gameObject);
        }
    }

    internal static void ApplyBloodAt(Vector2 position)
    {
        if (!applied)
            return;
        
        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (renderer == null || !renderer.gameObject.name.StartsWith("Blood", StringComparison.Ordinal) || ((Vector2)renderer.transform.position - position).sqrMagnitude > 0.04f)
                continue;
            
            ApplyToNewSpriteRenderer(renderer);
        }
    }

    internal static void RegisterBloodProp(GameObject gameObject)
    {
        if (gameObject == null || (gameObject.name != "BloodOnWall" && gameObject.name != "BloodDrop") || gameObject.GetComponent<BlackoutBloodPropVisual>() != null)
            return;
        
        gameObject.AddComponent<BlackoutBloodPropVisual>();
    }

    private static void ApplyDismembermentEffectPrefabMaterials()
    {
        if (!applied)
            return;

        foreach (var path in dismembermentEffectPrefabPaths)
            ApplyToObject(Resources.Load<GameObject>(path));
    }

    internal static void MakeWeaponLaserBright(LineRenderer line)
    {
        if (!applied)
            return;
        var material = GetUnlitMaterial();
        if (line != null && material != null)
            line.sharedMaterial = material;
    }

    internal static void ApplyScarfMaterial(ScarfPhysics scarf)
    {
        if (!applied)
            return;
        
        var material = GetScarfLitMaterial();
        if (material == null)
            return;
        
        var line = scarf == null ? null : scarf.pointRenderer;
        if (line == null)
            return;
        
        if (!originalLineMaterials.ContainsKey(line))
            originalLineMaterials.Add(line, line.sharedMaterial);
        
        line.sharedMaterial = material;
    }


    private static void ApplyToNewParticleRenderer(ParticleSystemRenderer renderer)
    {
        if (!applied || renderer == null || renderer.GetComponentInParent<AlwaysBrightVisualMarker>() != null || renderer.GetComponentInParent<FireScript>() != null ||
            renderer.GetComponentInParent<RocketProjectile>() != null || originalParticleMaterials.ContainsKey(renderer))
            return;

        var template = GetLitMaterial();
        if (template == null)
            return;
        
        originalParticleMaterials.Add(renderer, renderer.sharedMaterial);
        var texture = GetMaterialTexture(renderer.sharedMaterial);
        texture ??= Texture2D.whiteTexture;
        
        if (!particleLitMaterials.TryGetValue(texture, out var material))
        {
            material = new Material(template) { mainTexture = texture };
            particleLitMaterials.Add(texture, material);
        }

        renderer.sharedMaterial = material;
    }

    private static Texture? GetMaterialTexture(Material material)
    {
        if (material == null)
            return null;
        
        if (material.mainTexture != null)
            return material.mainTexture;
        
        foreach (var property in material.GetTexturePropertyNames())
        {
            var texture = material.GetTexture(property);
            if (texture != null)
                return texture;
        }

        return null;
    }

    private static Material? GetScarfLitMaterial()
    {
        if (scarfLitMaterial != null)
            return scarfLitMaterial;
        
        var material = GetLitMaterial();
        if (material == null)
            return null;
        
        scarfLitMaterial = new Material(material) { mainTexture = Texture2D.whiteTexture };
        return scarfLitMaterial;
    }

    private static Material? GetUnlitMaterial()
    {
        if (unlitMaterial != null)
            return unlitMaterial;
        
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
       
        if (shader != null)
            unlitMaterial = new Material(shader);
       
        return unlitMaterial;
    }

    private static void BindSpriteTexture(SpriteRenderer renderer)
    {
        if (renderer == null || renderer.sprite == null || renderer.sprite.texture == null)
            return;
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetTexture("_MainTex", renderer.sprite.texture);
        renderer.SetPropertyBlock(block);
    }

    internal static bool IsVisibleInHeadlamp(BodyScript body) =>
        IsPositionIlluminated(body == null ? Vector2.zero : body.transform.position);

    internal static bool IsPositionIlluminated(Vector2 position)
    {
        if (!CanApplyBlackout())
            return true;

        var localBody = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;
        var lamp = localBody == null ? null : localBody.headTransform.GetComponentInChildren<Headlamp>(true);

        return lamp != null && lamp.Illuminates(position);
    }

    private static void PlayHeadlampSwitchSound()
    {
        if (headlampToggleSound == null)
            headlampToggleSound = Resources.Load<AudioClip>("Sounds/revolverRel5");

        if (headlampToggleSound != null)
            Sound.Play(headlampToggleSound, Vector2.zero, twoDimensional: true, pitchShift: false, pitch: 8f);
    }

    private static void HandleInput()
    {
        if (MultiplayerHud.IsTyping || Controls.IsTextInputSelected || LogicTickService.HudCapturesInput
            || !CanApplyBlackout() || !Input.GetKeyDown(Controls.keys[Controls.TOGGLE_HEADLAMP]))
            return;

        var body = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;
        var lamp = body == null ? null : body.headTransform.GetComponentInChildren<Headlamp>(true);

        if (lamp == null)
            return;

        var packet = new HeadlampPacket(MultiplayerSession.LocalPeerId, !lamp.Enabled, ++localSequence);
        Volatile.Read(ref headlampState).States[packet.OwnerId] = new HeadlampPacket(packet.OwnerId, packet.Enabled, packet.Sequence, MultiplayerSession.LocalSessionSequence);
        lamp.SetState(packet.Enabled, packet.Sequence);
        PlayHeadlampSwitchSound();
        MultiplayerSession.Send(packet);
    }

    internal static void ResetHeadlampState() => Volatile.Write(ref headlampState, new HeadlampState());

    internal static void EnqueueHeadlamp(HeadlampPacket packet) => Volatile.Read(ref headlampState).Incoming.Enqueue(packet);

    private static bool TryGetHeadlampState(ushort ownerId, PeerState? connection, out HeadlampPacket state)
    {
        var buffer = Volatile.Read(ref headlampState);
        if (!buffer.States.TryGetValue(ownerId, out state)) return false;
        if (ownerId == MultiplayerSession.LocalPeerId)
            return state.OwnerSession == MultiplayerSession.LocalSessionSequence && ReferenceEquals(buffer, Volatile.Read(ref headlampState));
        return MultiplayerSession.TryGetPeerSession(ownerId, out var current, out var session) &&
            ReferenceEquals(connection, current) && state.OwnerSession == session && ReferenceEquals(buffer, Volatile.Read(ref headlampState));
    }

    private static bool TryRememberHeadlamp(HeadlampState buffer, HeadlampPacket packet)
    {
        if (!MultiplayerSession.CanReceivePeerState(packet.OwnerId, packet.OwnerSession) ||
            !ReferenceEquals(buffer, Volatile.Read(ref headlampState))) return false;
        if (buffer.States.TryGetValue(packet.OwnerId, out var previous) &&
            previous.OwnerSession == packet.OwnerSession && previous.Sequence >= packet.Sequence)
            return false;
        buffer.States[packet.OwnerId] = packet;
        return true;
    }

    private static void ProcessHeadlampPackets()
    {
        var buffer = Volatile.Read(ref headlampState);
        while (buffer.Incoming.TryDequeue(out var packet))
        {
            if (!TryRememberHeadlamp(buffer, packet)) continue;
            if (MultiplayerSession.IsHost) MultiplayerSession.Send(packet);
            if (!NetworkAvatarManager.replicas.TryGetValue(packet.OwnerId, out var replica) || replica == null ||
                !TryGetHeadlampState(packet.OwnerId, replica.remotePeer, out var state))
                continue;

            var body = replica.remoteBody;
            var lamp = body == null ? null : body.headTransform.GetComponentInChildren<Headlamp>(true);
            if (lamp != null)
                lamp.SetState(state.Enabled, state.Sequence);
        }
    }

    private static void RegisterRespawnedLocalBody()
    {
        var body = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;
        if (body == null || body == localBodyWithHeadlamp)
            return;
        RegisterBody(body);
        if (body.headTransform != null && body.headTransform.GetComponentInChildren<Headlamp>(true) != null)
            localBodyWithHeadlamp = body;
    }

    private static void TickHeadlamps()
    {
        headlamps.RemoveWhere(lamp => lamp == null);

        foreach (var lamp in headlamps)
            lamp.Tick();

        if (!headlampRenderingSubscribed)
        {
            Camera.onPreCull += PrepareHeadlampRendering;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += PrepareHeadlampSrpRendering;
            headlampRenderingSubscribed = true;
        }
        ApplyLevitatorMaterials();
    }

    private static void ApplyLevitatorMaterials()
    {
        var localLevitator = PlayerScript.player == null ? null : PlayerScript.player.levitLine;
        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<LineRenderer>())
        {
            if (renderer == null || renderer != localLevitator &&
                renderer.gameObject.name.IndexOf("Levit", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            if (!originalLineMaterials.ContainsKey(renderer))
                originalLineMaterials.Add(renderer, renderer.sharedMaterial);

            if (levitatorMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default") ??
                             Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader != null)
                    levitatorMaterial = new Material(shader);
            }

            if (levitatorMaterial != null && renderer.sharedMaterial != levitatorMaterial)
                renderer.sharedMaterial = levitatorMaterial;
        }
    }

    private static void RestoreLights()
    {
        foreach (var pair in disabledLights)
            if (pair.Key != null)
                pair.Key.enabled = pair.Value;

        disabledLights.Clear();

        foreach (var pair in globalLightIntensities)
            if (pair.Key != null)
                pair.Key.intensity = pair.Value;
        globalLightIntensities.Clear();

        foreach (var pair in backgroundColors)
            if (pair.Key != null)
                pair.Key.backgroundColor = pair.Value;
        backgroundColors.Clear();

        appliedSceneHandle = int.MinValue;
        Volatile.Read(ref headlampState).States.Clear();
        headlamps.Clear();
        if (headlampRenderingSubscribed)
        {
            Camera.onPreCull -= PrepareHeadlampRendering;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= PrepareHeadlampSrpRendering;
            headlampRenderingSubscribed = false;
        }
        headlampRenderingFrame = -1;
        headlampCameraBounds.Clear();
        ReleaseHeadlampVisibility();
        restrictLightApplied = false;
        localBodyWithHeadlamp = null;
        RestoreMaterials();
        lampSprites.Clear();
        GraffitiSystem.SetBlackoutMaterials(false);
        chainlinkFenceCache.Clear();

        foreach (var lamp in UnityEngine.Object.FindObjectsOfType<Headlamp>())
            if (lamp != null)
                UnityEngine.Object.Destroy(lamp.gameObject);

        RemoveRestrictLightShadows();

        foreach (var fireLight in UnityEngine.Object.FindObjectsOfType<BlackoutFireLight>())
            if (fireLight != null)
                UnityEngine.Object.Destroy(fireLight.gameObject);
    }

    private static void RestoreMaterials()
    {
        foreach (var pair in originalMaterials)
            if (pair.Key != null)
                pair.Key.sharedMaterial = pair.Value;
        originalMaterials.Clear();
        foreach (var pair in lampSpriteProperties)
            if (pair.Key != null)
                pair.Key.SetPropertyBlock(pair.Value);
        lampSpriteProperties.Clear();

        foreach (var pair in originalParticleMaterials)
            if (pair.Key != null)
                pair.Key.sharedMaterial = pair.Value;
        originalParticleMaterials.Clear();

        foreach (var material in particleLitMaterials.Values)
            if (material != null)
                UnityEngine.Object.Destroy(material);
        particleLitMaterials.Clear();

        foreach (var pair in originalGroundMaterials)
            if (pair.Key != null)
                pair.Key.sharedMaterials = pair.Value;
        originalGroundMaterials.Clear();

        foreach (var pair in originalLineMaterials)
            if (pair.Key != null)
                pair.Key.sharedMaterial = pair.Value;
        originalLineMaterials.Clear();
        if (scarfLitMaterial != null)
            UnityEngine.Object.Destroy(scarfLitMaterial);
        scarfLitMaterial = null;
    }
}

internal sealed class Headlamp : MonoBehaviour
{
    private Light2D mainLight;
    private Light2D faceLight;
    private float transitionStarted;
    private float fromMain;
    private float fromFace;
    private uint sequence;
    private const int RestrictedBlockerLimit = 64;
    private const int RestrictedBlockerDataWidth = RestrictedBlockerLimit * 2;
    private readonly Collider2D[] blockingColliders = new Collider2D[64];
    private readonly Vector4[] blockerFirstPoints = new Vector4[RestrictedBlockerLimit];
    private readonly Vector4[] blockerSecondPoints = new Vector4[RestrictedBlockerLimit];
    private readonly float[] blockerDistances = new float[RestrictedBlockerLimit];
    private readonly bool[] blockerGround = new bool[RestrictedBlockerLimit];
    private int blockerCount;

    private static readonly Dictionary<Collider2D, SpriteRenderer> colliderVisuals =
        new Dictionary<Collider2D, SpriteRenderer>();

    internal bool Enabled { get; private set; } = true;

    internal void Configure(Light2D main, Light2D face)
    {
        mainLight = main;
        faceLight = face;
    }

    internal void SetState(bool enabled, uint newSequence)
    {
        if (newSequence <= sequence)
            return;
        sequence = newSequence;
        Enabled = enabled;
        transitionStarted = Time.unscaledTime;
        fromMain = mainLight == null ? 0f : mainLight.intensity;
        fromFace = faceLight == null ? 0f : faceLight.intensity;
    }

    internal void Tick()
    {
        var elapsed = Time.unscaledTime - transitionStarted;
        var target = Enabled ? TurnOnAnimation(elapsed) : Mathf.Lerp(fromMain, 0f, Mathf.Clamp01(elapsed / 0.05f));
        var faceTarget = Enabled ? target * 0.11666667f : Mathf.Lerp(fromFace, 0f, Mathf.Clamp01(elapsed / 0.05f));
        var useShader = BlackoutRule.UseHeadlampShader;

        if (mainLight != null)
        {
            mainLight.enabled = !useShader;
            mainLight.intensity = target;
            UpdateRestrictedShape();
        }

        if (faceLight != null)
        {
            faceLight.enabled = !useShader;
            faceLight.intensity = faceTarget;
        }
    }

    private void UpdateRestrictedShape()
    {
        if (mainLight == null)
            return;
        mainLight.shadowsEnabled = MultiplayerSession.RestrictLightEnabled;
        mainLight.shadowIntensity = MultiplayerSession.RestrictLightEnabled ? 1f : 0f;
        mainLight.lightType = Light2D.LightType.Point;
        mainLight.pointLightInnerAngle = MultiplayerSession.HeadlampAngle * (38f / 64f);
        mainLight.pointLightOuterAngle = MultiplayerSession.HeadlampAngle;
        mainLight.pointLightOuterRadius = MultiplayerSession.HeadlampRadius;
        blockerCount = 0;
        if (!MultiplayerSession.RestrictLightEnabled)
            return;
        var origin = (Vector2)mainLight.transform.position;
        var count = Physics2D.OverlapCircleNonAlloc(origin, mainLight.pointLightOuterRadius, blockingColliders);
        for (var index = 0; index < Mathf.Min(count, blockingColliders.Length); index++)
        {
            var collider = blockingColliders[index];
            if (collider == null || !collider.enabled || collider.isTrigger ||
                BlackoutRule.IsChainlinkFence(collider) ||
                collider.name.IndexOf("Lamp", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                collider.GetComponentInParent<BodyScript>() != null)
                continue;
            var ground = IsGroundCollider(collider);
            if (!ground && collider.GetComponentInParent<Renderer>() == null &&
                collider.GetComponentInChildren<Renderer>(true) == null)
                continue;
            var bounds = collider.bounds;
            if (!CanIlluminate(bounds) || (!ground && bounds.Contains(origin)))
                continue;
            if (ground)
            {
                if (AddGroundSegments(collider, origin))
                    continue;
            }

            GetColliderPoints(collider, bounds, out var firstPoints, out var secondPoints);
            AddBlocker(firstPoints, secondPoints, ((Vector2)bounds.ClosestPoint(origin) - origin).sqrMagnitude, false);
        }
    }

    private static bool IsGroundCollider(Collider2D collider) =>
        collider.gameObject.layer == LayerMask.NameToLayer("Ground") ||
        collider.name.StartsWith("GroundShape", StringComparison.OrdinalIgnoreCase);

    private bool AddGroundSegments(Collider2D collider, Vector2 origin)
    {
        var added = false;
        if (collider is PolygonCollider2D polygon)
        {
            for (var path = 0; path < 1; path++)
            {
                var points = polygon.GetPath(path);
                for (var point = 0; point < points.Length; point++)
                {
                    AddGroundSegment(polygon.transform.TransformPoint(points[point]),
                        polygon.transform.TransformPoint(points[(point + 1) % points.Length]), origin);
                    added = true;
                }
            }
        }
        else if (collider is EdgeCollider2D edge)
        {
            var points = edge.points;
            for (var point = 0; point + 1 < points.Length; point++)
            {
                AddGroundSegment(edge.transform.TransformPoint(points[point]),
                    edge.transform.TransformPoint(points[point + 1]), origin);
                added = true;
            }
        }

        return added;
    }

    private void AddGroundSegment(Vector2 start, Vector2 end, Vector2 origin)
    {
        var segment = end - start;
        var lengthSquared = segment.sqrMagnitude;
        if (lengthSquared < 0.000001f)
            return;
        var first = new Vector4(start.x, start.y, end.x, end.y);
        var second = new Vector4(end.x, end.y, start.x, start.y);
        var nearest = start + segment * Mathf.Clamp01(Vector2.Dot(origin - start, segment) / lengthSquared);
        AddBlocker(first, second, (nearest - origin).sqrMagnitude * 0.25f, true);
    }

    private void AddBlocker(Vector4 firstPoints, Vector4 secondPoints, float distance, bool ground)
    {
        for (var existing = 0; existing < blockerCount; existing++)
        {
            var sameDirection =
                (new Vector2(blockerFirstPoints[existing].x, blockerFirstPoints[existing].y) -
                 new Vector2(firstPoints.x, firstPoints.y)).sqrMagnitude < 0.000001f &&
                (new Vector2(blockerFirstPoints[existing].z, blockerFirstPoints[existing].w) -
                 new Vector2(firstPoints.z, firstPoints.w)).sqrMagnitude < 0.000001f;
            var reversed =
                (new Vector2(blockerFirstPoints[existing].x, blockerFirstPoints[existing].y) -
                 new Vector2(firstPoints.z, firstPoints.w)).sqrMagnitude < 0.000001f &&
                (new Vector2(blockerFirstPoints[existing].z, blockerFirstPoints[existing].w) -
                 new Vector2(firstPoints.x, firstPoints.y)).sqrMagnitude < 0.000001f;
            if (sameDirection || reversed)
                return;
        }

        var insert = blockerCount;
        while (insert > 0 && blockerDistances[insert - 1] > distance)
            insert--;
        if (insert >= RestrictedBlockerLimit)
            return;
        var last = Mathf.Min(blockerCount, RestrictedBlockerLimit - 1);
        for (var move = last; move > insert; move--)
        {
            blockerDistances[move] = blockerDistances[move - 1];
            blockerFirstPoints[move] = blockerFirstPoints[move - 1];
            blockerSecondPoints[move] = blockerSecondPoints[move - 1];
            blockerGround[move] = blockerGround[move - 1];
        }

        blockerDistances[insert] = distance;
        blockerFirstPoints[insert] = firstPoints;
        blockerSecondPoints[insert] = secondPoints;
        blockerGround[insert] = ground;
        blockerCount = Mathf.Min(blockerCount + 1, RestrictedBlockerLimit);
    }

    private static void GetColliderPoints(Collider2D collider, Bounds bounds, out Vector4 first, out Vector4 second)
    {
        var tileVisual = collider.name.IndexOf("Tile", System.StringComparison.OrdinalIgnoreCase) >= 0
            ? collider.GetComponent<SpriteRenderer>() ?? collider.GetComponentInParent<SpriteRenderer>() ??
            collider.GetComponentInChildren<SpriteRenderer>(true)
            : null;

        if (tileVisual != null && tileVisual.sprite != null)
        {
            var half = tileVisual.size * 0.5f;
            var center = (Vector2)tileVisual.sprite.bounds.center;
            var transform = tileVisual.transform;
            var bottomLeft = transform.TransformPoint(center + new Vector2(-half.x, -half.y));
            var topLeft = transform.TransformPoint(center + new Vector2(-half.x, half.y));
            var topRight = transform.TransformPoint(center + new Vector2(half.x, half.y));
            var bottomRight = transform.TransformPoint(center + new Vector2(half.x, -half.y));
            first = new Vector4(bottomLeft.x, bottomLeft.y, topLeft.x, topLeft.y);
            second = new Vector4(topRight.x, topRight.y, bottomRight.x, bottomRight.y);
            return;
        }

        if (collider is BoxCollider2D box)
        {
            var mesh = box.CreateMesh(true, true);
            var vertices = mesh == null ? null : mesh.vertices;
            if (vertices != null)
            {
                var points = new Vector2[4];
                var count = 0;

                foreach (var vertex in vertices)
                {
                    var point = (Vector2)vertex;
                    var duplicate = false;
                    for (var index = 0; index < count; index++)
                        if ((points[index] - point).sqrMagnitude < 0.000001f)
                            duplicate = true;
                    if (!duplicate && count < points.Length)
                        points[count++] = point;
                }

                if (count == 4)
                {
                    var center = (points[0] + points[1] + points[2] + points[3]) * 0.25f;
                    for (var index = 1; index < count; index++)
                    {
                        var point = points[index];
                        var angle = Mathf.Atan2(point.y - center.y, point.x - center.x);
                        var previous = index - 1;
                        while (previous >= 0 &&
                               Mathf.Atan2(points[previous].y - center.y, points[previous].x - center.x) > angle)
                        {
                            points[previous + 1] = points[previous];
                            previous--;
                        }

                        points[previous + 1] = point;
                    }

                    first = new Vector4(points[0].x, points[0].y, points[1].x, points[1].y);
                    second = new Vector4(points[2].x, points[2].y, points[3].x, points[3].y);
                    Destroy(mesh);
                    return;
                }
            }

            if (mesh != null)
                Destroy(mesh);
        }

        if (!colliderVisuals.TryGetValue(collider, out var visual) || visual == null)
        {
            var largestArea = 0f;
            foreach (var sprite in collider.GetComponentsInParent<SpriteRenderer>(true))
            {
                if (sprite == null || sprite.sprite == null)
                    continue;
                var area = sprite.bounds.size.sqrMagnitude;
                if (area <= largestArea)
                    continue;
                largestArea = area;
                visual = sprite;
            }

            foreach (var sprite in collider.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sprite == null || sprite.sprite == null)
                    continue;
                var area = sprite.bounds.size.sqrMagnitude;
                if (area <= largestArea)
                    continue;
                largestArea = area;
                visual = sprite;
            }

            if (visual != null)
                colliderVisuals[collider] = visual;
        }

        if (visual != null && visual.sprite != null)
        {
            var localBounds = visual.sprite.bounds;
            var transform = visual.transform;
            var bottomLeft = transform.TransformPoint(new Vector2(localBounds.min.x, localBounds.min.y));
            var topLeft = transform.TransformPoint(new Vector2(localBounds.min.x, localBounds.max.y));
            var topRight = transform.TransformPoint(new Vector2(localBounds.max.x, localBounds.max.y));
            var bottomRight = transform.TransformPoint(new Vector2(localBounds.max.x, localBounds.min.y));
            first = new Vector4(bottomLeft.x, bottomLeft.y, topLeft.x, topLeft.y);
            second = new Vector4(topRight.x, topRight.y, bottomRight.x, bottomRight.y);
            return;
        }

        first = new Vector4(bounds.min.x, bounds.min.y, bounds.min.x, bounds.max.y);
        second = new Vector4(bounds.max.x, bounds.max.y, bounds.max.x, bounds.min.y);
    }

    internal bool WriteShaderData(Vector4[] data, Vector4[] settings, Vector4[] faces, Color[] blockers,
        float[] blockerCounts, Color32[] groundBlockers, int index)
    {
        if (!Enabled || mainLight == null || mainLight.intensity <= 0.01f)
            return false;
        var direction = (Vector2)mainLight.transform.up;
        var position = (Vector2)mainLight.transform.position;
        data[index] = new Vector4(position.x, position.y, direction.x, direction.y);
        settings[index] = new Vector4(mainLight.intensity * 0.5f, mainLight.pointLightOuterRadius,
            mainLight.pointLightInnerAngle, mainLight.pointLightOuterAngle);
        var facePosition = faceLight == null ? position : (Vector2)faceLight.transform.position;
        faces[index] = new Vector4(facePosition.x, facePosition.y, faceLight == null ? 0f : faceLight.intensity * 0.5f,
            faceLight == null ? 0f : faceLight.pointLightOuterRadius);
        blockerCounts[index] = blockerCount;
        for (var blocker = 0; blocker < RestrictedBlockerLimit; blocker++)
        {
            var first = blocker < blockerCount ? blockerFirstPoints[blocker] : Vector4.zero;
            var second = blocker < blockerCount ? blockerSecondPoints[blocker] : Vector4.zero;
            blockers[index * RestrictedBlockerDataWidth + blocker * 2] = new Color(first.x, first.y, first.z, first.w);
            blockers[index * RestrictedBlockerDataWidth + blocker * 2 + 1] =
                new Color(second.x, second.y, second.z, second.w);
            groundBlockers[index * RestrictedBlockerLimit + blocker] =
                new Color32(blocker < blockerCount && blockerGround[blocker] ? (byte)255 : (byte)0, 0, 0, 255);
        }

        return true;
    }

    internal bool Illuminates(Vector2 position)
    {
        if (!Enabled || mainLight == null)
            return false;
        var offset = position - (Vector2)mainLight.transform.position;
        if (offset.sqrMagnitude > mainLight.pointLightOuterRadius * mainLight.pointLightOuterRadius || offset.sqrMagnitude < 0.01f)
            return offset.sqrMagnitude < 0.01f;
        return Vector2.Angle(mainLight.transform.up, offset) <= mainLight.pointLightOuterAngle * 0.5f;
    }

    internal bool CanIlluminate(Bounds bounds)
    {
        if (!Enabled || mainLight == null || mainLight.intensity <= 0.01f)
            return false;
        var origin = (Vector2)mainLight.transform.position;
        var center = (Vector2)bounds.center;
        var radius = ((Vector2)bounds.extents).magnitude;
        var offset = center - origin;
        var distance = offset.magnitude;
        if (distance - radius > mainLight.pointLightOuterRadius)
            return false;
        if (distance <= radius)
            return true;
        var padding = Mathf.Asin(Mathf.Min(1f, radius / distance)) * Mathf.Rad2Deg;
        return Vector2.Angle(mainLight.transform.up, offset) <= mainLight.pointLightOuterAngle * 0.5f + padding;
    }

    private float TurnOnAnimation(float elapsed)
    {
        var phase = ((sequence * 1103515245u + 12345u) & 255u) / 255f;
        if (elapsed < 0.025f)
            return 0.15f + phase * 0.2f;
        if (elapsed < 0.055f)
            return 1.4f + phase * 0.6f;
        if (elapsed < 0.085f)
            return 0.05f;
        if (elapsed < 0.125f)
            return 1f + phase;
        if (elapsed < 0.18f)
            return 0.35f + phase * 0.3f;
        return 2f;
    }
}

internal sealed class BlackoutFireLight : MonoBehaviour
{
}















internal sealed class BlackoutShadowCaster : MonoBehaviour;

internal sealed class AlwaysBrightVisualMarker : MonoBehaviour;

internal sealed class BlackoutBloodPropVisual : MonoBehaviour
{
    private void Start()
    {
        BlackoutRule.ApplyToObject(gameObject);
    }
}
