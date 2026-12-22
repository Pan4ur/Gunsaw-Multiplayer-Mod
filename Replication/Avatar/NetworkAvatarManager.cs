using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using static LocalPlayerReplication;
using static MultiplayerSession;
using static NetworkAvatarUtilities;

internal sealed class NetworkAvatarManager : MonoBehaviour
{
    internal static readonly Dictionary<ushort, NetworkAvatarReplication> replicas = new();
    internal const string ProtogenPrefabPath = "Enemies/RobotEnemy";
    private const string AlbinoPrefabPath = "Enemies/AlbinoEnemy";
    internal static readonly List<string> knownCharacterPrefabs = [];
    private static readonly Dictionary<string, string> characterDisplayNames = new();
    private string identitySent = "";
    private float nextIdentity;
    private static readonly Dictionary<int, BodyScript> lastDamageSources = new();
    private static readonly Dictionary<int, string> lastDamageSourceNames = new();
    private static readonly Dictionary<int, (ushort PeerId, PeerState? Connection)> lastDamageSourcePeers = new();
    private static readonly Dictionary<int, string> lastDamageWeapons = new();
    private static readonly Dictionary<int, float> lastDamageSourceTimes = new();
    private static readonly Dictionary<int, float> lastGrabSourceTimes = new();
    private static readonly Dictionary<int, PlayerDeathCause> environmentalDeathCauses = new();
    private static readonly Dictionary<int, float> environmentalDeathCauseTimes = new();
    private static readonly Dictionary<int, PlayerDeathCause> deathCauses = new();
    private static readonly Dictionary<int, float> localKillBloodTimes = new();
    private static readonly HashSet<int> announcedDeaths = [];
    internal static readonly HashSet<string> exhaustedLivesLobbies = [];
    private static BodyScript suppressNpcKillEffectFor;
    internal static BodyScript currentShooter;
    internal static ShotState activeShotState;
    internal static bool applyingNetworkPlayerDamage;
    private static int suppressedTargetScreenEffects;
    private static float suppressedCameraUntil = -1f;
    private static int remoteAvatarCreationDepth;
    private static BodyScript initialScaleAppliedBody;
    private static float initialScaleBase = float.NaN;
    private static float appliedInitialScale = float.NaN;
    private const string PvpRemoteTeam = "gunsaw_mp_remote_player";
    private static BodyScript currentSoundBody;
    internal static readonly List<string> animatedSoundNames = new();
    private static readonly Dictionary<string, ushort> animatedSoundIds = new(StringComparer.Ordinal);
    private static bool animatedSoundCatalogBuilt;
    private static int currentFootstepSurface = -1;
    private static float nextTelekinesisSound;
    private static RocketProjectile activeRocketProjectile;
    private static BodyScript replicatedExplosionShooter;
    private static WeaponPreset? replicatedExplosionWeapon;
    private static readonly ConditionalWeakTable<Component, WeaponPreset> projectileWeapons = new();
    internal static ushort replicatedExplosionImpulseExclusionPeerId;
    private static int nextShotSpreadSeed;
    private static readonly HashSet<WebScript> localVelvetWebs = [];
    
    internal static void UnregisterReplica(NetworkAvatarReplication replica)
    {
        if (ReferenceEquals(replica, null)) return;
        NetworkAvatarReplication current;
        if (replicas.TryGetValue(replica.remotePeerId, out current) && ReferenceEquals(current, replica))
            replicas.Remove(replica.remotePeerId);
    }

    internal static NetworkAvatarReplication GetOrCreateReplica(ushort peerId)
    {
        var local = LocalPlayerReplication.Instance;
        if (local == null || peerId == 0 || peerId == LocalPeerId) return null;
        var peer = GetPeer(peerId);
        if (peer == null) return null;
        if (replicas.TryGetValue(peerId, out var replica) && replica != null)
        {
            if (ReferenceEquals(replica.remotePeer, peer)) return replica;
            replica.DestroyRemote();
            UnityEngine.Object.Destroy(replica);
        }
        replica = local.gameObject.AddComponent<NetworkAvatarReplication>();
        replica.remotePeerId = peerId;
        replica.remotePeer = peer;
        replicas[peerId] = replica;
        return replica;
    }

    internal static NetworkAvatarReplication ReplicaForBody(BodyScript body)
    {
        if (body == null) return null;
        foreach (var replica in replicas.Values)
            if (replica != null && replica.remoteBody == body) return replica;
        return null;
    }

    internal static BodyScript RemoteBodyForPeer(ushort peerId) =>
        replicas.TryGetValue(peerId, out var replica) && replica != null ? replica.remoteBody : null;

    internal static RemotePlayerInfo[] RemotePlayers()
    {
        var result = new List<RemotePlayerInfo>(replicas.Count);
        foreach (var pair in replicas)
            if (pair.Value != null)
                result.Add(new RemotePlayerInfo
                {
                    PeerId = pair.Key,
                    Name = pair.Value.remoteName,
                    Body = pair.Value.remoteBody,
                    AuthoritativePosition = pair.Value.lastAuthoritativePosition,
                    HasAuthoritativePosition = pair.Value.hasAuthoritativePosition,
                    PingMs = PeerPing(pair.Key)
                });
        result.Sort((left, right) => left.PeerId.CompareTo(right.PeerId));
        return result.ToArray();
    }

    internal static string RemoteNameForBody(BodyScript body)
    {
        var replica = ReplicaForBody(body);
        return replica == null ? "Player" : replica.remoteName;
    }

    internal static bool IsRemoteAvatarBody(BodyScript body)
    {
        return ReplicaForBody(body) != null;
    }

    internal static bool IsRemoteReplicaBody(BodyScript body)
    {
        return body != null && (ReplicaForBody(body) != null || body.GetComponentInParent<NetworkReplica>() != null);
    }

    internal static void CleanupDisconnectedReplicas()
    {
        var stale = new List<ushort>();
        foreach (var pair in replicas)
            if (pair.Value == null || !ReferenceEquals(pair.Value.remotePeer, GetPeer(pair.Key))) stale.Add(pair.Key);
        foreach (var peerId in stale)
        {
            NetworkAvatarReplication replica;
            if (replicas.TryGetValue(peerId, out replica) && replica != null)
            {
                replica.DestroyRemote();
                UnityEngine.Object.Destroy(replica);
            }
            replicas.Remove(peerId);
        }
    }

    internal static void DestroyAllReplicas()
    {
        foreach (var replica in new List<NetworkAvatarReplication>(replicas.Values))
            if (replica != null)
            {
                replica.DestroyRemote();
                UnityEngine.Object.Destroy(replica);
            }
        replicas.Clear();
    }

    internal static void CreateRemoteExplosionCracks(Vector2 position)
    {
        var trace = CaptureExplosionTrace(position);
        CreateRemoteExplosionCracks(new ProjectileImpactPacket(position.x, position.y, "",
            trace.HasBackgroundCrack, trace.BackgroundCrackRotation, trace.BackgroundCrackFlipX,
            trace.BackgroundCrackFlipY, trace.HasFloorCrack, trace.FloorCrackPosition.x,
            trace.FloorCrackPosition.y, trace.FloorCrackFlipX));
    }

    internal static void CreateRemoteExplosionCracks(ProjectileImpactPacket packet)
    {
        var position = new Vector2(packet.PositionX, packet.PositionY);
        var backgroundCrack = Resources.Load<GameObject>("Spawnables/BackgroundCrack");
        if (packet.HasBackgroundCrack)
        {
            var crack = InstantiateExplosionCrack(backgroundCrack, position, Quaternion.Euler(0f, 0f, packet.BackgroundCrackRotation));
            SetCrackFlip(crack, packet.BackgroundCrackFlipX, packet.BackgroundCrackFlipY);
            if (crack != null) 
                Destroy(crack, LevelCleanupSystem.TraceLifetime);
        }

        var floorCrack = Resources.Load<GameObject>("Spawnables/FloorCrack");
        if (packet.HasFloorCrack)
        {
            var crack = InstantiateExplosionCrack(floorCrack, new Vector2(packet.FloorCrackX, packet.FloorCrackY), Quaternion.identity);
            SetCrackFlip(crack, packet.FloorCrackFlipX, false);
            if (crack != null) 
                Destroy(crack, LevelCleanupSystem.TraceLifetime);
        }
    }

    private static ExplosionTrace CaptureExplosionTrace(Vector2 position)
    {
        var trace = new ExplosionTrace();
        foreach (var wall in GameManager.wallColls)
        {
            if (wall == null || !wall.OverlapPoint(position)) continue;
            trace.HasBackgroundCrack = true;
            trace.BackgroundCrackRotation = UnityEngine.Random.Range(0f, 360f);
            trace.BackgroundCrackFlipX = UnityEngine.Random.Range(0f, 1f) > 0.5f;
            trace.BackgroundCrackFlipY = UnityEngine.Random.Range(0f, 1f) > 0.5f;
            break;
        }
        foreach (var hit in Physics2D.RaycastAll(position, Vector2.down, 10f, LayerMask.GetMask("Ground")))
        {
            if (hit.rigidbody != null) continue;
            trace.HasFloorCrack = true;
            trace.FloorCrackPosition = hit.point;
            trace.FloorCrackFlipX = UnityEngine.Random.Range(0f, 1f) > 0.5f;
            break;
        }
        return trace;
    }

    private static GameObject InstantiateExplosionCrack(GameObject prefab, Vector2 position, Quaternion rotation)
    {
        if (prefab == null) return null;
        var crack = Instantiate(prefab, position, rotation);
        var sourceRenderer = prefab.GetComponent<SpriteRenderer>();
        var renderer = crack.GetComponent<SpriteRenderer>();
        if (sourceRenderer != null && renderer != null)
        {
            renderer.sortingLayerID = sourceRenderer.sortingLayerID;
            renderer.sortingOrder = sourceRenderer.sortingOrder;
        }
        return crack;
    }

    private static void SetCrackFlip(GameObject crack, bool flipX, bool flipY)
    {
        if (crack == null) return;
        var renderer = crack.GetComponent<SpriteRenderer>();
        if (renderer == null) return;
        renderer.flipX = flipX;
        renderer.flipY = flipY;
    }

    internal readonly struct SuppressedTeleportBody
    {
        internal readonly BodyScript Body;
        internal readonly Vector3 Position;
        internal readonly bool IsPlayer;

        internal SuppressedTeleportBody(BodyScript body)
        {
            Body = body;
            Position = body.transform.position;
            IsPlayer = body.isPlayer;
        }
    }

    internal static void RecordBodyColliderHit(BodyScript body, LimbScript limb)
    {
        if (!IsConnected ||
            activeShotState == null ||
            activeShotState.Weapon == null ||
            body == null ||
            limb == null)
            return;

        var replica = NetworkAvatarManager.ReplicaForBody(body);

        if (replica == null || replica.remotePeerId == 0)
            return;

        if (!activeShotState.PendingBodyColliderHits.TryGetValue(replica.remotePeerId, out var queue))
        {
            queue = new Queue<LimbScript>();
            activeShotState.PendingBodyColliderHits[replica.remotePeerId] = queue;
        }

        queue.Enqueue(limb);
    }

    internal static bool TakeBodyColliderHit(ShotState state, ushort targetPeerId, LimbScript limb)
    {
        if (state == null || targetPeerId == 0 || limb == null)
            return false;

        if (!state.PendingBodyColliderHits.TryGetValue(targetPeerId, out var queue))
            return false;

        if (queue.Count == 0)
            return false;

        if (queue.Peek() != limb)
            return false;

        queue.Dequeue();

        if (queue.Count == 0)
            state.PendingBodyColliderHits.Remove(targetPeerId);

        return true;
    }

    internal static void AddForceAtPositionWithPropAuthority(Rigidbody2D rb, Vector2 force, Vector2 position, ForceMode2D mode)
    {
        if (!rb.simulated) return;
        if (activeShotState != null)
        {
            activeShotState.HitRigidbody = rb;
            activeShotState.HitImpulse = mode == ForceMode2D.Impulse ? force : force * Time.fixedDeltaTime;
        }
        rb.AddForceAtPosition(force, position, mode);
        NpcReplication.QueueClientCorpseImpulse(rb, force, position, mode);
        TryTakePropAuthority(rb);
    }

    internal static void AddForceWithPropAuthority(Rigidbody2D rb, Vector2 force, ForceMode2D mode)
    {
        PropHuntSystem.KickHit(currentShooter, rb);
        rb.AddForce(force, mode);
        NpcReplication.QueueClientCorpseImpulse(rb, force, rb.worldCenterOfMass, mode);
        TryTakePropAuthority(rb);
    }

    private static void TryTakePropAuthority(Rigidbody2D rb)
    {
        if (!IsConnected || IsHost || rb == null)
            return;

        var player = PlayerScript.player;
        if (player == null || currentShooter != player.bodyScript)
            return;

        GunsawMultiplayerPlugin.World?.QueueLevitated(rb);
    }

    internal static void EndWeaponShot(ShotState state)
    {
        if (state != null)
        {
            foreach (var collider in state.DisabledColliders)
                if (collider != null) collider.enabled = true;
            currentShooter = state.PreviousShooter;
            activeShotState = state.PreviousShotState;
        }
        else
        {
            currentShooter = null;
            activeShotState = null;
        }
    }

    internal sealed class ShotState
    {
        internal BodyScript PreviousShooter;
        internal ShotState PreviousShotState;
        internal WeaponScript Weapon;
        internal WeaponPreset? ExplosionWeapon;
        internal bool IsExplosion;
        internal int AmmoBefore;
        internal float CooldownBefore;
        internal int SpreadSeed;
        internal int SpreadIndex;
        internal readonly List<Vector2> ShotDirections = new();
        internal readonly HashSet<string> DestroyedLampIds = new();
        internal readonly List<string> NewlyDestroyedLampIds = new();
        internal Vector2 Origin;
        internal Vector2 Direction;
        internal Vector2 Up;
        internal string WeaponSprite = "";
        internal Rigidbody2D HitRigidbody;
        internal LimbScript? DamageLimb;
        internal float? LocalHealthBeforeDamage;
        internal Vector2 HitImpulse;
        internal readonly List<PlayerWound> Wounds = new();
        internal List<(ushort Target, PlayerDamagePacket Damage)>? ControlledHits;
        internal readonly List<Collider2D> DisabledColliders = new();
        internal readonly Dictionary<ushort, Queue<float>> PendingBaseDamage = new();
        internal readonly Dictionary<ushort, Queue<LimbScript>> PendingBodyColliderHits = new();
    }

    internal sealed class TargetScreenEffectState
    {
        internal bool Suppress;
        internal float ScreenShake;
    }

    internal sealed class PlayerWound
    {
        internal ushort TargetPeerId;
        internal short LimbIndex;
        internal Vector2 LocalPoint;
        internal Vector2 Direction;
        internal Vector2 HitImpulse;
        internal string WeaponSprite;
        internal string WoundSprite;
        internal bool HasSplash;
        internal bool Critical;
        internal float BaseDamage;
        internal bool BodyColliderHit;
        internal bool IsRozaShot;
    }

    internal static void ReplicateExplosion(GameObject explosionObject, Vector2 position,
        float range, float force, bool playExplosionSound)
    {
        if (!IsConnected || !IsHost || !NetworkAvatarUtilities.IsFinite(position.x) ||
            !NetworkAvatarUtilities.IsFinite(position.y) || !NetworkAvatarUtilities.IsFinite(range) || !NetworkAvatarUtilities.IsFinite(force) || range <= 0f || force <= 0f)
            return;
        GunsawMultiplayerPlugin.World?.BroadcastExplosion(explosionObject, position, range, force,
            replicatedExplosionImpulseExclusionPeerId, playExplosionSound);
    }

    internal static void ConfigureProjectileCollisions(Component projectile, BodyScript shooter)
    {
        if (projectile != null && activeShotState?.Weapon is WeaponScript weapon && weapon.body == shooter && weapon.stats != null)
        {
            projectileWeapons.Remove(projectile);
            projectileWeapons.Add(projectile, weapon.stats);
        }
        var player = PlayerScript.player;
        if (!IsConnected || (PvpEnabled && !TeamSystem.Enabled && !PropHuntSystem.Enabled) ||
            LocalPlayerReplication.Instance == null || projectile == null || player == null ||
            shooter != player.bodyScript) return;
        
        foreach (var projectileCollider in projectile.GetComponentsInChildren<Collider2D>(true))
        foreach (var replica in replicas.Values)
        {
            if (replica == null || (PvpEnabled && !TeamSystem.BlocksFriendlyDamage(LocalPeerId, replica.remotePeerId)))
                continue;
            
            foreach (var remoteCollider in replica.remoteColliderTriggers.Keys)
                if (projectileCollider != null && remoteCollider != null)
                    Physics2D.IgnoreCollision(projectileCollider, remoteCollider, true);
        }
    }

    internal static BodyScript ProjectileOwner(GameObject projectile)
    {
        if (projectile == null) return null;
        var rocket = projectile.GetComponentInChildren<RocketProjectile>(true);
        if (rocket != null) return rocket.origBody;
        var grenade = projectile.GetComponentInChildren<GrenadeScript>(true);
        return grenade == null ? null : grenade.origBody;
    }

    private static WeaponPreset? ProjectileWeapon(GameObject projectile)
    {
        if (projectile == null) 
            return null;
            
        Component component = projectile.GetComponentInChildren<RocketProjectile>(true);
        
        if (component == null) 
            component = projectile.GetComponentInChildren<GrenadeScript>(true);
            
        return component != null && projectileWeapons.TryGetValue(component, out var preset) ? preset : null;
    }

    internal static void CompleteWeaponShot(ShotState state, bool completed)
    {
        try
        {
            var player = PlayerScript.player;
            var shooter = state == null || state.Weapon == null ? null : state.Weapon.body;
            var localPlayerShot = player != null && shooter == player.bodyScript;
            var hostNpcShot = IsHost && shooter != null && !shooter.isPlayer &&
                shooter.GetComponentInParent<NetworkReplica>() == null;
            if (!completed || state == null || state.Weapon == null || shooter == null ||
                (!localPlayerShot && !hostNpcShot) ||
                !CustomWeaponsCompatibility.DidFireWeapon(state.Weapon, state.AmmoBefore, state.CooldownBefore)) return;
            if (localPlayerShot && LogicTickService.CanSimulate)
                LogicTickService.PublishWeaponActivity(LocalPeerId, "WEAPONFIRED", state.Weapon.stats?.name ?? "", state.Origin);
            if (!IsConnected) return;
            var targetPeers = new List<ushort>();
            foreach (var wound in state.Wounds)
                if (wound.TargetPeerId != 0 && !targetPeers.Contains(wound.TargetPeerId))
                    targetPeers.Add(wound.TargetPeerId);
            
            Send(new ShotVisualPacket(state.Origin.x, state.Origin.y, state.Direction.x, state.Direction.y, state.Up.x, state.Up.y,
                state.WeaponSprite, hostNpcShot, [.. targetPeers], state.SpreadSeed, [..state.ShotDirections], []));
            if (LogicTickService.NeedsHitControl)
                SubmitControlledShots(state, shooter);
            else
                foreach (var wound in state.Wounds)
                    SendRemotePlayerWound(wound, wound.BaseDamage > 20f || wound.Critical, shooter);
        }
        finally { EndWeaponShot(state); }
    }

    internal static void RecordRemoteWound(WeaponScript weapon, LimbScript limb, Vector2 hitpoint,
        Vector2 direction, GameObject splash)
    {
        var replica = limb == null ? null : NetworkAvatarManager.ReplicaForBody(limb.body);
        if (!IsConnected || activeShotState == null || replica == null ||
weapon != activeShotState.Weapon) return;
        var limbs = replica.remoteBody.limbs ?? [];
        var limbIndex = limbs.IndexOf(limb);
        if (limbIndex < 0 || limbIndex > short.MaxValue) return;
        var woundRenderer = FindLatestWound(limb, hitpoint);
        var bodyColliderHit = TakeBodyColliderHit(activeShotState, replica.remotePeerId, limb);
        var hitRigidbody = bodyColliderHit ? limb.body.rb : limb.rb;
        activeShotState.Wounds.Add(new PlayerWound
        {
            TargetPeerId = replica.remotePeerId,
            LimbIndex = (short)limbIndex,
            LocalPoint = limb.transform.InverseTransformPoint(hitpoint),
            Direction = direction,
            WeaponSprite = NetworkAvatarUtilities.SpriteId(weapon == null || weapon.stats == null ? null : weapon.stats.sprite),
            WoundSprite = NetworkAvatarUtilities.SpriteId(woundRenderer == null ? null : woundRenderer.sprite),
            HasSplash = splash != null,
            Critical = limb.isCritical,
            BaseDamage = TakeBaseDamage(activeShotState, replica.remotePeerId),
            BodyColliderHit = bodyColliderHit,
            HitImpulse = hitRigidbody != null && activeShotState.HitRigidbody == hitRigidbody ? activeShotState.HitImpulse : Vector2.zero,
            IsRozaShot = weapon.isRoza
        });
    }

    internal static void ObserveLocalWeaponHit(BodyScript victim)
    {
        if (!LogicTickService.CanSimulate || victim == null || IsRemoteReplicaBody(victim)) return;
        var weapon = activeShotState?.Weapon;
        if (weapon == null || weapon.body == null || weapon.body != PlayerScript.player?.bodyScript || weapon.stats == null) return;
        LogicTickService.PublishWeaponHit(LocalPeerId, victim, weapon.stats.name);
    }

    private static void SendRemotePlayerWound(
        PlayerWound wound,
        bool createScreenCrack, BodyScript source)
    {
        var target = RemoteBodyForPeer(wound.TargetPeerId);
        if (TeamSystem.BlocksFriendlyDamage(PeerIdOfBody(source), wound.TargetPeerId)) return;
        if (source != null && source.isPlayer && NoPvpZoneRuntime.Protects(target, wound.TargetPeerId)) return;
        var type = IsHost
            ? PacketType.PlayerDamage
            : PacketType.PvpDamage;

        Send(
            new PlayerWoundPacket(
                type,
                wound.LimbIndex,
                wound.LocalPoint.x,
                wound.LocalPoint.y,
                wound.Direction.x,
                wound.Direction.y,
                wound.WeaponSprite,
                wound.WoundSprite,
                wound.HasSplash,
                createScreenCrack,
                AdvancedLogicOwnerModifiers.OutgoingDamage(source, wound.BaseDamage),
                wound.BodyColliderHit,
                wound.IsRozaShot,
                source != null && source.isPlayer,
                PeerIdOfBody(source),
                wound.HitImpulse.x,
                wound.HitImpulse.y
            ),
            wound.TargetPeerId
        );
    }

    private static void SubmitControlledShots(ShotState shot, BodyScript source)
    {
        if (shot.ControlledHits == null) return;
        foreach (var hit in shot.ControlledHits)
        {
            PlayerDamagePacket? effect = null;
            var index = shot.Wounds.FindIndex(wound => wound.TargetPeerId == hit.Target && wound.LimbIndex == hit.Damage.LimbIndex);
            if (index >= 0)
            {
                var wound = shot.Wounds[index];
                shot.Wounds.RemoveAt(index);
                effect = PlayerDamagePacket.Wound(wound.LimbIndex, wound.LocalPoint.x, wound.LocalPoint.y, wound.Direction.x,
                    wound.Direction.y, wound.WeaponSprite, wound.WoundSprite, wound.HasSplash, wound.BaseDamage > 20f || wound.Critical,
                    AdvancedLogicOwnerModifiers.OutgoingDamage(source, wound.BaseDamage), wound.BodyColliderHit, wound.IsRozaShot,
                    hit.Damage.HasPlayerSource, hit.Damage.SourcePeerId, wound.HitImpulse.x, wound.HitImpulse.y);
            }
            SubmitControlledHit(hit.Target, hit.Damage, effect);
        }
    }

    private static void SubmitControlledHit(ushort target, PlayerDamagePacket damage, PlayerDamagePacket? wound = null)
    {
        if (!TryGetPeerSession(target, out _, out var session)) return;
        var hit = new ControlledHitPacket(CurrentSceneEpoch, target, session, damage, wound);
        if (IsHost) HandleControlledHit(damage.SourcePeerId, hit, fromNetwork: false);
        else Send(hit, HostPeerId);
    }

    private static void PumpControlledHits()
    {
        for (var index = 0; index < 64 && TryTakeControlledHit(out var sender, out var hit); index++)
        {
            if (IsHost) HandleControlledHit(sender, hit, fromNetwork: true);
            else if (sender == HostPeerId && hit.Target == LocalPeerId && hit.TargetSession == LocalSessionSequence &&
                PlayerScript.player?.bodyScript is BodyScript body && body != null &&
                LogicTickService.IsLoadedMapEpoch(hit.Epoch, body.gameObject.scene.handle))
            {
                if (LogicTickService.NeedsDeathControl) AdvancedLogicControlledDeath.ReceiveHit(body, hit);
                else ApplyControlledDamage(body, hit.Damage, hit.Wound);
            }
        }
    }

    private static void HandleControlledHit(ushort sender, ControlledHitPacket hit, bool fromNetwork)
    {
        if (!LogicTickService.NeedsHitControl || hit.Epoch != CurrentSceneEpoch || sender == hit.Target ||
            fromNetwork && (!PvpEnabled || sender == 0 || !TryGetPeerSession(sender, out _, out _))) return;
        var local = hit.Target == LocalPeerId;
        if (!local && !CanReceivePeerState(hit.Target, hit.TargetSession)) return;
        var body = local ? PlayerScript.player?.bodyScript : RemoteBodyForPeer(hit.Target);
        var source = fromNetwork ? RemoteBodyForPeer(sender) : null;
        if (body == null || !body.isAlive || !LogicTickService.IsLoadedMapEpoch(hit.Epoch, body.gameObject.scene.handle) ||
            fromNetwork && (source == null || source.gameObject.scene != body.gameObject.scene) ||
            KartPassengers.IsProtectedPassenger(body) || PropHuntSystem.IsProtectedHunter(body) ||
            sender != 0 && (!PvpEnabled || TeamSystem.BlocksFriendlyDamage(sender, hit.Target) || NoPvpZoneRuntime.Protects(body, hit.Target))) return;
        var amount = hit.Damage.Amount;
        if (!LogicTickService.AdjustGameplayDamage(hit.Target, body, ref amount)) return;
        var damage = PlayerDamagePacket.Damage(amount, hit.Damage.Critical, sender != 0, sender,
            fromNetwork ? MultiplayerSession.PlayerName(sender) : hit.Damage.SourceName, hit.Damage.SourceWeapon, hit.Damage.LimbIndex);
        var wound = hit.Wound is PlayerDamagePacket effect ? ScaleControlledWound(effect, amount / hit.Damage.Amount, sender) : (PlayerDamagePacket?)null;
        if (local) ApplyControlledDamage(body, damage, wound);
        else
        {
            var hitId = LogicTickService.NeedsDeathControl && ReplicaForBody(body) is NetworkAvatarReplication replica
                ? AdvancedLogicControlledDeath.Issue(replica, hit.Epoch) : 0;
            Send(new ControlledHitPacket(hit.Epoch, hit.Target, hit.TargetSession, damage, wound, hitId), hit.Target, targetSession: hit.TargetSession);
        }
    }

    private static PlayerDamagePacket ScaleControlledWound(PlayerDamagePacket wound, float ratio, ushort sender) =>
        PlayerDamagePacket.Wound(wound.LimbIndex, wound.LocalPointX, wound.LocalPointY, wound.DirectionX, wound.DirectionY,
            wound.WeaponSprite, wound.WoundSprite, wound.HasSplash, wound.CreateScreenCrack,
            Mathf.Min(AdvancedPlayerActionPacket.MaxHealthAmount, wound.BaseDamage * ratio), wound.BodyColliderHit,
            wound.IsRozaShot, sender != 0, sender, wound.HitKnockbackX, wound.HitKnockbackY);

    internal static void ApplyControlledDamage(BodyScript body, PlayerDamagePacket damage, PlayerDamagePacket? wound)
    {
        var wasAlive = body.isAlive;
        var before = body.health;
        ApplyPlayerDamage(body, damage, allowDeathTrigger: false, beforeApply: () => RecordNetworkPlayerDamageSource(body, damage),
            evaluateMapDamage: false);
        if (body.health < before && wound is PlayerDamagePacket effect) ApplyNetworkWound(body, effect, wasAlive);
    }

    internal static bool WouldControlledHitKill(BodyScript body, PlayerDamagePacket packet)
    {
        if (Time.unscaledTime < localRespawnProtectionUntil || PropHuntSystem.IsProtectedHunter(body) ||
            KartPassengers.IsProtectedPassenger(body) || !PlayerDamageSourceAllowed(body, packet)) return false;
        var amount = EffectivePlayerDamage(body, packet.Amount);
        return amount > 0 && amount >= body.health;
    }

    private static bool PlayerDamageSourceAllowed(BodyScript body, PlayerDamagePacket packet) =>
        !packet.HasPlayerSource || !TeamSystem.BlocksFriendlyDamage(packet.SourcePeerId, LocalPeerId) &&
        (packet.SourcePeerId == LocalPeerId || !NoPvpZoneRuntime.Protects(body, LocalPeerId));

    private static float EffectivePlayerDamage(BodyScript body, float amount) =>
        LobbyHealthRule.ClampDamage(body, AdvancedLogicOwnerModifiers.IncomingDamage(body, amount));

    internal static uint PlayerActionSoundId(string name)
    {
        if (name == "Kick") return 0x40000001u;
        if (name == "Hit") return 0x40000002u;
        if (name == "boneCrunch") return 0x40000003u;
        return NetworkWireId.FromResourceName(name);
    }

    internal static void LoadPlayerSoundClips()
    {
        if (playerSoundClipsLoaded) return;
        playerSoundClipsLoaded = true;
        foreach (var clip in Resources.LoadAll<AudioClip>("Sounds"))
            if (clip != null) playerSoundClips[NetworkWireId.FromResourceName(clip.name)] = clip;
    }

    internal static AudioClip? FindResourceSoundClip(uint id)
    {
        LoadPlayerSoundClips();
        return playerSoundClips.TryGetValue(id, out var clip) ? clip : null;
    }

    internal static readonly Dictionary<uint, AudioClip> playerSoundClips = new();
    private static bool playerSoundClipsLoaded;
    internal static ShotState BeginWeaponShot(WeaponScript weapon)
    {
//        if (MultiplayerSession.IsConnected && weapon != null && !weapon.dismembered && weapon.body != null &&
//            weapon.body.IsConsc() && weapon.cooldown < 0f && weapon.ammo > 0 && !weapon.body.unarmed)
//            Physics2D.SyncTransforms();

        var state = new ShotState
        {
            PreviousShooter = currentShooter,
            PreviousShotState = activeShotState,
            Weapon = weapon,
            AmmoBefore = weapon == null ? 0 : weapon.ammo,
            CooldownBefore = weapon == null ? 0f : weapon.cooldown,
            SpreadSeed = Interlocked.Increment(ref nextShotSpreadSeed)
        };
        activeShotState = state;
        currentShooter = weapon == null ? null : weapon.body;
        if (weapon != null && weapon.stats != null)
        {
            state.Origin = weapon.transform.TransformPoint(weapon.stats.barrelPosition);
            var facing = weapon.body != null && !weapon.body.isRight ? -1f : 1f;
            state.Direction = (Vector2)(weapon.transform.right * facing);
            state.Up = weapon.transform.up;
            state.WeaponSprite = weapon.stats.name;
        }
        var player = PlayerScript.player;
        if (!IsConnected || (PvpEnabled && !TeamSystem.Enabled && !PropHuntSystem.Enabled && !NoPvpZoneRuntime.HasZones) ||
            LocalPlayerReplication.Instance == null || player == null || currentShooter != player.bodyScript)
            return state;
        foreach (var replica in NetworkAvatarManager.replicas.Values)
            if (replica != null && replica.remoteBody != null && replica.remoteBody.isAlive)
            {
                if (PvpEnabled && !TeamSystem.BlocksFriendlyDamage(LocalPeerId, replica.remotePeerId) &&
                    !NoPvpZoneRuntime.Protects(replica.remoteBody, replica.remotePeerId))
                    continue;
                foreach (var collider in replica.remoteColliderTriggers.Keys)
                {
                    if (collider == null || !collider.enabled) continue;
                    collider.enabled = false;
                    state.DisabledColliders.Add(collider);
                }
            }
        return state;
    }

    internal static ShotState BeginMeleeAttack(BodyScript attacker)
    {
        var state = new ShotState { PreviousShooter = currentShooter, PreviousShotState = activeShotState };
        activeShotState = state;
        currentShooter = attacker;
        var player = PlayerScript.player;
        if (!IsConnected || (PvpEnabled && !TeamSystem.Enabled && !PropHuntSystem.Enabled && !NoPvpZoneRuntime.HasZones) ||
            LocalPlayerReplication.Instance == null || player == null || attacker != player.bodyScript)
            return state;
        foreach (var replica in NetworkAvatarManager.replicas.Values)
            if (replica != null)
            {
                if (PvpEnabled && !TeamSystem.BlocksFriendlyDamage(LocalPeerId, replica.remotePeerId) &&
                    !NoPvpZoneRuntime.Protects(replica.remoteBody, replica.remotePeerId))
                    continue;
                foreach (var collider in replica.remoteColliderTriggers.Keys)
                {
                    if (collider == null || !collider.enabled) continue;
                    collider.enabled = false;
                    state.DisabledColliders.Add(collider);
                }
            }
        return state;
    }

    internal static void EndMeleeAttack(ShotState state)
    {
        EndWeaponShot(state);
    }

    internal static void BeginPlayerSound(BodyScript body, int footstepSurface = -1)
    {
        currentSoundBody = body;
        currentFootstepSurface = footstepSurface;
    }

    internal static void EndPlayerSound(BodyScript body)
    {
        if (currentSoundBody == body)
        {
            currentSoundBody = null;
            currentFootstepSurface = -1;
        }
    }

    internal static float PlayPlayerActionSound(AudioClip clip, Vector2 position, bool twoDimensional = false, bool pitchShift = false, Transform parent = null, float volume = 1f, float pitch = 1f)
    {
        var result = Sound.Play(clip, position, twoDimensional, pitchShift, parent, volume, pitch);
        var player = PlayerScript.player;
        if (clip != null && currentSoundBody != null && IsConnected && player != null && currentSoundBody == player.bodyScript && !string.IsNullOrWhiteSpace(clip.name))
            Send(new PlayerSoundPacket(currentFootstepSurface < 0 ? PlayerActionSoundId(clip.name) : 0x80000000u | (uint)currentFootstepSurface, position.x, position.y, (byte)Mathf.Clamp(Mathf.RoundToInt(volume * 64f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(pitch * 64f), 0, 255)));
        return result;
    }

    internal static void ReplicateWeaponPickup(BodyScript body)
    {
        if (!IsConnected || body == null || PlayerScript.player == null || body != PlayerScript.player.bodyScript) return;
        Send(new PlayerSoundPacket(0x40000004u, body.transform.position.x, body.transform.position.y, 64, 64));
    }

    internal static void ReplicatePain(BodyScript body)
    {
        if (!IsConnected || body == null || PlayerScript.player == null || body != PlayerScript.player.bodyScript) return;
        if (body.painNoises == null || body.painNoises.Count == 0) return;
        var index = UnityEngine.Random.Range(0, body.painNoises.Count);
        if (body.painNoises[index] == null) return;
        var head = body.headTransform == null ? body.transform : body.headTransform;
        Send(new PlayerSoundPacket(0x10000000u | (uint)index, head.position.x, head.position.y, 64, (byte)Mathf.Clamp(Mathf.RoundToInt(body.voicePitch * 64f), 0, 255)));
    }

    internal static void ReplicateScream(BodyScript body)
    {
        if (!IsConnected || body == null || PlayerScript.player == null || body != PlayerScript.player.bodyScript) return;
        if (body.deathNoises == null || body.deathNoises.Count == 0) return;
        var index = UnityEngine.Random.Range(0, body.deathNoises.Count);
        if (body.deathNoises[index] == null) return;
        var head = body.headTransform == null ? body.transform : body.headTransform;
        Send(new PlayerSoundPacket(0x11000000u | (uint)index, head.position.x, head.position.y, 64, (byte)Mathf.Clamp(Mathf.RoundToInt(body.voicePitch * 64f), 0, 255)));
    }

    internal static void ReplicateTelekinesis(LevitatorScript levitator)
    {
        var body = levitator == null ? null : levitator.refBody;
        if (!IsConnected || body == null || PlayerScript.player == null || body != PlayerScript.player.bodyScript || Time.unscaledTime < nextTelekinesisSound) return;
        nextTelekinesisSound = Time.unscaledTime + 0.1f;
        var active = levitator.currentlyLevitating != null;
        Send(new PlayerSoundPacket(0x50000000u, body.transform.position.x, body.transform.position.y, active ? (byte)38 : (byte)0, active ? (byte)64 : (byte)0));
    }
    internal static void ReplicateFootstep(BodyScript body, SType surface)
    {
        if (!IsConnected || body == null || PlayerScript.player == null || body != PlayerScript.player.bodyScript || body.controlState != BodyScript.RagdollState.FullControl || body.inVehicle) return;
        Send(new PlayerSoundPacket(0x80000000u | (uint)surface, body.transform.position.x, body.transform.position.y, 38, 64));
    }
    internal static void BuildAnimatedSoundCatalog()
    {
        if (animatedSoundCatalogBuilt) return;
        animatedSoundCatalogBuilt = true;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var clip in Resources.FindObjectsOfTypeAll<AnimationClip>())
        {
            if (clip == null) continue;
            foreach (var animationEvent in clip.events)
                if (animationEvent.functionName == "DoSound" && !string.IsNullOrWhiteSpace(animationEvent.stringParameter))
                    names.Add(animationEvent.stringParameter);
        }
        animatedSoundNames.AddRange(names);
        animatedSoundNames.Sort(StringComparer.Ordinal);
        for (ushort index = 0; index < animatedSoundNames.Count && index < ushort.MaxValue; index++)
            animatedSoundIds[animatedSoundNames[index]] = index;
    }

    internal static void ReplicateAnimatedSound(AnimatedBodyScript animatedBody, string soundName)
    {
        var body = animatedBody == null ? null : animatedBody.GetComponentInParent<BodyScript>();
        if (!IsConnected || body == null || PlayerScript.player == null || body != PlayerScript.player.bodyScript) return;
        BuildAnimatedSoundCatalog();
        ushort soundId;
        if (!animatedSoundIds.TryGetValue(soundName ?? "", out soundId)) return;
        Send(new PlayerSoundPacket(0x20000000u | soundId, body.transform.position.x, body.transform.position.y, 64, 64));
    }
    
    internal static void PrepareNpcTarget(AIScript ai)
    {
        if (!IsConnected || !IsHost || LocalPlayerReplication.Instance == null || ai == null || ai.body == null || ai.followPlayer)
            return;
        
        var player = PlayerScript.player;
        var localBody = player == null ? null : player.bodyScript;
        if (localBody == null) return;
        var current = ai.targetBody;
        
        if (current != null && current.isPlayer && !NpcTeamsDiffer(current, ai.body))
        {
            ai.targetBody = null;
            current = null;
        }

        if (current != null && current != localBody && NetworkAvatarManager.ReplicaForBody(current) == null)
            return;

        BodyScript best = null;
        var bestDistance = float.MaxValue;
        SelectNpcPlayerTarget(ai.body, localBody, ref best, ref bestDistance);
        foreach (var replica in NetworkAvatarManager.replicas.Values)
        {
            var remote = replica == null ? null : replica.remoteBody;
            if (remote == null) continue;
            remote.isPlayer = true;
            remote.team = RemoteTeam(localBody);
            SelectNpcPlayerTarget(ai.body, remote, ref best, ref bestDistance);
        }

        best.Let(it => ai.targetBody = it);
    }

    private static void SelectNpcPlayerTarget(BodyScript npc, BodyScript candidate, ref BodyScript best, ref float bestDistance)
    {
        if (candidate == null || !candidate.isAlive || !candidate.gameObject.activeInHierarchy || !NpcTeamsDiffer(candidate, npc))
            return;
        
        var distance = Vector2.Distance(npc.transform.position, candidate.transform.position);
        if (distance > 40f || distance >= bestDistance) return;
        var from = npc.headTransform == null ? (Vector2)npc.transform.position : (Vector2)npc.headTransform.position;
        var to = candidate.headTransform == null ? (Vector2)candidate.transform.position : (Vector2)candidate.headTransform.position;
        if (distance >= 3.5f && Physics2D.Linecast(from, to, LayerMask.GetMask("Ground"))) return;
        best = candidate;
        bestDistance = distance;
    }

    internal static bool NpcTeamsDiffer(BodyScript candidate, BodyScript npc)
    {
        if (candidate.team == npc.team) 
            return false;
            
        if (!IsConnected || !TeamSystem.Enabled) 
            return true;
            
        var peerId = PeerIdOfBody(candidate);
        return peerId == 0 || TeamSystem.Name(peerId) != npc.team;
    }

    internal static string RemoteTeam(BodyScript localBody) => PvpEnabled ? PvpRemoteTeam : localBody.team;

    internal static ShotState BeginProjectileExplosion(GameObject projectile)
    {
        var state = new ShotState
        {
            PreviousShooter = currentShooter,
            PreviousShotState = activeShotState,
            IsExplosion = true,
            ExplosionWeapon = ProjectileWeapon(projectile) ?? replicatedExplosionWeapon
        };
        activeShotState = state;
        currentShooter = ProjectileOwner(projectile) ?? replicatedExplosionShooter;
        return state;
    }

    internal static Collider2D[] ExcludeHostFromExplosion(Collider2D[] targets)
    {
        if (!IsHost)
            return targets;
        
        var pl = PlayerScript.player;
        var other = currentShooter;
        if (pl == null || pl.bodyScript == null || other == null || !other.isPlayer || other == pl.bodyScript 
            || PvpEnabled && !TeamSystem.BlocksFriendlyDamage(PeerIdOfBody(other), LocalPeerId) &&
            !NoPvpZoneRuntime.Protects(pl.bodyScript, LocalPeerId))
            return targets;

        return Array.FindAll(targets, c => c == null || c.GetComponentInParent<BodyScript>() != pl.bodyScript);
    }

    internal static RocketProjectile BeginRocketUpdate(RocketProjectile projectile)
    {
        var previous = activeRocketProjectile;
        activeRocketProjectile = projectile;
        return previous;
    }

    internal static void EndRocketUpdate(RocketProjectile previous)
    {
        activeRocketProjectile = previous;
    }

    internal static GameObject ResolveExplosionProjectile(GameObject projectile) =>
        projectile == null && activeRocketProjectile != null ? activeRocketProjectile.gameObject : projectile;

    internal static void ReplicateProjectileImpact(GameObject projectile, Vector2 position)
    {
        if (!IsConnected || projectile == null || !IsFinite(position.x) || !IsFinite(position.y))
            return;
        
        var rocket = projectile.GetComponentInChildren<RocketProjectile>(true);
        var grenade = projectile.GetComponentInChildren<GrenadeScript>(true);
        if (rocket == null && grenade == null) return;
        var shooter = ProjectileOwner(projectile);
        var player = PlayerScript.player;
        var localPlayerShot = shooter != null && player != null && shooter == player.bodyScript;
        var hostNpcShot = IsHost && shooter != null && !shooter.isPlayer && shooter.GetComponentInParent<NetworkReplica>() == null;
       
        if (!localPlayerShot && !hostNpcShot)
            return;
       
        var weapon = ProjectileWeapon(projectile) ?? shooter.weapon?.stats;
        var trace = CaptureExplosionTrace(position);
        Send(new ProjectileImpactPacket(position.x, position.y,
            NetworkAvatarUtilities.SpriteId(weapon == null ? null : weapon.sprite),
            trace.HasBackgroundCrack, trace.BackgroundCrackRotation, trace.BackgroundCrackFlipX,
            trace.BackgroundCrackFlipY, trace.HasFloorCrack, trace.FloorCrackPosition.x,
            trace.FloorCrackPosition.y, trace.FloorCrackFlipX));
    }

    internal static bool ShouldSuppressClientProjectileFires(GameObject projectile)
    {
        if (!IsConnected || IsHost || projectile == null || (projectile.GetComponentInChildren<RocketProjectile>(true) == null &&
             projectile.GetComponentInChildren<GrenadeScript>(true) == null)) 
            return false;
        var player = PlayerScript.player;
        return player != null && ProjectileOwner(projectile) == player.bodyScript;
    }

    internal static bool ApplyRemoteProjectileExplosion(ushort senderId, ProjectileImpactPacket packet)
    {
        if (senderId == 0 || !IsFinite(packet.PositionX) || !IsFinite(packet.PositionY)) 
            return false;
        
        var replica = NetworkAvatarManager.GetOrCreateReplica(senderId);
        var shooter = replica == null ? null : replica.remoteBody;
        var preset = WeaponPresetProvider.FindWeaponPreset(packet.WeaponSpriteId);
        var projectile = preset == null ? null : preset.tracerLine;
        var rocket = projectile == null ? null : projectile.GetComponentInChildren<RocketProjectile>(true);
        var grenade = projectile == null ? null : projectile.GetComponentInChildren<GrenadeScript>(true);
      
        if (shooter == null || (rocket == null && grenade == null))
            return false;
        
        var range = rocket == null ? grenade.range : rocket.range;
        var force = rocket == null ? grenade.force : rocket.force;
        var damage = rocket == null ? grenade.damage : rocket.damage;
        damage *= 2f; // Not vanilla but fun
        var fireAmount = rocket == null ? grenade.fireAmount : rocket.fireAmount;
        var sound = rocket == null ? grenade.explosionSound : rocket.sound;
        var impactEffect = rocket == null ? grenade.objOnDestroy : rocket.objOnDestroy;
       
        if (!IsFinite(range) || !IsFinite(force) || !IsFinite(damage) || range <= 0f || force <= 0f || damage < 0f) 
            return false;

        var previousShooter = replicatedExplosionShooter;
        var previousWeapon = replicatedExplosionWeapon;
        var previousExclusionPeerId = replicatedExplosionImpulseExclusionPeerId;
        replicatedExplosionShooter = shooter;
        replicatedExplosionWeapon = preset;
        replicatedExplosionImpulseExclusionPeerId = senderId;
        try
        {
            var position = new Vector2(packet.PositionX, packet.PositionY);
            ExplosionHandler.CreateExplosion(null, position, range, force, damage, Mathf.Clamp(fireAmount, 0, 64), sound);
            
            if (impactEffect != null)
            {
                var effect = Instantiate(impactEffect, position, Quaternion.identity);
                BlackoutRule.MakeAlwaysBright(effect);
                Destroy(effect, 60f);
            }
            return true;
        }
        finally
        {
            replicatedExplosionShooter = previousShooter;
            replicatedExplosionWeapon = previousWeapon;
            replicatedExplosionImpulseExclusionPeerId = previousExclusionPeerId;
        }
    }

    internal static void ReplicateVelvetWeb(VelvetScript velvet)
    {
        if (!IsConnected || velvet == null) return;
        var body = velvet.GetComponent<BodyScript>();
        var player = PlayerScript.player;
        if (body == null || player == null || body != player.bodyScript || body.headTransform == null) return;
        WebScript web = null;
        var origin = (Vector2)body.headTransform.position - (Vector2)body.headTransform.up * 0.2f;
        foreach (var candidate in FindObjectsOfType<WebScript>())
        {
            if (candidate == null || localVelvetWebs.Contains(candidate) || ((Vector2)candidate.transform.position - origin).sqrMagnitude > 1f)
                continue;
            web = candidate;
            break;
        }
        if (web == null) return;
        localVelvetWebs.Add(web);
        localVelvetWebs.RemoveWhere(candidate => candidate == null);
        var direction = (Vector2) web.transform.right;
        if (direction.sqrMagnitude < 0.01f) return;
        var normalizedDirection = direction.normalized;
        Send(new VelvetWebPacket(web.transform.position.x, web.transform.position.y, normalizedDirection.x, normalizedDirection.y));
    }

    internal static void ReplicateTeleportZone(TeleportZone zone, int activationId)
    {
        if (!IsHost || zone == null || zone.id != activationId || zone.teleportPoint == null)
            return;
        var collider = zone.GetComponent<BoxCollider2D>();
        if (collider == null) return;
        var teleported = new HashSet<BodyScript>();
        foreach (var candidate in Physics2D.OverlapBoxAll(zone.transform.position, collider.size, zone.transform.eulerAngles.z))
        {
            BodyScript body;
            if (!candidate.TryGetComponent(out body))
            {
                LimbScript limb;
                if (!candidate.TryGetComponent(out limb) || limb == null) continue;
                body = limb.body;
            }

            if (body != null)
                teleported.Add(body);
        }
        foreach (var replica in NetworkAvatarManager.replicas.Values)
        {
            if (replica == null || replica.remoteBody == null || replica.remotePeerId == 0) 
                continue;
            
            if (!teleported.Contains(replica.remoteBody) && !IsInsideTeleportZone(replica.remoteBody, zone.transform, collider)) 
                continue;
            
            if (IsHost)
                Send(new PlayerTeleportPacket(zone.teleportPoint.position.x, zone.teleportPoint.position.y), replica.remotePeerId);
        }
    }

    internal static List<SuppressedTeleportBody> SuppressRemoteTeleportEffects(TeleportZone zone, int activationId)
    {
        var suppressed = new List<SuppressedTeleportBody>();
        if (!IsHost || zone == null || zone.id != activationId)
            return suppressed;
        
        var collider = zone.GetComponent<BoxCollider2D>();
        if (collider == null) return suppressed;
        foreach (var replica in NetworkAvatarManager.replicas.Values)
        {
            var body = replica == null ? null : replica.remoteBody;
            if (body == null || !body.isPlayer || !IsInsideTeleportZone(body, zone.transform, collider))
                continue;
            
            suppressed.Add(new SuppressedTeleportBody(body));
            body.isPlayer = false;
        }
        return suppressed;
    }

    internal static void RestoreRemoteTeleportEffects(List<SuppressedTeleportBody> suppressed)
    {
        if (suppressed == null) return;
        foreach (var state in suppressed)
        {
            if (state.Body == null) 
                continue;
            
            state.Body.transform.position = state.Position;
            state.Body.isPlayer = state.IsPlayer;
        }
    }

    private static bool IsInsideTeleportZone(BodyScript body, Transform zone, BoxCollider2D collider)
    {
        if (IsInsideTeleportZone(body.transform.position, zone, collider)) 
            return true;
        
        foreach (var limb in body.GetComponentsInChildren<LimbScript>(true))
            if (limb != null && IsInsideTeleportZone(limb.transform.position, zone, collider)) 
                return true;
        
        return false;
    }

    private static bool IsInsideTeleportZone(Vector3 point, Transform zone, BoxCollider2D collider)
    {
        var localPoint = (Vector2)zone.InverseTransformPoint(point) - collider.offset;
        var halfSize = collider.size * 0.5f;
        return Mathf.Abs(localPoint.x) <= halfSize.x && Mathf.Abs(localPoint.y) <= halfSize.y;
    }

    internal static void ApplyRemoteTeleport(BodyScript body, PlayerTeleportPacket packet)
    {
        if (body == null || IsHost)
            return;
        if (packet.SceneEpoch is int epoch && (!body.isAlive || !LogicTickService.IsLoadedMapEpoch(epoch, body.gameObject.scene.handle)))
            return;
        
        var position = new Vector2(packet.PositionX, packet.PositionY);
        if (!NetworkAvatarUtilities.IsFinite(position.x) || !NetworkAvatarUtilities.IsFinite(position.y))
            return;
        TeleportOwnedBody(body, position, packet.ResetVelocity, showEffects: true);
    }

    internal static void TeleportOwnedBody(BodyScript body, Vector2 position, bool resetVelocity, bool showEffects)
    {
        AdvancedLogicUnityWorld.SetCharacterPosition(body, position);
        LocalPlayerReplication.MarkPositionChanged();
        if (resetVelocity)
            ChatCommandSystem.ResetTeleportVelocity(body);
     
        if (CameraFollow.cam != null) 
            CameraFollow.cam.CenterToPlayer();
        if (!showEffects) return;
      
        if (ScreenFXManager.main != null) 
            ScreenFXManager.main.Teleported();
       
        foreach (var unloader in FindObjectsOfType<ObjectUnloader>())
            if (unloader != null)
                
                unloader.CheckDistance();
        var sound = Resources.Load<AudioClip>("Sounds/Teleport");
        if (sound != null) Sound.Play(sound, position, false, false);
    }

    internal static void RouteVehicleImpact(BodyScript body, float impact, Vector2 position, Vector2 velocityChange)
    {
        if (!IsConnected || !IsHost || body == null || !NetworkAvatarUtilities.IsFinite(impact) || impact <= 6f) 
            return;
        
        var replica = NetworkAvatarManager.ReplicaForBody(body);
        if (replica == null || replica.remotePeerId == 0 || !replica.receivedFirstSnapshot || KartPassengers.IsProtectedPassenger(body)) 
            return;
        
        Send(new VehicleImpactPacket(impact, position.x, position.y, true, velocityChange.x, velocityChange.y), replica.remotePeerId);
    }

    internal static void ApplyVehicleImpact(BodyScript body, VehicleImpactPacket packet)
    {
        if (PropHuntSystem.IsProtectedHunter(body))
            return;
            
        if (body == null || !body.isAlive || !NetworkAvatarUtilities.IsFinite(packet.Impact) || packet.Impact <= 6f ||
            Time.unscaledTime < localRespawnProtectionUntil || KartPassengers.IsProtectedPassenger(body)) return;
        var impact = Mathf.Min(packet.Impact, 1000f);
        body.shockTime += 3f;

        if (packet.Ragdoll && body.controlState == BodyScript.RagdollState.FullControl)
            body.EnterHalfControl();

        if (NetworkAvatarUtilities.IsFinite(packet.VelocityX) && NetworkAvatarUtilities.IsFinite(packet.VelocityY))
        {
            var velocityChange = Vector2.ClampMagnitude(new Vector2(packet.VelocityX, packet.VelocityY), impact);
            body.lastMoveDir += velocityChange;
            foreach (var rigidbody in body.GetComponentsInChildren<Rigidbody2D>(true))
                if (rigidbody != null && rigidbody.simulated && rigidbody.bodyType == RigidbodyType2D.Dynamic)
                    rigidbody.velocity += velocityChange;
        }

        body.health -= impact * 2.5f;
        body.stamina -= impact * 3f;
        body.temporarySlowdown += impact * 0.1f;
        if (GameManager.main != null && NetworkAvatarUtilities.IsFinite(packet.PositionX) && NetworkAvatarUtilities.IsFinite(packet.PositionY))
            GameManager.main.DamageNumber(new Vector2(packet.PositionX, packet.PositionY), impact * 2.5f, body);
    }

    internal static void ApplyVehicleEject(BodyScript body)
    {
        if (body != null && !IsHost && body.inVehicle)
        {
            Vector2 yVelocity = (Vector2)body.curVehicle.mainPart.transform.up * 10f;
            body.ExitVehicle();
            body.lastMoveDir += yVelocity;
            body.EnterHalfControl();
            body.Damaged();
        }
    }

    internal static void HandleTeleportRequest(ushort requesterId, TeleportRequestPacket request)
    {
        if (!IsHost || PvpEnabled || requesterId == 0) return;
        var target = request.TargetPeerId == LocalPeerId
            ? (PlayerScript.player == null ? null : PlayerScript.player.bodyScript)
            : NetworkAvatarManager.RemoteBodyForPeer(request.TargetPeerId);
        if (target == null || !target.isAlive) return;
        var position = target.transform.position;
        if (!NetworkAvatarUtilities.IsFinite(position.x) || !NetworkAvatarUtilities.IsFinite(position.y)) return;
        Send(new PlayerTeleportPacket(position.x, position.y, true), requesterId);
    }
    
    internal static void UpdateRemotePlayerPropCollisions(Rigidbody2D prop, NetworkAvatarReplication? onlyReplica = null)
    {
        if (prop == null || replicas.Count == 0) return;
        var ignore = IsHost || WorldReplication.Instance == null || !WorldReplication.Instance.bodies.locallyControlledUntil.ContainsKey(prop);
        SetRemoteWorldBodyCollisions(prop.GetComponentsInChildren<Collider2D>(true), ignore, onlyReplica);
    }

    internal static void IgnoreRemoteVehicleCollisions(Rigidbody2D body, NetworkAvatarReplication? onlyReplica = null)
    {
        if (IsHost && IsConnected && replicas.Count != 0 && body != null && body.GetComponent<VehiclePart>() != null)
            SetRemoteWorldBodyCollisions(body.GetComponents<Collider2D>(), true, onlyReplica);
    }

    private static void SetRemoteWorldBodyCollisions(Collider2D[] colliders, bool ignore, NetworkAvatarReplication? onlyReplica)
    {
        if (colliders.Length == 0) return;
        foreach (var replica in NetworkAvatarManager.replicas.Values)
        {
            if (replica == null || !ReferenceEquals(onlyReplica, null) && !ReferenceEquals(replica, onlyReplica)) continue;
            foreach (var remoteCollider in replica.remoteColliderTriggers.Keys)
            {
                if (remoteCollider == null) continue;
                foreach (var collider in colliders)
                    if (collider != null)
                        Physics2D.IgnoreCollision(remoteCollider, collider, ignore);
            }
        }
    }

    internal static void RefreshRemotePropCollisions(NetworkAvatarReplication? onlyReplica = null)
    {
        foreach (var body in FindObjectsOfType<Rigidbody2D>())
        {
            if (body == null) continue;
            if (WorldReplication.IsInteractivePropBodyUncached(body))
                UpdateRemotePlayerPropCollisions(body, onlyReplica);
            else 
                IgnoreRemoteVehicleCollisions(body, onlyReplica);
        }
    }

    internal static void TryGrabRemotePlayer(LevitatorScript levitator)
    {
        if (LocalPlayerReplication.Instance == null || levitator == null || levitator.currentlyLevitating != null ||
            !IsConnected || !CanGrabPlayers) return;
        var camera = Camera.main;
        if (camera == null || levitator.refBody == null) return;
        var grabberId = PeerIdOfBody(levitator.refBody);
        var mouse = (Vector2)camera.ScreenToWorldPoint(Input.mousePosition);
        var origin = (Vector2)levitator.refBody.transform.position;
        foreach (var hit in PropHuntTelekinesisRaycastPatch.ExcludeSelf(Physics2D.LinecastAll(origin, mouse), levitator))
        {
            var collider = hit.collider;
            if (collider == null || collider.GetComponentInParent<BodyScript>() == levitator.refBody ||
                collider.gameObject.layer == LayerMask.NameToLayer("Cosmetic")) continue;
            if (PropHuntSystem.IsProp(collider.GetComponentInParent<BodyScript>())) continue;
            var prop = collider.GetComponentInParent<PropHuntHitbox>();
            if (prop != null && PropHuntSystem.Enabled)
            {
                if (!PropHuntSystem.CanUseGravity(levitator.refBody) || !CanGrabBody(RemoteBodyForPeer(prop.Peer), grabberId)) return;
                levitator.currentlyLevitating = collider.attachedRigidbody;
                levitator.point = hit.point;
                levitator.localGrabPoint = levitator.currentlyLevitating.transform.InverseTransformPoint(hit.point);
                return;
            }
            var marker = collider.GetComponentInParent<NetworkReplica>();
            if (marker == null)
            {
                if (!collider.isTrigger) break;
                continue;
            }
            var remote = NetworkAvatarManager.ReplicaForBody(collider.GetComponentInParent<BodyScript>());
            if (remote == null || !CanGrabBody(remote.remoteBody, grabberId)) continue;
            var rigidbody = hit.rigidbody == null ? collider.attachedRigidbody : hit.rigidbody;
            if (rigidbody == null) return;
            levitator.currentlyLevitating = rigidbody;
            levitator.point = hit.point;
            levitator.localGrabPoint = rigidbody.transform.InverseTransformPoint(hit.point);
            return;
        }
    }

    internal static void ValidateRemoteGrab(LevitatorScript levitator)
    {
        if (levitator == null || levitator.currentlyLevitating == null) return;
        var prop = levitator.currentlyLevitating.GetComponent<PropHuntHitbox>();
        if (prop != null)
        {
            if (!PropHuntSystem.CanUseGravity(levitator.refBody) || !CanGrabBody(RemoteBodyForPeer(prop.Peer), PeerIdOfBody(levitator.refBody))) levitator.UnGrab();
            return;
        }
        if (levitator.currentlyLevitating.GetComponentInParent<NetworkReplica>() == null) return;
        var body = levitator.currentlyLevitating.GetComponentInParent<BodyScript>();
        if (!CanGrabBody(body, PeerIdOfBody(levitator.refBody))) levitator.UnGrab();
    }

    internal static void QueueRemoteGrab(LevitatorScript levitator)
    {
        if (LocalPlayerReplication.Instance == null || !IsConnected || levitator == null) return;
        var target = levitator.currentlyLevitating;
        var prop = target == null ? null : target.GetComponent<PropHuntHitbox>();
        var targetBody = prop != null ? RemoteBodyForPeer(prop.Peer) : target == null ? null : target.GetComponentInParent<BodyScript>();
        var replica = NetworkAvatarManager.ReplicaForBody(targetBody);
        byte kind = 0;
        short index = 0;
        var localPoint = levitator.localGrabPoint;
        var hasTarget = false;
        if (target != null && replica != null && CanGrabBody(targetBody, PeerIdOfBody(levitator.refBody)))
        {
            var limb = target.GetComponent<LimbScript>();
            if (prop != null && PropHuntSystem.CanUseGravity(levitator.refBody))
            {
                kind = 3;
                hasTarget = true;
            }
            else if (prop == null && limb != null && limb.limbType == 1 && targetBody.rb != null)
            {
                kind = 0;
                index = 0;
                localPoint = targetBody.rb.transform.InverseTransformPoint(levitator.point);
                hasTarget = true;
            }
            else if (prop == null) hasTarget = replica.TryRemotePart(target, out kind, out index);
        }
        if (hasTarget)
        {
            if (LocalPlayerReplication.Instance.outgoingGrabPeerId != 0 && LocalPlayerReplication.Instance.outgoingGrabPeerId != replica.remotePeerId)
                Send(new PlayerGrabPacket(false), LocalPlayerReplication.Instance.outgoingGrabPeerId);
            Send(new PlayerGrabPacket(true, kind, index, levitator.point.x,
                levitator.point.y, localPoint.x, localPoint.y), replica.remotePeerId);
            LocalPlayerReplication.Instance.outgoingGrabPeerId = replica.remotePeerId;
            return;
        }
        if (LocalPlayerReplication.Instance.outgoingGrabPeerId == 0) return;
        Send(new PlayerGrabPacket(false), LocalPlayerReplication.Instance.outgoingGrabPeerId);
        LocalPlayerReplication.Instance.outgoingGrabPeerId = 0;
    }

    internal static bool CanGrabBody(BodyScript body, ushort grabberId)
    {
        if (body == null || !CanGrabPlayers) return false;
        var carrierId = PlayerCarrySystem.CarrierOf(grabberId);
        if (carrierId != 0 && carrierId == PeerIdOfBody(body)) return false;
        if (PropHuntSystem.Enabled) return PropHuntSystem.CanBeGrabbed(body);
        if (!GrabOnlyUnconscious) return true;
        var replica = NetworkAvatarManager.ReplicaForBody(body);
        if (replica != null) return replica.remoteCanBeGrabbed;
        return CanGrabOnlyState(body);
    }

    internal static bool CanGrabOnlyState(BodyScript body)
    {
        if (body == null) return false;
        if (!body.isAlive) return true;
        if (body.inVehicle) return false;
        return !body.IsConsc() || !body.CanMove() || body.health < body.dyingStateTreshold;
    }

    internal static bool HandleHostRemoteDamaged(BodyScript body, bool critical)
    {
        var replica = NetworkAvatarManager.ReplicaForBody(body);
        if (!IsConnected || replica == null || !replica.receivedFirstSnapshot) return false;
        var amount = LobbyHealthRule.ClampDamage(body, replica.lastRemoteHealth - body.health);
        if (amount > 0.001f &&
            activeShotState != null &&
            activeShotState.Weapon != null &&
            activeShotState.Weapon.stats != null)
        {
            float baseDamage = amount;

            if (critical)
            {
                float critMultiplier = activeShotState.Weapon.stats.critDamage;

                float divisor = 1f + critMultiplier;

                if (Mathf.Abs(divisor) > 0.0001f)
                    baseDamage = amount / divisor;
            }

            baseDamage = LobbyHealthRule.ClampDamage(body, baseDamage);
            QueueBaseDamage(activeShotState, replica.remotePeerId, baseDamage);
        }

        body.health = replica.lastRemoteHealth;
        body.isAlive = replica.lastRemoteAlive;
        if (amount > 0.001f) RouteRemotePlayerDamage(replica, amount, critical, LimbIndex(body, activeShotState?.DamageLimb));
        return true;
    }

    internal static bool HandleHostRemoteDeath(BodyScript body)
    {
        var replica = NetworkAvatarManager.ReplicaForBody(body);
        if (!IsConnected || replica == null || !replica.receivedFirstSnapshot) return false;
        body.health = replica.lastRemoteHealth;
        body.isAlive = replica.lastRemoteAlive;
        RouteRemotePlayerDamage(replica, Mathf.Max(1f, replica.lastRemoteHealth + 1f), true);
        return true;
    }

    internal static bool HasLocalRespawnProtection => Time.unscaledTime < localRespawnProtectionUntil;

    private static void QueueBaseDamage(
        ShotState state,
        ushort targetPeerId,
        float baseDamage)
    {
        if (state == null || targetPeerId == 0)
            return;

        if (!state.PendingBaseDamage.TryGetValue(targetPeerId, out var queue))
        {
            queue = new Queue<float>();
            state.PendingBaseDamage[targetPeerId] = queue;
        }

        queue.Enqueue(baseDamage);
    }

    internal static float TakeBaseDamage(
        ShotState state,
        ushort targetPeerId)
    {
        if (state == null || targetPeerId == 0)
            return 0f;

        if (!state.PendingBaseDamage.TryGetValue(targetPeerId, out var queue))
            return 0f;

        if (queue.Count == 0)
            return 0f;

        var damage = queue.Dequeue();

        if (queue.Count == 0)
            state.PendingBaseDamage.Remove(targetPeerId);

        return damage;
    }

    private static void RouteRemotePlayerDamage(NetworkAvatarReplication replica, float amount, bool critical, short limb = -1)
    {
        if (ShouldCancelExplosionDamage() || TeamSystem.BlocksFriendlyDamage(PeerIdOfBody(currentShooter), replica.remotePeerId))
            return;

        if (replica != null)
        {
            if (currentShooter != null && currentShooter.isPlayer && currentShooter != replica.remoteBody &&
                NoPvpZoneRuntime.Protects(replica.remoteBody, replica.remotePeerId)) return;

            if (KartPassengers.IsProtectedPassenger(replica.remoteBody))
                return;   
        }
        
        amount = AdvancedLogicOwnerModifiers.OutgoingDamage(currentShooter, amount);
        if (amount <= 0f) return;
        if (PvpEnabled && currentShooter == PlayerScript.player?.bodyScript)
            ScoreboardSystem.RecordLocalPvpHit(amount, critical);
        if (LogicTickService.NeedsHitControl)
        {
            if (currentShooter != null && currentShooter.isPlayer && !PvpEnabled) return;
            if (!IsHost && currentShooter != PlayerScript.player?.bodyScript) return;
            var source = PeerIdOfBody(currentShooter);
            var damage = PlayerDamagePacket.Damage(amount, critical, source != 0, source, DamageSourceName(currentShooter),
                ActiveWeaponName(currentShooter), limb);
            if (activeShotState is { Weapon: not null } shot && limb >= 0)
                (shot.ControlledHits ??= []).Add((replica.remotePeerId, damage));
            else SubmitControlledHit(replica.remotePeerId, damage);
            return;
        }
        
        if (IsHost)
        {
            if (currentShooter == null || !currentShooter.isPlayer || PvpEnabled)
                SendRemotePlayerDamage(replica.remotePeerId, amount, critical, currentShooter, limb);
            
            return;
        }
        
        if (currentShooter == null)
            return;
        
        var localPlayer = PlayerScript.player;

        if (localPlayer == null || currentShooter != localPlayer.bodyScript) return;
        Send(new PvpDamagePacket(amount, critical, ActiveWeaponName(currentShooter), limb), replica.remotePeerId);
    }

    internal static bool IsRozaShot => activeShotState?.Weapon != null && activeShotState.Weapon.isRoza;

    internal static bool ShouldCancelExplosionDamage() =>
        !IsHost && activeShotState?.IsExplosion == true && PlayerScript.player != null && currentShooter == PlayerScript.player.bodyScript;

    private static void SendRemotePlayerDamage(ushort targetPeerId, float amount, bool critical, BodyScript source, short limb = -1)
    {
        if (IsHost)
            Send(PlayerDamagePacket.Damage(amount, critical, source != null && source.isPlayer,
                PeerIdOfBody(source), DamageSourceName(source), ActiveWeaponName(source), limb), targetPeerId);
    }

    public static ushort PeerIdOfBody(BodyScript body)
    {
        if (body == null || !body.isPlayer) return 0;
        var player = PlayerScript.player;
        return body == player?.bodyScript ? LocalPeerId : ReplicaForBody(body)?.remotePeerId ?? 0;
    }

    internal static void RecordNetworkPlayerDamageSource(BodyScript victim, PlayerDamagePacket packet)
    {
        if (victim == null) return;
        var weaponName = DamageWeaponName(packet);
        var sourcePeer = GetPeer(packet.SourcePeerId);
        BodyScript? source = null;
        if (packet.SourcePeerId == LocalPeerId)
            source = PlayerScript.player?.bodyScript;
        else if (sourcePeer != null && replicas.TryGetValue(packet.SourcePeerId, out var replica) &&
                 replica != null && ReferenceEquals(replica.remotePeer, sourcePeer))
            source = replica.remoteBody;
        if (source != null) SetDamageSource(victim, source, weaponName);
        else SetDamageSourceName(victim, packet.SourceName, weaponName);
        if (packet.SourcePeerId != 0) lastDamageSourcePeers[victim.GetInstanceID()] = (packet.SourcePeerId, sourcePeer);
    }

    private static string DamageWeaponName(PlayerDamagePacket packet)
    {
        if (AdvancedPlayerActionPacket.IsShortName(packet.SourceWeapon)) 
            return packet.SourceWeapon;
            
        if (packet.Effect == PlayerDamageEffect.Wound && !string.IsNullOrEmpty(packet.WeaponSprite))
        {
            var preset = WeaponPresetProvider.FindWeaponPreset(packet.WeaponSprite);
            if (preset != null && NetworkAvatarUtilities.SpriteId(preset.sprite) == packet.WeaponSprite)
                return preset.name;
        }
        
        return "";
    }

    private static string DamageSourceName(BodyScript source)
    {
        if (source == null) return "";
        if (source.isPlayer)
        {
            var player = PlayerScript.player;
            if (player != null && player.bodyScript == source) return LocalPlayerName;
            return NetworkAvatarManager.RemoteNameForBody(source);
        }
        if (!string.IsNullOrWhiteSpace(source.characterName)) return source.characterName.Trim();
        return source.gameObject == null ? "Bot" : source.gameObject.name.Replace("(Clone)", "").Trim();
    }

    internal static short LimbIndex(BodyScript body, LimbScript? limb)
    {
        var index = limb != null && limb.body == body ? body.limbs?.IndexOf(limb) ?? -1 : -1;
        return index >= 0 && index <= short.MaxValue ? (short)index : (short)-1;
    }

    internal static void SetShotHealth(BodyScript body, float value)
    {
        if (activeShotState is ShotState state && body == PlayerScript.player?.bodyScript &&
            body.isAlive && value < body.health)
            state.LocalHealthBeforeDamage ??= body.health;
        body.health = value;
    }

    internal static void ReportShotDamage(BodyScript body, LimbScript limb)
    {
        var state = activeShotState;
        if (state == null)
        {
            body.Damaged(limb.isCritical);
            return;
        }
        var previousLimb = state.DamageLimb;
        state.DamageLimb = limb;
        try { body.Damaged(limb.isCritical); }
        finally
        {
            state.DamageLimb = previousLimb;
            if (body == PlayerScript.player?.bodyScript) state.LocalHealthBeforeDamage = null;
        }
    }

    internal static void RecordLocalShotDamage(BodyScript body)
    {
        if (body != PlayerScript.player?.bodyScript || !body.isAlive ||
            activeShotState is not { LocalHealthBeforeDamage: float before, DamageLimb: LimbScript limb } ||
            limb.body != body || currentShooter == null || applyingNetworkPlayerDamage) return;
        LocalPlayerReplication.Instance?.RecordDamage(body, before, PeerIdOfBody(currentShooter),
            DamageSourceName(currentShooter), ActiveWeaponName(currentShooter), LimbIndex(body, limb));
    }

    internal static void ApplyPlayerDamage(BodyScript body, PlayerDamagePacket playerDamage, bool allowDeathTrigger = true,
        Action? beforeApply = null, ushort scriptedSource = 0, bool evaluateMapDamage = true, bool evaluateMapDeath = true)
    {
        if (body == null)
            return;
            
        if (PropHuntSystem.IsProtectedHunter(body))
            return;
            
        if (!PlayerDamageSourceAllowed(body, playerDamage)) return;
        if (allowDeathTrigger && playerDamage.Effect == PlayerDamageEffect.Damage &&
            playerDamage.Amount == PlayerDamagePacket.TriggerDeathDamage)
        {
            if (body.isAlive && (!evaluateMapDeath || LogicTickService.AllowGameplayDeath(LocalPeerId, body)))
            {
                beforeApply?.Invoke();
                body.Death();
            }
            return;
        }
        if (KartPassengers.IsProtectedPassenger(body))
        {
            return;
        }

        if (AdvancedLogicOwnerModifiers.IncomingDamage(body, 1f) == 0f) return;
        var amount = EffectivePlayerDamage(body, playerDamage.Amount);
        if (evaluateMapDamage && amount > 0 && body.isAlive && Time.unscaledTime >= localRespawnProtectionUntil &&
            !LogicTickService.AdjustGameplayDamage(LocalPeerId, body, ref amount)) return;
        if (evaluateMapDeath && amount > 0 && amount >= body.health && body.isAlive && Time.unscaledTime >= localRespawnProtectionUntil &&
            !LogicTickService.AllowGameplayDeath(LocalPeerId, body)) return;
        var critical = playerDamage.Critical;
        var effectType = playerDamage.Effect;

        if (CameraFollow.cam != null)
        {
            CameraFollow.cam.AddOffset(new Vector2(
                UnityEngine.Random.Range(-amount, amount) * 0.3f,
                UnityEngine.Random.Range(-amount, amount) * 0.3f
            ));

            CameraFollow.cam.AddRot(UnityEngine.Random.Range(-amount, amount) * 0.2f);
        }

        MusicManager.main.intensity += amount * 0.5f;
        if (Time.unscaledTime < localRespawnProtectionUntil) return;

        var wasAlive = body.isAlive;
        if (amount > 0f && wasAlive)
        {
            beforeApply?.Invoke();
            var before = body.health;
            var appliedAmount = Mathf.Min(amount, Mathf.Max(0f, body.health));
            body.health -= amount;
            if (body == PlayerScript.player?.bodyScript)
            {
                var attacker = scriptedSource != 0 ? scriptedSource : playerDamage.SourcePeerId;
                var attackerName = attacker != 0 ? MultiplayerSession.PlayerName(attacker) : playerDamage.SourceName;
                LocalPlayerReplication.Instance?.RecordDamage(body, before, attacker, attackerName, playerDamage.SourceWeapon,
                    playerDamage.Effect == PlayerDamageEffect.Damage ? playerDamage.LimbIndex : (short)-1);
                ScoreboardSystem.RecordLocalDamageReceived(appliedAmount);
                if (MissionManager.main != null)
                    MissionManager.main.damageReceived += appliedAmount;
            }
            applyingNetworkPlayerDamage = true;
            try
            {
                body.Damaged(critical);
                body.DoGrunt();
            }
            catch (Exception e)
            {
                GunsawMultiplayerPlugin.LogInfo(e.Message);
            }
            finally { applyingNetworkPlayerDamage = false; }
        }

        if (effectType == PlayerDamageEffect.Wound)
        {
            if (wasAlive && playerDamage.BaseDamage > 0f)
                beforeApply?.Invoke();
                
            ApplyNetworkWound(body, playerDamage, wasAlive);
        }
    }

    private static void ApplyNetworkWound(BodyScript body, PlayerDamagePacket packet, bool wasAlive)
    {
        var localPlayer = PlayerScript.player;

        if (localPlayer == null || localPlayer.bodyScript == null || body != localPlayer.bodyScript)
            return;

        var limbIndex = packet.LimbIndex;
        var localPoint = new Vector2(packet.LocalPointX, packet.LocalPointY);
        var direction = new Vector2(packet.DirectionX, packet.DirectionY);
        var weaponSprite = packet.WeaponSprite;
        var woundSprite = packet.WoundSprite;
        var hasSplash = packet.HasSplash;
        var createScreenCrack = packet.CreateScreenCrack;
        var limbs = body.limbs ?? [];
        float baseDamage = LobbyHealthRule.ClampDamage(body, AdvancedLogicOwnerModifiers.IncomingDamage(body, packet.BaseDamage));

        if (limbIndex >= 0 && limbIndex < limbs.Count)
        {
            var limb = limbs[limbIndex];
            var preset = WeaponPresetProvider.FindWeaponPreset(weaponSprite);

            if (limb != null && preset != null)
            {
                float staminaDamage = baseDamage * 1.38f;
                if (limb.isCritical)
                    staminaDamage += baseDamage * preset.critDamage;

                body.stamina -= staminaDamage;

                body.DoGrunt();

                if (limb.passer != null && limb.passer.relevantDismember != null)
                    limb.passer.relevantDismember.currentDamage += baseDamage;

                if (limb.limbType == 1) // arm (not ARM) (shake aim)
                {
                    if (packet.BodyColliderHit)
                    {
                        if (Mathf.Abs(body.currentRecoil) < 250f)
                        {
                            float recoilMult = 1f;
                            if (body.crouchAmount > 0.5f) recoilMult = 0.5f;
                            body.currentRecoil += localPlayer.aimPunchAmount * recoilMult;
                            localPlayer.aimPunchAmount *= -1f;
                        }
                    }
                    else
                    {
                        body.currentRecoil += localPlayer.aimPunchAmount;
                        localPlayer.aimPunchAmount *= -1f;
                    }
                }
                else if (limb.limbType == 2) // leg (reduce jump height)
                    body.temporarySlowdown += baseDamage * 0.065f;

                if (packet.BodyColliderHit && body.crouchAmount < 0.4f)
                {
                    body.crouchAmount += 0.15f;
                }

                GameObject sourceObject = new GameObject("MP Wound Source");
                sourceObject.SetActive(false);
                var sourceWeapon = sourceObject.AddComponent<WeaponScript>();
                sourceWeapon.stats = preset;
                sourceWeapon.body = body;
                var hitPoint = (Vector2)limb.transform.TransformPoint(localPoint);

                if (direction.sqrMagnitude > 0.001f) // hit velocity
                {
                    Vector2 hitDir = direction.normalized;
                    Rigidbody2D hitRb = packet.BodyColliderHit ? body.rb : limb.rb;

                    if (hitRb != null)
                        hitRb.AddForceAtPosition(new Vector2(packet.HitKnockbackX, packet.HitKnockbackY), hitPoint, ForceMode2D.Impulse);

                    if (packet.BodyColliderHit && body.controlState != BodyScript.RagdollState.FullControl && limb.rb != null)
                        limb.rb.AddForceAtPosition(hitDir * preset.knockback * 1.65f, hitPoint, ForceMode2D.Impulse);
                }

                sourceWeapon.DoWound(limb, hitPoint, direction, hasSplash ? preset.bloodSplash : null);
                if (!string.IsNullOrEmpty(woundSprite))
                {
                    var wound = FindLatestWound(limb, hitPoint);
                    var sprite = NetworkAvatarUtilities.FindSprite(woundSprite);
                    if (wound != null && sprite != null) wound.sprite = sprite;
                }

                if (sourceObject != null) Destroy(sourceObject);

                if (baseDamage > 0 && wasAlive && packet.HasPlayerSource && packet.SourcePeerId != 0
                    && AdvancedPlayerActionPacket.IsShortName(preset.name))
                {
                    if (IsHost) LogicTickService.PublishWeaponHit(packet.SourcePeerId, body, preset.name);
                    else if (IsConnected)
                    {
                        try { Send(new ReloadEffectPacket(preset.name, AdvancedWeaponActivity.Hit, packet.SourcePeerId, CurrentSceneEpoch), HostPeerId); }
                        catch (IOException) { }
                    }
                }

                if (createScreenCrack && CameraFollow.cam != null)
                    CameraFollow.cam.CreateScreenCrack();
            }
        }
        
        if (packet.IsRozaShot && body.temporarySlowdown < 0.5f)
            body.temporarySlowdown = 0.5f;
    }

    internal static SpriteRenderer FindLatestWound(LimbScript limb, Vector2 hitPoint)
    {
        SpriteRenderer best = null;
        var bestDistance = float.MaxValue;
        foreach (var renderer in limb.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer == null || renderer.gameObject.name != "gunshotwound") continue;
            var distance = ((Vector2)renderer.transform.position - hitPoint).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = renderer;
        }
        return best;
    }

    internal static bool BlockNetworkPlayerDrop(BodyScript body, bool allWeapons)
    {
        var player = PlayerScript.player;
        if ((!IsConnected && !IsHosting) || body == null) return false;
        var isLocalPlayer = player != null && body == player.bodyScript;
        var isStartingPlayerBody = body.GetComponentInParent<PlayerScript>() != null;
        if (!isLocalPlayer && !isStartingPlayerBody && !body.isPlayer && !NetworkAvatarManager.IsRemoteAvatarBody(body)) return false;
        if (allWeapons && IsHost && (isLocalPlayer || NetworkAvatarManager.IsRemoteAvatarBody(body))) return false;
        if (isLocalPlayer && !IsHost && body.isAlive && !allWeapons)
        {
            ClearDroppedWeapon(body, false);
            return true;
        }
        if (body.isAlive && !allWeapons) return false;
        ClearDroppedWeapon(body, allWeapons);
        return true;
    }

    internal static void ClearDroppedWeapon(BodyScript body, bool allWeapons)
    {
        if (body.weapons == null || body.weaponAmmos == null) return;
        if (allWeapons)
        {
            for (var index = 0; index < body.weapons.Count; index++)
            {
                body.weapons[index] = null;
                if (index < body.weaponAmmos.Count) body.weaponAmmos[index] = 0;
            }
        }
        else
        {
            var slot = body.currentWeapon;
            if (slot >= 0 && slot < body.weapons.Count) body.weapons[slot] = null;
            if (slot >= 0 && slot < body.weaponAmmos.Count) body.weaponAmmos[slot] = 0;
        }
        if (!body.unarmed) body.ChangeToUnarmed();
    }
    
    internal static void ApplyPvpDamage(BodyScript body, ushort senderId, PlayerDamagePacket packet)
    {
        if (LogicTickService.NeedsHitControl || !PvpEnabled || body == null || TeamSystem.BlocksFriendlyDamage(senderId, LocalPeerId) ||
            NoPvpZoneRuntime.Protects(body, LocalPeerId)) return;
        var exactWeapon = DamageWeaponName(packet);
        var damage = PlayerDamagePacket.Damage(packet.Amount, packet.Critical, true, senderId, PlayerName(senderId), exactWeapon, packet.LimbIndex);
        ApplyPlayerDamage(body, packet.Effect == PlayerDamageEffect.Damage ? damage : packet, beforeApply: () => RecordNetworkPlayerDamageSource(body, damage));
    }

    internal static void ClearReplicaBloodEffects(BodyScript body)
    {
        if (body == null) return;
        foreach (var transform in body.GetComponentsInChildren<Transform>(true))
        {
            if (transform == null || transform == body.transform) continue;
            var name = transform.name;
            if (name != "gunshotwound" && !name.StartsWith("BloodSplash", StringComparison.Ordinal)) continue;
            Destroy(transform.gameObject);
        }
    }

    internal static void RestoreLocalPlayerSingleton()
    {
        PlayerScript.player = localPlayerInstance;
        PlayerScript.globalBody = localGlobalBody;
    }

    internal static void ApplyInitialLobbyScale(BodyScript body)
    {
        if (!IsActive)
        {
            if (initialScaleAppliedBody != null && initialScaleAppliedBody.characterScale > 0f && initialScaleBase > 0f)
            {
                var factor = initialScaleBase / initialScaleAppliedBody.characterScale;
                initialScaleAppliedBody.UpdateScale(factor);
                foreach (var tail in initialScaleAppliedBody.tails ?? Array.Empty<Transform>())
                    if (tail != null && !tail.IsChildOf(initialScaleAppliedBody.transform)) tail.localScale *= factor;
            }
            initialScaleAppliedBody = null;
            initialScaleBase = float.NaN;
            appliedInitialScale = float.NaN;
            return;
        }
        if (body == null) return;
        var target = InitialScale;
        if (body == initialScaleAppliedBody && Mathf.Abs(appliedInitialScale - target) < 0.001f) return;
        if (body != initialScaleAppliedBody) initialScaleBase = body.characterScale;
        if (float.IsNaN(initialScaleBase) || initialScaleBase <= 0f) return;
        if (!AvatarScaleHandler.TrySet(body, initialScaleBase * target)) return;
        initialScaleAppliedBody = body;
        appliedInitialScale = target;
    }

    internal static bool IsCreatingRemoteAvatar() => remoteAvatarCreationDepth > 0;

    internal static IDisposable BeginRemoteAvatarCreation()
    {
        remoteAvatarCreationDepth++;
        return new RemoteAvatarCreationScope();
    }

    private sealed class RemoteAvatarCreationScope : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                RestoreLocalPlayerSingleton();
            }
            finally
            {
                remoteAvatarCreationDepth--;
            }
        }
    }
    
    internal static void RecordDamageSource(BodyScript victim)
    {
        if (victim == null) return;
        if (victim.isAlive) announcedDeaths.Remove(victim.GetInstanceID());
        var explosion = activeShotState != null && activeShotState.IsExplosion;
        if (explosion) RecordEnvironmentalDeathCause(victim, PlayerDeathCause.Explosion);
        if (applyingNetworkPlayerDamage || currentShooter == null || currentShooter == victim) return;
        SetDamageSource(victim, currentShooter, ActiveWeaponName(currentShooter));
    }

    internal static void TryCreateLocalKillBloodSplat(BodyScript victim)
    {
        var player = PlayerScript.player;
        if (!IsConnected || IsHost || victim == null || victim.isRobot ||
            player == null || player.bodyScript == null || currentShooter != player.bodyScript ||
            victim == player.bodyScript || victim.health > 0f || CameraFollow.cam == null ||
            CameraFollow.cam.DistanceFromCam(victim.transform.position) >= 4f) return;
        var id = victim.GetInstanceID();
        float previous;
        if (localKillBloodTimes.TryGetValue(id, out previous) && Time.unscaledTime - previous < 0.5f) return;
        localKillBloodTimes[id] = Time.unscaledTime;
        CameraFollow.cam.CreateBloodSplat(victim.transform.position, victim.bloodColor);
    }

    internal static void RecordDamageSource(BodyScript victim, BodyScript? source, string? weapon = null)
    {
        if (victim == null) return;
        if (victim.isAlive) announcedDeaths.Remove(victim.GetInstanceID());
        if (source != null && source != victim) SetDamageSource(victim, source, weapon ?? WeaponName(source.weapon));
    }

    internal static void RecordGrabSource(BodyScript victim, BodyScript source)
    {
        if (victim == null || source == null || source == victim) return;
        SetDamageSource(victim, source, WeaponName(source.weapon));
        lastGrabSourceTimes[victim.GetInstanceID()] = Time.unscaledTime;
    }

    internal static BodyScript DamageSourceFor(BodyScript victim)
    {
        if (victim == null) return null;
        BodyScript source;
        return lastDamageSources.TryGetValue(victim.GetInstanceID(), out source) ? source : null;
    }

    internal static string DamageWeaponFor(BodyScript victim)
    {
        if (victim == null) return "";
        string weapon;
        return lastDamageWeapons.TryGetValue(victim.GetInstanceID(), out weapon) ? weapon : "";
    }

    internal static string DamageSourceNameFor(BodyScript victim)
    {
        if (victim == null) return "";
        string name;
        return lastDamageSourceNames.TryGetValue(victim.GetInstanceID(), out name) ? name : "";
    }

    internal static ushort DamageSourcePeerIdFor(BodyScript victim) =>
        victim == null ? (ushort)0 : ResolveDamageSourcePeerId(victim.GetInstanceID());

    private static ushort ResolveDamageSourcePeerId(int victimId)
    {
        if (!lastDamageSourcePeers.TryGetValue(victimId, out var source)) return 0;
        return source.PeerId == LocalPeerId ||
            source.Connection != null && ReferenceEquals(source.Connection, GetPeer(source.PeerId)) ? source.PeerId : (ushort)0;
    }

    internal static void SetDamageSource(BodyScript victim, BodyScript source, string weaponName)
    {
        var id = victim.GetInstanceID();
        lastGrabSourceTimes.Remove(id);
        lastDamageSources[id] = source;
        lastDamageSourceNames.Remove(id);
        if (source != null && source == PlayerScript.player?.bodyScript)
            lastDamageSourcePeers[id] = (LocalPeerId, null);
        else if (source != null && ReplicaForBody(source) is { } replica)
            lastDamageSourcePeers[id] = (replica.remotePeerId, replica.remotePeer);
        else
            lastDamageSourcePeers.Remove(id);
        lastDamageSourceTimes[id] = Time.unscaledTime;
        if (string.IsNullOrEmpty(weaponName)) lastDamageWeapons.Remove(id);
        else lastDamageWeapons[id] = weaponName;
    }

    internal static void SetDamageSourceName(BodyScript victim, string sourceName, string weaponName)
    {
        if (victim == null) return;
        var id = victim.GetInstanceID();
        lastGrabSourceTimes.Remove(id);
        lastDamageSources.Remove(id);
        lastDamageSourcePeers.Remove(id);
        if (string.IsNullOrWhiteSpace(sourceName)) lastDamageSourceNames.Remove(id);
        else lastDamageSourceNames[id] = sourceName.Trim();
        lastDamageSourceTimes[id] = Time.unscaledTime;
        if (string.IsNullOrEmpty(weaponName)) lastDamageWeapons.Remove(id);
        else lastDamageWeapons[id] = weaponName;
    }

    private static void ClearDamageSource(BodyScript victim)
    {
        if (victim == null) return;
        var id = victim.GetInstanceID();
        lastDamageSources.Remove(id);
        lastDamageSourceNames.Remove(id);
        lastDamageSourcePeers.Remove(id);
        lastDamageWeapons.Remove(id);
        lastDamageSourceTimes.Remove(id);
        lastGrabSourceTimes.Remove(id);
    }

    internal static string ActiveWeaponName(BodyScript source)
    {
        if (source != null && activeShotState?.IsExplosion == true && source == currentShooter)
            return activeShotState.ExplosionWeapon?.name ?? WeaponName(source == null ? null : source.weapon);
        return activeShotState != null && activeShotState.Weapon != null &&
            activeShotState.Weapon.body == source ? WeaponName(activeShotState.Weapon) : "";
    }

    internal static string WeaponName(WeaponScript weapon)
    {
        return weapon == null || weapon.stats == null || string.IsNullOrWhiteSpace(weapon.stats.name)
            ? "" : weapon.stats.name.Replace("(Clone)", "").Trim();
    }

    internal static void CaptureDeathCause(BodyScript body)
    {
        if (body == null) return;
        var id = body.GetInstanceID();
        float grabTime;
        var hasGrabSource = lastGrabSourceTimes.TryGetValue(id, out grabTime) && Time.unscaledTime - grabTime <= 5f;

        var hasRecentEnvironmentalCause =
            environmentalDeathCauses.TryGetValue(id, out var cause) &&
            environmentalDeathCauseTimes.TryGetValue(id, out var environmentalTime) &&
            Time.unscaledTime - environmentalTime <= 0.5f;

        if (!hasRecentEnvironmentalCause)
        {
            environmentalDeathCauses.Remove(id);
            environmentalDeathCauseTimes.Remove(id);
            cause = PlayerDeathCause.Unknown;
            if (body.burnIntensity > 0.01f)
                cause = PlayerDeathCause.Fire;
            else if (body.oxygen <= 0.01f && body.headInWater)
                cause = PlayerDeathCause.Drowning;
            else if (body.oxygen <= 0.01f && body.forcedOxyLoss > 0)
                cause = PlayerDeathCause.Suffocation;
            else if (body.fallDamageCooldown > 0f && !applyingNetworkPlayerDamage && activeShotState?.Weapon == null)
                cause = PlayerDeathCause.Fall;
        }

        if (hasGrabSource && cause == PlayerDeathCause.Fall)
            cause = PlayerDeathCause.Telekinesis;

        var attributionSeconds = ResolveDamageSourcePeerId(id) != 0 && (cause is PlayerDeathCause.Unknown or PlayerDeathCause.Fall) ? 5f : 0.25f;
        if (!lastDamageSourceTimes.TryGetValue(id, out var damageTime) || Time.unscaledTime - damageTime > attributionSeconds && !hasGrabSource)
            ClearDamageSource(body);

        deathCauses[id] = cause;
    }

    internal static void RecordSawDamage(SawScript saw, Collision2D collision)
    {
        if (saw == null || collision == null) return;
        var limb = collision.gameObject.GetComponent<LimbScript>();
        var body = limb == null ? collision.gameObject.GetComponent<BodyScript>() : limb.body;
        RecordEnvironmentalDeathCause(body, IsHotPlate(saw) ? PlayerDeathCause.HotPlate : PlayerDeathCause.Saw);
    }

    private static bool IsHotPlate(SawScript saw)
    {
        for (var current = saw == null ? null : saw.transform; current != null; current = current.parent)
        {
            var name = current.name;
            if (name.IndexOf("hotplate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (name.IndexOf("hot", StringComparison.OrdinalIgnoreCase) >= 0 &&
                 name.IndexOf("plate", StringComparison.OrdinalIgnoreCase) >= 0)) return true;
        }
        return false;
    }

    internal static void RecordAcidDamage(WaterScript water, Collider2D collision)
    {
        if (water == null || water.damagePerSecond <= 0f || collision == null) return;
        var limb = collision.GetComponent<LimbScript>();
        RecordEnvironmentalDeathCause(limb == null ? null : limb.body, PlayerDeathCause.Acid);
    }

    internal static void RecordIncineratorDamage(Incinerator incinerator, Collider2D collision)
    {
        if (incinerator == null || collision == null) return;
        var body = collision.GetComponent<BodyScript>();
        if (body == null)
        {
            var limb = collision.GetComponent<LimbScript>();
            body = limb == null ? null : limb.body;
        }
        RecordEnvironmentalDeathCause(body, PlayerDeathCause.Incinerator);
    }

    public static void RecordEnvironmentalDeathCause(BodyScript body, PlayerDeathCause cause)
    {
        if (body == null) return;
        var id = body.GetInstanceID();
        environmentalDeathCauses[id] = cause;
        environmentalDeathCauseTimes[id] = Time.unscaledTime;
        ClearDamageSource(body);
    }

    internal static PlayerDeathCause DeathCauseFor(BodyScript body)
    {
        if (body == null) return PlayerDeathCause.Unknown;
        PlayerDeathCause cause;
        return deathCauses.TryGetValue(body.GetInstanceID(), out cause) ? cause : PlayerDeathCause.Unknown;
    }

    internal static void RouteNpcKillScreenEffect(BodyScript victim)
    {
        if (!IsConnected || !IsHost || victim == null ||
            victim.isPlayer || !victim.isAlive) return;
        var killerPeerId = DamageSourcePeerIdFor(victim);
        if (killerPeerId == 0 || killerPeerId == LocalPeerId) return;

        Send(new KillScreenEffectPacket(), killerPeerId);
        suppressNpcKillEffectFor = victim;
    }

    internal static void RoutePlayerKillScreenEffect(ushort killerPeerId)
    {
        if (!IsHosting || killerPeerId == 0) return;
        if (killerPeerId == LocalPeerId)
        {
            PlayKillScreenEffect();
            return;
        }
        Send(new KillScreenEffectPacket(), killerPeerId);
    }

    internal static void PlayKillScreenEffect()
    {
        if (ScreenFXManager.main != null) ScreenFXManager.main.OnKill(true);
    }

    internal static bool AllowNpcKillScreenEffect()
    {
        if (suppressNpcKillEffectFor == null) return true;
        suppressNpcKillEffectFor = null;
        return false;
    }

    internal static void EndNpcKillScreenEffect(BodyScript victim)
    {
        if (suppressNpcKillEffectFor == victim) suppressNpcKillEffectFor = null;
    }

    internal static bool BeginDeathAnnouncement(BodyScript victim)
    {
        if (victim == null) return false;
        var id = victim.GetInstanceID();
        if (victim.isAlive)
        {
            ResetDeathAttribution(victim);
            return false;
        }
        return announcedDeaths.Add(id);
    }

    internal static void ResetDeathAttribution(BodyScript body)
    {
        var id = body.GetInstanceID();
        announcedDeaths.Remove(id);
        deathCauses.Remove(id);
        ClearDamageSource(body);
        environmentalDeathCauses.Remove(id);
        environmentalDeathCauseTimes.Remove(id);
    }

    internal static string RemoteNameTag(BodyScript body)
    {
        var replica = NetworkAvatarManager.ReplicaForBody(body);
        if (replica == null) return "Player";
        var ping = PeerPing(replica.remotePeerId);
        var label = replica.remoteName + " [" + (ping < 0 ? "-" : ping.ToString()) + "]";
        if (!body.isAlive) return "DEAD " + label;
        if (!body.IsConsc()) return "K.O. " + label;
        return label;
    }

    internal static bool SuppressLocalShotScreenCrack()
    {
        var player = PlayerScript.player;
        return suppressedTargetScreenEffects > 0 ||
            Time.unscaledTime < suppressedCameraUntil ||
            (IsConnected && PvpEnabled &&
            player != null && player.bodyScript != null && currentShooter == player.bodyScript);
    }

    internal static bool SuppressTargetedScreenEffect()
    {
        return suppressedTargetScreenEffects > 0 || Time.unscaledTime < suppressedCameraUntil;
    }

    internal static TargetScreenEffectState BeginTargetScreenEffect(BodyScript target)
    {
        var state = new TargetScreenEffectState();
        var localPlayer = PlayerScript.player;
        if (!IsConnected || target == null || localPlayer == null ||
            localPlayer.bodyScript == null || target == localPlayer.bodyScript)
            return state;
        state.Suppress = true;
        suppressedTargetScreenEffects++;
        if (CameraFollow.cam != null) state.ScreenShake = CameraFollow.cam.screenShakeAmount;
        return state;
    }

    internal static void EndTargetScreenEffect(TargetScreenEffectState state)
    {
        if (state == null || !state.Suppress) return;
        if (CameraFollow.cam != null) CameraFollow.cam.screenShakeAmount = state.ScreenShake;
        suppressedCameraUntil = Time.unscaledTime + 0.35f;
        if (suppressedTargetScreenEffects > 0) suppressedTargetScreenEffects--;
    }

    internal static void ClearSuppressedCameraShake(CameraFollow camera)
    {
        if (camera == null || (suppressedTargetScreenEffects <= 0 &&
            Time.unscaledTime >= suppressedCameraUntil)) return;
        camera.screenShakeAmount = 0f;
    }

    internal static IEnumerable<string> SwapCharacterNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in knownCharacterPrefabs)
        {
            string displayName;
            if (characterDisplayNames.TryGetValue(path, out displayName) && !string.IsNullOrWhiteSpace(displayName))
                names.Add(displayName);
            else names.Add(path.Substring(path.LastIndexOf('/') + 1));
        }
        return names.OrderBy(name => name, StringComparer.OrdinalIgnoreCase);
    }

    internal static bool TryResolveCharacterPrefab(string character, out string prefabPath, out string characterName)
    {
        prefabPath = "";
        characterName = "";
        var requested = (character ?? "").Trim();
        if (string.IsNullOrEmpty(requested)) return false;
        foreach (var path in knownCharacterPrefabs)
        {
            characterDisplayNames.TryGetValue(path, out var displayName);
            var pathName = path.Substring(path.LastIndexOf('/') + 1);
            if (NetworkAvatarUtilities.IsCustomCharacterPath(path))
            {
                if (!string.Equals(requested, displayName, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(requested, pathName, StringComparison.OrdinalIgnoreCase))
                    continue;
                prefabPath = path;
                characterName = string.IsNullOrWhiteSpace(displayName) ? pathName : displayName;
                return true;
            }
            var prefab = Resources.Load<GameObject>(path);
            var body = prefab == null ? null : prefab.GetComponentInChildren<BodyScript>(true);
            if (body == null) continue;
            var prefabName = NetworkAvatarUtilities.CleanCloneName(prefab.name);
            if (!string.Equals(requested, body.characterName, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(requested, prefabName, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(requested, displayName, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(requested, pathName, StringComparison.OrdinalIgnoreCase))
                continue;
            prefabPath = path;
            characterName = string.IsNullOrWhiteSpace(displayName)
                ? (string.IsNullOrWhiteSpace(body.characterName) ? prefabName : body.characterName) : displayName;
            return true;
        }
        return false;
    }

    internal static bool TryBroadcastSwapRequest(ushort senderId, string message)
    {
        if (!IsHost || string.IsNullOrWhiteSpace(message)) return false;
        const string prefix = "/swap";
        if (!message.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            (message.Length > prefix.Length && !char.IsWhiteSpace(message[prefix.Length]))) return false;
        var requested = message.Length == prefix.Length ? "" : message.Substring(prefix.Length).Trim();
        if (!AllowSwap) return true;
        if (!TryResolveCharacterPrefab(requested, out _, out var characterName)) return true;
        var playerName = senderId == LocalPeerId
            ? LocalPlayerName : PlayerName(senderId);
        BroadcastSwapAnnouncement(playerName, characterName);
        return true;
    }

    internal static void BroadcastSwapAnnouncement(string playerName, string characterName)
    {
        var message = playerName + " will respawn as " + characterName + ".";
        MultiplayerHud.AddSystemMessage(message);
        ChatPacket packet;
        if (ChatService.TryCreate(message, true, out packet)) Send(packet);
    }

    internal static void EjectRemoteVehicleOccupants(VehicleBase vehicle)
    {
        if (!IsHost || vehicle == null) return;
        foreach (var replica in NetworkAvatarManager.replicas.Values)
        {
            if (replica == null || replica.remotePeerId == 0 || replica.remoteBody == null ||
                !replica.remoteBody.inVehicle || replica.remoteBody.curVehicle != vehicle) continue;
            var body = replica.remoteBody;
            if (vehicle.occupant != body)
                body.ExitVehicle();
            Send(new VehicleEjectPacket(), replica.remotePeerId);
        }
    }

    internal static void ForceRefreshRemotePhysics()
    {
        foreach (var replica in NetworkAvatarManager.replicas.Values)
        {
            if (replica == null) continue;
            replica.remotePhysicsModeKnown = false;
            replica.UpdateRemotePhysicsMode(false);
        }
        RefreshRemotePropCollisions();
    }

    internal static void CaptureCharacterMenu(MainMenuManager menu)
    {
        if (menu == null) return;
        var characters = menu.characters;
        if (characters == null) return;

        for (var index = 0; index < characters.Count; index++)
        {
            var path = characters[index] == null ? null : characters[index].prefabPath;
            if (!string.IsNullOrEmpty(path) && !knownCharacterPrefabs.Contains(path))
                knownCharacterPrefabs.Add(path);
            if (!string.IsNullOrEmpty(path) && !string.IsNullOrWhiteSpace(characters[index].name))
                characterDisplayNames[path] = characters[index].name.Trim();
        }

        if (!knownCharacterPrefabs.Contains(ProtogenPrefabPath)) knownCharacterPrefabs.Add(ProtogenPrefabPath);
        characterDisplayNames[ProtogenPrefabPath] = "G4-A";
        if (!knownCharacterPrefabs.Contains(AlbinoPrefabPath)) knownCharacterPrefabs.Add(AlbinoPrefabPath);
        characterDisplayNames[AlbinoPrefabPath] = "Albino";

        var selectedIndex = menu.charIndex;
        if (selectedIndex >= 0 && selectedIndex < characters.Count)
        {
            var path = characters[selectedIndex] == null ? null : characters[selectedIndex].prefabPath;
            if (!string.IsNullOrEmpty(path)) selectedCharacterPrefab = path;
        }
    }

    private void SendLocalIdentity(LocalPlayerReplication local, string prefab)
    {
        var serverOnlyHost = HeadlessLobbyService.IsHeadlessServer;
        if (!serverOnlyHost) TeamSystem.UpdateRacewarSpecies(LocalPeerId, prefab);
        var currentIdentity = local.localName + "\n" + prefab;
        var identityChanged = identitySent != currentIdentity;
        if (!serverOnlyHost && (identityChanged || Time.unscaledTime >= nextIdentity))
        {
            identitySent = currentIdentity;
            if (identityChanged)
                local.forceFullInventoryUntil = Time.unscaledTime + 0.5f;
            nextIdentity = Time.unscaledTime + 2f;
            Send(new IdentityPacket(local.localName, prefab));
        }

    }

    private static void PumpWeaponActivity()
    {
        while (TryTakeShotVisual(out var peer, out var shot))
        {
            if (IsHost && !shot.IsNpcShot)
            {
                var position = new Vector2(shot.OriginX, shot.OriginY);
                NpcReplication.AlertForRemoteShot(peer, position);
                LogicTickService.PublishWeaponActivity(peer, "WEAPONFIRED", shot.WeaponSprite, position);
            }
            GetOrCreateReplica(peer)?.PlayRemoteShot(shot);
        }

        while (TryTakeReloadEffect(out var peer, out var reload))
        {
            if (reload.ActivityWeapon is string weapon)
            {
                if (!IsHost) continue;
                if (reload.Activity == AdvancedWeaponActivity.Hit)
                {
                    if (reload.Epoch == CurrentSceneEpoch && PvpEnabled && reload.Attacker != peer
                        && !TeamSystem.BlocksFriendlyDamage(reload.Attacker, peer)
                        && RemoteBodyForPeer(peer) is BodyScript victim && victim != null && !NoPvpZoneRuntime.Protects(victim, peer))
                        LogicTickService.PublishWeaponHit(reload.Attacker, victim, weapon);
                }
                else LogicTickService.PublishWeaponActivity(peer, ReloadEffectPacket.Operation(reload.Activity), weapon);
            }
            else GetOrCreateReplica(peer)?.PlayRemoteReloadEffect(reload);
        }
    }

    private void Update()
    {
        var performanceStarted = MultiplayerPerformance.Start();
        try
        {
            DuneEatReplication.Update();
            if (!IsHosting && !IsConnected)
            {
                NetworkAvatarManager.DestroyAllReplicas();
                ApplyInitialLobbyScale(null);
                return;
            }

            NetworkAvatarManager.CleanupDisconnectedReplicas();
            var local = LocalPlayerReplication.Instance;
            if (local == null) return;
            LocalPlayerReplication.EnsureLocalPlayerSingleton();
            UpdatePing();
            if (SceneManager.GetActiveScene().name == "LevelSelect")
            {
                SendLocalIdentity(local, LocalPlayerReplication.SelectedCharacterPrefab);
                return;
            }
            PumpControlledHits();
            var player = PlayerScript.player;
            if (player == null || player.bodyScript == null)
            {
                if (IsHost) PumpWeaponActivity();
                return;
            }
            localPlayerInstance = player;
            localGlobalBody = PlayerScript.globalBody == null
                ? player.bodyScript.transform
                : PlayerScript.globalBody;
            ApplyInitialLobbyScale(player.bodyScript);
            LobbyHealthRule.Apply(player.bodyScript, HealthFactor);
            LobbyRegenRule.Apply(player.bodyScript, RegenFactor);
            local.ApplyPendingRespawnLobbyLoadout(player.bodyScript);
            local.ApplyStartingLobbyLoadout(player.bodyScript);
            local.ApplyStartingLobbyAmmo(player.bodyScript);
            local.UpdateLocalRespawn(player);
            player = PlayerScript.player;
            if (player == null || player.bodyScript == null)
                return;

            ushort senderId;
            HalfControlPacket halfControl;
            while (TryTakeHalfControl(out senderId, out halfControl))
            {
                if (!player.bodyScript.CanMove()) continue;
                player.bodyScript.EnterHalfControl();
                player.bodyScript.shockTime = halfControl.Duration;
            }

            PlayerTeleportPacket playerTeleport;
            while (TryTakePlayerTeleport(out senderId, out playerTeleport))
                ApplyRemoteTeleport(player.bodyScript, playerTeleport);

            VehicleEjectPacket vehicleEject;
            while (TryTakeVehicleEject(out senderId, out vehicleEject))
                ApplyVehicleEject(player.bodyScript);

            VehicleImpactPacket vehicleImpact;
            while (TryTakeVehicleImpact(out senderId, out vehicleImpact))
                ApplyVehicleImpact(player.bodyScript, vehicleImpact);

            TeleportRequestPacket teleportRequest;
            while (TryTakeTeleportRequest(out senderId, out teleportRequest))
                HandleTeleportRequest(senderId, teleportRequest);

            PlayerDamagePacket playerDamage;
            while (TryTakePlayerDamage(out senderId, out playerDamage))
            {
                if (playerDamage.HasPlayerSource && TeamSystem.BlocksFriendlyDamage(playerDamage.SourcePeerId, LocalPeerId))
                    continue;
                var damage = playerDamage;
                var victim = player.bodyScript;
                ApplyPlayerDamage(victim, damage, beforeApply: damage.Effect == PlayerDamageEffect.Wound && !damage.HasPlayerSource ? null : () => RecordNetworkPlayerDamageSource(victim, damage));
            }

            while (TryTakePvpDamage(out senderId, out var pvpDamage))
                ApplyPvpDamage(player.bodyScript, senderId, pvpDamage);
            
            PumpWeaponActivity();

            while (TryTakePlayerSound(out senderId, out var playerSound))
            {
                var source = NetworkAvatarManager.GetOrCreateReplica(senderId);
                if (source != null)
                    source.PlayRemotePlayerSound(playerSound);
            }

            while (TryTakeProjectileImpact(out senderId, out var projectileImpact))
            {
                if (IsHost && ApplyRemoteProjectileExplosion(senderId, projectileImpact))
                    continue;
                var shooter = NetworkAvatarManager.GetOrCreateReplica(senderId);
                if (shooter != null)
                    shooter.PlayRemoteProjectileImpact(projectileImpact);
            }

            VelvetWebPacket velvetWeb;
            while (TryTakeVelvetWeb(out senderId, out velvetWeb))
            {
                var shooter = NetworkAvatarManager.GetOrCreateReplica(senderId);
                if (shooter != null)
                    shooter.PlayRemoteVelvetWeb(velvetWeb);
            }

            PlayerGrabPacket playerGrab;
            while (TryTakePlayerGrab(out senderId, out playerGrab))
                local.ReceivePlayerGrab(senderId, playerGrab);
            local.UpdateLocalRespawn(player);
            player = PlayerScript.player;
            if (player == null)
                return;
            if (player.bodyScript == null)
                return;
            local.UpdateSpectator(player);
            if (!IsConnected) return;

            SendLocalIdentity(local, local.ResolveLocalCharacterPrefab(player.bodyScript));

            string identity;
            while (TryTakeIdentity(out senderId, out identity))
            {
                var split = identity.IndexOf('\n');
                if (split >= 0) TeamSystem.UpdateRacewarSpecies(senderId, identity.Substring(split + 1));
                var replica = NetworkAvatarManager.GetOrCreateReplica(senderId);
                if (replica != null)
                    replica.pendingIdentity = identity;
            }

            PlayerSnapshotPacket snapshot;
            while (TryTakeSnapshot(out senderId, out snapshot))
            {
                NetworkAvatarReplication replica;
                if (NetworkAvatarManager.replicas.TryGetValue(senderId, out replica) && replica != null)
                {
                    if (replica.pendingIdentity != null)
                    {
                        replica.CreateRemote(replica.pendingIdentity, player.bodyScript);
                        replica.pendingIdentity = null;
                    }
                    replica.Apply(snapshot);
                }
            }

            PlayerStatePacket state;
            while (TryTakePlayerState(out senderId, out state))
            {
                NetworkAvatarReplication replica;
                if (NetworkAvatarManager.replicas.TryGetValue(senderId, out replica) && replica != null)
                    replica.Apply(state);
            }

            PlayerSpecialLinesPacket specialLines;
            while (TryTakePlayerSpecialLines(out senderId, out specialLines))
            {
                NetworkAvatarReplication replica;
                if (NetworkAvatarManager.replicas.TryGetValue(senderId, out replica) && replica != null)
                    replica.Apply(specialLines);
            }
        }
        finally
        {
            MultiplayerPerformance.AddAvatar(performanceStarted);
        }
    }

    public static void BroadcastDeathByTrigger(string team)
    {
        if (!IsHost || !IsConnected || !string.Equals(team, "goodguys", StringComparison.OrdinalIgnoreCase))
            return;

        var packet = PlayerDamagePacket.Damage(PlayerDamagePacket.TriggerDeathDamage, false);
        foreach (var replica in replicas.Values)
            if (replica != null && replica.remotePeerId != 0)
                Send(packet, replica.remotePeerId);
    }

    public static void BroadcastHalfControlByTrigger(string team, float duration)
    {
        if (!IsHost || !IsConnected || (!string.IsNullOrEmpty(team) && !string.Equals(team, "goodguys", StringComparison.OrdinalIgnoreCase))) 
            return;

        var packet = new HalfControlPacket(duration);
        foreach (var replica in replicas.Values)
            if (replica != null && replica.remotePeerId != 0)
                Send(packet, replica.remotePeerId);
    }

    internal struct ExplosionTrace
    {
        internal bool HasBackgroundCrack;
        internal float BackgroundCrackRotation;
        internal bool BackgroundCrackFlipX;
        internal bool BackgroundCrackFlipY;
        internal bool HasFloorCrack;
        internal Vector2 FloorCrackPosition;
        internal bool FloorCrackFlipX;
    }
}
