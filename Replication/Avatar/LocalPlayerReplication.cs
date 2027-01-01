using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using static NetworkAvatarManager;
using static NetworkAvatarUtilities;

internal sealed partial class LocalPlayerReplication : NetworkAvatarReplication
{
    internal static string selectedCharacterPrefab = "";
    internal static string SelectedCharacterPrefab => string.IsNullOrEmpty(selectedCharacterPrefab) ? PlayerPrefs.GetString("charPrefab") : selectedCharacterPrefab;
    internal static float localRespawnProtectionUntil = -1f;
    private const float RespawnProtectionSeconds = 1.5f;
    internal static PlayerScript localPlayerInstance;
    internal static Transform localGlobalBody;
    private const float StateInterval = 1f / 10f;
    private const float VisualStateInterval = 0.3f;
    private const float FullVisualStateInterval = 5f;
    private float nextState;
    internal PlayerStatePacket? pendingStatePacket;
    internal PlayerSpecialLinesPacket? pendingSpecialLinesPacket;
    private bool specialLinesWereVisible;
    private PlayerVisualState lastSerializedVisualState;
    private float nextVisualState;
    private float nextFullVisualSnapshot;
    private string lastSerializedInventory = "";
    protected float nextFullInventory;
    internal float forceFullInventoryUntil;
    private VisualLayout localVisualLayout;

    internal static LocalPlayerReplication Instance { get; private set; }
    internal string localName;
    private BodyScript identityBody;
    private string identityCharacterName = "";
    private string identitySpeciesName = "";
    private string identityRootName = "";
    private string identityFallback = "";
    private string resolvedIdentityPrefab = "";
    private string? cachedCharacterPrefabPreference;
    internal float nextSnapshot;
    internal static byte PositionRevision { get; private set; }

    internal static void MarkPositionChanged() => PositionRevision = unchecked((byte)(PositionRevision + 1));

    internal static void RefreshSeasonalHatVisual()
    {
        if (Instance == null) return;
        if (Instance.localVisualLayout != null) Instance.localVisualLayout.NextValidation = 0f;
        Instance.nextVisualState = 0f;
    }

    internal ushort outgoingGrabPeerId;
    private GrabCommand incomingGrab;
    private float incomingGrabUntil;
    private ushort incomingGrabber, appliedGrabber;
    private BodyScript? grabbedBody;
    private float appliedGrabUntil;
    private BodyScript localVehicleBody;
    private VehicleBase localVehicle;
    private bool localVehicleLocked;
    private bool localVehicleWasSimulated;
    private RigidbodyInterpolation2D localVehicleInterpolation;
    private BodyScript startingLoadoutAppliedBody;
    private BodyScript startingAmmoAppliedBody;
    private BodyScript pendingRespawnLoadoutBody;
    private WeaponPreset? pendingRespawnStartingWeapon;
    private int localSpawnScene = int.MinValue;
    private Vector3 localSpawnPosition;
    private Vector3 localDeathPosition;
    private bool localWasAlive = true;
    private int remainingLives;
    private bool mapLives;
    private int livesRule = -1;
    private BodyScript dropWeaponBody;
    private bool originalDropWeapon;
    private GameManager swapManager;
    private int originalSwapAmount;
    public float respawnAt = -1f;
    internal bool localRespawnPending;
    private int localRespawnGeneration;
    public ushort spectatorPeerId;
    internal bool spectating;
    internal static bool IsSpectating => Instance != null && Instance.spectating && !Instance.CanRespawn;
    private readonly Queue<(PlayerDamageSample Sample, float Expires)> recentDamage = new();
    private BodyScript? damageBody;
    private int damageEpoch;
    private uint damageSequence;

    internal void RecordDamage(BodyScript body, float before, ushort attacker, string attackerName, string weapon, short limb)
    {
        if (!LogicTickService.NeedsPlayerDamage) return;
        var after = body.health;
        if (!(before > after) || Math.Abs(before) > 1000000f || Math.Abs(after) > 1000000f) return;
        RefreshDamageHistory(body);
        if (recentDamage.Count == PlayerDamageSample.Limit) recentDamage.Dequeue();
        var session = attacker == MultiplayerSession.LocalPeerId ? MultiplayerSession.LocalSessionSequence
            : MultiplayerSession.TryGetPeerSession(attacker, out _, out var peerSession) ? peerSession : 0;
        recentDamage.Enqueue((new PlayerDamageSample(++damageSequence, before, after, attacker,
            attackerName.Length <= 128 ? attackerName : "", weapon.Length <= 128 ? weapon : "", limb, session),
            Time.unscaledTime + 1f));
    }

    internal PlayerDamageSample[] DamageSamples(BodyScript body)
    {
        if (recentDamage.Count == 0) return [];
        RefreshDamageHistory(body);
        if (recentDamage.Count == 0) return [];
        var samples = new PlayerDamageSample[recentDamage.Count];
        var index = 0;
        foreach (var damage in recentDamage) samples[index++] = damage.Sample;
        return samples;
    }

    private void RefreshDamageHistory(BodyScript body)
    {
        var epoch = MultiplayerSession.CurrentSceneEpoch;
        if (body != damageBody || epoch != damageEpoch)
        {
            recentDamage.Clear();
            damageBody = body;
            damageEpoch = epoch;
        }
        while (recentDamage.Count > 0 && recentDamage.Peek().Expires < Time.unscaledTime) recentDamage.Dequeue();
    }

    internal PlayerSnapshotPacket Serialize(int sequence, BodyScript body)
    {
        var performanceStarted = MultiplayerPerformance.Start();
        var includeState = Time.unscaledTime >= nextState;
        if (includeState) nextState = Time.unscaledTime + StateInterval;
        pendingStatePacket = null;
        pendingSpecialLinesPacket = null;
        var visualState = default(PlayerVisualState);
        var includeVisualState = false;
        if (includeState)
        {
            localVisualLayout = GetVisualLayout(localVisualLayout, body.transform);
            visualState = SerializeVisualState(localVisualLayout);
            var visualChanged = !PlayerVisualState.Equals(lastSerializedVisualState, visualState);
            includeVisualState = Time.unscaledTime >= nextFullVisualSnapshot ||
                visualChanged && Time.unscaledTime >= nextVisualState;
            if (includeVisualState)
            {
                lastSerializedVisualState = visualState;
                nextVisualState = Time.unscaledTime + VisualStateInterval;
                nextFullVisualSnapshot = Time.unscaledTime + FullVisualStateInterval;
            }
        }
        {
            var vehicleId = body.inVehicle && body.curVehicle != null && GunsawMultiplayerPlugin.World != null
                ? GunsawMultiplayerPlugin.World.VehicleWireId(body.curVehicle) : 0UL;
            var inVehicle = vehicleId != 0UL;
            var isVehicleDriver = inVehicle && body.curVehicle.occupant == body;
            var isActive = body.transform.root.gameObject.activeInHierarchy;
            var headReferenceRotation = vehicleId != 0UL && body.curVehicle.mainPart != null &&
                body.curVehicle.mainPart.rb != null ? body.curVehicle.mainPart.transform.eulerAngles.z : body.transform.eulerAngles.z;
            var headRotation = body.headTransform == null ? 0f :
                Mathf.DeltaAngle(headReferenceRotation, body.headTransform.eulerAngles.z);
            var limbs = body.limbs ?? [];
            var limbStates = new PlayerSnapshotLimbState[limbs.Count];
            var limbIndex = 0;
            foreach (LimbScript limb in limbs)
            {
                var limbBody = limb.rb == null ? new PlayerSnapshotPose(0f, 0f, 0f) :
                    new PlayerSnapshotPose(limb.transform.position.x, limb.transform.position.y, limb.transform.eulerAngles.z);
                var dismembered = limb.dismembered;
                var burning = IsBurning(limb);
                limbStates[limbIndex++] = new PlayerSnapshotLimbState(limbBody, dismembered, burning);
            }
            var tailBases = GetNetworkTailBodies(body);
            var tailBaseStates = new PlayerSnapshotTailState[tailBases.Count];
            var tailBaseIndex = 0;
            foreach (Rigidbody2D tailBase in tailBases)
            {
                var tailBaseTransform = tailBase == null ? null : tailBase.transform;
                var tailBaseRotation = tailBaseTransform != null ? tailBaseTransform.eulerAngles.z : 0f;
                tailBaseStates[tailBaseIndex++] = CreateTailBaseState(body.transform, tailBaseTransform, tailBaseRotation);
            }
            var tails = body.tails;
            var tailStates = new PlayerSnapshotTailState[tails.Length];
            for (var tailIndex = 0; tailIndex < tails.Length; tailIndex++)
            {
                var tail = tails[tailIndex];
                var tailRotation = tail == null ? 0f : tail.eulerAngles.z;
                tailStates[tailIndex] = CreateTailBaseState(body.transform, tail, tailRotation);
            }

            var arms = body.Arms;
            var gunTransform = body.gunTransform;
            var gunAnimationTransform = body.gunAnimTransform;
            var armsTransform = arms == null ? new PlayerSnapshotPose(0f, 0f, 0f) : new PlayerSnapshotPose(arms.position.x, arms.position.y, arms.eulerAngles.z);
            var gunTransformState = gunTransform == null ? new PlayerSnapshotPose(0f, 0f, 0f) : new PlayerSnapshotPose(gunTransform.localPosition.x, gunTransform.localPosition.y, gunTransform.localEulerAngles.z);
            var gunAnimationTransformState = gunAnimationTransform == null ? new PlayerSnapshotPose(0f, 0f, 0f) : new PlayerSnapshotPose(gunAnimationTransform.localPosition.x, gunAnimationTransform.localPosition.y, gunAnimationTransform.localEulerAngles.z);
            var health = body.health;
            var isAlive = body.isAlive;
            var deathCause = DeathCauseFor(body);
            var stamina = body.stamina;
            var controlState = (byte)body.controlState;
            var canBeGrabbed = CanGrabOnlyState(body);
            var burnIntensity = body.burnIntensity;
            var hasNoLegs = body.noLegs;
            var isDecapitated = body.deHeaded;
            var weaponSlot = body.unarmed ? -1 : body.currentWeapon;
            var weaponAmmo = body.weapon == null ? 0 : body.weapon.ammo;
            var weapons = body.weapons ?? [];
            var inventoryIds = new ulong[weapons.Count];
            for (var index = 0; index < weapons.Count; index++)
            {
                var preset = weapons[index];
                inventoryIds[index] = NetworkWireId.FromString(preset == null ? "" : NetworkAvatarUtilities.SpriteId(preset.sprite));
            }
            var inventoryKey = string.Join("|", inventoryIds);
            var inventoryChanged = inventoryKey != lastSerializedInventory || Time.unscaledTime >= nextFullInventory || Time.unscaledTime < forceFullInventoryUntil;
            if (inventoryChanged && includeState)
            {
                lastSerializedInventory = inventoryKey;
                nextFullInventory = Time.unscaledTime + 1f;
            }
            var weaponLaserState = CreateWeaponLaserState(body.wepLaserLine);
            var player = PlayerScript.player;
            var levitatorLaserState = CreateWeaponLaserState(player == null ? null : player.levitLine);
            var crystalTongue = body.GetComponent<CrystalTongue>();
            var crystalTongueState = CreateWeaponLaserState(crystalTongue == null ? null : crystalTongue.line);
            var scarfState = CreateScarfState(body);
            var coreBody = body.rb == null ? new PlayerSnapshotPose(0f, 0f, 0f) :
                new PlayerSnapshotPose(body.transform.position.x, body.transform.position.y, body.transform.eulerAngles.z);
            var packetVisualState = includeVisualState ? CreatePacketVisualState(visualState) :
                (PlayerSnapshotVisualState?)null;
            if (includeState)
            {
                pendingStatePacket = new PlayerStatePacket(health, isAlive, stamina, controlState, canBeGrabbed,
                    burnIntensity, hasNoLegs, isDecapitated, weaponSlot, weaponAmmo, inventoryIds, inventoryChanged,
                    weaponLaserState, scarfState, includeVisualState, packetVisualState, deathCause,
                    body.susnessMult, body.characterScale, limbStates, tailBaseStates, tailStates, AppliedGrabber(body), player.observed,
                    MapReadableLives, LogicTickService.NeedsPlayerAim ? body.targetLookPos : (Vector2?)null,
                    MultiplayerSession.CurrentSceneEpoch, MultiplayerSession.IsHost || !LogicTickService.NeedsPlayerDamage ? null : DamageSamples(body),
                    !MultiplayerSession.IsHost && LogicTickService.NeedsPlayerMotion && body.rb != null
                        ? new PlayerMotionSample(body.transform.position, body.rb.velocity, body.transform.eulerAngles.z, body.rb.angularVelocity)
                        : (PlayerMotionSample?)null);
            }
            var specialLinesVisible = levitatorLaserState.Visible || crystalTongueState.Visible;
            if (specialLinesVisible || specialLinesWereVisible)
                pendingSpecialLinesPacket = new PlayerSpecialLinesPacket(levitatorLaserState, crystalTongueState);
            specialLinesWereVisible = specialLinesVisible;
            ulong mechanismId = 0;
            var mechanismOffset = Vector2.zero;
            var grounded = false;
            if (!inVehicle && !PlayerCarrySystem.IsLocalTarget && WorldReplication.Instance != null)
                WorldReplication.Instance.doors.TryGetPlayerSupport(body, out mechanismId, out mechanismOffset, out grounded);
            var disguisePose = PropHuntSystem.IsProp(body) ? body.GetComponent<PropHuntDisguise>()?.SnapshotPose : null;
            var snapshot = new PlayerSnapshotPacket(sequence, inVehicle, vehicleId, isVehicleDriver,
                (byte)body.CurrentState, body.isRight, isActive, headRotation, coreBody,
                armsTransform, gunTransformState, gunAnimationTransformState, limbStates, tailBaseStates, tailStates,
                disguisePose.HasValue ? PropHuntDisguise.FeetOffset(body) : float.NaN, disguisePose,
                mechanismId, mechanismOffset.x, mechanismOffset.y, grounded, PositionRevision);
            MultiplayerPerformance.AddAvatarSerialize(performanceStarted);
            return snapshot;
        }
    }

    private static PlayerVisualState SerializeVisualState(VisualLayout layout)
    {
        var renderers = layout == null || layout.Renderers == null
            ? new SpriteRenderer[0]
            : layout.Renderers;
        var rendererStates = new RendererVisualState[renderers.Length];
        for (var index = 0; index < renderers.Length; index++)
        {
            var renderer = renderers[index];
            var path = layout.RendererPaths != null && index < layout.RendererPaths.Length
                ? layout.RendererPaths[index] ?? ""
                : "";
            if (renderer != null && renderer.gameObject.name == DetachedSeasonalHatSlot)
                path = DetachedSeasonalHatPathPrefix + path;
            rendererStates[index] = renderer == null
                ? new RendererVisualState(path, false, Color.white, false, false)
                : new RendererVisualState(path, renderer.enabled && renderer.gameObject.activeInHierarchy,
                    renderer.color, renderer.flipX, renderer.flipY);
        }

        var lights = layout == null || layout.Lights == null ? new Component[0] : layout.Lights;
        var lightStates = new LightVisualState[lights.Length];
        for (var index = 0; index < lights.Length; index++)
        {
            var light = lights[index];
            var path = layout.LightPaths != null && index < layout.LightPaths.Length
                ? layout.LightPaths[index] ?? ""
                : "";
            if (light == null)
            {
                lightStates[index] = new LightVisualState(path, false, 0f, Color.white);
                continue;
            }
            var behaviour = light as Behaviour;
            var light2D = light as UnityEngine.Experimental.Rendering.Universal.Light2D;
            lightStates[index] = new LightVisualState(path,
                behaviour == null || behaviour.enabled && light.gameObject.activeInHierarchy,
                light2D == null ? 0f : light2D.intensity, light2D == null ? Color.white : light2D.color);
        }
        var expressions = layout == null || layout.Root == null
            ? Array.Empty<FacialExpression>() : layout.Root.GetComponentsInChildren<FacialExpression>(true);
        var expressionStates = new byte[expressions.Length];
        for (var index = 0; index < expressions.Length; index++)
            expressionStates[index] = FacialExpressionState(expressions[index]);
        return new PlayerVisualState(rendererStates, lightStates, expressionStates);
    }

    private static PlayerSnapshotVisualState CreatePacketVisualState(PlayerVisualState state)
    {
        var sourceRenderers = state == null || state.Renderers == null
            ? new RendererVisualState[0]
            : state.Renderers;
        var renderers = new PlayerSnapshotRendererState[sourceRenderers.Length];
        for (var index = 0; index < sourceRenderers.Length; index++)
        {
            var renderer = sourceRenderers[index];
            renderers[index] = new PlayerSnapshotRendererState(renderer.Path, renderer.Visible, (Color32) renderer.Color, renderer.FlipX, renderer.FlipY);
        }
        var sourceLights = state == null || state.Lights == null ? new LightVisualState[0] : state.Lights;
        var lights = new PlayerSnapshotLightState[sourceLights.Length];
        for (var index = 0; index < sourceLights.Length; index++)
        {
            var light = sourceLights[index];
            lights[index] = new PlayerSnapshotLightState(light.Path, light.Visible, light.Intensity, (Color32) light.Color);
        }
        return new PlayerSnapshotVisualState(renderers, lights, state == null ? Array.Empty<byte>() : state.FacialExpressions);
    }

    public static string ResolveCharacterPrefab(BodyScript body)
    {
        if (NetworkAvatarUtilities.IsCustomCharacterPath(body.speciesName)) return body.speciesName;

        var fallback = string.IsNullOrEmpty(selectedCharacterPrefab)
            ? PlayerPrefs.GetString("charPrefab")
            : selectedCharacterPrefab;
        var bestPath = "";
        var bestScore = -1;
        var currentRootName = NetworkAvatarUtilities.CleanCloneName(body.transform.root.name);

        var paths = new List<string>(knownCharacterPrefabs);
        if (!string.IsNullOrEmpty(fallback) && !paths.Contains(fallback)) paths.Add(fallback);
        foreach (var path in paths)
        {
            if (NetworkAvatarUtilities.IsCustomCharacterPath(path)) continue;
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) continue;
            var prefabBody = prefab.GetComponentInChildren<BodyScript>(true);
            if (prefabBody == null) continue;
            var score = path == fallback ? 1 : 0;
            if (prefabBody.characterName == body.characterName) score += 100;
            if (prefabBody.speciesName == body.speciesName) score += 10;
            if (NetworkAvatarUtilities.CleanCloneName(prefab.name) == currentRootName) score += 200;
            if (score <= bestScore) continue;
            bestScore = score;
            bestPath = path;
        }
        return string.IsNullOrEmpty(bestPath) ? fallback : bestPath;
    }

    internal string ResolveLocalCharacterPrefab(BodyScript body)
    {
        if (body == null) return "";
        if (IsProtogenBody(body)) return ProtogenPrefabPath;
        var fallback = string.IsNullOrEmpty(selectedCharacterPrefab)
            ? (cachedCharacterPrefabPreference ??= PlayerPrefs.GetString("charPrefab"))
            : selectedCharacterPrefab;
        var characterName = body.characterName ?? "";
        var speciesName = body.speciesName ?? "";
        var rootName = NetworkAvatarUtilities.CleanCloneName(body.transform.root.name);
        if (identityBody == body && identityCharacterName == characterName &&
            identitySpeciesName == speciesName && identityRootName == rootName &&
            identityFallback == fallback)
            return resolvedIdentityPrefab;
        identityBody = body;
        identityCharacterName = characterName;
        identitySpeciesName = speciesName;
        identityRootName = rootName;
        identityFallback = fallback;
        resolvedIdentityPrefab = ResolveCharacterPrefab(body);
        return resolvedIdentityPrefab;
    }

    private static bool IsProtogenBody(BodyScript body)
    {
        var root = body == null || body.transform.root == null ? "" :  NetworkAvatarUtilities.CleanCloneName(body.transform.root.name);
        return string.Equals(root, "RobotEnemy", StringComparison.OrdinalIgnoreCase) || string.Equals(body.characterName, "G4", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool BlockLocalRespawnDeath(BodyScript body)
    {
        if (!MultiplayerSession.IsInLobby || body == null || Time.unscaledTime >= localRespawnProtectionUntil) return false;
        var player = PlayerScript.player;
        if (player == null || player.bodyScript != body) return false;

        ReviveRespawnBody(body);
        return true;
    }

    internal static void ConsumeLocalDeathWeapon(BodyScript body, bool allWeapons)
    {
        var player = PlayerScript.player;
        if (!MultiplayerSession.IsInLobby || player == null || body == null || body.isAlive ||
            body != player.bodyScript) return;
        ClearDroppedWeapon(body, allWeapons);
    }

    internal static bool HandleClientRestart()
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return true;
        KillLocalPlayer(PlayerDeathCause.SelfKill);
        return false;
    }

    internal static bool KillLocalPlayer(PlayerDeathCause cause)
    {
        var player = PlayerScript.player;
        var body = player?.bodyScript;
        if (body == null || !body.isAlive) return false;
        RecordEnvironmentalDeathCause(body, cause);
        body.Death();
        return true;
    }

    internal static bool PrepareLocalPlayerUpdate(PlayerScript player)
    {
        if (player == null || player != PlayerScript.player || player.bodyScript == null)
            return false;

        if (Instance != null && Instance.localRespawnPending) return false;
        var body = player.bodyScript;
        if (!body.gameObject.activeInHierarchy || body.limbs == null || body.limbs.Count < 15 ||
            body.limbs[0] == null || body.limbs[11] == null || body.limbs[14] == null ||
            GameManager.main == null || ResourceManager.main == null || ScreenFXManager.main == null)
            return false;
        if (MultiplayerSession.IsInLobby)
        {
            if (Instance != null && Instance.dropWeaponBody != body)
            {
                Instance.dropWeaponBody = body;
                Instance.originalDropWeapon = body.dropWeapon;
            }
            body.dropWeapon = false;
        }

        var buttons = player.buttons;
        if (buttons != null)
            foreach (var button in buttons)
                if (button == null)
                {
                    player.buttons = null;
                    break;
                }
        return true;
    }

    internal static BodyScript SpectatorTargetBody()
    {
        if (Instance == null || !Instance.spectating || Instance.CanRespawn || Instance.spectatorPeerId == 0)
            return null;
        NetworkAvatarReplication replica;
        return NetworkAvatarManager.replicas.TryGetValue(Instance.spectatorPeerId, out replica) && replica != null ? replica.remoteBody : null;
    }

    internal static void ResetExhaustedLives()
    {
        exhaustedLivesLobbies.Remove(MultiplayerSession.LobbyId);
    }

    internal static bool TrySetRespawnCharacter(string character, out string characterName)
    {
        if (!TryResolveCharacterPrefab(character, out var prefabPath, out characterName)) return false;
        selectedCharacterPrefab = prefabPath;
        PlayerPrefs.SetString("charPrefab", prefabPath);
        return true;
    }

    internal void ReceivePlayerGrab(ushort senderId, PlayerGrabPacket packet)
    {
        if (PropHuntSystem.Enabled && !PropHuntSystem.IsHunter(senderId)) return;
        if (!MultiplayerSession.CanGrabPlayers || !packet.IsGrabbing || PlayerCarrySystem.CarrierOf(senderId) == MultiplayerSession.LocalPeerId)
        {
            if (incomingGrabber == senderId) incomingGrabUntil = 0f;
            if (appliedGrabber == senderId) appliedGrabUntil = 0f;
            return;
        }
        if (PropHuntSystem.Enabled && (packet.PartKind != 3 || !PropHuntSystem.CanUseGravity(NetworkAvatarManager.RemoteBodyForPeer(senderId)) ||
            !PropHuntSystem.CanBeGrabbed(PlayerScript.player?.bodyScript))) return;
        var command = new GrabCommand
        {
            Kind = packet.PartKind,
            Index = packet.PartIndex,
            Point = new Vector2(packet.PointX, packet.PointY),
            LocalPoint = new Vector2(packet.LocalPointX, packet.LocalPointY)
        };
        if (!NetworkAvatarUtilities.IsFinite(command.Point.x) || !NetworkAvatarUtilities.IsFinite(command.Point.y) ||
            !NetworkAvatarUtilities.IsFinite(command.LocalPoint.x) || !NetworkAvatarUtilities.IsFinite(command.LocalPoint.y)) return;
        incomingGrab = command;
        incomingGrabber = senderId;
        incomingGrabUntil = Time.unscaledTime + 0.15f;
        RecordGrabSource(PlayerScript.player?.bodyScript, NetworkAvatarManager.GetOrCreateReplica(senderId)?.remoteBody);
    }

    internal ushort AppliedGrabber(BodyScript body) =>
        grabbedBody == body && body.isAlive && Time.unscaledTime < appliedGrabUntil && MultiplayerSession.CanGrabPlayers
            ? appliedGrabber : (ushort)0;

    private void ApplyIncomingGrab()
    {
        if (Time.unscaledTime > incomingGrabUntil || !MultiplayerSession.CanGrabPlayers) return;
        var player = PlayerScript.player;
        var body = player?.bodyScript;
        if (body == null || !CanGrabBody(body, incomingGrabber))
        {
            incomingGrabUntil = 0f;
            if (appliedGrabber == incomingGrabber) appliedGrabUntil = 0f;
            return;
        }
        if (PropHuntSystem.Enabled && incomingGrab.Kind == 3)
        {
            var disguise = body.GetComponent<PropHuntDisguise>();
            if (disguise == null || !disguise.ApplyGravity(incomingGrab.Point, incomingGrab.LocalPoint)) return;
        }
        else
        {
            var rigidbody = ResolveLocalPart(body, incomingGrab.Kind, incomingGrab.Index);
            if (rigidbody == null || !rigidbody.simulated) return;
            var force = incomingGrab.Point - rigidbody.position;
            if (force.magnitude > 5f) force = force.normalized * 5f;
            rigidbody.AddForceAtPosition(force * 100f, rigidbody.transform.TransformPoint(incomingGrab.LocalPoint));
            rigidbody.angularVelocity *= 0.96f;
            if (force.magnitude > 2f && body.controlState == 0) body.EnterHalfControl();
        }
        grabbedBody = body;
        appliedGrabber = incomingGrabber;
        appliedGrabUntil = incomingGrabUntil;
    }

    private void UpdateLocalVehicleLock()
    {
        var player = PlayerScript.player;
        var body = player?.bodyScript;
        var vehicle = body != null && body.inVehicle ? body.curVehicle : null;

        var valid =
            MultiplayerSession.IsConnected &&
            !MultiplayerSession.IsHost &&
            body != null &&
            body.rb != null &&
            vehicle != null &&
            vehicle.mainPart != null &&
            vehicle.mainPart.rb != null;

        if (!valid)
        {
            RestoreLocalVehiclePhysics();
            return;
        }

        if (localVehicleLocked && (localVehicleBody != body || localVehicle != vehicle))
        {
            RestoreLocalVehiclePhysics();
        }

        if (!localVehicleLocked)
        {
            localVehicleBody = body;
            localVehicle = vehicle;
            localVehicleWasSimulated = body.rb.simulated;
            localVehicleInterpolation = body.rb.interpolation;
            localVehicleLocked = true;

            body.rb.velocity = Vector2.zero;
            body.rb.angularVelocity = 0f;
            body.rb.simulated = false;
            body.rb.interpolation = RigidbodyInterpolation2D.None;
        }

        var seat = KartPassengers.SeatPosition(vehicle, body);
        var angle = vehicle.mainPart.transform.eulerAngles.z;

        var position = body.transform.position;
        position.x = seat.x;
        position.y = seat.y;

        body.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));

        body.rb.position = seat;
        body.rb.rotation = angle;

        var vehicleRb = vehicle.mainPart.rb;
        var vehicleVelocity = vehicleRb.velocity;
        var world = WorldReplication.Instance;
        if (world != null && world.bodies.renderedVelocities.TryGetValue(vehicleRb, out var renderedVelocity))
            vehicleVelocity = renderedVelocity;

        body.rb.velocity = vehicleVelocity;
        body.rb.angularVelocity = vehicleRb.angularVelocity;
        body.lastMoveDir = vehicleVelocity;
    }

    internal void RestoreLocalVehiclePhysics()
    {
        if (!localVehicleLocked)
            return;

        if (localVehicleBody != null && localVehicleBody.rb != null)
        {
            var rb = localVehicleBody.rb;

            rb.position = localVehicleBody.transform.position;
            rb.rotation = localVehicleBody.transform.eulerAngles.z;

            if (localVehicle != null &&
                localVehicle.mainPart != null &&
                localVehicle.mainPart.rb != null)
            {
                rb.velocity = localVehicle.mainPart.rb.velocity;
                rb.angularVelocity = localVehicleBody.inVehicle ? localVehicle.mainPart.rb.angularVelocity : 0f;
            }

            rb.simulated = localVehicleWasSimulated;
            rb.interpolation = localVehicleInterpolation;
        }

        localVehicleBody = null;
        localVehicle = null;
        localVehicleLocked = false;
    }

    internal bool TryGetLocalSpawnPosition(out Vector3 position)
    {
        var body = PlayerScript.player?.bodyScript;
        if (body == null)
        {
            position = default(Vector3);
            return false;
        }
        var scene = SceneManager.GetActiveScene();
        if (localSpawnScene != scene.handle)
        {
            localSpawnScene = scene.handle;
            localSpawnPosition = body.transform.position;
        }
        position = localSpawnPosition;
        return true;
    }

    internal void UpdateLocalRespawn(PlayerScript player)
    {
        if (localRespawnPending) return;
        var body = player?.bodyScript;
        if (body == null) return;
        var scene = SceneManager.GetActiveScene();
        if (livesRule != MultiplayerSession.NumberOfLives)
        {
            livesRule = MultiplayerSession.NumberOfLives;
            if (!mapLives) remainingLives = exhaustedLivesLobbies.Contains(MultiplayerSession.LobbyId) ? 0 : livesRule;
        }
        if (scene.handle != localSpawnScene)
        {
            localSpawnScene = scene.handle;
            localSpawnPosition = body.transform.position;
            localDeathPosition = localSpawnPosition;
            localWasAlive = body.isAlive;
            respawnAt = -1f;
            ClearAutomaticRespawn();
            if (!mapLives)
                remainingLives = exhaustedLivesLobbies.Contains(MultiplayerSession.LobbyId) ? 0 : MultiplayerSession.NumberOfLives;
        }

        if (body.isAlive)
        {
            ClearAutomaticRespawn();
            localWasAlive = true;
            if (HasLimitedLives && remainingLives == 0)
            {
                localWasAlive = false;
                body.Death();
                return;
            }
            respawnAt = -1f;
            return;
        }

        if (localWasAlive)
        {
            ClearAutomaticRespawn();
            localWasAlive = false;
            localDeathPosition = body.transform.position;
            if (HasLimitedLives) remainingLives = Mathf.Max(0, remainingLives - 1);
            if (!mapLives && remainingLives == 0) exhaustedLivesLobbies.Add(MultiplayerSession.LobbyId);
            respawnAt = CanRespawn
                ? Time.unscaledTime + MultiplayerSession.RespawnTimeSeconds
                : -1f;
        }
        TeleportRespawnBodyToNpc(body);
        if (CanRespawn)
        {
            if (respawnAt >= 0f && Time.unscaledTime >= respawnAt)
                TryAutomaticRespawn(player, body);
        }
        else
        {
            if (swapManager != GameManager.main)
            {
                swapManager = GameManager.main;
                originalSwapAmount = swapManager.swapAmount;
            }
            GameManager.main.swapAmount = 0;
        }
    }

    private void TeleportRespawnBodyToNpc(BodyScript body)
    {
        if (MultiplayerSession.RespawnAtStart || MultiplayerSession.PvpEnabled || !CanRespawn ||
            respawnAt < 0f || body == null || body.isAlive || !Input.GetMouseButtonDown(0)) return;
        var camera = Camera.main;
        if (camera == null) return;
        var point = (Vector2) camera.ScreenToWorldPoint(Input.mousePosition);
        foreach (var collider in Physics2D.OverlapPointAll(point))
        {
            var npc = collider == null ? null : collider.GetComponentInParent<BodyScript>();
            if (npc == null || npc.isPlayer || !npc.gameObject.activeInHierarchy) continue;
            Vector3 position;
            if (!TryFindRespawnPositionNearBody(npc, body, out position)) return;
            var offset = position - body.transform.position;
            body.transform.root.position += offset;
            foreach (var rigidbody in body.GetComponentsInChildren<Rigidbody2D>(true))
            {
                if (rigidbody == null) continue;
                rigidbody.velocity = Vector2.zero;
                rigidbody.angularVelocity = 0f;
            }
            localDeathPosition = position;
            return;
        }
    }

    private bool HasLimitedLives => mapLives || MultiplayerSession.NumberOfLives > 0;
    private bool RespawnAllowed => MultiplayerSession.AllowRespawn && (!HasLimitedLives || remainingLives > 0);
    public bool CanRespawn => RespawnAllowed && cancelledAutoRespawnBody == null;

    internal static int MapReadableLives => Instance != null && Instance.HasLimitedLives ? Instance.remainingLives : -1;

    internal static bool SetLivesFromMap(BodyScript body, int count)
    {
        var replication = Instance;
        if (!MultiplayerSession.IsActive || replication == null || PlayerScript.player?.bodyScript != body)
            return false;
        replication.mapLives = true;
        replication.remainingLives = count;
        if (!body.isAlive && !replication.localWasAlive && replication.CanRespawn && replication.respawnAt < 0f)
            replication.respawnAt = Time.unscaledTime + MultiplayerSession.RespawnTimeSeconds;
        return true;
    }

    internal static void ClearMapLives()
    {
        var replication = Instance;
        if (replication == null || !replication.mapLives) return;
        replication.mapLives = false;
        replication.livesRule = -1;
    }

    internal void UpdateSpectator(PlayerScript player)
    {
        var body = player?.bodyScript;
        if (body == null) return;
        if (CanRespawn || body.isAlive)
        {
            if (spectating)
            {
                if (CameraFollow.cam != null) CameraFollow.cam.target = body.transform;
                RestoreSpectatorVisuals(player);
            }
            spectating = false;
            spectatorPeerId = 0;
            return;
        }

        var candidates = new List<NetworkAvatarReplication>();
        foreach (var pair in NetworkAvatarManager.replicas)
        {
            var replica = pair.Value;
            if (replica != null && replica.remoteBody != null && replica.remoteBody.isAlive)
                candidates.Add(replica);
        }
        candidates.Sort((left, right) => left.remotePeerId.CompareTo(right.remotePeerId));

        if (candidates.Count == 0)
        {
            spectating = true;
            spectatorPeerId = 0;
            if (CameraFollow.cam != null) CameraFollow.cam.target = body.transform;
            SuppressSpectatorDeathEffects(player);
            return;
        }

        var requestedChange = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) ||
            Input.GetKeyDown(KeyCode.Q) || GraffitiSystem.GameplayScrollDelta().y < 0f;
        var requestedNext = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ||
            Input.GetKeyDown(KeyCode.E) || GraffitiSystem.GameplayScrollDelta().y > 0f;
        var selectedIndex = -1;
        for (var index = 0; index < candidates.Count; index++)
            if (candidates[index].remotePeerId == spectatorPeerId)
            {
                selectedIndex = index;
                break;
            }
        if (selectedIndex < 0) selectedIndex = 0;
        if (requestedChange) selectedIndex = (selectedIndex + candidates.Count - 1) % candidates.Count;
        if (requestedNext) selectedIndex = (selectedIndex + 1) % candidates.Count;

        var target = candidates[selectedIndex];
        spectating = true;
        spectatorPeerId = target.remotePeerId;
        SuppressSpectatorDeathEffects(player);
        if (CameraFollow.cam != null && CameraFollow.cam.target != target.remoteBody.transform)
            CameraFollow.cam.target = target.remoteBody.transform;
    }

    internal static void SuppressSpectatorDeathEffects(PlayerScript player)
    {
        if (!MultiplayerSession.IsInLobby || player == null || player.bodyScript == null || player.bodyScript.isAlive) return;
        player.deathText.Let(it => it.SetActive(false));
        if (player.swapText != null && player.swapText.transform.parent != null)
            player.swapText.transform.parent.gameObject.SetActive(false);
        if (Instance == null || !Instance.spectating || Instance.CanRespawn) return;
        var target = SpectatorTargetBody();
        UpdateSpectatorHealthHud(player, target != null && target.isAlive ? target : player.bodyScript);
        player.deathNoise.Let(it => it.color = Color.clear);
        player.crosshair.Let(it => it.gameObject.SetActive(false));
        player.crossDot.Let(it => it.gameObject.SetActive(false));
        player.crossLine.Let(it => it.gameObject.SetActive(false));
        player.lungRect.Let(it => it.anchoredPosition = new Vector2(-300f, it.anchoredPosition.y));
        player.underwaterSource.Let(it => it.volume = 0f);
        player.maxFreq = 22000f;
        player.cutoffFreq = 22000f;
        if (ResourceManager.main != null && ResourceManager.main.mixer != null)
            ResourceManager.main.mixer.audioMixer.SetFloat("Cutoff", player.cutoffFreq);
        var screen = ScreenFXManager.main;
        if (screen == null) return;
        screen.targetVign = 0f;
        screen.vign.Let(it => it.intensity.value = 0f);
        screen.saturation = 0f;
        screen.targetBlur = 4f;
        screen.doFogBlur = true;
    }

    private static void UpdateSpectatorHealthHud(PlayerScript player, BodyScript body)
    {
        if (body == null || body.maxHealth <= 0f || float.IsNaN(body.maxHealth) || float.IsInfinity(body.maxHealth))
            return;

        var health = Mathf.Clamp01(body.health / body.maxHealth);
        var stamina = Mathf.Clamp01(body.stamina / body.maxHealth);
        var color = player.healthGradient.Evaluate(health);

        player.healthText.Let(it =>
        {
            it.text = health > 0f ? Mathf.Round(health * 100f) + "%" : "--";
            it.color = color;
        });

        player.staminaText.Let(it =>
        {
            it.text = stamina > 0f ? Mathf.Round(stamina * 100f) + "%" : "K/O";
            it.color = new Color(color.r, color.g, color.b, 0.5f);
        });

        player.heartBeatImg.Let(it => it.color = color);
        player.heartBeatBackground.Let(it => it.sprite = body.isAlive ? player.normalHeartBeatSprite : player.flatLine);

        player.statusText.Let(it =>
        {
            it.color = color;
            it.text = !body.isAlive ? "DECEASED" : body.stamina < 0f ? "KNOCKED OUT" : body.health < body.dyingStateTreshold ? "DOWNED" : "";
        });
    }

    private static void RestoreSpectatorVisuals(PlayerScript player)
    {
        var screen = ScreenFXManager.main;
        screen.Let(it => it.targetVign = 0.45f);
        if (player == null) return;
        UpdateSpectatorHealthHud(player, player.bodyScript);
        player.crosshair.Let(it => it.gameObject.SetActive(true));
        player.crossDot.Let(it => it.gameObject.SetActive(true));
        player.crossLine.Let(it => it.gameObject.SetActive(true));
    }

    internal static bool RespawnFromMap(BodyScript body, Vector2? position)
    {
        var replication = Instance;
        var player = PlayerScript.player;
        if (!MultiplayerSession.IsActive || replication == null || player == null || player.bodyScript != body
            || body.isAlive || replication.localWasAlive || !replication.RespawnAllowed
            || replication.localSpawnScene != body.gameObject.scene.handle || replication.localRespawnPending) return false;
        replication.RespawnLocalPlayer(player, body, position);
        return player.bodyScript != body;
    }

    internal static bool RestoreBodyFromMap(BodyScript body)
    {
        var replication = Instance;
        var player = PlayerScript.player;
        if (replication == null || player == null || player.bodyScript != body || !body.isAlive || body.inVehicle
            || replication.localRespawnPending || PlayerCarrySystem.IsLocalTarget || PlayerCarrySystem.IsLocalCarrier) return false;
        player.levit?.UnGrab();
        replication.RespawnLocalPlayer(player, body, body.transform.position, preserveInventory: true);
        return player.bodyScript != body;
    }

    internal static bool ChangeSpeciesFromMap(BodyScript body, string prefab)
    {
        var replication = Instance;
        var player = PlayerScript.player;
        if (replication == null || player == null || body == null || player.bodyScript != body || !body.isAlive || body.inVehicle || replication.localRespawnPending || PlayerCarrySystem.IsLocalTarget || PlayerCarrySystem.IsLocalCarrier)
            return false;

        if (string.Equals(replication.ResolveLocalCharacterPrefab(body), prefab, StringComparison.OrdinalIgnoreCase))
            return true;

        try
        {
            replication.ReplaceLocalBody(player, body, body.transform.position, preserveInventory: true, speciesPrefab: prefab);
        }
        finally
        {
            replication.localRespawnPending = false;
        }

        return player.bodyScript != body;
    }

    private void RespawnLocalPlayer(PlayerScript player, BodyScript oldBody, Vector2? scriptedPosition = null, bool preserveInventory = false) =>
        ReplaceLocalBody(player, oldBody, scriptedPosition, preserveInventory);

    private void ReplaceLocalBody(PlayerScript player, BodyScript oldBody, Vector2? scriptedPosition, bool preserveInventory, string? speciesPrefab = null)
    {
        if (localRespawnPending) return;
        var changingSpecies = speciesPrefab != null;
        localRespawnPending = true;
        var generation = ++localRespawnGeneration;
        if (!changingSpecies)
        {
            respawnAt = -1f;
            localRespawnProtectionUntil = Time.unscaledTime + RespawnProtectionSeconds;
        }
        var prefabPath = speciesPrefab ?? (preserveInventory ? ResolveLocalCharacterPrefab(oldBody)
            : AdvancedLogicPlayerActions.RespawnCharacterPrefab ?? SelectedCharacterPrefab);
        var prefab = string.IsNullOrEmpty(prefabPath) ? null : Resources.Load<GameObject>(prefabPath);
        if (prefab == null)
        {
            localRespawnPending = false;
            GunsawMultiplayerPlugin.LogInfo("Could not respawn player: character prefab is missing.");
            return;
        }
        EnsureRespawnWeaponSlots(oldBody);

        var position = scriptedPosition is Vector2 destination ? (Vector3)destination : ResolveRespawnPosition(oldBody);
        var source = prefab.GetComponentInChildren<BodyScript>(true);
        if (source == null)
        {
            NetworkAvatarUtilities.ReleaseCustomCharacterTemplate(prefabPath, prefab);
            localRespawnPending = false;
            GunsawMultiplayerPlugin.LogInfo("Could not replace player body: character body is invalid.");
            return;
        }
        var baseMaxHealth = source.health * 2f;
        var startingWeapon = source.desiredStartWep;
        GameObject avatar;
        try { avatar = Instantiate(prefab, position, Quaternion.identity); }
        finally { NetworkAvatarUtilities.ReleaseCustomCharacterTemplate(prefabPath, prefab); }

        foreach (var prefabPlayer in avatar.GetComponentsInChildren<PlayerScript>(true))
            DestroyImmediate(prefabPlayer);
        var newBody = avatar.GetComponentInChildren<BodyScript>();
        if (newBody == null)
        {
            Destroy(avatar);
            localRespawnPending = false;
            GunsawMultiplayerPlugin.LogInfo("Could not replace player body: character body is invalid.");
            return;
        }

        if (!changingSpecies) pendingRespawnStartingWeapon = startingWeapon;
        if (changingSpecies)
        {
            newBody.WakeUp();
            foreach (var manager in newBody.GetComponentsInChildren<DismemberManager>(true))
            {
                manager.currentDamage = 0f;
                manager.damageFall += 4f;
                manager.damageReq *= 1.8f;
            }
        }
        LobbyHealthRule.Apply(newBody, MultiplayerSession.HealthFactor, baseMaxHealth);
        if (!changingSpecies) ReviveRespawnBody(newBody);
        newBody.isPlayer = true;
        newBody.team = preserveInventory ? oldBody.team : "goodguys";
        newBody.crateDamage = true;
        newBody.healthRegen = newBody.regenOnSwap;
        LobbyRegenRule.Apply(newBody, MultiplayerSession.RegenFactor);
        if (!changingSpecies) LobbyHealthRule.RestoreFull(newBody);
        newBody.isWalking = false;
        newBody.EnterFullControl();
        foreach (var chatter in avatar.GetComponentsInChildren<Chatter>(true)) DestroyImmediate(chatter);
        foreach (var ai in avatar.GetComponentsInChildren<AIScript>(true)) DestroyImmediate(ai);
        if (newBody.limbs == null || newBody.limbs.Count == 0)
        {
            Destroy(avatar);
            localRespawnPending = false;
            GunsawMultiplayerPlugin.LogInfo("Could not respawn player: character has no initialized limbs.");
            return;
        }

        EnsureRespawnWeaponSlots(newBody);
        RestoreRespawnScarf(newBody);
        var levitator = newBody.gameObject.AddComponent<LevitatorScript>();
        levitator.levitMask = LayerMask.GetMask("Ground");
        levitator.grabMask = LayerMask.GetMask("Default", "Ground", "Entity", "EntityStand", "DropWeapon");
        levitator.rb = newBody.rb;
        levitator.refBody = newBody;
        var weaponBack = newBody.GetComponent<WeaponBackShow>();
        if (weaponBack != null) weaponBack.active = true;
        if (changingSpecies) player.levit?.UnGrab();
        TransferWeaponPickupPrompts(oldBody, newBody, player.transform);
        player.bodyScript = newBody;
        MarkPositionChanged();
        player.levit = levitator;
        player.enabled = true;
        localPlayerInstance = player;
        localGlobalBody = newBody.transform;
        RestoreLocalPlayerSingleton();
        localWasAlive = true;
        if (changingSpecies)
        {
            FinalizeLocalBody(newBody, oldBody, generation, preserveInventory, changingSpecies: true);
            nextSnapshot = 0f;
            return;
        }
        StartCoroutine(FinalizeLocalRespawn(newBody, oldBody, generation, preserveInventory));

        if (ScreenFXManager.main != null) ScreenFXManager.main.Teleported();

        Sound.Play(EmbeddedAudioLoader.RespawnSound, position, true, false);
    }

    private IEnumerator FinalizeLocalRespawn(BodyScript newBody, BodyScript oldBody, int generation, bool preserveInventory)
    {
        yield return null;
        FinalizeLocalBody(newBody, oldBody, generation, preserveInventory, changingSpecies: false);
    }

    private void FinalizeLocalBody(BodyScript newBody, BodyScript oldBody, int generation, bool preserveInventory, bool changingSpecies)
    {
        try
        {
            if (generation != localRespawnGeneration)
            {
                var current = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;
                if (newBody != null && newBody != current) Destroy(newBody.transform.root.gameObject);
                return;
            }
            if (newBody == null || newBody.limbs == null ||
                newBody.limbs.Count == 0) return;
            EnsureRespawnWeaponSlots(oldBody);
            EnsureRespawnWeaponSlots(newBody);

            if (localPlayerInstance == null) return;
            localPlayerInstance.bodyScript = newBody;
            localGlobalBody = newBody.transform;
            RestoreLocalPlayerSingleton();
            EnsurePlayerAmmoDisplaySlots(localPlayerInstance);

            if (!changingSpecies)
            {
                ReviveRespawnBody(newBody);
                LobbyRegenRule.Apply(newBody, MultiplayerSession.RegenFactor);
                LobbyHealthRule.RestoreFull(newBody);
                newBody.isPlayer = true;
                newBody.team = preserveInventory && oldBody != null ? oldBody.team : "goodguys";

                if (newBody.isInWater)
                    newBody.EnterHalfControl();
                else
                    newBody.EnterFullControl();
            }

            if (oldBody != null)
            {
                oldBody.OnWeaponChanged.RemoveListener(localPlayerInstance.BodyWeaponChanged);
                oldBody.OnDeath.RemoveListener(localPlayerInstance.OnDied);
                oldBody.OnAmmoChanged.RemoveListener(localPlayerInstance.BodyAmmoChanged);
            }
            newBody.OnWeaponChanged.AddListener(localPlayerInstance.BodyWeaponChanged);
            newBody.OnDeath.AddListener(localPlayerInstance.OnDied);
            newBody.OnAmmoChanged.AddListener(localPlayerInstance.BodyAmmoChanged);
            if (preserveInventory && oldBody != null)
            {
                newBody.weapons = new List<WeaponPreset>(oldBody.weapons);
                newBody.weaponAmmos = new List<int>(oldBody.weaponAmmos);
                newBody.ammoAmount = oldBody.ammoAmount == null ? new List<int>() : new List<int>(oldBody.ammoAmount);
                var slot = oldBody.currentWeapon;
                if (!oldBody.unarmed && slot >= 0 && slot < newBody.weapons.Count && newBody.weapons[slot] != null)
                {
                    if (oldBody.weapon != null) newBody.weaponAmmos[slot] = oldBody.weapon.ammo;
                    newBody.ChangeWeapon(slot);
                }
                else newBody.ChangeToUnarmed();
                startingLoadoutAppliedBody = newBody;
                startingAmmoAppliedBody = newBody;
                pendingRespawnStartingWeapon = null;
                forceFullInventoryUntil = Time.unscaledTime + 0.5f;
                nextFullInventory = 0f;
            }
            if (changingSpecies) TransferSpeciesState(oldBody, newBody);
            localPlayerInstance.BodyWeaponChanged();
            localPlayerInstance.BodyAmmoChanged();
            localPlayerInstance.curHealthShow = newBody.health;
            localPlayerInstance.curStaminaShow = newBody.stamina;
            if (changingSpecies)
            {
                BindSpeciesLimbDamageIndicators(localPlayerInstance, newBody);
            }
            else
            {
                RebindLimbDamageIndicators(localPlayerInstance, newBody, oldBody);
                localPlayerInstance.UnDie();
                localRespawnProtectionUntil = MultiplayerSession.IsInLobby ? Time.unscaledTime + RespawnProtectionSeconds : -1f;
            }
            pendingRespawnLoadoutBody = MultiplayerSession.IsInLobby && !preserveInventory ? newBody : null;
            if (CameraFollow.cam != null) CameraFollow.cam.target = newBody.transform;
            if (localPlayerInstance.bloodBars != null)
                localPlayerInstance.bloodBars.body = newBody;
        }
        finally
        {
            if (oldBody != null && oldBody.transform != null && newBody != null &&
                oldBody.transform.root != newBody.transform.root)
            {
                var previousAvatar = oldBody.transform.root.gameObject;
                if (changingSpecies) previousAvatar.SetActive(false);
                Destroy(previousAvatar);
            }
            localRespawnPending = false;
        }
    }

    private static void TransferWeaponPickupPrompts(BodyScript oldBody, BodyScript newBody, Transform player)
    {
        if (!oldBody.TryGetComponent<BodyWepPickup>(out var previous) || !newBody.TryGetComponent<BodyWepPickup>(out var replacement))
            return;

        var oldAvatar = oldBody.transform.root;
        if (previous.pickupSprite != null)
        {
            var prompt = previous.pickupSprite;
            previous.pickupSprite = null;
            replacement.pickupSprite = prompt;
            prompt.enabled = false;
            if (prompt.transform.IsChildOf(oldAvatar))
                prompt.transform.SetParent(player, true);
        }
        
        if (previous.outlineObj != null)
        {
            var outline = previous.outlineObj;
            previous.outlineObj = null;
            replacement.outlineObj = outline;
            outline.SetActive(false);
            if (outline.transform.IsChildOf(oldAvatar))
                outline.transform.SetParent(player, true);
        }
    }

    private static void TransferSpeciesState(BodyScript previous, BodyScript replacement)
    {
        var bodyTransform = replacement.transform;
        var avatar = bodyTransform.root;
        var rotation = previous.transform.rotation * Quaternion.Inverse(bodyTransform.rotation);
        avatar.SetPositionAndRotation(previous.transform.position + rotation * (avatar.position - bodyTransform.position),
            rotation * avatar.rotation);
        if (replacement.isRight != previous.isRight)
        {
            var tailOffsets = (replacement.tails ?? []).Where(tail => tail != null && !tail.IsChildOf(bodyTransform))
                .Select(tail => (Tail: tail, Offset: bodyTransform.InverseTransformPoint(tail.position))).ToArray();
            replacement.SwitchDir(true);
            foreach (var (tail, offset) in tailOffsets)
                tail.position = bodyTransform.TransformPoint(offset);
        }
        foreach (var tail in replacement.tails ?? [])
            if (tail != null && tail.TryGetComponent<CustJoint>(out var joint)
                && joint.enabled && joint.gameObject.activeInHierarchy && joint.rb == null)
                joint.Start();
        Physics2D.SyncTransforms();
        replacement.health = Mathf.Min(previous.health, replacement.maxHealth);
        replacement.stamina = Mathf.Min(previous.stamina, replacement.maxHealth);
        replacement.oxygen = previous.oxygen;
        replacement.CurrentState = previous.CurrentState;
        replacement.fireImmunityTime = previous.fireImmunityTime;
        replacement.isInWater = previous.isInWater;
        replacement.isWalking = previous.isWalking;
        if (previous.controlState == BodyScript.RagdollState.HalfControl) replacement.EnterHalfControl();
        else if (previous.controlState == BodyScript.RagdollState.NoControl) replacement.EnterNoControl();
        if (previous.rb != null)
        {
            var velocity = previous.rb.velocity;
            var difference = velocity - replacement.rb.velocity;
            if (AdvancedLogicUnityWorld.SetCharacterVelocity(replacement, velocity))
                foreach (var tail in GetNetworkTailBodies(replacement))
                    if (!tail.transform.IsChildOf(bodyTransform) && tail.simulated && tail.bodyType == RigidbodyType2D.Dynamic)
                        tail.velocity += difference;
            if (!replacement.rb.freezeRotation) replacement.rb.angularVelocity = previous.rb.angularVelocity;
        }
    }

    private static void BindSpeciesLimbDamageIndicators(PlayerScript player, BodyScript body)
    {
        int[] limbIndices = [0, 1, 2, 9];
        var managers = player.dismemberMananagers;
        if (managers != null)
            for (var slot = 0; slot < managers.Length; slot++)
            {
                var index = slot < limbIndices.Length ? limbIndices[slot] : -1;
                var limb = index >= 0 && index < body.limbs.Count ? body.limbs[index] : null;
                managers[slot] = limb != null ? limb.GetComponent<DismemberManager>() : null;
            }
        if (player.limbImages != null)
            foreach (var image in player.limbImages)
                if (image != null) image.color = Color.clear;
    }

    private static void RebindLimbDamageIndicators(PlayerScript player, BodyScript newBody, BodyScript oldBody)
    {
        if (player == null || newBody == null || player.dismemberMananagers == null) return;
        var managers = player.dismemberMananagers;
        var fallback = newBody.GetComponentsInChildren<DismemberManager>(true);
        var fallbackIndex = 0;
        for (var slot = 0; slot < managers.Length; slot++)
        {
            DismemberManager rebound = null;
            var previous = managers[slot];
            if (previous != null && oldBody != null && oldBody.limbs != null && newBody.limbs != null)
            {
                var limbIndex = oldBody.limbs.IndexOf(previous.GetComponent<LimbScript>());
                if (limbIndex >= 0 && limbIndex < newBody.limbs.Count && newBody.limbs[limbIndex] != null)
                    rebound = newBody.limbs[limbIndex].GetComponent<DismemberManager>();
            }
            if (rebound == null && fallbackIndex < fallback.Length) rebound = fallback[fallbackIndex++];
            managers[slot] = rebound;
        }
    }

    private static void RestoreRespawnScarf(BodyScript body)
    {
        if (body == null || body.limbs == null || body.limbs.Count < 2 || body.limbs[1] == null) return;
        RemoveReplicaScarfArtifacts(body.transform.root.gameObject);
        PlayerScript.AddScarfToCreature(body);
        var neck = body.limbs[1];
        var neckRenderer = neck.GetComponent<SpriteRenderer>();
        var sprite = Resources.Load<Sprite>("scarfImage");
        if (neckRenderer == null || sprite == null) return;
        var hold = new GameObject("ScarfHold", typeof(SpriteRenderer));
        var renderer = hold.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.material = body.limbMat;
        renderer.color = Color.HSVToRGB(PlayerPrefs.GetFloat("scStHue"),
            PlayerPrefs.GetFloat("scStSat"), PlayerPrefs.GetFloat("scStVal"));
        renderer.sortingOrder = neckRenderer.sortingOrder + 1;
        renderer.sortingLayerName = neckRenderer.sortingLayerName;
        hold.transform.SetParent(neck.transform);
        hold.transform.localPosition = Vector3.zero;
        hold.transform.localRotation = Quaternion.identity;
        hold.transform.localScale = Vector3.one;
    }

    private Vector3 ResolveRespawnPosition(BodyScript oldBody)
    {
        Vector3 spawnPoint;
        if (MultiplayerSession.RespawnAtStart &&
            CustomLevelSpawnSelection.TryGetRandomSpawnPosition(out spawnPoint))
        {
            if (!IsRespawnPositionBlocked(spawnPoint, oldBody)) return spawnPoint;
            for (var index = 0; index < 8; index++)
            {
                var angle = index * Mathf.PI * 0.25f;
                var offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 2.5f;
                if (!IsRespawnPositionBlocked(spawnPoint + offset, oldBody)) return spawnPoint + offset;
            }
        }
        var candidate = MultiplayerSession.RespawnAtStart
            ? localSpawnPosition
            : (oldBody == null ? localDeathPosition : oldBody.transform.position);
        if (!IsRespawnPositionBlocked(candidate, oldBody)) return candidate;
        if (!MultiplayerSession.RespawnAtStart &&
            TryFindRespawnPositionNearPlayer(oldBody, out candidate)) return candidate;
        if (!IsRespawnPositionBlocked(localSpawnPosition, oldBody)) return localSpawnPosition;
        for (var index = 0; index < 8; index++)
        {
            var angle = index * Mathf.PI * 0.25f;
            var offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 2.5f;
            if (!IsRespawnPositionBlocked(localSpawnPosition + offset, oldBody))
                return localSpawnPosition + offset;
        }
        return localSpawnPosition;
    }

    private static bool TryFindRespawnPositionNearPlayer(BodyScript oldBody, out Vector3 position)
    {
        foreach (var player in FindObjectsOfType<BodyScript>())
        {
            if (player == null || player == oldBody || !player.isPlayer || !player.isAlive ||
                !player.gameObject.activeInHierarchy) continue;
            if (TryFindRespawnPositionNearBody(player, oldBody, out position)) return true;
        }
        position = default(Vector3);
        return false;
    }

    private static bool TryFindRespawnPositionNearBody(BodyScript target, BodyScript oldBody, out Vector3 position)
    {
        if (target != null)
            for (var index = 0; index < 8; index++)
            {
                var angle = index * Mathf.PI * 0.25f;
                var offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 2.5f;
                var candidate = target.transform.position + offset;
                if (!IsRespawnPositionBlocked(candidate, oldBody))
                {
                    position = candidate;
                    return true;
                }
            }
        position = default(Vector3);
        return false;
    }

    private static bool IsRespawnPositionBlocked(Vector3 position, BodyScript oldBody)
    {
        // test anti nugget
        foreach (var collider in Physics2D.OverlapPointAll(position + Vector3.up * 0.01f))
        {
            if (collider == null || collider.isTrigger) continue;
            if (oldBody != null && collider.transform.IsChildOf(oldBody.transform.root)) continue;
            return true;
        }
        return false;
    }

    internal static void ReviveRespawnBody(BodyScript body)
    {
        if (body == null) return;
        ResetDeathAttribution(body);
        body.CurrentState = 0;
        body.controlState = BodyScript.RagdollState.FullControl;
        body.isAlive = true;
        body.WakeUp();
        LobbyHealthRule.RestoreFull(body);
        body.isAlive = true;

        foreach (var limb in body.limbs)
        {
            if (limb == null || limb.passer == null || limb.passer.relevantDismember == null)
                continue;

            var manager = limb.passer.relevantDismember;
                                        // Expie
            manager.currentDamage = 0f; // 0 0
            manager.damageFall += 4f;   // 0 4
            manager.damageFall *= 1.8f; // 33 59.4
        }
    }

    internal static void EnsureRespawnWeaponSlots(BodyScript body)
    {
        if (body == null) return;

        if (body.weapons == null) body.weapons = new List<WeaponPreset>();
        while (body.weapons.Count < 3) body.weapons.Add(null);

        if (body.weaponAmmos == null) body.weaponAmmos = new List<int>();
        while (body.weaponAmmos.Count < body.weapons.Count) body.weaponAmmos.Add(0);

        if (body.currentWeapon < 0 || body.currentWeapon >= body.weapons.Count)
            body.currentWeapon = 0;
    }

    internal static void ApplyLobbyLoadout(BodyScript body, string rule)
    {
        if (body == null || string.Equals((rule ?? "").Trim(), "Default", StringComparison.OrdinalIgnoreCase)) return;
        EnsureRespawnWeaponSlots(body);
        var values = LobbyWeaponRules.Split(rule);
        var firstWeapon = -1;
        for (var slot = 0; slot < 3; slot++)
        {
            var value = slot < values.Count ? values[slot].Trim() : "None";
            if (string.Equals(value, "Default", StringComparison.OrdinalIgnoreCase))
            {
                if (body.weapons[slot] != null && firstWeapon < 0) firstWeapon = slot;
                continue;
            }
            if (string.Equals(value, "None", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(value))
            {
                body.weapons[slot] = null;
                body.weaponAmmos[slot] = 0;
                continue;
            }
            var preset = FindLobbyWeaponPreset(value);
            body.weapons[slot] = preset;
            body.weaponAmmos[slot] = preset == null ? 0 : preset.magSize;
            if (preset != null && firstWeapon < 0) firstWeapon = slot;
        }
        if (firstWeapon >= 0)
        {
            body.currentWeapon = firstWeapon;
            body.ChangeWeapon(firstWeapon);
        }
        else body.ChangeToUnarmed();
    }

    internal void ApplyStartingLobbyLoadout(BodyScript body)
    {
        if (body == null || body == startingLoadoutAppliedBody || localRespawnPending) return;
        if (MultiplayerSession.GunGameEnabled)
        {
            startingLoadoutAppliedBody = body;
            return;
        }
        var rule = MultiplayerSession.StartingWeapon;
        if (string.Equals((rule ?? "").Trim(), "Default", StringComparison.OrdinalIgnoreCase)) return;
        ApplyLobbyLoadout(body, rule);
        startingLoadoutAppliedBody = body;
    }

    internal void ApplyPendingRespawnLobbyLoadout(BodyScript body)
    {
        if (body == null || body != pendingRespawnLoadoutBody || !body.isAlive) return;
        if (MultiplayerSession.GunGameEnabled)
        {
            pendingRespawnLoadoutBody = null;
            pendingRespawnStartingWeapon = null;
            startingLoadoutAppliedBody = body;
            startingAmmoAppliedBody = body;
            return;
        }
        var rule = MultiplayerSession.RespawnWeapon;
        if (string.Equals((rule ?? "").Trim(), "Default", StringComparison.OrdinalIgnoreCase))
            ApplyDefaultLobbyLoadout(body, pendingRespawnStartingWeapon);
        else ApplyLobbyLoadout(body, rule);
        LobbyAmmoRules.Apply(body, MultiplayerSession.RespawnAmmo);
        startingLoadoutAppliedBody = body;
        startingAmmoAppliedBody = body;
        pendingRespawnLoadoutBody = null;
        pendingRespawnStartingWeapon = null;
        forceFullInventoryUntil = Time.unscaledTime + 0.5f;
        nextFullInventory = 0f;
        nextSnapshot = 0f;
    }

    private static void ApplyDefaultLobbyLoadout(BodyScript body, WeaponPreset? startingWeapon)
    {
        if (body == null) return;
        EnsureRespawnWeaponSlots(body);
        var preset = body.desiredStartWep ?? startingWeapon;
        if (preset != null && preset.slot >= 0 && preset.slot < 3)
        {
            for (var slot = 0; slot < 3; slot++)
            {
                body.weapons[slot] = null;
                body.weaponAmmos[slot] = 0;
            }
            body.weapons[preset.slot] = preset;
            body.weaponAmmos[preset.slot] = preset.magSize;
            body.currentWeapon = preset.slot;
            body.ChangeWeapon(preset.slot);
            return;
        }
        ApplyLobbyLoadout(body, "None;None;None");
    }

    internal void ApplyStartingLobbyAmmo(BodyScript body)
    {
        if (body == null || body == startingAmmoAppliedBody || !MultiplayerSession.LobbySettingsReceived) return;
        LobbyAmmoRules.Apply(body, MultiplayerSession.StartingAmmo);
        startingAmmoAppliedBody = body;
    }

    private static WeaponPreset FindLobbyWeaponPreset(string value)
    {
        if (!LobbyWeaponRules.TryParseRandom(value, out var include, out var names)) return FindWeaponPresetByName(value);
        var candidates = new List<WeaponPreset>();
        foreach (var preset in Resources.FindObjectsOfTypeAll<WeaponPreset>())
        {
            if (preset == null || preset.sprite == null) continue;
            var listed = false;
            foreach (var name in names)
            {
                if (string.Equals(preset.name, name, StringComparison.OrdinalIgnoreCase))
                {
                    listed = true;
                    break;
                }
            }
            if ((include && names.Count > 0 && !listed) || (!include && listed)) continue;
            candidates.Add(preset);
        }
        return candidates.Count == 0 ? null : candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    private static WeaponPreset FindWeaponPresetByName(string name)
    {
        foreach (var preset in Resources.FindObjectsOfTypeAll<WeaponPreset>())
            if (preset != null && preset.sprite != null && string.Equals(preset.name, name, StringComparison.OrdinalIgnoreCase))
                return preset;
        return null;
    }

    internal static void EnsurePlayerAmmoDisplaySlots(PlayerScript player)
    {
        if (player == null || player.bodyScript == null) return;
        var ammoTexts = player.ammoTexts;
        var required = ammoTexts == null ? 0 : ammoTexts.Count;
        if (required <= 0) return;
        if (player.bodyScript.ammoAmount == null)
            player.bodyScript.ammoAmount = new List<int>();
        while (player.bodyScript.ammoAmount.Count < required)
            player.bodyScript.ammoAmount.Add(0);
    }

    internal static bool PrepareWeaponReload(WeaponScript weapon)
    {
        if (weapon == null || weapon.stats == null || weapon.body == null) return false;

        var body = weapon.body;
        var ammoType = weapon.stats.ammoType;
        if (ammoType < 0) return false;
        if (body.ammoAmount == null) body.ammoAmount = new List<int>();
        while (body.ammoAmount.Count <= ammoType) body.ammoAmount.Add(0);

        var slot = body.currentWeapon;
        if (slot < 0) return false;
        body.weaponAmmos ??= [];
        while (body.weaponAmmos.Count <= slot) body.weaponAmmos.Add(0);

        if (!weapon.stats.hasSpecialReload) return true;
        if (weapon.stats.specialAnims == null) return false;
        var animationIndex = body.ammoAmount[ammoType] < weapon.stats.magSize &&
            body.ammoAmount[ammoType] < weapon.stats.magSize - weapon.ammo
            ? weapon.stats.magSize - body.ammoAmount[ammoType]
            : weapon.ammo;
        return animationIndex >= 0 && animationIndex < weapon.stats.specialAnims.Length;
    }

    internal static void EnsureLocalPlayerSingleton()
    {
        if (localPlayerInstance != null && localPlayerInstance.bodyScript != null &&
            localPlayerInstance.gameObject.activeInHierarchy)
        {
            localGlobalBody = localPlayerInstance.bodyScript.transform;
            RestoreLocalPlayerSingleton();
            return;
        }

        var current = PlayerScript.player;
        if (current != null && current.bodyScript != null)
        {
            localPlayerInstance = current;
            if (PlayerScript.globalBody == null)
                localGlobalBody = current.bodyScript.transform;
            RestoreLocalPlayerSingleton();
            return;
        }

        if (SceneManager.GetActiveScene().name == "LevelEditor") return;

        foreach (var candidate in FindObjectsOfType<PlayerScript>())
        {
            if (candidate == null || candidate.bodyScript == null ||
                !candidate.bodyScript.isPlayer) continue;
            localPlayerInstance = candidate;
            localGlobalBody = candidate.bodyScript.transform;
            RestoreLocalPlayerSingleton();
            return;
        }
    }

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    internal void Configure(string name)
    {
        localName = string.IsNullOrEmpty(name) ? "Player" : name;
    }

    private void Update()
    {
        if (MultiplayerSession.IsActive) return;
        if (dropWeaponBody != null) dropWeaponBody.dropWeapon = originalDropWeapon;
        dropWeaponBody = null;
        if (swapManager != null) swapManager.swapAmount = originalSwapAmount;
        swapManager = null;
        if (spectating)
        {
            var player = PlayerScript.player;
            RestoreSpectatorVisuals(player);
            if (player != null && player.bodyScript != null)
            {
                if (CameraFollow.cam != null) CameraFollow.cam.target = player.bodyScript.transform;
                if (!player.bodyScript.isAlive && player.deathText != null) player.deathText.SetActive(true);
            }
        }
        spectating = false;
        spectatorPeerId = 0;
        respawnAt = -1f;
        ClearAutomaticRespawn();
        localRespawnProtectionUntil = -1f;
        startingLoadoutAppliedBody = null;
        startingAmmoAppliedBody = null;
        pendingRespawnLoadoutBody = null;
        pendingRespawnStartingWeapon = null;
        localSpawnScene = int.MinValue;
        livesRule = -1;
    }

    protected override void LateUpdate()
    {
        UpdateLocalVehicleLock();
        PlayerEmotes.ApplyLocalPose();
        if (!MultiplayerSession.IsConnected || HeadlessLobbyService.IsHeadlessServer || Time.unscaledTime < nextSnapshot) return;
        var player = PlayerScript.player;
        if (player == null || player.bodyScript == null) return;
        nextSnapshot = Time.unscaledTime + SnapshotInterval;
        MultiplayerSession.Send(Serialize(PacketSequences.NextPlayerSnapshot(), player.bodyScript));
        if (pendingStatePacket.HasValue)
            MultiplayerSession.Send(pendingStatePacket.Value);
        if (pendingSpecialLinesPacket.HasValue)
            MultiplayerSession.Send(pendingSpecialLinesPacket.Value);
    }

    protected override void FixedUpdate() => ApplyIncomingGrab();
    
    internal static void RestoreCharacterSelection()
    {
        if (!string.IsNullOrEmpty(selectedCharacterPrefab))
            PlayerPrefs.SetString("charPrefab", selectedCharacterPrefab);
    }

    protected override void OnDestroy()
    {
        RestoreLocalVehiclePhysics();
        if (Instance == this)
            Instance = null;
    }

    private sealed class GrabCommand
    {
        internal byte Kind;
        internal short Index;
        internal Vector2 Point;
        internal Vector2 LocalPoint;
    }
}
