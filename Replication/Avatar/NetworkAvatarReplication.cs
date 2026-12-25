using System.Collections;
using UnityEngine;
using static NetworkAvatarManager;
using static NetworkAvatarUtilities;

internal class NetworkAvatarReplication : MonoBehaviour
{
    internal PeerState? remotePeer;
    internal BodyScript remoteBody;
    internal Vector2 lastAuthoritativePosition;
    internal bool hasAuthoritativePosition;
    internal PlayerMotionSample? LogicMotion { get; set; }
    private GameObject remoteAvatar;
    private Transform remoteAvatarParent;
    private string remotePrefabPath = "";
    internal string remoteName = "Player";
    private readonly Queue<RemoteProjectileVisual> remoteProjectiles = new();
    private readonly Dictionary<Transform, TargetState> targets = new();
    internal bool receivedFirstSnapshot;
    internal bool receivedPlayerState;
    internal string? pendingIdentity;
    private Transform snapshotMechanism;
    private Vector3 snapshotMechanismPosition;
    private Vector3 mechanismFrameOffset;
    private Vector3 sourceRootFrom, sourceRootTarget;
    private bool remoteGrounded;
    private float poseStartedAt;
    private float poseDuration = SnapshotInterval;
    private float feetOffsetFrom, feetOffsetTarget = float.NaN;
    internal float FeetOffsetY => float.IsNaN(feetOffsetTarget) ? float.NaN : Mathf.Lerp(feetOffsetFrom, feetOffsetTarget, PoseProgress);
    private TargetState? disguiseTarget;
    internal PlayerSnapshotPose? DisguisePose
    {
        get
        {
            if (!disguiseTarget.HasValue) return null;
            var target = disguiseTarget.Value;
            var position = target.PositionAt(PoseProgress) + mechanismFrameOffset;
            var rotation = Quaternion.Slerp(target.fromRotation, target.rotation, PoseProgress);
            return new PlayerSnapshotPose(position.x, position.y, rotation.eulerAngles.z);
        }
    }
    private float PoseProgress => Mathf.Clamp01((Time.unscaledTime - poseStartedAt) / poseDuration);
    private int appliedWeapon = -1;
    private ulong appliedWeaponSprite;
    private string appliedInventory = "";
    private VisualLayout remoteVisualLayout;
    private bool receivedVisualState;
    private LineRenderer remoteLevitLine;
    private LineRenderer remoteCrystalTongueLine;
    private readonly RemoteLineInterpolation remoteLevitInterpolation = new();
    private readonly RemoteLineInterpolation remoteCrystalTongueInterpolation = new();
    private GameObject remoteScarf;
    private GameObject remoteScarfHold;
    private readonly Dictionary<int, GameObject> remoteFires = new();
    internal readonly Dictionary<Collider2D, bool> remoteColliderTriggers = new();
    private BodyScript? collisionRuleLocalBody;
    private readonly List<Collider2D> collisionRuleLocalColliders = new();
    private bool collisionRuleApplied;
    private bool collisionRulePlayerCollisions;
    private byte localPositionRevision, remotePositionRevision;
    private bool waitingForPlayerSeparation;
    private float playerSeparationCheckAt;
    private const float PlayerSeparationDelay = 0.30f;
    private readonly Dictionary<SpriteRenderer, Sprite> originalDismemberSprites = new();
    private readonly HashSet<int> displayedDismembermentEffects = new();
    private bool dismembermentVisualsInitialized;
    private readonly List<Transform> staleTargets = [];
    private readonly NetworkAvatarTransformOrder targetOrder = new();
    private Rigidbody2D[] remoteRigidbodies = new Rigidbody2D[0];
    private readonly List<Rigidbody2D> remoteTailBases = [];
    private Transform[] remoteTails = new Transform[0];
    private readonly List<SpriteRenderer[]> remoteTailSprites = [];
    private readonly List<SpriteRenderer[]> remoteTailRootSprites = [];
    internal bool remotePhysicsModeKnown;
    private float remoteVehicleHeadRotation;
    private float vehicleHeadFromRotation;
    private float vehicleHeadStartedAt;
    private bool hasRemoteVehicleHeadRotation;
    private float vehicleArmsTargetRotation;
    private Vector2 vehicleArmsLocalPosition;
    private float vehicleArmsLocalRotation;
    private Vector2 vehicleArmsFromLocalPosition;
    private float vehicleArmsFromLocalRotation;
    private float vehicleArmsStartedAt;
    private bool hasVehicleArmsTarget;
    private readonly List<VehicleTailTarget> vehicleTailTargets = [];
    private readonly List<VehicleTailTransformTarget> vehicleTailTransformTargets = [];
    internal ushort remotePeerId;
    internal float lastRemoteHealth;
    internal PlayerDeathCause DeathCause { get; private set; }
    internal bool lastRemoteAlive = true;
    internal float AutoRespawnDeathTime { get; private set; } = -1f;
    internal AutoRespawnPacket? AutoRespawnReply { get; set; }
    internal long LastAutoRespawnRequest { get; set; }
    private readonly Dictionary<long, (float Deadline, ControlledDeathDecision Decision)> controlledDeathHits = new();
    private readonly List<long> expiredDeathHits = new();
    private int controlledDeathEpoch;

    internal void AddControlledDeathHit(int epoch, long id)
    {
        if (controlledDeathEpoch != epoch)
        {
            controlledDeathHits.Clear();
            controlledDeathEpoch = epoch;
        }
        var now = Time.unscaledTime;
        foreach (var hit in controlledDeathHits)
            if (hit.Value.Deadline <= now) expiredDeathHits.Add(hit.Key);
        foreach (var expired in expiredDeathHits) controlledDeathHits.Remove(expired);
        expiredDeathHits.Clear();
        if (controlledDeathHits.Count >= 256) controlledDeathHits.Remove(controlledDeathHits.Keys.First());
        controlledDeathHits[id] = (now + 8f, ControlledDeathDecision.Request);
    }

    internal bool TryDecideControlledDeath(int epoch, long id, Func<bool> allow, out ControlledDeathDecision decision)
    {
        decision = ControlledDeathDecision.Cancelled;
        if (epoch != controlledDeathEpoch || !controlledDeathHits.TryGetValue(id, out var hit) || hit.Deadline <= Time.unscaledTime)
            return false;
        decision = hit.Decision;
        if (decision == ControlledDeathDecision.Request)
        {
            decision = allow() ? ControlledDeathDecision.Allowed : ControlledDeathDecision.Cancelled;
            controlledDeathHits[id] = (hit.Deadline, decision);
        }
        return true;
    }
    private AudioSource remoteTelekinesisSound;
    private int appliedDismembermentHash = int.MinValue;
    internal bool remoteCanBeGrabbed;
    internal ushort Grabber { get; private set; }
    internal bool IsObserver { get; private set; }
    internal int LivesRemaining { get; private set; } = -1;
    internal Vector2? AimPosition { get; private set; }
    private Vector3 remoteScaleBeforeVehicle;
    private bool hasRemoteScaleBeforeVehicle;

    private void TickRemote()
    {
        if (!MultiplayerSession.HasPeer(remotePeerId))
        {
            if (remoteAvatar != null) DestroyRemote();
            return;
        }
        if (remoteAvatar == null) return;
        UpdateRemoteLineInterpolation(remoteLevitLine, remoteLevitLine == null ? null : remoteLevitLine.gameObject, remoteLevitInterpolation);
        UpdateRemoteLineInterpolation(remoteCrystalTongueLine, null, remoteCrystalTongueInterpolation);
        if (PlayerCarrySystem.MustLockRemoteCarryPose(remoteBody))
        {
            targets.Clear();
            mechanismFrameOffset = Vector3.zero;
            return;
        }
        if (remoteGrounded)
            mechanismFrameOffset = Vector3.Lerp(mechanismFrameOffset, Vector3.zero, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
        UpdateRemotePhysicsMode();
        VoyagerBody.UpdatePvpVoyagerVisuals(remoteBody, Time.deltaTime);
        var progress = PoseProgress;

        staleTargets.Clear();
        foreach (var transform in targetOrder.Update(targets))
        {
            if (transform == null) { staleTargets.Add(transform); continue; }
            var target = targets[transform];
            var position = target.PositionAt(progress);
            if (!target.local) position += mechanismFrameOffset;
            if (target.mechanism != null)
            {
                target.mechanismPosition = target.MechanismOrigin;
                targets[transform] = target;
            }
            var rotation = Quaternion.Slerp(target.fromRotation, target.rotation, progress);
            if (target.local)
            {
                transform.localPosition = position;
                transform.localRotation = rotation;
            }
            else
            {
                transform.position = position;
                transform.rotation = rotation;
            }
        }
        foreach (var transform in staleTargets) targets.Remove(transform);
        if (disguiseTarget.HasValue)
        {
            var target = disguiseTarget.Value;
            target.mechanismPosition = target.MechanismOrigin;
            disguiseTarget = target;
        }
    }

    protected virtual void LateUpdate()
    {
        TickRemote();
        SawTuner.Apply(remoteBody, remotePrefabPath);
        if (remoteBody != null) LobbyHealthRule.Apply(remoteBody, MultiplayerSession.HealthFactor);

        if (!MultiplayerSession.IsConnected || remoteAvatar == null)
            return;

        if (remoteBody != null && remoteBody.inVehicle)
        {
            MaintainRemoteVehiclePose();
            MaintainRemoteVehicleAttachment();
            ApplyVehicleArmsTarget();
            SnapRemoteVehicleArmLimbs();

            if (hasRemoteVehicleHeadRotation)
                ApplyVehicleHeadRotation();

            ApplyVehicleTailTargets();
        }
    }

    protected virtual void OnDestroy()
    {
        NetworkAvatarManager.UnregisterReplica(this);
    }

    protected virtual void FixedUpdate()
    {
        if (remoteAvatar != null && remoteAvatar.activeInHierarchy)
            ApplyPlayerCollisionRule(PlayerScript.player?.bodyScript);
    }

    internal void CreateRemote(string identity, BodyScript localBody)
    {
        var split = identity.IndexOf('\n');
        if (split < 1) return;
        var name = identity.Substring(0, split);
        var prefabPath = identity.Substring(split + 1);
        var sanitizedName = NetworkAvatarUtilities.SanitizePlayerName(name);
        if (remoteBody != null && remotePrefabPath == prefabPath)
        {
            remoteName = sanitizedName;
            return;
        }
        var prefab = Resources.Load<GameObject>(prefabPath);
        if (prefab == null)
        {
            GunsawMultiplayerPlugin.LogInfo("Remote character prefab not found: " + prefabPath);
            return;
        }

        DestroyRemote();
        remoteName = sanitizedName;
        var prefabBody = prefab.GetComponentInChildren<BodyScript>(true);
        var baseMaxHealth = prefabBody == null ? 0f : prefabBody.health * 2f;
        GameObject avatar = null;
        var creationScope = NetworkAvatarManager.BeginRemoteAvatarCreation();
        try
        {
            avatar = Instantiate(prefab, localBody.transform.position + new Vector3(2f, 0f, 0f), Quaternion.identity);
            foreach (var remotePlayer in avatar.GetComponentsInChildren<PlayerScript>(true))
                DestroyImmediate(remotePlayer);
            NetworkAvatarManager.RestoreLocalPlayerSingleton();
            avatar.AddComponent<NetworkReplica>();
        }
        finally
        {
            creationScope.Dispose();
            NetworkAvatarUtilities.ReleaseCustomCharacterTemplate(prefabPath, prefab);
        }
        remoteAvatar = avatar;
        remoteAvatarParent = avatar.transform.parent;
        remotePrefabPath = prefabPath;
        remoteBody = avatar.GetComponentInChildren<BodyScript>();
        if (remoteBody == null) { Destroy(avatar); return; }
        InitializeSeasonalHats(avatar);
        RemoveReplicaScarfArtifacts(avatar);
        remoteBody.WakeUp();
        remoteBody.isPlayer = true;
        SawTuner.Apply(remoteBody, prefabPath);
        LobbyHealthRule.Apply(remoteBody, MultiplayerSession.HealthFactor, baseMaxHealth);
        remoteBody.dropWeapon = false;
        remoteBody.team = RemoteTeam(localBody);
        foreach (var chatter in avatar.GetComponentsInChildren<Chatter>(true)) DestroyImmediate(chatter);
        foreach (var ai in avatar.GetComponentsInChildren<AIScript>(true)) DestroyImmediate(ai);
        foreach (var collider in avatar.GetComponentsInChildren<Collider2D>(true))
            remoteColliderTriggers[collider] = collider.isTrigger;
        remoteRigidbodies = avatar.GetComponentsInChildren<Rigidbody2D>(true);
        remotePhysicsModeKnown = false;

        remoteTailBases.Clear();
        remoteTailBases.AddRange(GetNetworkTailBodies(remoteBody));

        remoteTails = remoteBody.tails ?? [];
        remoteTailSprites.Clear();
        foreach (var tailBase in remoteTailBases)
            remoteTailSprites.Add(tailBase == null ? new SpriteRenderer[0] : tailBase.GetComponentsInChildren<SpriteRenderer>(true));
        remoteTailRootSprites.Clear();
        foreach (var tail in remoteTails)
            remoteTailRootSprites.Add(tail == null ? new SpriteRenderer[0] : tail.GetComponentsInChildren<SpriteRenderer>(true));
        foreach (var behaviour in avatar.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
        foreach (var animator in avatar.GetComponentsInChildren<Animator>()) animator.enabled = false;
        BlackoutRule.RegisterBody(remoteBody);
       
        var remoteCrystalTongue = avatar.GetComponentInChildren<CrystalTongue>(true);
        remoteCrystalTongueLine = remoteCrystalTongue == null ? null : remoteCrystalTongue.line;
        if (remoteCrystalTongueLine != null) remoteCrystalTongueLine.enabled = false;
        
        UpdateRemotePhysicsMode();
        CacheDismembermentVisuals();
        CreateRemoteLevitLine(avatar.transform);
    }

    internal void DestroyRemote()
    {
        if (remoteAvatar != null)
        {
            KartPassengers.UpdateVehicleCollisions(remoteBody, null);
            foreach (var remotePlayer in remoteAvatar.GetComponentsInChildren<PlayerScript>(true))
                DestroyImmediate(remotePlayer);
            Destroy(remoteAvatar);
            RestoreLocalPlayerSingleton();
        }
        remoteAvatar = null;
        remoteAvatarParent = null;
        remoteBody = null;
        LogicMotion = null;
        AutoRespawnDeathTime = -1f;
        AutoRespawnReply = null;
        LastAutoRespawnRequest = 0;
        controlledDeathHits.Clear();
        remotePrefabPath = "";
        remoteName = "Player";
        remoteLevitLine = null;
        remoteCrystalTongueLine = null;
        remoteLevitInterpolation.Active = false;
        remoteCrystalTongueInterpolation.Active = false;
        remoteScarf = null;
        remoteScarfHold = null;
        remoteFires.Clear();
        remoteRigidbodies = [];
        remotePhysicsModeKnown = false;
        feetOffsetFrom = 0f;
        feetOffsetTarget = float.NaN;
        disguiseTarget = null;
        remoteTailBases.Clear();
        remoteTails = new Transform[0];
        remoteTailSprites.Clear();
        remoteTailRootSprites.Clear();
        remoteColliderTriggers.Clear();
        collisionRuleLocalBody = null;
        collisionRuleLocalColliders.Clear();
        collisionRuleApplied = false;
        originalDismemberSprites.Clear();
        displayedDismembermentEffects.Clear();
        dismembermentVisualsInitialized = false;
        targets.Clear();
        snapshotMechanism = null;
        snapshotMechanismPosition = Vector3.zero;
        mechanismFrameOffset = Vector3.zero;
        remoteGrounded = false;
        targetOrder.Clear();
        receivedFirstSnapshot = false;
        receivedPlayerState = false;
        receivedVisualState = false;
        appliedWeapon = -1;
        appliedWeaponSprite = 0UL;
        appliedInventory = "";
        appliedDismembermentHash = int.MinValue;
        remoteCanBeGrabbed = false;
        Grabber = 0;
        IsObserver = false;
        LivesRemaining = -1;
        AimPosition = null;
        hasRemoteScaleBeforeVehicle = false;
    }

    private void CreateRemoteLevitLine(Transform avatar)
    {
        var player = PlayerScript.player;
        var source = player == null ? null : player.levitLine;
        if (source == null) return;
        var beam = new GameObject("MP Levit Beam");
        beam.transform.SetParent(avatar.root, true);
        remoteLevitLine = beam.AddComponent<LineRenderer>();
        remoteLevitLine.sharedMaterial = source.sharedMaterial;
        remoteLevitLine.widthMultiplier = source.widthMultiplier;
        remoteLevitLine.startWidth = source.startWidth;
        remoteLevitLine.endWidth = source.endWidth;
        remoteLevitLine.startColor = source.startColor;
        remoteLevitLine.endColor = source.endColor;
        remoteLevitLine.useWorldSpace = source.useWorldSpace;
        remoteLevitLine.textureMode = source.textureMode;
        remoteLevitLine.alignment = source.alignment;
        remoteLevitLine.numCapVertices = source.numCapVertices;
        remoteLevitLine.numCornerVertices = source.numCornerVertices;
        remoteLevitLine.sortingLayerID = source.sortingLayerID;
        remoteLevitLine.sortingOrder = source.sortingOrder;
        beam.SetActive(false);
    }

    internal void Apply(PlayerSnapshotPacket snapshot)
    {
        if (remoteBody == null || remoteBody.rb == null)
            return;
        
        var performanceStarted = MultiplayerPerformance.Start();
        try
        {
            var currentDisguise = DisguisePose;
            var sourceRoot = receivedFirstSnapshot ? Vector3.Lerp(sourceRootFrom, sourceRootTarget, PoseProgress) :
                new Vector3(snapshot.Body.X, snapshot.Body.Y, remoteBody.transform.position.z);
            var previousMechanism = snapshotMechanism;
            snapshotMechanism = snapshot.MechanismId != 0 && !snapshot.InVehicle && WorldReplication.Instance != null
                ? WorldReplication.Instance.doors.SupportTransform(snapshot.MechanismId) : null;
            snapshotMechanismPosition = snapshotMechanism == null ? Vector3.zero :
                new Vector3(snapshot.Body.X - snapshot.MechanismOffsetX, snapshot.Body.Y - snapshot.MechanismOffsetY, 0f);
            remoteGrounded = snapshot.Grounded;
            if (snapshot.InVehicle) mechanismFrameOffset = Vector3.zero;
            else if (receivedFirstSnapshot && previousMechanism != snapshotMechanism)
            {
                var position = new Vector3(snapshot.Body.X, snapshot.Body.Y, remoteBody.transform.position.z);
                if (snapshotMechanism != null)
                    position += new Vector3(snapshotMechanism.position.x, snapshotMechanism.position.y, 0f) - snapshotMechanismPosition;
                mechanismFrameOffset = remoteBody.transform.position - (snapshotMechanism == null ? sourceRoot : position);
            }
            var remoteInVehicle = snapshot.InVehicle;
            var remoteVehicleId = snapshot.VehicleId;
            var remoteVehicleDriver = snapshot.IsVehicleDriver;
            var remoteState = (BodyScript.EntityState)snapshot.EntityState;
            if (remoteState < BodyScript.EntityState.Idle || remoteState > BodyScript.EntityState.MoveLeft)
                remoteState = BodyScript.EntityState.Idle;
            var remoteVehicleAttached = SynchronizeRemoteVehicle(remoteInVehicle, remoteVehicleId, remoteVehicleDriver, remoteState);
            var remoteVehicleStreamed = remoteInVehicle && remoteBody.inVehicle && remoteBody.curVehicle != null && remoteBody.curVehicle.mainPart != null && remoteBody.curVehicle.mainPart.rb != null;

            var isRight = snapshot.IsRight;

            if (!receivedFirstSnapshot || remotePositionRevision != snapshot.PositionRevision ||
                (snapshot.IsActive && !remoteAvatar.activeSelf))
                WaitForPlayerSeparation();
            remotePositionRevision = snapshot.PositionRevision;
            remoteAvatar.SetActive(snapshot.IsActive);
            var remoteHeadRotation = snapshot.HeadRotation;
            var hadVehicleHeadRotation = hasRemoteVehicleHeadRotation;

            hasRemoteVehicleHeadRotation = remoteVehicleStreamed;
            hasVehicleArmsTarget = remoteVehicleStreamed;

            if (remoteVehicleStreamed)
            {
                if (hadVehicleHeadRotation)
                {
                    var progress = Mathf.Clamp01((Time.unscaledTime - vehicleHeadStartedAt) / 0.10f);
                    vehicleHeadFromRotation = Mathf.LerpAngle(vehicleHeadFromRotation, remoteVehicleHeadRotation, progress);
                }
                else
                    vehicleHeadFromRotation = remoteHeadRotation;

                vehicleHeadStartedAt = Time.unscaledTime;
            }

            remoteVehicleHeadRotation = remoteHeadRotation;

            if (!remoteInVehicle && remoteBody.isRight != isRight)
                remoteBody.SwitchDir(true);

            var limbs = remoteBody.limbs ?? [];
            var sourceVehicleRoot = Vector2.zero;
            var sourceVehicleRotation = 0f;
            if (remoteInVehicle)
            {
                sourceVehicleRoot = new Vector2(snapshot.Body.X, snapshot.Body.Y);
                sourceVehicleRotation = snapshot.Body.Rotation;
                lastAuthoritativePosition = remoteBody.rb.position;
            }
            else
                lastAuthoritativePosition = SetTarget(snapshot.Body, remoteBody.rb);

            hasAuthoritativePosition = true;
            for (var index = 0; index < snapshot.Limbs.Length; index++)
            {
                if (index >= limbs.Count)
                    continue;
                var limb = limbs[index];
                if (!remoteInVehicle)
                    SetQuantizedLimbTarget(snapshot.Limbs[index].Body, limb.rb);
            }

            if (!remoteVehicleStreamed)
            {
                vehicleTailTargets.Clear();
                vehicleTailTransformTargets.Clear();
            }

            for (var index = 0; index < snapshot.TailBases.Length; index++)
                ApplyTailTarget(snapshot.TailBases[index],
                    index < remoteTailBases.Count ? remoteTailBases[index] : null,
                    index < remoteTailSprites.Count ? remoteTailSprites[index] : null, remoteVehicleStreamed, snapshot.Body.Rotation);
            for (var index = 0; index < snapshot.Tails.Length; index++)
                ApplyTailTarget(snapshot.Tails[index], index < remoteTails.Length ? remoteTails[index] : null,
                    index < remoteTailRootSprites.Count ? remoteTailRootSprites[index] : null, remoteVehicleStreamed, snapshot.Body.Rotation);

            if (remoteVehicleStreamed)
            {
                ApplyVehicleArmsTarget(snapshot.ArmsTransform, sourceVehicleRoot, sourceVehicleRotation);
                ApplyLocalRotationImmediately(snapshot.GunTransform, remoteBody.gunTransform);
                ApplyLocalRotationImmediately(snapshot.GunAnimationTransform, remoteBody.gunAnimTransform);
            }
            else
            {
                ApplyWorldTransform(snapshot.ArmsTransform, remoteBody.Arms);
                ApplyLocalTransform(snapshot.GunTransform, remoteBody.gunTransform);
                ApplyLocalTransform(snapshot.GunAnimationTransform, remoteBody.gunAnimTransform);
            }

            if (remoteVehicleStreamed)
                ApplyVehicleHeadRotation();
            feetOffsetFrom = float.IsNaN(feetOffsetTarget) ? snapshot.FeetOffsetY : FeetOffsetY;
            feetOffsetTarget = snapshot.FeetOffsetY;
            if (snapshot.DisguisePose.HasValue)
            {
                var pose = snapshot.DisguisePose.Value;
                var origin = snapshotMechanism == null ? Vector3.zero :
                    new Vector3(snapshotMechanism.position.x, snapshotMechanism.position.y, 0f);
                var position = new Vector3(pose.X, pose.Y, 0f) - snapshotMechanismPosition;
                disguiseTarget = new TargetState
                {
                    fromPosition = currentDisguise.HasValue ?
                        new Vector3(currentDisguise.Value.X, currentDisguise.Value.Y, 0f) - origin - mechanismFrameOffset : position,
                    position = position,
                    fromRotation = Quaternion.Euler(0f, 0f, currentDisguise?.Rotation ?? pose.Rotation),
                    rotation = Quaternion.Euler(0f, 0f, pose.Rotation),
                    mechanism = snapshotMechanism,
                    mechanismPosition = origin
                };
            }
            else disguiseTarget = null;
            sourceRootFrom = sourceRoot;
            sourceRootTarget = new Vector3(snapshot.Body.X, snapshot.Body.Y, remoteBody.transform.position.z);
            var now = Time.unscaledTime;
            poseDuration = receivedFirstSnapshot ? Mathf.Clamp(now - poseStartedAt, SnapshotInterval, 0.30f) : SnapshotInterval;
            poseStartedAt = now;
            receivedFirstSnapshot = true;
        }
        catch (Exception e)
        {
            GunsawMultiplayerPlugin.LogInfo("Failed to apply player snapshot packet: " + e);
        }
        finally
        {
            MultiplayerPerformance.AddAvatarApply(performanceStarted);
        }
    }

    internal void Apply(PlayerStatePacket packet)
    {
        if (remoteBody == null)
            return;
        
        receivedPlayerState = true;
        var remoteHealth = packet.Health;
        var wasRemoteAlive = lastRemoteAlive;
        LobbyHealthRule.Apply(remoteBody, MultiplayerSession.HealthFactor);
        remoteBody.health = remoteHealth;
        remoteBody.isAlive = packet.IsAlive;
        remoteBody.stamina = packet.Stamina;
        remoteBody.controlState = (BodyScript.RagdollState)packet.ControlState;
        remoteCanBeGrabbed = packet.CanBeGrabbed;
        Grabber = packet.IsAlive && packet.Grabber != remotePeerId ? packet.Grabber : (ushort)0;
        IsObserver = packet.IsObserver;
        LivesRemaining = packet.LivesRemaining;
        AimPosition = packet.AimPosition;
        lastRemoteHealth = remoteBody.health;
        DeathCause = packet.IsAlive ? PlayerDeathCause.Unknown : packet.DeathCause;
        lastRemoteAlive = remoteBody.isAlive;
        if (wasRemoteAlive != lastRemoteAlive)
        {
            AutoRespawnDeathTime = lastRemoteAlive ? -1f : Time.unscaledTime;
            AutoRespawnReply = null;
            if (!lastRemoteAlive) controlledDeathHits.Clear();
        }
        if (MultiplayerSession.IsHost)
        {
            var currentLogic = packet.LogicEpoch == MultiplayerSession.CurrentSceneEpoch;
            LogicMotion = currentLogic ? packet.Motion : null;
            LogicTickService.ObservePlayerLifecycle(remotePeerId, remoteBody, currentLogic ? packet.DamageSamples : null);
        }
        if (MultiplayerSession.IsHost && wasRemoteAlive && !lastRemoteAlive)
        {
            ScoreboardSystem.NoteHostPlayerDeath(remotePeerId);
            remoteBody.DropAllWeapons();
        }
        if (lastRemoteAlive && !wasRemoteAlive)
        {
            if (MultiplayerSession.IsHost)
                ScoreboardSystem.NoteHostPlayerRespawn(remotePeerId);
            ClearReplicaBloodEffects(remoteBody);
        }

        remoteBody.burnIntensity = packet.BurnIntensity;
        remoteBody.noLegs = packet.HasNoLegs;
        remoteBody.deHeaded = packet.IsDecapitated;
        if (remoteBody.limbMat != null)
            remoteBody.limbMat.SetFloat("BurnIntensity", remoteBody.burnIntensity);
        var weaponSlot = packet.WeaponSlot;
        var weaponAmmo = packet.WeaponAmmo;
        var inventoryCount = packet.InventorySpriteIds.Length;
        var inventoryChanged = packet.InventoryChanged;
        var inventorySprites = new ulong[inventoryCount];
        if (inventoryChanged)
            Array.Copy(packet.InventorySpriteIds, inventorySprites, inventoryCount);
        else
            for (var index = 0; index < inventoryCount && index < remoteBody.weapons.Count; index++)
                inventorySprites[index] = NetworkWireId.FromString(remoteBody.weapons[index] == null
                    ? ""
                    : NetworkAvatarUtilities.SpriteId(remoteBody.weapons[index].sprite));
      
        var weaponSprite = weaponSlot >= 0 && weaponSlot < inventorySprites.Length
            ? inventorySprites[weaponSlot]
            : 0UL;
        
        var inventoryKey = weaponSlot + "|" + string.Join("|", inventorySprites);
        if (inventoryKey != appliedInventory)
        {
            while (remoteBody.weapons.Count < inventorySprites.Length)
                remoteBody.weapons.Add(null);
            while (remoteBody.weaponAmmos.Count < inventorySprites.Length)
                remoteBody.weaponAmmos.Add(0);
            for (var index = 0; index < inventorySprites.Length; index++)
                remoteBody.weapons[index] =
                    WeaponPresetProvider.FindWeaponPresetBySpriteHash(inventorySprites[index]);
        }

        if (weaponSlot >= 0 && weaponSlot < remoteBody.weaponAmmos.Count)
            remoteBody.weaponAmmos[weaponSlot] = weaponAmmo;
        
        if (weaponSlot < 0)
        {
            if (!remoteBody.unarmed)
                remoteBody.ChangeToUnarmed();

            appliedWeapon = -1;
            appliedWeaponSprite = 0UL;
            appliedInventory = inventoryKey;
        }
        else if (weaponSlot != appliedWeapon || inventoryKey != appliedInventory)
        {
            remoteBody.ChangeWeapon(weaponSlot);
            appliedWeapon = weaponSlot;
        }

        if (weaponSlot >= 0 && remoteBody.weapon != null)
        {
            remoteBody.weapon.ammo = weaponAmmo;
            if (weaponSprite != appliedWeaponSprite || inventoryKey != appliedInventory)
            {
                ApplyWeaponVisual(remoteBody, weaponSprite, weaponSlot, inventorySprites);
                appliedWeaponSprite = weaponSprite;
                appliedInventory = inventoryKey;
            }
        }

        if (inventoryChanged && MultiplayerSession.IsHost)
            LogicTickService.ObservePlayerInventory(remotePeerId, remoteBody);
        ApplyLineState(remoteBody.wepLaserLine, remoteBody.wepLaser, packet.WeaponLaser);
        ApplyScarfState(packet.Scarf);
        if (packet.IncludesVisualState && packet.VisualState.HasValue)
            ApplyVisualState(packet.VisualState.Value, remoteBody.transform);
        remoteBody.susnessMult = Mathf.Clamp(packet.SusnessMultiplier, 0.25f, 1f);
        ApplyRemoteCharacterScale(packet.CharacterScale);
        {
            var limbs = remoteBody.limbs ?? [];
            var dismembermentHash = 17;
            for (var index = 0; index < packet.LimbDismembered.Length; index++)
            {
                var dismembered = packet.LimbDismembered[index];
                var burning = packet.LimbBurning[index];
                if (index >= limbs.Count)
                    continue;
                var limb = limbs[index];
                limb.dismembered = dismembered;
                dismembermentHash = unchecked(dismembermentHash * 31 + (dismembered ? 1 : 0));
                SetRemoteFire(index, limb, burning);
            }

            if (dismembermentHash != appliedDismembermentHash)
            {
                appliedDismembermentHash = dismembermentHash;
                ApplyDismembermentVisuals();
            }
        }
    }

    internal void SetObserverState(bool value) => IsObserver = value;

    internal void SetLivesState(int value) => LivesRemaining = value;

    internal void Apply(PlayerSpecialLinesPacket packet)
    {
        SetRemoteLineTarget(remoteLevitLine, remoteLevitLine == null ? null : remoteLevitLine.gameObject, packet.Levitator, remoteLevitInterpolation);
        SetRemoteLineTarget(remoteCrystalTongueLine, null, packet.CrystalTongue, remoteCrystalTongueInterpolation);
    }

    private void ApplyRemoteCharacterScale(float characterScale)
    {
        if (remoteBody == null || float.IsNaN(characterScale) || float.IsInfinity(characterScale)) return;
        AvatarScaleHandler.TrySet(remoteBody, characterScale);
    }

    private bool SynchronizeRemoteVehicle(bool inVehicle, ulong vehicleId, bool driver, BodyScript.EntityState state)
    {
        if (remoteBody == null) return false;
        remoteBody.CurrentState = state;
        if (!inVehicle || vehicleId == 0UL)
        {
            if (remoteBody.inVehicle && remoteBody.curVehicle != null)
            {
                remoteBody.ExitVehicle();
                DetachRemoteAvatar();
            }
            return false;
        }
        var world = GunsawMultiplayerPlugin.World;
        var vehicle = world == null ? null : world.FindVehicle(vehicleId);
        if (vehicle == null || (driver && vehicle.occupant != null && vehicle.occupant != remoteBody)) return false;
        if (!remoteBody.inVehicle || remoteBody.curVehicle != vehicle)
        {
            if (remoteBody.inVehicle && remoteBody.curVehicle != null)
            {
                remoteBody.ExitVehicle();
                DetachRemoteAvatar();
            }
            AttachRemoteToVehicle(vehicle, driver);
        }
        if (!remoteBody.inVehicle || remoteBody.curVehicle != vehicle) return false;
        return true;
    }

    private void AttachRemoteToVehicle(VehicleBase vehicle, bool driver)
    {
        if (vehicle == null || remoteBody == null || vehicle.mainPart == null ||
            vehicle.mainPart.rb == null || vehicle.seatPos == null) return;

        if (!remoteBody.isRight) remoteBody.SwitchDir(true);
        remoteScaleBeforeVehicle = remoteBody.transform.localScale;
        hasRemoteScaleBeforeVehicle = true;

        if (driver)
        {
            vehicle.occupant = remoteBody;
            vehicle.occupJoint = null;
            KartPassengers.RegisterDriver(vehicle, remoteBody);
        }
        else 
            KartPassengers.Attach(vehicle, remoteBody, false);

        remoteBody.inVehicle = true;
        remoteBody.curVehicle = vehicle;
        remoteBody.rb.freezeRotation = true;
        SetRemoteVehicleRigPhysics(false);
        remoteBody.enabled = false;

        foreach (var limb in remoteAvatar.GetComponentsInChildren<LimbScript>(true)) limb.enabled = false;

        if (remoteBody.BodyAnimator != null)
        {
            remoteBody.BodyAnimator.enabled = true;
            remoteBody.BodyAnimator.SetBool("inVehicle", true);
            remoteBody.BodyAnimator.Play("PlayerSit");
        }

        if (remoteAvatar != null)
        {
            var offset = (Vector3) KartPassengers.SeatPosition(vehicle, remoteBody) - remoteBody.transform.position;
            remoteAvatar.transform.position += offset;
        }

        remoteBody.BodyAnimator.Update(0f);
        SnapRemoteVehicleLimbs();
        targets.Clear();
        CaptureRemoteVehicleRigPose(vehicle);
    }

    private void MaintainRemoteVehiclePose()
    {
        if (remoteBody == null || !remoteBody.inVehicle || remoteBody.BodyAnimator == null) return;
        var animator = remoteBody.BodyAnimator;
        animator.enabled = true;
        animator.SetBool("inVehicle", true);
        animator.Play("PlayerSit", 0, 0f);
        animator.Update(0f);
        remoteBody.standAnimForce = 1f;
    }

    private void SnapRemoteVehicleLimbs()
    {
        if (remoteBody == null) return;
        foreach (var limb in remoteBody.limbs)
        {
            if (limb == null || limb.dismembered || limb.rb == null || limb.transformToFollow == null) continue;
            var position = limb.transformToFollow.localPosition;
            if (limb.reverseXPosWhenFlipped && !remoteBody.isRight) position = -position;
            limb.transform.localPosition = position;
            limb.transform.localRotation = Quaternion.Euler(0f, 0f, limb.transformToFollow.localEulerAngles.z);
            limb.rb.position = limb.transform.position;
            limb.rb.rotation = limb.transform.eulerAngles.z;
            limb.rb.velocity = Vector2.zero;
            limb.rb.angularVelocity = 0f;
        }
    }

    private void SetRemoteVehicleRigPhysics(bool simulated)
    {
        collisionRuleApplied = false;
        foreach (var body in remoteRigidbodies)
        {
            if (body == null) continue;
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.simulated = simulated;
        }
    }

    private void CaptureRemoteVehicleRigPose(VehicleBase vehicle)
    {
        hasVehicleArmsTarget = remoteBody != null && remoteBody.Arms != null && vehicle != null &&
            vehicle.mainPart != null && vehicle.mainPart.rb != null;

        vehicleTailTargets.Clear();

        if (!hasVehicleArmsTarget) return;
        vehicleArmsLocalPosition = vehicle.mainPart.transform.InverseTransformPoint(remoteBody.Arms.position);
        vehicleArmsLocalRotation = Mathf.DeltaAngle(vehicle.mainPart.transform.eulerAngles.z, remoteBody.Arms.eulerAngles.z);
        vehicleArmsFromLocalPosition = vehicleArmsLocalPosition;
        vehicleArmsFromLocalRotation = vehicleArmsLocalRotation;
        vehicleArmsStartedAt = Time.unscaledTime;
        foreach (var tailBody in remoteTailBases)
        {
            if (tailBody == null)
                continue;

            var localRotation = Mathf.DeltaAngle(vehicle.mainPart.transform.eulerAngles.z, tailBody.rotation);

            vehicleTailTargets.Add(new VehicleTailTarget
            {
                Body = tailBody,
                LocalRotation = localRotation,
                FromLocalRotation = localRotation,
                StartedAt = Time.unscaledTime
            });
        }

        for (var index = 0; index < vehicleTailTransformTargets.Count; index++)
        {
            var state = vehicleTailTransformTargets[index];
            if (state.Transform == null)
                continue;

            var localRotation = Mathf.DeltaAngle(vehicle.mainPart.transform.eulerAngles.z, state.Transform.eulerAngles.z);

            state.LocalRotation = localRotation;
            state.FromLocalRotation = localRotation;
            state.StartedAt = Time.unscaledTime;

            vehicleTailTransformTargets[index] = state;
        }
    }

    private void DetachRemoteAvatar()
    {
        if (remoteBody != null)
        {
            remoteBody.inVehicle = false;
            remoteBody.curVehicle = null;
            remoteBody.standAnimForce = 1f;
            if (remoteBody.BodyAnimator != null)
            {
                remoteBody.BodyAnimator.enabled = true;
                remoteBody.BodyAnimator.SetBool("inVehicle", false);
                remoteBody.BodyAnimator.Rebind();
                remoteBody.BodyAnimator.Update(0f);
            }

            if (hasRemoteScaleBeforeVehicle)
            {
                remoteBody.transform.localScale = remoteScaleBeforeVehicle;
                hasRemoteScaleBeforeVehicle = false;
            }

            SnapRemoteVehicleLimbs();
            remoteBody.enabled = false;
        }
        
        if (remoteAvatar != null)
            foreach (var limb in remoteAvatar.GetComponentsInChildren<LimbScript>(true))
                limb.enabled = false;
        
        if (remoteBody != null && remoteBody.BodyAnimator != null)
            remoteBody.BodyAnimator.enabled = false;
        
        if (remoteAvatar != null) 
            remoteAvatar.transform.SetParent(remoteAvatarParent, true);
        
        remotePhysicsModeKnown = false;
        UpdateRemotePhysicsMode();
        targets.Clear();
        vehicleTailTargets.Clear();
        vehicleTailTransformTargets.Clear();
        hasRemoteVehicleHeadRotation = false;
        hasVehicleArmsTarget = false;
    }

    private void MaintainRemoteVehicleAttachment()
    {
        if (remoteBody == null || !remoteBody.inVehicle || remoteBody.curVehicle == null ||
            remoteBody.curVehicle.seatPos == null || remoteBody.curVehicle.mainPart == null ||
            remoteBody.curVehicle.mainPart.rb == null || remoteBody.rb == null) return;
        if (remoteAvatar == null) return;
        var vehicleTransform = remoteBody.curVehicle.mainPart.transform;
        var rotationDelta = vehicleTransform.rotation * Quaternion.Inverse(remoteBody.transform.rotation);
        remoteAvatar.transform.rotation = rotationDelta * remoteAvatar.transform.rotation;
        var offset = KartPassengers.SeatPosition(remoteBody.curVehicle, remoteBody) - (Vector2)remoteBody.transform.position;
        remoteAvatar.transform.position += (Vector3)offset;
        remoteBody.transform.rotation = vehicleTransform.rotation;
        remoteBody.rb.position = remoteBody.transform.position;
        remoteBody.rb.rotation = remoteBody.transform.eulerAngles.z;
        lastAuthoritativePosition = remoteBody.rb.position;
    }

    private void ApplyVehicleHeadRotation()
    {
        if (remoteBody == null || remoteBody.headTransform == null || remoteBody.curVehicle == null || remoteBody.curVehicle.mainPart == null || remoteBody.curVehicle.mainPart.rb == null)
            return;
        
        var progress = Mathf.Clamp01((Time.unscaledTime - vehicleHeadStartedAt) / 0.10f);
        var relativeRotation = Mathf.LerpAngle(vehicleHeadFromRotation, remoteVehicleHeadRotation, progress);
        remoteBody.headTransform.rotation = Quaternion.Euler(0f, 0f, remoteBody.curVehicle.mainPart.transform.eulerAngles.z + relativeRotation);
    }

    private void ApplyVehicleArmsTarget(PlayerSnapshotPose pose, Vector2 sourceRoot, float sourceRootRotation)
    {
        var position = new Vector2(pose.X, pose.Y);
        var rotation = pose.Rotation;
        if (remoteBody == null || remoteBody.curVehicle == null || remoteBody.curVehicle.mainPart == null || remoteBody.curVehicle.mainPart.rb == null)
            return;
        
        var vehicle = remoteBody.curVehicle;
        var angle = vehicle.mainPart.transform.eulerAngles.z - sourceRootRotation;
        var target = KartPassengers.SeatPosition(vehicle, remoteBody) + (Vector2)(Quaternion.Euler(0f, 0f, angle) * (position - sourceRoot));
        var localPosition = vehicle.mainPart.transform.InverseTransformPoint(target);
        var localRotation = Mathf.DeltaAngle(vehicle.mainPart.transform.eulerAngles.z, vehicle.mainPart.transform.eulerAngles.z + Mathf.DeltaAngle(sourceRootRotation, rotation));
        var progress = Mathf.Clamp01((Time.unscaledTime - vehicleArmsStartedAt) / 0.02f);
        
        vehicleArmsFromLocalPosition = Vector2.Lerp(vehicleArmsFromLocalPosition, vehicleArmsLocalPosition, progress);
        vehicleArmsFromLocalRotation = Mathf.LerpAngle(vehicleArmsFromLocalRotation, vehicleArmsLocalRotation, progress);
        vehicleArmsLocalPosition = localPosition;
        vehicleArmsLocalRotation = localRotation;
        vehicleArmsStartedAt = Time.unscaledTime;
        hasVehicleArmsTarget = true;
    }

    private void ApplyVehicleArmsTarget()
    {
        if (!hasVehicleArmsTarget || remoteBody == null || !remoteBody.inVehicle || remoteBody.Arms == null 
            || remoteBody.curVehicle == null || remoteBody.curVehicle.mainPart == null || remoteBody.curVehicle.mainPart.rb == null)
            return;

        var progress = Mathf.Clamp01((Time.unscaledTime - vehicleArmsStartedAt) / 0.02f);
        var localRotation = Mathf.LerpAngle(vehicleArmsFromLocalRotation, vehicleArmsLocalRotation, progress);

        vehicleArmsTargetRotation = remoteBody.curVehicle.mainPart.transform.eulerAngles.z + localRotation;
        remoteBody.Arms.rotation = Quaternion.Euler(0f, 0f, vehicleArmsTargetRotation);
    }

    private void ApplyVehicleTailTargets()
    {
        if (remoteBody == null || !remoteBody.inVehicle || remoteBody.curVehicle == null || remoteBody.curVehicle.mainPart == null || remoteBody.curVehicle.mainPart.rb == null)
            return;

        var vehicle = remoteBody.curVehicle;
        var vehicleRotation = vehicle.mainPart.transform.eulerAngles.z;
        var seatPosition = KartPassengers.SeatPosition(vehicle, remoteBody) - (Vector2) vehicle.mainPart.transform.right * 0.15f; // оффсет так называемой попы (мне кажется я делаю что-то не так)

        foreach (var target in vehicleTailTransformTargets)
        {
            if (target.Transform == null)
                continue;

            var position = target.Transform.position;

            position.x = seatPosition.x;
            position.y = seatPosition.y;

            target.Transform.position = position;
            var progress = Mathf.Clamp01((Time.unscaledTime - target.StartedAt) / SnapshotInterval);
            var localRotation = Mathf.LerpAngle(target.FromLocalRotation, target.LocalRotation, progress);
            target.Transform.rotation = Quaternion.Euler( 0f, 0f, vehicleRotation + localRotation);
        }

        foreach (var target in vehicleTailTargets)
        {
            if (target.Body == null)
                continue;

            var progress = Mathf.Clamp01((Time.unscaledTime - target.StartedAt) / SnapshotInterval);
            var localRotation = Mathf.LerpAngle(target.FromLocalRotation, target.LocalRotation, progress);
            var worldRotation = vehicleRotation + localRotation;

            target.Body.transform.rotation = Quaternion.Euler(0f, 0f, worldRotation);
            target.Body.rotation = worldRotation;
            target.Body.velocity = Vector2.zero;
            target.Body.angularVelocity = 0f;
        }
    }

    internal void UpdateRemotePhysicsMode(bool refreshPropCollisions = true)
    {
        if (remoteAvatar == null) return;
        var player = PlayerScript.player;
        if (remoteBody != null && player != null && player.bodyScript != null)
            remoteBody.team = RemoteTeam(player.bodyScript);

        if (remotePhysicsModeKnown) return;
        remotePhysicsModeKnown = true;
        collisionRuleApplied = false;

        foreach (var body in remoteRigidbodies)
        {
            if (body == null) continue;
            body.simulated = remoteBody == null || !remoteBody.inVehicle;
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.None;
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
        }

        foreach (var pair in remoteColliderTriggers)
            if (pair.Key != null) pair.Key.isTrigger = pair.Value;

        if (refreshPropCollisions)
            NetworkAvatarManager.RefreshRemotePropCollisions(this);
    }

    internal bool TryRemotePart(Rigidbody2D rigidbody, out byte kind, out short index)
    {
        kind = 0;
        index = 0;
        if (remoteBody == null) return false;
        if (rigidbody == remoteBody.rb) return true;
        var limbs = remoteBody.limbs ?? [];
        for (var position = 0; position < limbs.Count; position++)
            if (limbs[position].rb == rigidbody)
            {
                kind = 1;
                index = (short)position;
                return true;
            }
        var tails = GetNetworkTailBodies(remoteBody);
        for (var position = 0; position < tails.Count; position++)
            if (tails[position] == rigidbody)
            {
                kind = 2;
                index = (short)position;
                return true;
            }
        return false;
    }

    internal void PlayRemoteVelvetWeb(VelvetWebPacket packet)
    {
        if (remoteBody == null) return;
        var origin = new Vector2(packet.PositionX, packet.PositionY);
        var direction = new Vector2(packet.DirectionX, packet.DirectionY);
        if (!IsFinite(origin.x) || !IsFinite(origin.y) || !IsFinite(direction.x) || !IsFinite(direction.y) || direction.sqrMagnitude < 0.01f)
            return;
        
        var velvet = remoteBody.GetComponent<VelvetScript>();
        var prefab = velvet == null ? null : velvet.spawnPrefab;
        if (prefab == null) return;
        var visual = Instantiate(prefab, origin, Quaternion.identity);
       
        var web = visual.GetComponent<WebScript>();
        if (web == null)
        {
            Destroy(visual);
            return;
        }
        
        var speed = web.speed;
        var groundSprite = web.groundSprite;
        var bodySprite = web.bodySprite;
        visual.name = "MP Velvet Web";
        visual.transform.right = direction.normalized;
        foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        foreach (var collider in visual.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
        foreach (var rigidbody in visual.GetComponentsInChildren<Rigidbody2D>(true)) rigidbody.simulated = false;
        foreach (var source in visual.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
        var splash = Resources.Load<GameObject>("Spawnables/WebSplashSpit");
        if (splash != null)
        {
            var effect = Instantiate(splash, origin, Quaternion.identity);
            effect.transform.right = direction.normalized;
            Destroy(effect, 10f);
        }
        var sound = Resources.Load<AudioClip>("Sounds/spit");
        if (sound != null) Sound.Play(sound, origin);
        StartCoroutine(MoveRemoteVelvetWeb(visual, speed, groundSprite, bodySprite, remoteBody));
    }

    private IEnumerator MoveRemoteVelvetWeb(GameObject visual, float speed, Sprite groundSprite, Sprite bodySprite, BodyScript ignoredBody)
    {
        var downwardVelocity = 0f;
        var remaining = 5f;
        while (visual != null && remaining > 0f)
        {
            Transform visualTransform = visual.transform;
            float deltaTime = Time.deltaTime;
            visualTransform.position += visualTransform.right * (speed * deltaTime);
            downwardVelocity += Physics2D.gravity.y * (0.1f * deltaTime);
            visualTransform.position += Vector3.up * (downwardVelocity * deltaTime);

            var velocity = ((Vector2)visual.transform.right * speed + Vector2.up * downwardVelocity).normalized;
            visual.transform.right = velocity;
            visual.transform.eulerAngles -= new Vector3(0f, 0f, Time.deltaTime * 10f);
            RaycastHit2D hit = default(RaycastHit2D);
            foreach (var candidate in Physics2D.RaycastAll(visual.transform.position, visual.transform.right, 1f))
            {
                if (candidate.collider == null || candidate.collider.isTrigger) continue;
                var body = candidate.collider.GetComponentInParent<BodyScript>();
                var limb = candidate.collider.GetComponentInParent<LimbScript>();
                var hitBody = body ?? (limb == null ? null : limb.body);
                if (hitBody != null && (hitBody == ignoredBody || hitBody.team == ignoredBody.team)) continue;
                if (candidate.collider.gameObject.layer != LayerMask.NameToLayer("Ground") &&
                    body == null && limb == null) continue;
                hit = candidate;
                break;
            }
            if (hit.collider != null)
            {
                CreateRemoteVelvetWebImpact(visual, hit, groundSprite, bodySprite);
                yield break;
            }
            remaining -= Time.deltaTime;
            yield return null;
        }
        if (visual != null) Destroy(visual);
    }

    private void CreateRemoteVelvetWebImpact(GameObject visual, RaycastHit2D hit, Sprite groundSprite, Sprite bodySprite)
    {
        var splash = Resources.Load<GameObject>("Spawnables/WebSplashHit");
        if (splash != null) Destroy(Instantiate(splash, hit.point, Quaternion.identity), 10f);
        var renderer = visual.GetComponent<SpriteRenderer>();
        var limb = hit.collider.GetComponentInParent<LimbScript>();
        var onGround = hit.collider.gameObject.layer == LayerMask.NameToLayer("Ground");
        if (onGround)
        {
            visual.transform.position = hit.point;
            visual.transform.up = hit.normal;
            visual.transform.SetParent(hit.collider.transform, true);
            if (renderer != null)
            {
                renderer.sprite = groundSprite;
                renderer.flipX = UnityEngine.Random.Range(0f, 1f) > 0.5f;
            }
        }
        else if (limb != null)
        {
            visual.transform.SetParent(limb.transform, false);
            visual.transform.localPosition = new Vector2(UnityEngine.Random.Range(-0.1f, 0.1f), UnityEngine.Random.Range(-0.1f, 0.1f));
            visual.transform.localScale = new Vector2(UnityEngine.Random.Range(0.7f, 1.3f), UnityEngine.Random.Range(0.7f, 1.3f));
            visual.transform.eulerAngles = new Vector3(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            if (renderer != null)
            {
                var limbRenderer = limb.GetComponent<SpriteRenderer>();
                renderer.sprite = bodySprite;
                renderer.flipX = UnityEngine.Random.Range(0f, 1f) > 0.5f;
                renderer.flipY = UnityEngine.Random.Range(0f, 1f) > 0.5f;
                if (limbRenderer != null)
                {
                    renderer.sortingLayerID = limbRenderer.sortingLayerID;
                    renderer.sortingOrder = limbRenderer.sortingOrder + 1;
                }
            }
        }
        else
        {
            Destroy(visual);
            return;
        }
        
        var sound = Resources.Load<AudioClip>("Sounds/webSplat");
        if (sound != null) 
            Sound.Play(sound, visual.transform.position);
        
        Destroy(visual, 20f);
    }

    internal void PlayRemotePlayerSound(PlayerSoundPacket packet)
    {
        if ((packet.SoundId & 0xf0000000u) == 0x80000000u)
        {
            var clip = ResourceManager.main == null ? null : ResourceManager.main.FootSound((SType)(packet.SoundId & 0xff));
            if (clip != null)
                Sound.Play(clip, new Vector2(packet.PositionX, packet.PositionY), false, true, null, packet.Volume / 64f, packet.Pitch / 64f);
            return;
        }

        if ((packet.SoundId & 0xff000000u) == 0x10000000u || (packet.SoundId & 0xff000000u) == 0x11000000u)
        {
            var sounds = (packet.SoundId & 0xff000000u) == 0x11000000u ? remoteBody?.deathNoises : remoteBody?.painNoises;
            var index = (int) (packet.SoundId & 0x00ffffffu);
            var clip = sounds != null && index < sounds.Count ? sounds[index] : null;
            if (clip != null)
                Sound.Play(clip, new Vector2(packet.PositionX, packet.PositionY), false, false, null, packet.Volume / 64f, packet.Pitch / 64f);
            return;
        }

        if ((packet.SoundId & 0xf0000000u) == 0x60000000u)
        {
            CustomWeaponsCompatibility.FindReloadSound(remoteBody == null || remoteBody.weapon == null ? null : remoteBody.weapon.stats, packet.SoundId).Let(
                    clip => Sound.Play(clip, new Vector2(packet.PositionX, packet.PositionY), false, false, null, packet.Volume / 64f, packet.Pitch / 64f)
            );
            return;
        }

        if ((packet.SoundId & 0xffff0000u) == 0x20000000u)
        {
            BuildAnimatedSoundCatalog();
            var index = (ushort) packet.SoundId;
            if (index < animatedSoundNames.Count)
            {
                var clip = Resources.Load<AudioClip>("Sounds/" + animatedSoundNames[index]);
                if (clip != null)
                    Sound.Play(clip, new Vector2(packet.PositionX, packet.PositionY), false, false, null, packet.Volume / 64f, packet.Pitch / 64f);
            }
            return;
        }

        if ((packet.SoundId & 0xff000000u) == 0x50000000u)
        {
            if (remoteTelekinesisSound == null)
            {
                var root = remoteAvatar == null ? gameObject : remoteAvatar;
                remoteTelekinesisSound = root.GetComponent<AudioSource>() ?? root.AddComponent<AudioSource>();
                remoteTelekinesisSound.clip = Resources.Load<AudioClip>("Sounds/Energy");
                remoteTelekinesisSound.loop = true;
                remoteTelekinesisSound.spatialBlend = 1f;
            }
            remoteTelekinesisSound.transform.position = new Vector2(packet.PositionX, packet.PositionY);
            remoteTelekinesisSound.volume = packet.Volume / 64f;
            remoteTelekinesisSound.pitch = packet.Pitch / 64f;
            
            if (packet.Volume > 0 && !remoteTelekinesisSound.isPlaying) 
                remoteTelekinesisSound.Play();
            else if (packet.Volume == 0 && remoteTelekinesisSound.isPlaying) 
                remoteTelekinesisSound.Stop();
            
            return;
        }

        if ((packet.SoundId & 0xff000000u) == 0x40000000u)
        {
            var name = packet.SoundId == 0x40000001u ? "Kick" : packet.SoundId == 0x40000002u ? "Hit" : packet.SoundId == 0x40000003u ? "boneCrunch" : "wepPickup";
            var clip = Resources.Load<AudioClip>("Sounds/" + name);
            if (clip != null)
                Sound.Play(clip, new Vector2(packet.PositionX, packet.PositionY), false, false, null, packet.Volume / 64f, packet.Pitch / 64f);
            return;
        }

        var sound = FindResourceSoundClip(packet.SoundId);
        if (sound != null)
            Sound.Play(sound, new Vector2(packet.PositionX, packet.PositionY), false, false, null, packet.Volume / 64f, packet.Pitch / 64f);
    }

    internal void PlayRemoteShot(ShotVisualPacket packet)
    {
        var origin = new Vector2(packet.OriginX, packet.OriginY);
        var direction = new Vector2(packet.DirectionX, packet.DirectionY);
        var up = new Vector2(packet.UpX, packet.UpY);
        var sprite = packet.WeaponSprite;
        var npcShot = packet.IsNpcShot;
        var spreadSeed = packet.SpreadSeed;
        var exactDirections = packet.ExactDirections;

        if (!IsFinite(origin.x) || !IsFinite(origin.y) || !IsFinite(direction.x) || !IsFinite(direction.y) || !IsFinite(up.x) || !IsFinite(up.y) || direction.sqrMagnitude < 0.01f || up.sqrMagnitude < 0.01f) 
            return;
        
        direction.Normalize();
        up.Normalize();
       
        var preset = WeaponPresetProvider.FindWeaponPreset(sprite);
        if (preset == null && remoteBody != null && remoteBody.weapon != null)
            preset = remoteBody.weapon.stats;
       
        if (preset == null)
            return;
        
        preset.fireSound.Let(s => Sound.Play(s, origin, false, false));
        
        if (preset.muzzleFlash != null)
        {
            var flash = Instantiate(preset.muzzleFlash, origin, Quaternion.identity);
            Destroy(flash, 0.4f);
        }

        if (preset.shootType != 1 && preset.range == 0f && remoteBody != null && CustomWeaponsCompatibility.TryPlayRemoteMelee(preset, remoteBody.weapon, remoteBody))
            return;

        if (preset.shootType == 1)
        {
            if (CustomWeaponsCompatibility.TryGetProjectileVisual(preset, out _))
            {
                var projectileCount = Mathf.Clamp(preset.bulletAmount, 1, 64);
                for (var index = 0; index < projectileCount; index++)
                {
                    var exactDirection = index < exactDirections.Length ? exactDirections[index] : Vector2.zero;
                    var projectileDirection = exactDirection.sqrMagnitude > 0.01f ? exactDirection.normalized : (direction + up * (preset.bulletSpread * SpreadValue(spreadSeed, index))).normalized;
                    PlayRemoteProjectile(preset, origin, projectileDirection, !npcShot);
                }
                return;
            }
            PlayRemoteProjectile(preset, origin, direction, !npcShot);
            return;
        }

        var count = Mathf.Clamp(preset.bulletAmount, 1, 12);
        for (var index = 0; index < count; index++)
        {
            var exactDirection = index < exactDirections.Length ? exactDirections[index] : Vector2.zero;
            var shotDirection = exactDirection.sqrMagnitude > 0.01f ? exactDirection.normalized : (direction + up * (preset.bulletSpread * SpreadValue(spreadSeed, index))).normalized;

            CreateRemoteTracer(preset, origin, FindRemoteShotEnd(origin, shotDirection, !npcShot, hitscan: true));
            CreateRemoteBulletImpact(preset, origin, shotDirection, !npcShot);
        }
    }

    private void PlayRemoteCasing()
    {
        if (remoteBody != null && remoteBody.weapon != null && remoteBody.weapon.casing != null)
            remoteBody.weapon.DoCasing();
    }

    internal void PlayRemoteReloadEffect(ReloadEffectPacket packet)
    {
        if (packet.Mag)
            CreateRemoteDroppedMagazine();
        else
            PlayRemoteCasing();
    }

    private void CreateRemoteDroppedMagazine()
    {
        var body = remoteBody;
        var weapon = body == null ? null : body.weapon;
        var stats = weapon == null ? null : weapon.stats;
        var sprite = stats == null ? null : stats.magSprite;
        if (weapon == null || sprite == null || CustomWeaponsCompatibility.SuppressMagazine(stats)) return;

        var prefab = Resources.Load<GameObject>("Spawnables/DropMag");
        if (prefab == null) return;
        var magazine = Instantiate(prefab, weapon.transform.TransformPoint(stats.magPosition), weapon.transform.rotation);
        if (magazine == null) return;

        if (!body.isRight) magazine.transform.localScale = new Vector2(-1f, 1f);
        var rigidbody = magazine.GetComponent<Rigidbody2D>();
        if (rigidbody != null)
        {
            rigidbody.velocity = body.lastMoveDir;
            rigidbody.angularVelocity = UnityEngine.Random.Range(-25f, 25f);
        }
        var renderer = magazine.GetComponent<SpriteRenderer>();
        if (renderer != null) renderer.sprite = sprite;
        var collider = magazine.GetComponent<BoxCollider2D>();
        if (collider != null && sprite.texture != null && sprite.pixelsPerUnit > 0f)
            collider.size = new Vector2(sprite.texture.width / sprite.pixelsPerUnit, sprite.texture.height / sprite.pixelsPerUnit);
        Destroy(magazine, 30f);
    }

    private void PlayRemoteProjectile(WeaponPreset preset, Vector2 origin, Vector2 direction, bool ignoreRemoteAvatar)
    {
        if (CustomWeaponsCompatibility.TryGetProjectileVisual(preset, out var customProjectile))
        {
            var customVisual = new GameObject("MP Custom Projectile Visual")
            {
                transform = { position = origin, right = direction }
            };
            customVisual.AddComponent<SpriteRenderer>().sprite = customProjectile.Sprite;
            remoteProjectiles.Enqueue(new RemoteProjectileVisual { Visual = customVisual, ExpiresAt = Time.unscaledTime + customProjectile.Lifetime });
            StartCoroutine(MoveRemoteCustomProjectile(customVisual, direction, customProjectile.Speed, customProjectile.Lifetime, customProjectile.Ricochets, ignoreRemoteAvatar));
            return;
        }

        GameObject visual = null;
        GameObject impactEffect = null;
        AudioClip explosionSound = null;
        var speed = 22f;
        var speedIncrease = 0f;
        var grenadeGravityScale = 1f;
        var ballisticGrenade = false;
        if (preset.tracerLine != null)
        {
            visual = Instantiate(preset.tracerLine, origin, Quaternion.identity);
            visual.name = "MP Projectile Visual";
            visual.transform.right = direction;
            BlackoutRule.MakeAlwaysBright(visual);
          
            var rocket = visual.GetComponentInChildren<RocketProjectile>(true);
            if (rocket != null)
            {
                if (rocket.moveSpeed > 0f) speed = rocket.moveSpeed;
                speedIncrease = rocket.moveSpeedSpeedUp;
                impactEffect = rocket.objOnDestroy;
                explosionSound = rocket.sound;
            }
           
            var grenade = visual.GetComponentInChildren<GrenadeScript>(true);
            if (grenade != null)
            {
                if (grenade.startSpeed > 0f) speed = grenade.startSpeed;
                impactEffect = grenade.objOnDestroy;
                explosionSound = grenade.explosionSound;
                var grenadeBody = grenade.GetComponent<Rigidbody2D>();
                if (grenadeBody != null) grenadeGravityScale = grenadeBody.gravityScale;
                ballisticGrenade = true;
            }
            foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            foreach (var collider in visual.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
            foreach (var rigidbody in visual.GetComponentsInChildren<Rigidbody2D>(true)) rigidbody.simulated = false;
            foreach (var source in visual.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
        }
        if (visual == null)
        {
            visual = new GameObject("MP Projectile Visual")
            {
                transform = { position = origin, right = direction }
            };
            var line = AddFallbackTracer(visual);
            line.SetPosition(0, origin - direction * 0.7f);
            line.SetPosition(1, origin);
        }
        remoteProjectiles.Enqueue(new RemoteProjectileVisual
        {
            Visual = visual,
            ImpactEffect = impactEffect,
            ExplosionSound = explosionSound,
            ExpiresAt = Time.unscaledTime + 5f
        });
       
        if (ballisticGrenade)
            StartCoroutine(MoveRemoteGrenade(visual, direction * speed, grenadeGravityScale, ignoreRemoteAvatar));
        else
            StartCoroutine(MoveRemoteProjectile(visual, direction, FindRemoteShotEnd(origin, direction, ignoreRemoteAvatar), speed, speedIncrease));
    }

    private static IEnumerator MoveRemoteProjectile(GameObject visual, Vector2 direction, Vector2 end, float speed, float speedIncrease)
    {
        var maximumLifetime = 2f;
        while (visual != null && maximumLifetime > 0f)
        {
            var current = (Vector2)visual.transform.position;
            var step = speed * Time.deltaTime;
            if (Vector2.Distance(current, end) <= step)
            {
                visual.transform.position = end;
                break;
            }
            visual.transform.position = current + direction * step;
            speed += speedIncrease * Time.deltaTime;
            maximumLifetime -= Time.deltaTime;
            yield return null;
        }
        if (visual != null) Destroy(visual);
    }

    private IEnumerator MoveRemoteGrenade(GameObject visual, Vector2 velocity, float gravityScale, bool ignoreRemoteAvatar)
    {
        var maximumLifetime = 5f;
        while (visual != null && maximumLifetime > 0f)
        {
            var current = (Vector2)visual.transform.position;
            velocity += Physics2D.gravity * gravityScale * Time.deltaTime;
            var next = current + velocity * Time.deltaTime;
            var hit = FindRemoteProjectileCollision(current, next, ignoreRemoteAvatar);
            visual.transform.position = hit.HasValue ? hit.Value : next;
            if (velocity.sqrMagnitude > 0.01f) visual.transform.right = velocity;
            if (hit.HasValue)
            {
                velocity = Vector2.zero;
            }
            maximumLifetime -= Time.deltaTime;
            yield return null;
        }
        if (visual != null) Destroy(visual);
    }

    private IEnumerator MoveRemoteCustomProjectile(GameObject visual, Vector2 direction, float speed, float lifetime, int ricochets, bool ignoreRemoteAvatar)
    {
        while (visual != null && lifetime > 0f)
        {
            var position = (Vector2)visual.transform.position;
            var distance = speed * Time.deltaTime;
            RaycastHit2D collision = default;
            foreach (var hit in Physics2D.RaycastAll(position, direction, distance))
            {
                var collider = hit.collider;
                if (collider == null || collider.isTrigger || (ignoreRemoteAvatar && remoteAvatar != null && collider.transform.IsChildOf(remoteAvatar.transform))) continue;
                collision = hit;
                break;
            }
            if (collision.collider == null) visual.transform.position = position + direction * distance;
            else
            {
                visual.transform.position = collision.point;
                var layer = collision.collider.gameObject.layer;
                if (ricochets <= 0 || (layer != LayerMask.NameToLayer("Ground") && layer != LayerMask.NameToLayer("Default"))) break;
                ricochets--;
                direction = Vector2.Reflect(direction, collision.normal).normalized;
                visual.transform.position = collision.point + direction * 0.01f;
                visual.transform.right = direction;
            }
            lifetime -= Time.deltaTime;
            yield return null;
        }
        if (visual != null) Destroy(visual);
    }

    internal void PlayRemoteProjectileImpact(ProjectileImpactPacket packet)
    {
        var position = new Vector2(packet.PositionX, packet.PositionY);
        var sprite = packet.WeaponSpriteId;
        if (!NetworkAvatarUtilities.IsFinite(position.x) || !NetworkAvatarUtilities.IsFinite(position.y)) return;

        RemoteProjectileVisual projectile = null;
        while (remoteProjectiles.Count > 0 && remoteProjectiles.Peek().ExpiresAt < Time.unscaledTime)
            remoteProjectiles.Dequeue();
        if (remoteProjectiles.Count > 0) projectile = remoteProjectiles.Dequeue();
        if (projectile == null)
        {
            var preset = WeaponPresetProvider.FindWeaponPreset(sprite);
            projectile = CreateRemoteProjectileVisualData(preset == null ? null : preset.tracerLine);
        }
        if (projectile == null) return;
        if (projectile.Visual != null) Destroy(projectile.Visual);
        CreateRemoteProjectileImpact(position, projectile.ImpactEffect, projectile.ExplosionSound, packet);
    }

    private RemoteProjectileVisual CreateRemoteProjectileVisualData(GameObject projectile)
    {
        if (projectile == null) return null;
        var result = new RemoteProjectileVisual { ExpiresAt = Time.unscaledTime + 5f };
        var rocket = projectile.GetComponentInChildren<RocketProjectile>(true);
        if (rocket != null)
        {
            result.ImpactEffect = rocket.objOnDestroy;
            result.ExplosionSound = rocket.sound;
        }
        var grenade = projectile.GetComponentInChildren<GrenadeScript>(true);
        if (grenade != null)
        {
            result.ImpactEffect = grenade.objOnDestroy;
            result.ExplosionSound = grenade.explosionSound;
        }
        return rocket == null && grenade == null ? null : result;
    }

    private static void CreateRemoteProjectileImpact(Vector2 position, GameObject impactEffect, AudioClip explosionSound, ProjectileImpactPacket packet)
    {
        if (impactEffect != null)
        {
            var effect = Instantiate(impactEffect, position, Quaternion.identity);
            BlackoutRule.MakeAlwaysBright(effect);
            foreach (var projectile in effect.GetComponentsInChildren<RocketProjectile>(true)) projectile.enabled = false;
            foreach (var grenade in effect.GetComponentsInChildren<GrenadeScript>(true)) grenade.enabled = false;
            foreach (var collider in effect.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
            foreach (var rigidbody in effect.GetComponentsInChildren<Rigidbody2D>(true)) rigidbody.simulated = false;
            Destroy(effect, 60f);
        }
        if (explosionSound != null) Sound.Play(explosionSound, position);
        CreateRemoteExplosionCracks(packet);
    }

    private void CreateRemoteTracer(WeaponPreset preset, Vector2 origin, Vector2 end)
    {
        GameObject visual = null;
        LineRenderer line = null;
        if (preset.tracerLine != null)
        {
            visual = Instantiate(preset.tracerLine, Vector3.zero, Quaternion.identity);
            line = visual.GetComponent<LineRenderer>();
            if (line == null) line = visual.GetComponentInChildren<LineRenderer>(true);
        }
        if (line == null)
        {
            if (visual != null) Destroy(visual);
            visual = new GameObject("MP Shot Tracer");
            line = AddFallbackTracer(visual);
        }
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.SetPosition(0, origin);
        line.SetPosition(1, end);
        Destroy(visual, 0.08f);
    }

    private Vector2 FindRemoteShotEnd(Vector2 origin, Vector2 direction, bool ignoreRemoteAvatar, bool hitscan = false)
    {
        var end = origin + direction * 100f;
        var closest = 100f;
        var hits = hitscan
            ? WorldBodyReplication.RaycastShot(origin, direction, 100f, Physics2D.DefaultRaycastLayers)
            : Physics2D.RaycastAll(origin, direction, 100f);
        foreach (var hit in hits)
        {
            var collider = hit.collider;
            if (collider == null || collider.isTrigger || (ignoreRemoteAvatar && remoteAvatar != null &&
                collider.transform.IsChildOf(remoteAvatar.transform))) continue;
            if (hit.distance < closest)
            {
                closest = hit.distance;
                end = hit.point;
            }
        }
        return end;
    }

    private Vector2? FindRemoteProjectileCollision(Vector2 origin, Vector2 end, bool ignoreRemoteAvatar)
    {
        var delta = end - origin;
        var distance = delta.magnitude;
        if (distance < 0.0001f) return null;
        foreach (var hit in Physics2D.RaycastAll(origin, delta / distance, distance))
        {
            var collider = hit.collider;
            if (collider == null || collider.isTrigger || (ignoreRemoteAvatar && remoteAvatar != null &&
                collider.transform.IsChildOf(remoteAvatar.transform))) continue;
            return hit.point;
        }
        return null;
    }

    private void CreateRemoteBulletImpact(WeaponPreset preset, Vector2 origin, Vector2 direction,
        bool ignoreRemoteAvatar)
    {
        if (preset == null || direction.sqrMagnitude < 0.01f) return;
        var penetration = preset.penetration;
        foreach (var hit in WorldBodyReplication.RaycastShot(origin, direction.normalized, preset.range,
            LayerMask.GetMask("Entity", "EntityStand", "Ground", "Default", "Water")))
        {
            var collider = hit.collider;
            if (collider == null || collider.isTrigger || (ignoreRemoteAvatar && remoteAvatar != null &&
                collider.transform.IsChildOf(remoteAvatar.transform))) continue;
            if (collider.transform.CompareTag("Water")) continue;
            if (collider.GetComponent<BodyScript>() != null)
            {
                penetration -= 2;
                if (penetration < 0) return;
                continue;
            }
            if (collider.GetComponent<LimbScript>() != null)
            {
                penetration--;
                if (penetration < 0) return;
                continue;
            }

            if (collider.transform.gameObject.CompareTag("Lamp")) return;

            if (preset.HitSounds != null && preset.HitSounds.Count > 0)
                Sound.Play(preset.HitSounds[UnityEngine.Random.Range(0, preset.HitSounds.Count)], hit.point);
            SpriteRenderer surface;
            if (collider.TryGetComponent<SpriteRenderer>(out surface))
            {
                var hole = new GameObject("MP BulletHole", typeof(SpriteRenderer));
                var renderer = hole.GetComponent<SpriteRenderer>();
                renderer.sprite = Resources.Load<Sprite>("Bhole/" + UnityEngine.Random.Range(1, 7));
                renderer.sortingOrder = surface.sortingOrder + 1;
                renderer.sortingLayerName = surface.sortingLayerName;
                renderer.material = Resources.Load<Material>("BaseSpriteMaterial");
                hole.transform.position = hit.point + hit.normal * UnityEngine.Random.Range(-0.03f, -0.25f);
                hole.transform.rotation = Quaternion.FromToRotation(Vector3.right, hit.normal);
                hole.transform.SetParent(collider.transform);
            }
            if (preset.hitSpark != null)
                Destroy(Instantiate(preset.hitSpark, hit.point, Quaternion.identity), 5f);
            return;
        }
    }

    private Vector2 SetTarget(PlayerSnapshotPose pose, Rigidbody2D body)
    {
        var position = new Vector2(pose.X, pose.Y);
        var rotation = Quaternion.Euler(0f, 0f, pose.Rotation);
        if (body == null) return position;
        SetTailTarget(body, position, rotation);
        return position;
    }

    private Vector2 SetQuantizedLimbTarget(PlayerSnapshotPose pose, Rigidbody2D body)
    {
        var position = new Vector2(pose.X, pose.Y);
        var rotation = Quaternion.Euler(0f, 0f, pose.Rotation);
        if (body != null) SetTailTarget(body, position, rotation);
        return position;
    }

    private void SetTailTarget(Rigidbody2D body, Vector2 position, Quaternion rotation)
    {
        if (body == null || PlayerCarrySystem.SetRemoteArmRotation(remoteBody, body, rotation)) return;
        SetTransformTarget(body.transform, new TargetState
        {
            position = position,
            rotation = rotation
        });
    }

    private void ApplyTailTarget(PlayerSnapshotTailState state, Rigidbody2D body, SpriteRenderer[] sprites, bool inVehicle, float bodyRotation)
    {
        var delta = new Vector2(state.OffsetX, state.OffsetY);
        var deltaAngle = state.Rotation;

        ApplyTailSpriteFlip(sprites, state.Flipped);
        ApplyTailSpriteColor(sprites, state.Colors);

        if (body == null)
            return;

        if (inVehicle)
        {
            SetVehicleTailRotationTarget(body, deltaAngle);
            return;
        }

        SetTailTarget(body, lastAuthoritativePosition + delta, Quaternion.Euler(0f, 0f, bodyRotation + deltaAngle));
    }

    private void SetVehicleTailRotationTarget(Rigidbody2D body, float localRotation)
    {
        var index = vehicleTailTargets.FindIndex(
            target => target.Body == body);

        if (index < 0)
            return;

        var state = vehicleTailTargets[index];
        var progress = Mathf.Clamp01((Time.unscaledTime - state.StartedAt) / SnapshotInterval);

        state.FromLocalRotation = Mathf.LerpAngle(state.FromLocalRotation, state.LocalRotation, progress);
        state.LocalRotation = localRotation;
        state.StartedAt = Time.unscaledTime;

        vehicleTailTargets[index] = state;
    }

    private void SetVehicleTailTransformTarget(Transform transform, float localRotation)
    {
        if (transform == null)
            return;

        var now = Time.unscaledTime;
        var index = vehicleTailTransformTargets.FindIndex(target => target.Transform == transform);

        if (index < 0)
        {
            vehicleTailTransformTargets.Add(
                new VehicleTailTransformTarget
                {
                    Transform = transform,
                    LocalRotation = localRotation,
                    FromLocalRotation = localRotation,
                    StartedAt = now
                });

            return;
        }

        var state = vehicleTailTransformTargets[index];
        var progress = Mathf.Clamp01((now - state.StartedAt) / SnapshotInterval);

        state.FromLocalRotation = Mathf.LerpAngle(state.FromLocalRotation, state.LocalRotation, progress);
        state.LocalRotation = localRotation;
        state.StartedAt = now;

        vehicleTailTransformTargets[index] = state;
    }

    private void ApplyTailTarget(PlayerSnapshotTailState state, Transform transform, SpriteRenderer[] sprites, bool inVehicle, float bodyRotation)
    {
        var delta = new Vector2(state.OffsetX, state.OffsetY);
        var deltaAngle = state.Rotation;

        ApplyTailSpriteFlip(sprites, state.Flipped);
        ApplyTailSpriteColor(sprites, state.Colors);

        if (transform == null)
            return;

        if (inVehicle)
        {
            SetVehicleTailTransformTarget(transform, deltaAngle);
            return;
        }

        SetTransformTarget(transform, new TargetState
        {
            position = new Vector3(lastAuthoritativePosition.x + delta.x, lastAuthoritativePosition.y + delta.y, transform.position.z),
            rotation = Quaternion.Euler(0f, 0f, bodyRotation + deltaAngle)
        });
    }

    private void ApplyWorldTransform(PlayerSnapshotPose pose, Transform transform)
    {
        var z = transform == null ? 0f : transform.position.z;
        SetTransformTarget(transform, new TargetState
        {
            position = new Vector3(pose.X, pose.Y, z),
            rotation = Quaternion.Euler(0f, 0f, pose.Rotation)
        });
    }

    private void ApplyLocalTransform(PlayerSnapshotPose pose, Transform transform)
    {
        if (transform == null) return;
        var target = new TargetState
        {
            position = new Vector3(pose.X, pose.Y, transform.localPosition.z),
            rotation = Quaternion.Euler(0f, 0f, pose.Rotation),
            local = true
        };
        SetTransformTarget(transform, target);
    }

    private void SetTransformTarget(Transform transform, TargetState target)
    {
        if (PlayerCarrySystem.MustLockRemoteCarryPose(remoteBody))
        {
            if (transform == remoteBody.Arms) PlayerCarrySystem.SetRemoteArmsRotation(remoteBody, target.rotation);
            return;
        }
        if (transform == null) return;
        TargetState previous;
        var firstTarget = !targets.TryGetValue(transform, out previous);
        target.position.z = target.local ? transform.localPosition.z : transform.position.z;
        if (!firstTarget)
        {
            var previousAngle = previous.rotation.eulerAngles.z;
            var angle = target.rotation.eulerAngles.z;
            target.rotation = Quaternion.Euler(0f, 0f,
                previousAngle + Mathf.DeltaAngle(previousAngle, angle));
        }
        var progress = PoseProgress;
        var fromPosition = receivedFirstSnapshot && !firstTarget ? previous.PositionAt(progress) : target.position;
        if (!target.local && snapshotMechanism != null)
        {
            target.mechanism = snapshotMechanism;
            target.mechanismPosition = target.MechanismOrigin;
            target.position -= snapshotMechanismPosition;
        }
        if (!target.local && receivedFirstSnapshot && !firstTarget && previous.mechanism != target.mechanism)
            fromPosition = transform.position - mechanismFrameOffset;
        targets[transform] = new TargetState
        {
            fromPosition = receivedFirstSnapshot && !firstTarget ? fromPosition - target.MechanismOrigin : target.position,
            fromRotation = receivedFirstSnapshot && !firstTarget ? Quaternion.Slerp(previous.fromRotation, previous.rotation, progress) : target.rotation,
            position = target.position,
            rotation = target.rotation,
            local = target.local,
            mechanism = target.mechanism,
            mechanismPosition = target.mechanismPosition
        };
    }

    private void WaitForPlayerSeparation()
    {
        waitingForPlayerSeparation = true;
        playerSeparationCheckAt = Time.unscaledTime + PlayerSeparationDelay;
    }

    private void ApplyPlayerCollisionRule(BodyScript? localBody)
    {
        if (localBody == null || remoteBody == null) return;
        if (collisionRuleLocalBody != localBody || localPositionRevision != LocalPlayerReplication.PositionRevision)
        {
            collisionRuleLocalBody = localBody;
            localPositionRevision = LocalPlayerReplication.PositionRevision;
            collisionRuleApplied = false;
            WaitForPlayerSeparation();
        }

        var lobbyAllowsCollisions = MultiplayerSession.PlayerCollisions && !PropHuntSystem.IsProp(localBody) && !PropHuntSystem.IsProp(remoteBody);
        if (collisionRuleApplied && collisionRulePlayerCollisions == lobbyAllowsCollisions &&
            (!lobbyAllowsCollisions || !waitingForPlayerSeparation)) return;

        localBody.GetComponentsInChildren(true, collisionRuleLocalColliders);
        if (lobbyAllowsCollisions && waitingForPlayerSeparation && receivedFirstSnapshot &&
            Time.unscaledTime >= playerSeparationCheckAt && localBody.rb != null && localBody.rb.simulated &&
            remoteBody.rb != null && remoteBody.rb.simulated)
        {
            Physics2D.SyncTransforms();
            waitingForPlayerSeparation = PlayersOverlap();
        }

        var collisionsEnabled = lobbyAllowsCollisions && !waitingForPlayerSeparation;
        if (collisionsEnabled && (PlayerCarrySystem.CarrierOf(remotePeerId) == MultiplayerSession.LocalPeerId ||
                                  PlayerCarrySystem.CarrierOf(MultiplayerSession.LocalPeerId) == remotePeerId)) return;

        foreach (var remoteCollider in remoteColliderTriggers.Keys)
        {
            if (remoteCollider == null || !remoteCollider.isActiveAndEnabled) continue;
            foreach (var localCollider in collisionRuleLocalColliders)
                if (localCollider != null && localCollider.isActiveAndEnabled &&
                    Physics2D.GetIgnoreCollision(remoteCollider, localCollider) == collisionsEnabled)
                    Physics2D.IgnoreCollision(remoteCollider, localCollider, !collisionsEnabled);
        }

        collisionRulePlayerCollisions = collisionsEnabled;
        collisionRuleApplied = true;
    }

    private bool PlayersOverlap()
    {
        foreach (var remoteCollider in remoteColliderTriggers.Keys)
        {
            if (remoteCollider == null || !remoteCollider.isActiveAndEnabled || remoteCollider.isTrigger) continue;
            foreach (var localCollider in collisionRuleLocalColliders)
            {
                if (localCollider == null || !localCollider.isActiveAndEnabled || localCollider.isTrigger) continue;
                var distance = remoteCollider.Distance(localCollider);
                if (distance.isValid && distance.distance <= 0.02f) return true;
            }
        }
        return false;
    }

    private void ApplyVisualState(PlayerSnapshotVisualState state, Transform root)
    {
        remoteVisualLayout = GetVisualLayout(remoteVisualLayout, root);
        foreach (var rendererState in state.Renderers)
        {
            var detachedHat = rendererState.Path.StartsWith(DetachedSeasonalHatPathPrefix, StringComparison.Ordinal);
            var path = detachedHat ? rendererState.Path.Substring(DetachedSeasonalHatPathPrefix.Length) : rendererState.Path;
            SpriteRenderer renderer;
            if (!remoteVisualLayout.RenderersByPath.TryGetValue(path, out renderer) || renderer == null)
                continue;
            if (detachedHat)
            {
                if (!renderer.TryGetComponent<SantaHatScript>(out _) || !renderer.gameObject.activeSelf) continue;
                if (receivedVisualState && renderer.enabled && renderer.gameObject.activeInHierarchy &&
                    renderer.TryGetComponent<Rigidbody2D>(out _))
                    ShowSeasonalHatFall(renderer);
                renderer.gameObject.SetActive(false);
                continue;
            }
            if (rendererState.Visible && !renderer.gameObject.activeSelf && renderer.TryGetComponent<SantaHatScript>(out _))
                renderer.gameObject.SetActive(true);
            renderer.enabled = rendererState.Visible;
            renderer.color = rendererState.Color;
            renderer.flipX = rendererState.FlipX;
            renderer.flipY = rendererState.FlipY;
        }
        foreach (var lightState in state.Lights)
        {
            Component light;
            if (!remoteVisualLayout.LightsByPath.TryGetValue(lightState.Path, out light) || light == null) continue;
            if (light.GetComponentInParent<Headlamp>() != null) continue;
            var behaviour = light as Behaviour;
            if (behaviour != null) behaviour.enabled = lightState.Visible;
            var light2D = light as UnityEngine.Experimental.Rendering.Universal.Light2D;
            if (light2D != null)
            {
                light2D.intensity = lightState.Intensity;
                light2D.color = lightState.Color;
            }
        }
        var expressions = root.GetComponentsInChildren<FacialExpression>(true);
        for (var index = 0; index < expressions.Length && index < state.FacialExpressions.Length; index++)
        {
            var sprite = FacialExpressionSprite(expressions[index], state.FacialExpressions[index]);
            if (sprite != null && expressions[index].head != null) expressions[index].head.sprite = sprite;
        }
        HideChildrenOfDisabledHeadAccessories(root);
        receivedVisualState = true;
    }

    private static void ShowSeasonalHatFall(SpriteRenderer renderer)
    {
        var transform = renderer.transform;
        var fallenHat = Instantiate(renderer.gameObject, transform.position, transform.rotation);
        fallenHat.AddComponent<NetworkReplica>();
        fallenHat.transform.localScale = transform.lossyScale;
        foreach (var collider in fallenHat.GetComponentsInChildren<Collider2D>(true))
            collider.enabled = false;
        foreach (var sprite in fallenHat.GetComponentsInChildren<SpriteRenderer>(true))
        {
            var color = sprite.color;
            color.a = 1f;
            sprite.color = color;
        }
        var body = fallenHat.GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.simulated = true;
        Destroy(fallenHat, 10f);
    }

    private void ApplyScarfState(PlayerSnapshotScarfState state)
    {
        if (!state.Visible)
        {
            if (remoteScarf != null) Destroy(remoteScarf);
            if (remoteScarfHold != null) Destroy(remoteScarfHold);
            remoteScarf = null;
            remoteScarfHold = null;
            return;
        }

        var startColor = (Color)state.StartColor;
        var endColor = (Color)state.EndColor;
        if (remoteScarf == null || remoteScarfHold == null) CreateRemoteScarf();
        if (remoteScarf == null) return;
        var scarf = remoteScarf.GetComponent<ScarfPhysics>();
        var line = scarf == null ? remoteScarf.GetComponent<LineRenderer>() : scarf.pointRenderer;
        if (line == null) return;
        line.startColor = startColor;
        line.endColor = endColor;
        if (remoteScarfHold != null)
        {
            var holdRenderer = remoteScarfHold.GetComponent<SpriteRenderer>();
            if (holdRenderer != null) holdRenderer.color = startColor;
        }
    }

    private void CreateRemoteScarf()
    {
        if (remoteBody == null) return;
        var limbs = remoteBody.limbs ?? [];
        if (limbs.Count < 2) return;
        var parent = limbs[1].transform;
        if (remoteScarf == null)
        {
            var prefab = Resources.Load<GameObject>("Scarf");
            if (prefab == null) return;
            remoteScarf = Instantiate(prefab, parent);
            remoteScarf.name = "MP Remote Scarf";
            remoteScarf.transform.localRotation = Quaternion.identity;
            remoteScarf.transform.localPosition = new Vector3(-0.067f, 0.052f, 0f);
            var scarf = remoteScarf.GetComponent<ScarfPhysics>();
            if (scarf != null)
            {
                scarf.refbody = remoteBody;
                scarf.enabled = true;
            }
        }
        CreateRemoteScarfHold(parent);
    }

    private void CreateRemoteScarfHold(Transform parent)
    {
        if (parent == null || remoteScarfHold != null) return;
        var sprite = Resources.Load<Sprite>("scarfImage");
        if (sprite == null) return;
        remoteScarfHold = new GameObject("MP Remote Scarf Hold", typeof(SpriteRenderer));
        remoteScarfHold.transform.SetParent(parent, false);
        remoteScarfHold.transform.localPosition = Vector3.zero;
        remoteScarfHold.transform.localRotation = Quaternion.identity;
        remoteScarfHold.transform.localScale = Vector3.one;
        var renderer = remoteScarfHold.GetComponent<SpriteRenderer>();
        var parentRenderer = parent.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = parentRenderer == null ? null : parentRenderer.sharedMaterial;
        renderer.color = parentRenderer == null ? Color.white : parentRenderer.color;
        renderer.sortingLayerID = parentRenderer == null ? 0 : parentRenderer.sortingLayerID;
        renderer.sortingOrder = parentRenderer == null ? 1 : parentRenderer.sortingOrder + 1;
    }

    private void SetRemoteFire(int limbIndex, LimbScript limb, bool burning)
    {
        GameObject visual;
        remoteFires.TryGetValue(limbIndex, out visual);
        if (!burning)
        {
            if (visual != null) Destroy(visual);
            remoteFires.Remove(limbIndex);
            return;
        }
        if (visual != null) return;

        var prefab = Resources.Load<GameObject>("Spawnables/FireParticle");
        if (prefab == null) return;
        visual = Instantiate(prefab, limb.transform.position, Quaternion.identity);
        visual.name = "MP Remote Fire";
        visual.transform.SetParent(limb.transform, true);
        BlackoutRule.MakeAlwaysBright(visual);
        foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (var behaviour in visual.GetComponentsInChildren<Behaviour>(true))
            if (behaviour.GetType().Name == "AudioSource") behaviour.enabled = false;
        remoteFires[limbIndex] = visual;
    }

    private void ApplyDismembermentVisuals()
    {
        if (remoteBody == null) return;
        foreach (var pair in originalDismemberSprites)
            if (pair.Key != null) pair.Key.sprite = pair.Value;
        foreach (var manager in remoteBody.GetComponentsInChildren<DismemberManager>(true))
        {
            var triggered = false;
            if (manager.dismemberLimbs != null)
            {
                foreach (var limb in manager.dismemberLimbs)
                {
                    if (limb == null || !limb.dismembered) continue;
                    triggered = true;
                    break;
                }
            }
            var managerId = manager.GetInstanceID();
            if (!triggered)
            {
                displayedDismembermentEffects.Remove(managerId);
                continue;
            }
            var showEffect = displayedDismembermentEffects.Add(managerId) && dismembermentVisualsInitialized;
            if (manager.dismemberJoint != null)
                foreach (var joint in manager.dismemberJoint)
                    if (joint != null) joint.enabled = false;
            if (manager.dismemberRender != null && manager.dismemberSprites != null)
            {
                var count = Mathf.Min(manager.dismemberRender.Length, manager.dismemberSprites.Length);
                for (var index = 0; index < count; index++)
                {
                    var render = manager.dismemberRender[index];
                    if (render != null)
                        render.sprite = manager.dismemberSprites[index];
                }
            }
            if (showEffect) SpawnRemoteDismembermentEffects(remoteBody, manager);
        }
        dismembermentVisualsInitialized = true;
    }

    internal static void SpawnRemoteDismembermentEffects(BodyScript body, DismemberManager manager)
    {
        if (HeadlessLobbyService.IsHeadlessMode || body == null || body.isRobot) return;
        var position = manager.transform.position;
        if (CameraFollow.cam != null && CameraFollow.cam.DistanceFromCam(position) < 4f)
        {
            CameraFollow.cam.AddRot(UnityEngine.Random.Range(-2.5f, 2.5f));
            CameraFollow.cam.AddOffset(new Vector2(UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(-0.5f, 0.5f)));
            CameraFollow.cam.CreateBloodSplat(position, body.bloodColor);
        }
        Sound.Play(Resources.Load<AudioClip>("Sounds/dismember" + UnityEngine.Random.Range(1, 4)), position, false, false);
        Sound.Play(Resources.Load<AudioClip>("Sounds/bloodDrip"), position, false, false, body.transform);
        var blood = Resources.Load<GameObject>("Spawnables/BloodSplashGoreBleed");
        if (blood != null)
        {
            var effect = Instantiate(blood, position, Quaternion.identity, body.transform);
            BlackoutRule.ApplyToObject(effect);
            Destroy(effect, 10f);
        }
        if (manager.lethal)
        {
            var gib = Resources.Load<GameObject>(manager.doDeHead ? "Spawnables/BrainDestroyGib" : "Spawnables/GutGib");
            if (gib != null)
            {
                var effect = Instantiate(gib, position, Quaternion.identity);
                BlackoutRule.ApplyToObject(effect);
            }
        }
        var gore = Resources.Load<GameObject>("Spawnables/GoreChunk");
        if (gore == null) return;
        var chunk = Instantiate(gore, position, Quaternion.identity);
        BlackoutRule.ApplyToObject(chunk);
        var particles = chunk.GetComponent<ParticleSystem>();
        if (particles != null)
        {
            var main = particles.main;
            main.startColor = body.bloodColor;
        }
        Destroy(chunk, LevelCleanupSystem.TraceLifetime);
    }

    private void CacheDismembermentVisuals()
    {
        originalDismemberSprites.Clear();
        if (remoteBody == null) return;
        foreach (var manager in remoteBody.GetComponentsInChildren<DismemberManager>(true))
        {
            if (manager.dismemberRender == null) continue;
            foreach (var renderer in manager.dismemberRender)
                if (renderer != null && !originalDismemberSprites.ContainsKey(renderer))
                    originalDismemberSprites.Add(renderer, renderer.sprite);
        }
    }

    private void SnapRemoteVehicleArmLimbs()
    {
        if (remoteBody == null || remoteBody.Arms == null ||
            remoteBody.limbs == null)
            return;

        foreach (var limb in remoteBody.limbs)
        {
            if (limb == null ||
                limb.dismembered ||
                limb.rb == null ||
                limb.transformToFollow == null)
                continue;

            var follow = limb.transformToFollow;

            if (follow != remoteBody.Arms &&
                !follow.IsChildOf(remoteBody.Arms))
                continue;

            limb.transform.position = follow.position;
            limb.transform.rotation = follow.rotation;

            limb.rb.position = follow.position;
            limb.rb.rotation = follow.eulerAngles.z;
            limb.rb.velocity = Vector2.zero;
            limb.rb.angularVelocity = 0f;
        }
    }

    private struct VehicleTailTarget
    {
        public Rigidbody2D Body;
        public float LocalRotation;
        public float FromLocalRotation;
        public float StartedAt;
    }

    private struct TargetState
    {
        public Vector3 fromPosition;
        public Quaternion fromRotation;
        public Vector3 position;
        public Quaternion rotation;
        public bool local;
        public Transform mechanism;
        public Vector3 mechanismPosition;
        public Vector3 MechanismOrigin => mechanism == null ? mechanismPosition : new Vector3(mechanism.position.x, mechanism.position.y, 0f);
        public Vector3 PositionAt(float progress) => Vector3.Lerp(fromPosition, position, progress) + MechanismOrigin;
    }

    private sealed class RemoteProjectileVisual
    {
        public GameObject Visual;
        public GameObject ImpactEffect;
        public AudioClip ExplosionSound;
        public float ExpiresAt;
    }

    private struct VehicleTailTransformTarget
    {
        public Transform Transform;
        public float LocalRotation;
        public float FromLocalRotation;
        public float StartedAt;
    }
}
