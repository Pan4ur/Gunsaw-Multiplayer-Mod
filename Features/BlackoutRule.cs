using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine.U2D;

internal static class BlackoutRule
{
    private const float BlackoutGlobalLightIntensity = 0.01f;
    private static readonly Dictionary<Light2D, bool> disabledLights = new();
    private static readonly HashSet<Light2D> pendingLights = [];
    private static readonly Dictionary<Light2D, (RestrictedHeadlampMesh Mesh, Transform Root)> retainedPointLights = new();
    private static readonly Dictionary<Light2D, (bool Enabled, float Intensity)> globalLightIntensities = new();
    private static readonly Dictionary<Camera, Color> backgroundColors = new();
    private static readonly Dictionary<SpriteRenderer, Material> originalMaterials = new();
    private static readonly HashSet<SpriteRenderer> lampSprites = [];
    private static readonly HashSet<Transform> levelLampRoots = [];
    private static readonly Dictionary<ParticleSystemRenderer, Material> originalParticleMaterials = new();
    private static readonly Dictionary<Texture, Material> particleLitMaterials = new();
    private static readonly Dictionary<SpriteShapeRenderer, Material[]> originalGroundMaterials = new();
    private static readonly List<Material> groundLitMaterials = new();
    private static readonly Dictionary<LineRenderer, Material> originalLineMaterials = new();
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
    private static bool headlampRenderingSubscribed;
    private static int headlampRenderingFrame = -1;
    private static Material levitatorMaterial;
    private static bool applied;
    private static int appliedSceneHandle = int.MinValue;
    private static uint localSequence;
    private static HeadlampState headlampState = new();
    private static readonly HashSet<Headlamp> headlamps = [];
    private static BodyScript localBodyWithHeadlamp;
    private static bool turnOffLampsApplied;
    private static AudioClip headlampToggleSound;

    private sealed class HeadlampState
    {
        internal readonly System.Collections.Concurrent.ConcurrentQueue<HeadlampPacket> Incoming = new();
        internal readonly Dictionary<ushort, HeadlampPacket> States = new();
    }

    internal static bool IsApplied => applied;
    internal static bool IsLightEnabledBeforeBlackout(Behaviour light) =>
        light.enabled || light is Light2D light2D && disabledLights.TryGetValue(light2D, out var previouslyEnabled) && previouslyEnabled;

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

        var sceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        if (!applied || sceneHandle != appliedSceneHandle || turnOffLampsApplied != ShouldTurnOffLamps)
        {
            if (appliedSceneHandle != sceneHandle)
                InvalidateScene();
            applied = true;
            appliedSceneHandle = sceneHandle;
            ApplyScene();
        }
        ProcessPendingLights();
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

    internal static void InvalidateScene()
    {
        appliedSceneHandle = int.MinValue;
        headlampRenderingFrame = -1;
        levelLampRoots.Clear();
        RestrictedHeadlampMesh.ClearGeometry();
    }

    internal static void RegisterLight(Light2D light)
    {
        if (applied && light != null)
            pendingLights.Add(light);
    }

    private static void ProcessPendingLights()
    {
        if (pendingLights.Count == 0)
            return;
        var lights = pendingLights.ToArray();
        pendingLights.Clear();
        foreach (var light in lights)
            ConfigureLight(light);
    }

    private static void ApplyScene()
    {
        turnOffLampsApplied = ShouldTurnOffLamps;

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
            ConfigureLight(light);

        GetLitMaterial();
        GraffitiSystem.SetBlackoutMaterials(true);
        ApplyDismembermentEffectPrefabMaterials();
        ApplyLitMaterials();
        foreach (var scarf in UnityEngine.Object.FindObjectsOfType<ScarfPhysics>())
            ApplyScarfMaterial(scarf);
    }

    private static void ConfigureLight(Light2D light)
    {
        if (light == null || IsLevelGlobalLight(light) || light.GetComponentInParent<Headlamp>() != null)
            return;

        var fire = light.GetComponentInParent<FireScript>();
        var lamp = GetLevelLampRoot(light);
        if (lamp != null)
        {
            levelLampRoots.Add(lamp.transform);
            foreach (var renderer in lamp.GetComponentsInChildren<SpriteRenderer>(true))
            {
                lampSprites.Add(renderer);
                if (!turnOffLampsApplied && originalMaterials.TryGetValue(renderer, out var original))
                {
                    renderer.sharedMaterial = original;
                    originalMaterials.Remove(renderer);
                }
                else if (turnOffLampsApplied)
                    ApplyToNewSpriteRenderer(renderer);
            }
        }

        if (fire != null || !turnOffLampsApplied && lamp != null)
        {
            if (disabledLights.TryGetValue(light, out var enabled))
            {
                disabledLights.Remove(light);
                light.enabled = enabled;
            }
            if (light.lightType == Light2D.LightType.Point && !retainedPointLights.ContainsKey(light))
                retainedPointLights.Add(light, (new RestrictedHeadlampMesh(), (lamp ?? (Component)fire).transform));
            return;
        }

        if (retainedPointLights.TryGetValue(light, out var retained))
        {
            retained.Mesh.Restore(light);
            retainedPointLights.Remove(light);
        }
        if (!disabledLights.ContainsKey(light))
            disabledLights.Add(light, light.enabled);
        light.enabled = false;
    }

    internal static bool IsTransparentScenery(Collider2D collider)
    {
        if (collider == null)
            return false;

        for (var current = collider == null ? null : collider.transform; current != null; current = current.parent)
        {
            var name = current.name;
            if (name.IndexOf("chainlink", StringComparison.OrdinalIgnoreCase) >= 0 ||
                MatchesPrefabName(name, "Ladder") || MatchesPrefabName(name, "LadderAlt") ||
                MatchesPrefabName(name, "OneWayPlatform"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesPrefabName(string name, string prefab) =>
        name.StartsWith(prefab, StringComparison.OrdinalIgnoreCase) &&
        (name.Length == prefab.Length || name[prefab.Length] == '(' ||
         name.Length > prefab.Length + 1 && name[prefab.Length] == ' ' && name[prefab.Length + 1] == '(');

    internal static IEnumerable<Transform> GetLevelLampRoots()
    {
        levelLampRoots.RemoveWhere(static root => root == null);
        return levelLampRoots;
    }

    private static void EnsureHeadlamp(BodyScript body)
    {
        var existing = body.headTransform.GetComponentInChildren<Headlamp>(true);
        if (existing != null)
        {
            headlamps.Add(existing);
            return;
        }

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

    private static void PrepareHeadlampSrpRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
    {
        if (!CanApplyBlackout())
            return;

        ProcessPendingLights();
        if (headlampRenderingFrame != Time.frameCount)
        {
            headlampRenderingFrame = Time.frameCount;
            if (MultiplayerSession.RestrictLightEnabled)
                RestrictedHeadlampMesh.BeginFrame();
            else
                RestrictedHeadlampMesh.ClearGeometry();
        }

        foreach (var lamp in headlamps)
            if (lamp != null && lamp.gameObject.activeInHierarchy)
                lamp.PrepareRendering();
        foreach (var pair in retainedPointLights)
            pair.Value.Mesh.Register(pair.Key, MultiplayerSession.RestrictLightEnabled, pair.Value.Root);
    }

    internal static Material GetLitMaterial()
    {
        if (litMaterial != null)
            return litMaterial;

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
                var replacement = new Material(material);
                groundLitMaterials.Add(replacement);
                renderer.sharedMaterial = replacement;
                continue;
            }

            var replacements = new Material[original.Length];
            for (var index = 0; index < replacements.Length; index++)
            {
                replacements[index] = new Material(material);
                groundLitMaterials.Add(replacements[index]);
            }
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
                globalLightIntensities.Add(light, (light.enabled, light.intensity));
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
        if (!applied || renderer == null || litMaterial == null || renderer.GetComponent<GraffitiMaterialMarker>() != null || renderer.GetComponentInParent<AlwaysBrightVisualMarker>() != null ||
            renderer.name.StartsWith("HotPlate", StringComparison.OrdinalIgnoreCase) || originalMaterials.ContainsKey(renderer))
            return;

        if (lampSprites.Contains(renderer))
        {
            if (!turnOffLampsApplied)
                return;

        }

        originalMaterials.Add(renderer, renderer.sharedMaterial);
        renderer.sharedMaterial = litMaterial;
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
        if (body == null || body.headTransform == null || body == localBodyWithHeadlamp &&
            body.headTransform.GetComponentInChildren<Headlamp>(true) != null)
            return;
        RegisterBody(body);
        if (body.headTransform != null && body.headTransform.GetComponentInChildren<Headlamp>(true) != null)
            localBodyWithHeadlamp = body;
    }

    private static void TickHeadlamps()
    {
        headlamps.RemoveWhere(lamp => lamp == null);
        foreach (var light in retainedPointLights.Keys.Where(light => light == null).ToArray())
        {
            retainedPointLights[light].Mesh.Restore(light);
            retainedPointLights.Remove(light);
        }

        foreach (var lamp in headlamps)
            lamp.Tick();

        if (!headlampRenderingSubscribed)
        {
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
        foreach (var pair in retainedPointLights)
            pair.Value.Mesh.Restore(pair.Key);
        retainedPointLights.Clear();

        foreach (var pair in globalLightIntensities)
            if (pair.Key != null)
            {
                pair.Key.intensity = pair.Value.Intensity;
                pair.Key.enabled = pair.Value.Enabled;
            }
        globalLightIntensities.Clear();
        pendingLights.Clear();

        foreach (var pair in backgroundColors)
            if (pair.Key != null)
                pair.Key.backgroundColor = pair.Value;
        backgroundColors.Clear();

        appliedSceneHandle = int.MinValue;
        Volatile.Read(ref headlampState).States.Clear();
        foreach (var lamp in headlamps)
            if (lamp != null)
            {
                lamp.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(lamp.gameObject);
            }
        headlamps.Clear();
        if (headlampRenderingSubscribed)
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= PrepareHeadlampSrpRendering;
            headlampRenderingSubscribed = false;
        }
        headlampRenderingFrame = -1;
        RestrictedHeadlampMesh.ClearGeometry();
        localBodyWithHeadlamp = null;
        RestoreMaterials();
        lampSprites.Clear();
        levelLampRoots.Clear();
        GraffitiSystem.SetBlackoutMaterials(false);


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
        foreach (var material in groundLitMaterials)
            if (material != null)
                UnityEngine.Object.Destroy(material);
        groundLitMaterials.Clear();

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
    private readonly RestrictedHeadlampMesh mainMesh = new();
    private readonly RestrictedHeadlampMesh faceMesh = new();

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
        if (mainLight != null)
        {
            mainLight.enabled = target > 0.001f;
            mainLight.intensity = target;
            mainLight.pointLightInnerAngle = MultiplayerSession.HeadlampAngle * (38f / 64f);
            mainLight.pointLightOuterAngle = MultiplayerSession.HeadlampAngle;
            mainLight.pointLightOuterRadius = MultiplayerSession.HeadlampRadius;
        }

        if (faceLight != null)
        {
            faceLight.enabled = faceTarget > 0.001f;
            faceLight.intensity = faceTarget;
        }
    }

    internal void PrepareRendering()
    {
        mainMesh.Register(mainLight, MultiplayerSession.RestrictLightEnabled);
        faceMesh.Register(faceLight, MultiplayerSession.RestrictLightEnabled);
    }

    private void OnDestroy()
    {
        mainMesh.Restore(mainLight);
        faceMesh.Restore(faceLight);
    }

    internal bool Illuminates(Vector2 position)
    {
        if (!Enabled || mainLight == null)
            return false;
        var origin = (Vector2)mainLight.transform.position;
        var offset = position - origin;
        if (offset.sqrMagnitude > mainLight.pointLightOuterRadius * mainLight.pointLightOuterRadius)
            return false;
        if (offset.sqrMagnitude >= 0.01f && Vector2.Angle(mainLight.transform.up, offset) > mainLight.pointLightOuterAngle * 0.5f)
            return false;
        return !MultiplayerSession.RestrictLightEnabled || RestrictedHeadlampMesh.HasLineOfSight(origin, position);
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















internal sealed class AlwaysBrightVisualMarker : MonoBehaviour;

internal sealed class BlackoutBloodPropVisual : MonoBehaviour
{
    private void Start()
    {
        BlackoutRule.ApplyToObject(gameObject);
    }
}
