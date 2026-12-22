using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public class WorldReplication : MonoBehaviour
{
    internal static WorldReplication Instance;
    
    // Ill just leave it like this for now (It's becoming painful to drive the karts)
    private const float SnapshotInterval = 1f / 50f;

    private const float FullSnapshotInterval = 3f;
    internal const float ClientAuthorityGrace = 0.35f;
    
    internal readonly Dictionary<Rigidbody2D, DroppedWeapon> droppedWeapons = new ();
    internal readonly Dictionary<Rigidbody2D, BodyLayout> bodyLayouts = new();
    internal readonly Dictionary<string, float> pendingDestroyedWeaponPickups = new();
    private readonly HashSet<string> clientDestroyedBodyIds = new();
    internal readonly Dictionary<Rigidbody2D, float> nextContactStateAt = new();
    private readonly Dictionary<string, float> damage = new();
    private readonly Dictionary<string, float> nextDamage = new();
    private int nextRuntimeId;
    private readonly HashSet<ulong> advancedCrateRemovals = new();
    private readonly List<ulong> pendingAdvancedCrateRemovals = new();
    private int worldSnapshotSequence;
    private int lastReceivedWorldSnapshotSequence;
    private bool hasReceivedWorldSnapshotSequence;
    internal readonly HashSet<Rigidbody2D> clientCreatedBodies = [];
    internal readonly HashSet<Rigidbody2D> clientBoundDroppedWeapons = [];
    private readonly HashSet<Rigidbody2D> networkCrateDebrisBodies = [];
    private readonly Dictionary<CrateScript, float> networkCrateDebrisDamageUntil = new();
    private readonly Dictionary<GameObject, bool> clientHiddenObjects = new();
    private readonly Dictionary<MonoBehaviour, bool> clientControllers = new();
    internal readonly HashSet<Rigidbody2D> initializedBodies = [];
    internal readonly Dictionary<string, ButtonScript> buttons = new();
    internal readonly Dictionary<ButtonScript, string> buttonIds = new();
    internal readonly Dictionary<string, uint> buttonActivations = new();
    internal readonly Dictionary<string, uint> receivedButtonActivations = new();
    internal readonly Dictionary<string, float> nextButtonActivation = new();
    internal readonly Dictionary<string, QDoorOpen> proximityDoors = new();
    internal readonly Dictionary<QDoorOpen, string> proximityDoorIds = new();
    internal readonly Dictionary<string, float> nextDoorActivation = new();
    internal readonly Dictionary<string, ActivateZoneScript> activationZones = new();
    internal readonly Dictionary<ActivateZoneScript, string> activationZoneIds = new();
    internal readonly Dictionary<string, float> nextZoneActivation = new();
    internal readonly HashSet<string> activatedZoneIds = [];
    internal readonly HashSet<string> localZonePrompts = [];
    internal ActivateZoneScript promptZone;
    internal ButtonScript promptButton;
    internal bool HasActivationPrompt => (promptZone != null || promptButton != null) && MultiplayerSession.IsConnected;
    internal readonly Dictionary<string, LampState> lamps = [];
    internal readonly Dictionary<Collider2D, string> lampIds = new();
    internal readonly HashSet<string> destroyedLamps = [];
    private int? worldHistoryRequestedEpoch;
    internal readonly Dictionary<string, DroneScript> drones = new();
    internal readonly Dictionary<DroneScript, string> droneIds = new();
    internal readonly HashSet<string> destroyedDrones = [];
    internal readonly HashSet<Rigidbody2D> droneBodies = [];
    internal readonly Dictionary<FireScript, string> fireIds = new();
    internal readonly Dictionary<string, FireScript> fires = new();
    internal readonly Dictionary<FireScript, int> pendingRuntimeFires = new();
    internal int nextRuntimeFireId;
    internal readonly HashSet<FireScript> clientCreatedFires = [];
    private readonly HashSet<SawScript> clientSaws = [];
    private WorldEnvironmentPacket? lastCapturedEnvironment;
    private WorldEnvironmentPacket? lastReliableEnvironment;
    private readonly Dictionary<string, WorldBodySnapshot> lastSerializedBodyStates = new();
    private readonly Dictionary<string, float> lastChangedBodyAt = new();
    internal float nextSnapshot;
    private float nextReliableEnvironment;
    private float nextFullWorldSnapshot;
    private bool wasConnected;
    private bool wasHost;
    private bool discoveredScene;
    private int activeSceneHandle;
    private int lastSentPropCount;
    private int lastSentOtherCount;
    private int culledPropCount;
    private int culledOtherCount;
    private float nextActivitySample;
    private int sentPacketsWindow;
    private int sentStatesWindow;
    private int receivedPacketsWindow;
    private int receivedStatesWindow;
    private int sentPacketsPerSecond;
    private int sentStatesPerSecond;
    private int receivedPacketsPerSecond;
    private int receivedStatesPerSecond;
    internal float clientFastSerializeState;
    internal Transform localContactRoot;

    internal int TotalPropCount
    {
        get
        {
            var count = 0;
            foreach (var body in bodies.bodies.Values)
                if (body != null && bodies.IsInteractivePropBody(body)) count++;
            return count;
        }
    }

    internal int TotalOtherCount
    {
        get
        {
            var count = buttons.Count;
            foreach (var fire in fires.Values) if (fire != null) count++;
            foreach (var body in bodies.bodies.Values)
                if (body != null && !bodies.IsInteractivePropBody(body)) count++;
            return count;
        }
    }

    internal int LastSnapshotPropCount => lastSentPropCount;
    internal int LastSnapshotOtherCount => lastSentOtherCount;
    internal int CulledPropCount => culledPropCount;
    internal int CulledOtherCount => culledOtherCount;
    internal int SentPacketsPerSecond => sentPacketsPerSecond;
    internal int SentStatesPerSecond => sentStatesPerSecond;
    internal int ReceivedPacketsPerSecond => receivedPacketsPerSecond;
    internal int ReceivedStatesPerSecond => receivedStatesPerSecond;
    
    internal readonly WorldDoorReplication doors = new();
    internal WorldBodyReplication bodies;
    private WorldEnvironmentReplication enviroment;
    internal DroppedWeaponReplication weapons;

    private void Awake()
    {
        Instance = this;
        bodies = new WorldBodyReplication();
        enviroment = new WorldEnvironmentReplication();
        weapons = new DroppedWeaponReplication();
    }

    internal void BroadcastExplosion(GameObject explosion, Vector2 pos, float range, float force, ushort shooterId, bool playSound)
    {
        if (!MultiplayerSession.IsHost || range <= 0f || force <= 0f) return;
        var body = explosion == null ? null : explosion.GetComponent<Rigidbody2D>();
        var srcId = body == null ? 0UL : WireId(Id(body));
        MultiplayerSession.Send(new WorldExplosionPacket(srcId, pos.x, pos.y, range, force, shooterId, playSound));
    }

    private void ApplyRemoteBarrelExplosion(WorldExplosionPacket packet)
    {
        var pos = new Vector2(packet.PositionX, packet.PositionY);
        if (float.IsNaN(pos.x) || float.IsInfinity(pos.x) || float.IsNaN(pos.y) || float.IsInfinity(pos.y)
            || float.IsNaN(packet.Range) || float.IsInfinity(packet.Range) || float.IsNaN(packet.Force) 
            || float.IsInfinity(packet.Force) || packet.Range <= 0f || packet.Force <= 0f)
            return;

        if (packet.PlaySound)
            NetworkAvatarManager.CreateRemoteExplosionCracks(pos);

        var player = PlayerScript.player;
        var localBody = player == null ? null : player.bodyScript;
        if (localBody == null || packet.ShooterId == MultiplayerSession.LocalPeerId) return;

        Rigidbody2D barrelBody = null;
        var barrelId = ResolveWireId(packet.SourceId);
        if (!string.IsNullOrEmpty(barrelId)) bodies.bodies.TryGetValue(barrelId, out barrelBody);
        var explosionObject = barrelBody == null ? null : barrelBody.gameObject;

        foreach (var collider in Physics2D.OverlapCircleAll(pos, packet.Range))
        {
            if (collider == null || !collider.TryGetComponent<Rigidbody2D>(out var rigidbody) || !IsLocalPlayerRigidbody(rigidbody, localBody)) 
                continue;

            var blocked = false;
            foreach (var hit in Physics2D.LinecastAll(pos, collider.transform.position, LayerMask.GetMask("Ground")))
            {
                if (hit.collider == null || hit.collider.gameObject == explosionObject || hit.collider.gameObject == rigidbody.gameObject)
                    continue;
                blocked = true;
                break;
            }
            if (blocked) 
                continue;

            var dir = (Vector2)collider.transform.position - pos;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;
            rigidbody.AddForce(dir * packet.Force * rigidbody.mass, ForceMode2D.Impulse);
            rigidbody.AddTorque(UnityEngine.Random.Range(-packet.Force, packet.Force), ForceMode2D.Impulse);
        }

        if (packet.PlaySound)
            Sound.Play(Resources.Load<AudioClip>("Sounds/ExplosionBad"), pos);
        
        player.actTin += 15f - Vector2.Distance(localBody.transform.position, pos);
    }

    private static bool IsLocalPlayerRigidbody(Rigidbody2D rigidbody, BodyScript localBody)
    {
        if (rigidbody.GetComponent<BodyScript>() == localBody) return true;
        var limb = rigidbody.GetComponent<LimbScript>();
        return limb != null && limb.body == localBody;
    }

    internal void RegisterDestroyedCrateDebris(CrateScript crate, Rigidbody2D[] debrisBodies)
    {
        if (!MultiplayerSession.IsHost || crate == null || crate.breakType != CrateScript.BreakType.None ||
            debrisBodies == null || debrisBodies.Length == 0) return;
        var crateBody = crate.GetComponent<Rigidbody2D>();
        if (crateBody == null) return;
        var crateId = Id(crateBody);
        RegisterCrateDebrisBodies(crateId, debrisBodies, false);
    }

    internal void ApplyDistanceCulling()
    {
        if (!MultiplayerSession.IsHost) return;
        culledPropCount = 0;
        culledOtherCount = 0;
        foreach (var body in bodies.bodies.Values)
        {
            if (body == null)
            {
                bodies.ForgetShotCrate(body);
                continue;
            }
            LoadDistanceSystem.ApplyWorldBody(body);
            if (!LoadDistanceSystem.IsSimulationCulled(body)) continue;
            if (bodies.IsInteractivePropBody(body)) culledPropCount++;
            else culledOtherCount++;
        }
    }

    private void Update()
    {
        var performanceStarted = MultiplayerPerformance.Start();
        try
        {
            SampleActivity();
            var scene = SceneManager.GetActiveScene();
            if (scene.name == "LevelEditor") return;
            var isHost = MultiplayerSession.IsHost;
            var sceneChanged = activeSceneHandle != scene.handle;
            var roleChanged = (wasConnected || wasHost) && wasHost != isHost;
            if (sceneChanged || roleChanged)
            {
                if (wasConnected || wasHost) RestoreClientWorld();
                activeSceneHandle = scene.handle;
                nextSnapshot = 0f;
                discoveredScene = false;
            }

            if (!MultiplayerSession.IsConnected)
            {
                if (wasConnected && !isHost) RestoreClientWorld();
                if (isHost && !discoveredScene) DiscoverScene();
                wasConnected = false;
                wasHost = isHost;
                return;
            }

            if (!wasConnected)
            {
                nextSnapshot = 0f;
                nextFullWorldSnapshot = 0f;
                discoveredScene = false;
            }

            wasConnected = true;
            wasHost = isHost;
            if (!discoveredScene) DiscoverScene();

            enviroment.ProcessPendingRuntimeFires();
            doors.Update();
            if (isHost)
            {
                weapons.PrunePickupReservations();
                var zonePromptStarted = MultiplayerPerformance.StartPhase();
                enviroment.UpdateZonePrompt();
                enviroment.UpdateButtonReactivationPrompt();
                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldZonePrompt, zonePromptStarted);
                var inputStarted = MultiplayerPerformance.StartPhase();
                WorldInteractionPacket interaction;
                ushort interactionPeer;
                while (MultiplayerSession.TryTakeWorldInteraction(out interactionPeer, out interaction))
                    ApplyWorldInteraction(interactionPeer, interaction);
                MapInfoScreens.SendChanges(MultiplayerSession.SnapshotEpoch);
                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldInput, inputStarted);
                return;
            }

            var clientZonePromptStarted = MultiplayerPerformance.StartPhase();
            enviroment.UpdateZonePrompt();
            enviroment.UpdateButtonReactivationPrompt();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldZonePrompt, clientZonePromptStarted);
            var sceneEpoch = MultiplayerSession.CurrentSceneEpoch;
            if (worldHistoryRequestedEpoch != sceneEpoch && PlayerScript.player?.bodyScript != null && SceneLoader.main?.isLoading != true)
            {
                var screenCount = LogicTickService.IsLoadedMapEpoch(sceneEpoch, scene.handle) ? MapInfoScreens.Screens.Count : 0;
                MultiplayerSession.PrepareInfoScreenChanges(sceneEpoch, screenCount);
                if (MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.WorldHistoryRequest, (uint)sceneEpoch), MultiplayerSession.HostPeerId))
                    worldHistoryRequestedEpoch = sceneEpoch;
            }
            MapInfoScreens.Apply(MultiplayerSession.TakeInfoScreenChanges(sceneEpoch));
            WorldInteractionPacket remoteInteraction;
            while (MultiplayerSession.TryTakeWorldInteraction(out _, out remoteInteraction)) ApplyRemoteWorldInteraction(remoteInteraction);

            byte[] snapshot;
            var snapshotQueueStarted = MultiplayerPerformance.StartPhase();
            var hasSnapshot = MultiplayerSession.TryTakeWorldSnapshot(out snapshot);
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotQueue, snapshotQueueStarted);
            if (hasSnapshot)
            {
                var readStarted = MultiplayerPerformance.StartPhase();
                ReadSnapshot(snapshot);
                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotRead, readStarted);
            }

            WorldEnvironmentPacket environment;
            WorldEnvironmentPacket? latestEnvironment = null;
            var queueStarted = MultiplayerPerformance.StartPhase();
            while (MultiplayerSession.TryTakeWorldEnvironment(out environment)) latestEnvironment = environment;
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotQueue, queueStarted);
            if (latestEnvironment.HasValue)
            {
                var readStarted = MultiplayerPerformance.StartPhase();
                enviroment.ApplyEnvironment(latestEnvironment.Value);
                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotRead, readStarted);
            }

            WorldFirePacket firePacket;
            while (MultiplayerSession.TryTakeWorldFire(out firePacket)) enviroment.ApplyFire(firePacket);

            WorldExplosionPacket explosionPacket;
            while (MultiplayerSession.TryTakeWorldExplosion(out explosionPacket)) ApplyRemoteBarrelExplosion(explosionPacket);

            var lodFreezeStarted = MultiplayerPerformance.StartPhase();
            bodies.FreezeFarClientProps();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldClientLodFreeze, lodFreezeStarted);
            var sawsStarted = MultiplayerPerformance.StartPhase();
            AnimateClientSaws();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldClientSaws, sawsStarted);
            var weaponIndicatorsStarted = MultiplayerPerformance.StartPhase();
            weapons.AnimateClientDroppedWeaponIndicators();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldDroppedWeaponIndicators,
                weaponIndicatorsStarted);
        }
        finally
        {
            MultiplayerPerformance.AddWorld(performanceStarted);
        }
    }

    private void DiscoverScene()
    {
        var discoveryStarted = MultiplayerPerformance.StartPhase();
        discoveredScene = true;
        worldHistoryRequestedEpoch = null;
        bodies.RefreshWorldBodies();
        enviroment.RefreshButtons();
        enviroment.RefreshProximityDoors();
        doors.Refresh();
        enviroment.RefreshActivationZones();
        enviroment.RefreshLamps();
        enviroment.RefreshDrones();
        RefreshClientSaws();
        RefreshWorldControllers();
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldDiscovery, discoveryStarted);
    }

    private void FixedUpdate()
    {
        if (SceneManager.GetActiveScene().name == "LevelEditor") return;
        var time = MultiplayerPerformance.Start();
        try
        {
            if (MultiplayerSession.IsConnected)
            {
                if (MultiplayerSession.IsHost)
                    UpdateHostWorld(); 
                else 
                    UpdateClientWorld();
            }
        }
        catch (Exception e)
        {
            GunsawMultiplayerPlugin.LogInfo($"Failed to update world on {(MultiplayerSession.IsHost ? "host" : "client")}: {e}");
        }
        finally
        {
            MultiplayerPerformance.AddWorld(time);
        }
    }

    private void UpdateHostWorld()
    {
        ApplyInput();
                
        if (Time.unscaledTime >= nextSnapshot)
        {
            nextSnapshot = Time.unscaledTime + SnapshotInterval;
            var serializeStarted = MultiplayerPerformance.StartPhase();
            var snapshot = BuildWorldSnapshot();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSerialize, serializeStarted);
            if (snapshot.HasValue) MultiplayerSession.Send(snapshot.Value);

            if (lastCapturedEnvironment.HasValue &&
                Time.unscaledTime >= nextReliableEnvironment &&
                (!lastReliableEnvironment.HasValue ||
                 !lastReliableEnvironment.Value.ContentEquals(lastCapturedEnvironment.Value)))
            {
                nextReliableEnvironment = Time.unscaledTime + 0.1f;
                MultiplayerSession.Send(lastCapturedEnvironment.Value);
                lastReliableEnvironment = lastCapturedEnvironment;
            }
        }
    }

    private void UpdateClientWorld()
    {
        var contactsStarted = MultiplayerPerformance.StartPhase();
        bodies.CaptureLocalContacts();
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldContacts, contactsStarted);
        var authorityStarted = MultiplayerPerformance.StartPhase();
        bodies.MaintainMovingLocalAuthorities();
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldAuthorityMaintenance,
            authorityStarted);
        if (bodies.received.Count > 0)
        {
            var applyStarted = MultiplayerPerformance.StartPhase();
            foreach (var pair in bodies.received)
            {
                var body = pair.Key;
                if (body == null)
                    continue;
                bodies.ApplyAuthoritativeState(body, pair.Value);
            }

            bodies.received.Clear();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldStateApply, applyStarted);
        }

        bodies.TickVehiclePaths();
        doors.FixedTick();
        if (clientFastSerializeState > 0f || Time.unscaledTime >= nextSnapshot)
        {
            var clientSendStarted = MultiplayerPerformance.StartPhase();
            clientFastSerializeState -= Time.fixedDeltaTime;
            nextSnapshot = Time.unscaledTime + SnapshotInterval;
           
            var pushes = SerializePushes();
            if (pushes.States.Length != 0)
                MultiplayerSession.Send(pushes, MultiplayerSession.HostPeerId);
            
            var damagePacket = SerializeDamage();
            if (damagePacket.Entries.Length != 0)
                MultiplayerSession.Send(damagePacket, MultiplayerSession.HostPeerId);
            
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldClientSend, clientSendStarted);
        }
    }

    private void ApplyInput()
    {
        var inputStarted = MultiplayerPerformance.StartPhase();
        ushort inputPeer;
        WorldInputPacket input;
        while (MultiplayerSession.TryTakeWorldInput(out inputPeer, out input)) ApplyPushes(inputPeer, input);
        WorldDamagePacket damagePacket;
        while (MultiplayerSession.TryTakeWorldDamage(out damagePacket)) ApplyDamage(damagePacket);
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldInput, inputStarted);
    }
    
    internal static bool IsInteractivePropBodyUncached(Rigidbody2D body) =>
        body != null && (body.GetComponentInParent<CrateScript>() != null || body.GetComponentInParent<DroppedWeapon>() != null);

    private static bool IsSafetyRailingAttached(BodyLayout layout)
    {
        if (!layout.SafetyRailing) return false;
        foreach (var joint in layout.Joints)
            if (joint != null && joint.enabled) return true;
        return false;
    }

    internal static bool IsGameplayOwned(Component component)
    {
        if (component == null) return false;
        if (component.GetComponentInParent<PropHuntHitbox>() != null) return true;
        if (component.GetComponentInParent<BodyScript>() != null ||
            component.GetComponentInParent<PlayerScript>() != null ||
            component.GetComponentInParent<NetworkReplica>() != null ||
            component.GetComponentInParent<WeaponScript>() != null ||
            component.GetComponentInParent<GrenadeScript>() != null ||
            component.GetComponentInParent<RocketProjectile>() != null) return true;

        var localPlayer = PlayerScript.player;
        return localPlayer != null && localPlayer.bodyScript != null &&
            component.transform.root == localPlayer.bodyScript.transform.root;
    }

    internal ulong VehicleWireId(VehicleBase vehicle)
    {
        if (vehicle == null || vehicle.mainPart == null || vehicle.mainPart.rb == null) return 0UL;
        return WireId(Id(vehicle.mainPart.rb));
    }

    internal VehicleBase FindVehicle(ulong wireId)
    {
        if (wireId == 0UL) return null;
        foreach (var vehicle in FindObjectsOfType<VehicleBase>())
        {
            if (vehicle == null || vehicle.mainPart == null || vehicle.mainPart.rb == null) continue;
            if (VehicleWireId(vehicle) == wireId) return vehicle;
        }
        return null;
    }

    private void RefreshWorldControllers()
    {
        if (MultiplayerSession.IsHost) return;
        RestoreGameplayControllers();
        DisableControllers(FindObjectsOfType<DoorScript>());
        DisableControllers(FindObjectsOfType<DelayedTrigger>());
        DisableControllers(FindObjectsOfType<TimedTrigger>());
        DisableControllers(FindObjectsOfType<MiniCrateSpawner>());
        DisableControllers(FindObjectsOfType<DroneScript>());
    }

    private void RefreshClientSaws()
    {
        clientSaws.Clear();
        foreach (var saw in FindObjectsOfType<SawScript>())
            if (saw != null && !IsGameplayOwned(saw)) clientSaws.Add(saw);
    }

    private void AnimateClientSaws()
    {
        foreach (var saw in clientSaws)
        {
            if (saw == null || saw.enabled || IsGameplayOwned(saw)) continue;
            var angles = saw.transform.eulerAngles;
            angles.z += saw.rotSpeed * Time.deltaTime;
            saw.transform.eulerAngles = angles;
        }
    }

    private void DisableControllers<T>(T[] controllers) where T : MonoBehaviour
    {
        foreach (var controller in controllers)
            DisableController(controller);
    }

    private void DisableController(MonoBehaviour controller)
    {
        if (controller == null || IsGameplayOwned(controller) || clientControllers.ContainsKey(controller)) return;
        clientControllers[controller] = controller.enabled;
        controller.enabled = false;
    }

    private void RestoreGameplayControllers()
    {
        var restore = new List<MonoBehaviour>();
        foreach (var pair in clientControllers)
            if (pair.Key != null && IsGameplayOwned(pair.Key))
                restore.Add(pair.Key);
        
        foreach (var controller in restore)
        {
            controller.enabled = clientControllers[controller];
            clientControllers.Remove(controller);
        }
    }
    
    private void RestoreClientWorld()
    {
        nextRuntimeId = 0;
        advancedCrateRemovals.Clear();
        pendingAdvancedCrateRemovals.Clear();
        doors.Clear();
        foreach (var pair in bodies.localSettings)
        {
            if (pair.Key == null) continue;
            pair.Key.bodyType = pair.Value.bodyType;
            pair.Key.simulated = pair.Value.simulated;
            if (pair.Value.crate != null) pair.Value.crate.enabled = pair.Value.crateEnabled;
            if (pair.Value.droppedWeapon != null) pair.Value.droppedWeapon.enabled = pair.Value.droppedWeaponEnabled;
        }
        bodies. localSettings.Clear();
        foreach (var pair in clientControllers)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        clientControllers.Clear();
        bodies.ClearMapProperties();
        bodies.bodies.Clear();
        droppedWeapons.Clear();
        bodyLayouts.Clear();
        bodies.interactivePropBodies.Clear();
        bodies.frozenFarClientProps.Clear();
        bodies.ClearShotCrates();
        pendingDestroyedWeaponPickups.Clear();
        weapons.ClearControlledPickups();
        clientDestroyedBodyIds.Clear();
        bodies.received.Clear();
        bodies.authoritativeStates.Clear();
        bodies.vehiclePaths.Clear();
        bodies.snapshotClockOffset = float.PositiveInfinity;
        bodies.snapshotClockWindowOffset = float.PositiveInfinity;
        bodies.nextSnapshotClockWindow = 0f;
        bodies.vehicleInterpolationDelay = 0.15f;
        bodies.vehicleInterpolationTargetDelay = 0.15f;
        bodies.vehicleRenderTime = float.NegativeInfinity;
        bodies.renderedVelocities.Clear();
        bodies.pushes.Clear();
        bodies.locallyControlledUntil.Clear();
        nextContactStateAt.Clear();
        localContactRoot = null;
        bodies.localContactBodies = new Rigidbody2D[0];
        bodies.propAuthorities.Clear();
        damage.Clear();
        bodies.ids.Clear();
        initializedBodies.Clear();
        buttons.Clear();
        buttonIds.Clear();
        OneTimeButtonReactivation.Clear();
        buttonActivations.Clear();
        receivedButtonActivations.Clear();
        nextButtonActivation.Clear();
        proximityDoors.Clear();
        proximityDoorIds.Clear();
        nextDoorActivation.Clear();
        activationZones.Clear();
        activationZoneIds.Clear();
        nextZoneActivation.Clear();
        activatedZoneIds.Clear();
        localZonePrompts.Clear();
        promptZone = null;
        promptButton = null;
        drones.Clear();
        droneIds.Clear();
        destroyedDrones.Clear();
        droneBodies.Clear();
        lamps.Clear();
        lampIds.Clear();
        destroyedLamps.Clear();
        foreach (var fire in clientCreatedFires)
            if (fire != null) Destroy(fire.gameObject);
        foreach (var pair in clientHiddenObjects)
            if (pair.Key != null) pair.Key.SetActive(pair.Value);
        clientHiddenObjects.Clear();
        foreach (var body in clientCreatedBodies)
            if (body != null) Destroy(body.gameObject);
        clientCreatedBodies.Clear();
        clientBoundDroppedWeapons.Clear();
        networkCrateDebrisBodies.Clear();
        networkCrateDebrisDamageUntil.Clear();
        clientCreatedFires.Clear();
        pendingRuntimeFires.Clear();
        nextRuntimeFireId = 0;
        fireIds.Clear();
        fires.Clear();
        clientSaws.Clear();
        bodies.wireIds.Clear();
        bodies.idsByWire.Clear();
        worldSnapshotSequence = 0;
        lastReceivedWorldSnapshotSequence = 0;
        hasReceivedWorldSnapshotSequence = false;
        lastCapturedEnvironment = null;
        lastReliableEnvironment = null;
        lastSerializedBodyStates.Clear();
        WorldCratePrefabIds.ResetUnknowns();
        lastChangedBodyAt.Clear();
        nextFullWorldSnapshot = 0f;
        nextReliableEnvironment = 0f;
        weapons.nextDroppedWeaponIndicatorUpdate = 0f;
        nextActivitySample = 0f;
        sentPacketsWindow = sentStatesWindow = receivedPacketsWindow = receivedStatesWindow = 0;
        sentPacketsPerSecond = sentStatesPerSecond = receivedPacketsPerSecond = receivedStatesPerSecond = 0;
    }

    private WorldSnapshotPacket? BuildWorldSnapshot()
    {
        var sceneEpoch = MultiplayerSession.SnapshotEpoch;
        var sequence = ++worldSnapshotSequence;
        var now = Time.unscaledTime;
        var fullSnapshot = now >= nextFullWorldSnapshot;
        if (fullSnapshot) nextFullWorldSnapshot = now + FullSnapshotInterval;
        var changedStates = new List<WorldBodySnapshot>();
        var changedPropCount = 0;
        var changedOtherBodyCount = 0;
        var bodySerializeStarted = MultiplayerPerformance.StartPhase();
        foreach (var pair in bodies.bodies)
        {
            var body = pair.Value;
            if (bodies.IsDoorBody(body)) continue;
            if (!fullSnapshot && body != null && !LoadDistanceSystem.IsWorldNearAnyPlayer(body)) continue;
            var awake = body != null && body.IsAwake();
            WorldBodySnapshot previous;
            var hasPrevious = lastSerializedBodyStates.TryGetValue(pair.Key, out previous);
            if (!fullSnapshot && body != null && !awake && hasPrevious && !previous.Awake)
            {
                var layout = bodies.BodyLayoutFor(body);
                if (layout.VehiclePart == null && (layout.Crate == null || layout.Crate.breakType != CrateScript.BreakType.Explode))
                    continue;
            }
            var state = CaptureWorldBodyState(pair.Key, body, awake);
            var stateChanged = !hasPrevious || !state.WireEquals(previous);
            if (stateChanged)
            {
                lastSerializedBodyStates[pair.Key] = state;
                lastChangedBodyAt[pair.Key] = now;
            }
            
            var repeatVehicleState = state.IsVehiclePart && lastChangedBodyAt.TryGetValue(pair.Key, out var changedAt) && now - changedAt < 0.5f;
            if (fullSnapshot || stateChanged || repeatVehicleState)
            {
                changedStates.Add(state);
                if (body != null && bodies.IsInteractivePropBody(body)) changedPropCount++;
                else changedOtherBodyCount++;
            }
        }
        if (fullSnapshot)
        {
            foreach (var id in advancedCrateRemovals) changedStates.Add(new WorldBodySnapshot(id, true, silentRemoval: true));
        }
        else
        {
            foreach (var id in pendingAdvancedCrateRemovals) changedStates.Add(new WorldBodySnapshot(id, true, silentRemoval: true));
        }
        pendingAdvancedCrateRemovals.Clear();
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSerializeBodies, bodySerializeStarted);
        var environmentSerializeStarted = MultiplayerPerformance.StartPhase();
        lastCapturedEnvironment = enviroment.CaptureEnvironment();
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSerializeEnvironment, environmentSerializeStarted);
        if (!fullSnapshot && changedStates.Count == 0) return null;
        var packet = new WorldSnapshotPacket(sceneEpoch, sequence, changedStates.ToArray(), Time.fixedTime);
        lastSentPropCount = changedPropCount;
        lastSentOtherCount = changedOtherBodyCount;
        sentPacketsWindow++;
        sentStatesWindow += changedStates.Count;
        return packet;
    }

    private void SendFullEnvironment(ushort peerId)
    {
        if (!MultiplayerSession.TryGetPeerSession(peerId, out _, out var session)) return;
        
        var packet = enviroment.CaptureEnvironment();
        lastCapturedEnvironment = packet;
        if (!MultiplayerSession.Send(packet, peerId, targetSession: session)) return;
        enviroment.SendFireStates(peerId, session);
    }

    internal void DrawReplicationDebugOverlay()
    {
        foreach (var pair in bodies.bodies)
        {
            var body = pair.Value;
            if (body == null) continue;
            float changedAt;
            MultiplayerHud.DrawReplicationMarker(body.worldCenterOfMass, lastChangedBodyAt.TryGetValue(pair.Key, out changedAt) && Time.unscaledTime - changedAt <= 1f);
        }
    }

    internal void RefreshBodySnapshot(Rigidbody2D body)
    {
        if (bodies.ids.TryGetValue(body, out var id)) lastSerializedBodyStates.Remove(id);
    }

    private WorldBodySnapshot CaptureWorldBodyState(string id, Rigidbody2D body, bool awake)
    {
        var wireId = WireId(id);
        if (body == null)
        {
            if (!ReferenceEquals(body, null)) bodies.RemoveMapProperties(body);
            return new WorldBodySnapshot(wireId, true);
        }
        DroppedWeapon dropped;
        droppedWeapons.TryGetValue(body, out dropped);
        var layout = bodies.BodyLayoutFor(body);
        var crate = layout.Crate;
        var vehiclePart = layout.VehiclePart;
        var vehicle = vehiclePart == null ? null : vehiclePart.vehicle ?? layout.Vehicle;
        var joint = layout.VehicleJoint;
        var hasMechanismTarget = bodies.TryGetMechanismTarget(body, out var mechanismTarget);
        return new WorldBodySnapshot(
            id: wireId,
            destroyed: false,
            isDroppedWeapon: dropped != null,
            isCrate: crate != null,
            cratePrefabId: crate == null || networkCrateDebrisBodies.Contains(body)
                ? (byte)0 : WorldCratePrefabIds.GetId(layout.CratePrefabName),
            positionX: body.position.x,
            positionY: body.position.y,
            rotation: body.rotation,
            velocityX: body.velocity.x,
            velocityY: body.velocity.y,
            angularVelocity: body.angularVelocity,
            hasMechanismTarget: hasMechanismTarget,
            mechanismTargetX: hasMechanismTarget ? mechanismTarget.x : 0f,
            mechanismTargetY: hasMechanismTarget ? mechanismTarget.y : 0f,
            gravityScale: body.gravityScale,
            constraints: (int)body.constraints,
            bodyType: (byte)body.bodyType,
            simulated: LoadDistanceSystem.IsSimulationEnabled(body),
            awake: awake,
            safetyRailing: layout.SafetyRailing,
            safetyRailingAttached: layout.SafetyRailing && IsSafetyRailingAttached(layout),
            isVehiclePart: vehiclePart != null,
            vehiclePartHealth: vehiclePart == null ? 0f : vehiclePart.health,
            vehicleHealth: vehicle == null ? 0f : vehicle.health,
            vehicleEngineDisabled: vehicle != null && vehicle.engineDisabled,
            vehicleJointAttached: joint != null && joint.enabled,
            weaponId: dropped == null ? 0UL : NetworkWireId.FromString(dropped.stats == null ? "" : dropped.stats.name),
            ammo: dropped == null ? 0 : dropped.ammoAmount)
        {
            Properties = bodies.CaptureMapProperties(body, crate)
        };
    }

    internal ulong WireId(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0UL;
        ulong wire;
        if (bodies.wireIds.TryGetValue(id, out wire)) return wire;
        wire = NetworkWireId.FromString(id);
        bodies.wireIds[id] = wire;
        bodies.idsByWire[wire] = id;
        return wire;
    }

    internal string ResolveWireId(ulong wire)
    {
        var started = MultiplayerPerformance.StartPhase();
        try
        {
            if (wire == 0UL) return "";
            string id;
            if (bodies.idsByWire.TryGetValue(wire, out id)) return id;
            id = FindKnownWireId(wire);
            if (id == null) id = "net/" + wire.ToString("X16");
            bodies.wireIds[id] = wire;
            bodies.idsByWire[wire] = id;
            return id;
        }
        finally
        {
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotWireResolve, started);
        }
    }

    private string FindKnownWireId(ulong wire)
    {
        foreach (var id in bodies.bodies.Keys) if (NetworkWireId.FromString(id) == wire) return id;
        foreach (var id in buttons.Keys) if (NetworkWireId.FromString(id) == wire) return id;
        foreach (var id in fires.Keys) if (NetworkWireId.FromString(id) == wire) return id;
        foreach (var id in proximityDoors.Keys) if (NetworkWireId.FromString(id) == wire) return id;
        foreach (var id in activationZones.Keys) if (NetworkWireId.FromString(id) == wire) return id;
        foreach (var id in drones.Keys) if (NetworkWireId.FromString(id) == wire) return id;
        return null;
    }

    private static bool IsNewerWorldSnapshotSequence(int sequence, int previous)
    {
        return unchecked(sequence - previous) > 0;
    }

    private void SampleActivity()
    {
        if (Time.unscaledTime < nextActivitySample) return;
        nextActivitySample = Time.unscaledTime + 1f;
        sentPacketsPerSecond = sentPacketsWindow;
        sentStatesPerSecond = sentStatesWindow;
        receivedPacketsPerSecond = receivedPacketsWindow;
        receivedStatesPerSecond = receivedStatesWindow;
        sentPacketsWindow = sentStatesWindow = receivedPacketsWindow = receivedStatesWindow = 0;
    }

    private void ReadSnapshot(byte[] data)
    {
        try
        {
            var reader = new PacketReader(data);
            WorldSnapshotPacket.ReadHeader(ref reader, out var sceneEpoch, out var sequence);
            if (!MultiplayerSession.IsSnapshotEpochCurrent(sceneEpoch)) return;
            if (hasReceivedWorldSnapshotSequence &&
                !IsNewerWorldSnapshotSequence(sequence, lastReceivedWorldSnapshotSequence)) return;
            var snapshot = WorldSnapshotPacket.ReadBodies(ref reader, sceneEpoch, sequence);
            if (!float.IsNaN(snapshot.SampleTime))
                bodies.ObserveSnapshotTime(snapshot.SampleTime);
            lastReceivedWorldSnapshotSequence = sequence;
            hasReceivedWorldSnapshotSequence = true;
            var count = snapshot.Bodies.Length;
            receivedPacketsWindow++;
            receivedStatesWindow += count;
            var parseStarted = MultiplayerPerformance.StartPhase();
            for (var index = 0; index < count; index++)
            {
                var snapshotBody = snapshot.Bodies[index];
                var id = ResolveWireId(snapshotBody.Id);
                var decodeStarted = MultiplayerPerformance.StartPhase();
                Rigidbody2D body;
                if (snapshotBody.Destroyed)
                {
                    MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotDecode, decodeStarted);
                    var dispatchStarted = MultiplayerPerformance.StartPhase();
                    try
                    {
                        clientDestroyedBodyIds.Add(id);
                        float pendingUntil;
                        if (pendingDestroyedWeaponPickups.TryGetValue(id, out pendingUntil) &&
                            Time.unscaledTime >= pendingUntil)
                            pendingDestroyedWeaponPickups.Remove(id);
                        if (bodies.bodies.TryGetValue(id, out body) && !ReferenceEquals(body, null))
                            bodies.RemoveMapProperties(body);
                        if (body != null)
                        {
                            if (IsGameplayOwned(body))
                            {
                                bodies.bodies.Remove(id);
                                bodies.ids.Remove(body);
                                continue;
                            }

                            var crate = body.GetComponentInParent<CrateScript>();
                            if (!snapshotBody.SilentRemoval && crate != null && crate.objOnDestroy != null)
                            {
                                if (crate.crateDestroy != null)
                                    Sound.Play(crate.crateDestroy, crate.transform.position);
                                var debris = Instantiate(crate.objOnDestroy, crate.transform.position,
                                    crate.transform.rotation);
                                BlackoutRule.ApplyToObject(debris);
                                if (crate.breakType == CrateScript.BreakType.None)
                                    RegisterCrateDebrisBodies(id, debris.GetComponentsInChildren<Rigidbody2D>(true),
                                        true);
                            }

                            var objectToRemove = crate != null ? crate.gameObject : body.gameObject;
                            if (clientCreatedBodies.Remove(body))
                            {
                                if (snapshotBody.SilentRemoval)
                                {
                                    bodies.RemoveWorldBody(body);
                                    objectToRemove = body.transform.root.gameObject;
                                }
                                if (objectToRemove != null) Destroy(objectToRemove);
                            }
                            else if (objectToRemove != null)
                            {
                                HideClientObjectHierarchy(objectToRemove);
                            }

                            bodies.ids.Remove(body);
                        }

                        bodies.bodies.Remove(id);
                    }
                    finally
                    {
                        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotDispatch,
                            dispatchStarted);
                    }

                    continue;
                }

                var position = new Vector2(snapshotBody.PositionX, snapshotBody.PositionY);
                var state = new State
                {
                    sampleTime = float.IsNaN(snapshot.SampleTime) ? Time.fixedTime : snapshot.SampleTime,
                    position = position,
                    rotation = snapshotBody.Rotation,
                    velocity = new Vector2(snapshotBody.VelocityX, snapshotBody.VelocityY),
                    angularVelocity = snapshotBody.AngularVelocity,
                    hasMechanismTarget = snapshotBody.HasMechanismTarget,
                    mechanismTarget = snapshotBody.HasMechanismTarget
                        ? new Vector2(snapshotBody.MechanismTargetX, snapshotBody.MechanismTargetY)
                        : Vector2.zero,
                    gravityScale = snapshotBody.GravityScale,
                    constraints = (RigidbodyConstraints2D)snapshotBody.Constraints,
                    bodyType = (RigidbodyType2D)snapshotBody.BodyType,
                    simulated = snapshotBody.Simulated,
                    awake = snapshotBody.Awake,
                    safetyRailing = snapshotBody.SafetyRailing,
                    safetyRailingAttached = snapshotBody.SafetyRailingAttached,
                    vehiclePart = snapshotBody.IsVehiclePart,
                    vehiclePartHealth = snapshotBody.VehiclePartHealth,
                    vehicleHealth = snapshotBody.VehicleHealth,
                    vehicleEngineDisabled = snapshotBody.VehicleEngineDisabled,
                    vehicleJointAttached = snapshotBody.VehicleJointAttached
                };

                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotDecode, decodeStarted);
                var stateDispatchStarted = MultiplayerPerformance.StartPhase();
                try
                {
                    if (clientDestroyedBodyIds.Contains(id)) continue;
                    if (snapshotBody.IsDroppedWeapon)
                    {
                        var weaponId = snapshotBody.WeaponId;
                        var ammo = snapshotBody.Ammo;
                        if (pendingDestroyedWeaponPickups.TryGetValue(id, out var pendingUntil))
                        {
                            if (Time.unscaledTime < pendingUntil) continue;
                            pendingDestroyedWeaponPickups.Remove(id);
                        }

                        if (!bodies.bodies.TryGetValue(id, out body) || body == null)
                        {
                            body = weapons.FindExistingDroppedWeapon(id, weaponId, state.position);
                            if (body == null)
                            {
                                var objectStarted = MultiplayerPerformance.StartPhase();
                                body = weapons.CreateDroppedWeapon(id, weaponId, ammo, state.position, state.rotation);
                                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotObjects,
                                    objectStarted);
                            }
                        }
                        else
                        {
                            DroppedWeapon dropped;
                            droppedWeapons.TryGetValue(body, out dropped);
                            weapons.SynchronizeDroppedWeapon(dropped, weaponId, ammo);
                        }
                    }
                    else if (snapshotBody.IsCrate && (!bodies.bodies.TryGetValue(id, out body) || body == null))
                    {
                        var objectStarted = MultiplayerPerformance.StartPhase();
                        body = CreateRuntimeCrate(id, snapshotBody.CratePrefabId, state.position, state.rotation);
                        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotObjects,
                            objectStarted);
                    }

                    if (bodies.bodies.TryGetValue(id, out body) && body != null)
                    {
                        if (snapshotBody.Properties is { } properties) bodies.ApplyMapProperties(body, properties);
                        bodies.received[body] = state;
                    }
                }
                finally
                {
                    MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotDispatch,
                        stateDispatchStarted);
                }
            }

            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.WorldSnapshotParse, parseStarted);
        }
        catch (EndOfStreamException e)
        {
            GunsawMultiplayerPlugin.LogInfo("Dropped truncated world snapshot: " + e.Message);
        }
        catch (Exception e)
        {
            GunsawMultiplayerPlugin.LogInfo("Could not apply world snapshot: " + e.GetType().Name + ": " + e.Message);
        }
    }

    internal void QueuePush(LimbScript limb, Collision2D collision)
    {
        if (limb == null || limb.rb == null) return;
        QueueBodyPush(limb.body, collision);
    }

    internal void QueueBodyPush(BodyScript pushingBody, Collision2D collision)
    {
        if (MultiplayerSession.IsHost || pushingBody == null || !pushingBody.isPlayer || collision == null) return;
        var localPlayer = PlayerScript.player;
        if (localPlayer == null || pushingBody != localPlayer.bodyScript) return;
        var body = collision.rigidbody ?? collision.gameObject.GetComponentInParent<Rigidbody2D>();
        if (!(bodies.IsInteractivePropBody(body) || droneBodies.Contains(body) || WorldBodyReplication.IsClientAuthorityJointBody(body))) return;
        bodies.QueueContactBodyState(body, Time.unscaledTime);
        var crate = body.GetComponentInParent<CrateScript>();
        if (crate != null && body.velocity.sqrMagnitude > crate.minDamageSpeed && collision.relativeVelocity.magnitude > 6f)
            QueueDamage(crate, collision.relativeVelocity.magnitude * crate.impactDamageMult);
    }

    internal void QueueBodyState(Rigidbody2D body)
    {
        if (PlayerCarrySystem.IsLocalTarget || body == null || body.bodyType == RigidbodyType2D.Kinematic) return;
        if (bodies.localSettings.TryGetValue(body, out var settings) && settings.bodyType == RigidbodyType2D.Kinematic) return;
        var hadLocalAuthority = bodies.locallyControlledUntil.ContainsKey(body);
        bodies.locallyControlledUntil[body] = Time.unscaledTime + ClientAuthorityGrace;
        if (!hadLocalAuthority && bodies.IsInteractivePropBody(body))
            NetworkAvatarManager.UpdateRemotePlayerPropCollisions(body);
        clientFastSerializeState = ClientAuthorityGrace;
        body.simulated = true;
        body.bodyType = RigidbodyType2D.Dynamic;
        body.WakeUp();
        var id = Id(body);
        bodies.pushes[id] = WorldBodyReplication.CaptureBodyState(body);
    }

    internal void QueueDamage(CrateScript crate, float amount)
    {
        if (MultiplayerSession.IsHost || crate == null || amount <= 0f) return;
        var body = crate.GetComponent<Rigidbody2D>();
        if (body == null) return;
        var id = Id(body);
        float allowedAt;
        if (nextDamage.TryGetValue(id, out allowedAt) && Time.unscaledTime < allowedAt) return;
        nextDamage[id] = Time.unscaledTime + 0.10f;
        damage[id] = Mathf.Min(100f, amount);
        clientFastSerializeState = Mathf.Max(clientFastSerializeState, 0.01f);
    }

    internal void QueueLevitated(Rigidbody2D body)
    {
        if (MultiplayerSession.IsHost || body == null ||
            !(bodies.IsInteractivePropBody(body) || droneBodies.Contains(body) ||
              WorldBodyReplication.IsClientAuthorityJointBody(body))) return;
        QueueBodyState(body);
    }
    
    internal void QueueButtonActivation(ButtonScript button)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost || button == null) return;
        var id = ButtonId(button);
        MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.ButtonActivate, WireId(id)), 1);
    }

    internal void QueueDoorActivation(QDoorOpen opener)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost || opener == null) return;
        MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.DoorActivate, WireId(ProximityDoorId(opener))), 1);
    }

    internal void QueueZoneActivation(ActivateZoneScript zone, bool manual = false)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost || zone == null) return;
        var id = ActivationZoneId(zone);
        if (!manual) localZonePrompts.Add(id);
        MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.ZoneActivate, WireId(id), manual: manual), 1);
    }

    internal void NotifyButtonActivated(ButtonScript button)
    {
        if (!MultiplayerSession.IsConnected || !MultiplayerSession.IsHost || button == null) return;
        var id = ButtonId(button);
        uint count;
        buttonActivations.TryGetValue(id, out count);
        buttonActivations[id] = count + 1;
    }

    internal void QueueVehicleDamage(VehiclePart part, float amount, bool collision, VehicleCollisionContact? contact = null)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost || part == null || part.rb == null || amount <= 0f) return;
        MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.VehicleDamage, WireId(Id(part.rb)),
            damage: Mathf.Min(100f, amount), collision: collision, vehicleContact: contact), MultiplayerSession.HostPeerId);
    }

    private WorldInputPacket SerializePushes()
    {
        var now = Time.unscaledTime;
        foreach (var pair in bodies.locallyControlledUntil)
        {
            var body = pair.Key;
            if (body == null || pair.Value < now) continue;
            bodies.pushes[Id(body)] = WorldBodyReplication.CaptureBodyState(body);
        }

        var states = new WorldInputState[bodies.pushes.Count];
        var index = 0;
        foreach (var pair in bodies.pushes)
        {
            var state = pair.Value;
            states[index++] = new WorldInputState(WireId(pair.Key), state.position.x, state.position.y,
                state.rotation, state.velocity.x, state.velocity.y, state.angularVelocity);
        }

        bodies.pushes.Clear();
        return new WorldInputPacket(states);
    }

    private WorldDamagePacket SerializeDamage()
    {
        var entries = new WorldDamageEntry[damage.Count];
        var index = 0;
        foreach (var pair in damage)
        {
            entries[index++] = new WorldDamageEntry(WireId(pair.Key), pair.Value);
        }
        damage.Clear();
        return new WorldDamagePacket(entries);
    }

    private void ApplyPushes(ushort peerId, WorldInputPacket packet)
    {
        if (PlayerCarrySystem.IsCarriedPeer(peerId)) return;
        foreach (var state in packet.States)
        {
            var id = ResolveWireId(state.BodyId);
            var predicted = new ClientBodyState
            {
                position = new Vector2(state.PositionX, state.PositionY),
                rotation = state.Rotation,
                velocity = new Vector2(state.VelocityX, state.VelocityY),
                angularVelocity = state.AngularVelocity
            };
            Rigidbody2D body;
            
            if (!bodies.bodies.TryGetValue(id, out body) || body == null)
                continue;
            if (!body.gameObject.activeInHierarchy || LogicTickService.IsAdvancedJointBody(body)) continue;

            if (!bodies.IsInteractivePropBody(body) && !droneBodies.Contains(body) && !WorldBodyReplication.IsClientAuthorityJointBody(body))
                continue;

            if (body.bodyType == RigidbodyType2D.Kinematic || !LoadDistanceSystem.IsSimulationEnabled(body)) continue;
           
            if (bodies.propAuthorities.TryGetValue(id, out var authority) && authority.expiresAt >= Time.unscaledTime && authority.peerId != peerId && !PlayerCarrySystem.IsCarriedPeer(authority.peerId))
                continue;
            
            if ((body.position - predicted.position).sqrMagnitude > 9f)
                continue;
            
            bodies.propAuthorities[id] = new PropAuthority
            {
                peerId = peerId,
                expiresAt = Time.unscaledTime + ClientAuthorityGrace
            };
            body.simulated = true;
            body.bodyType = RigidbodyType2D.Dynamic;
            body.position = predicted.position;
            body.rotation = predicted.rotation;
            body.velocity = predicted.velocity;
            body.angularVelocity = predicted.angularVelocity;
            body.WakeUp();
        }
    }

    private void ApplyDamage(WorldDamagePacket packet)
    {
        foreach (var entry in packet.Entries)
        {
            var id = ResolveWireId(entry.TargetId);
            var amount = Mathf.Clamp(entry.Amount, 0f, 100f);
            Rigidbody2D body;
            if (!bodies.bodies.TryGetValue(id, out body) || body == null) continue;
            var crate = body.GetComponentInParent<CrateScript>();
            if (crate != null && (crate.enabled || LoadDistanceSystem.IsSimulationCulled(body) &&LoadDistanceSystem.IsSimulationEnabled(body)))
                crate.Damage(amount);
        }
    }

    private void ApplyWorldInteraction(ushort peerId, WorldInteractionPacket packet)
    {
        var type = packet.InteractionType;
        if (type == InteractionType.WorldHistoryRequest)
        {
            if (packet.TargetId != (uint)MultiplayerSession.SnapshotEpoch) return;
            nextSnapshot = 0f;
            nextFullWorldSnapshot = 0f;
            MapInfoScreens.BeginSync(peerId);
            SendFullEnvironment(peerId);
            SendLampHistory(peerId);
            StationRuntime.SendHistory(peerId);
            return;
        }

        var id = ResolveWireId(packet.TargetId);

        switch (type)
        {
            case InteractionType.StationUse:
            case InteractionType.LogicInteractionUse:
                StationRuntime.TryUse(packet.TargetId, peerId, packet.SceneEpoch);
                return;

            case InteractionType.ButtonActivate:
                enviroment.ApplyButtonActivation(id, peerId);
                return;

            case InteractionType.DoorActivate:
                enviroment.ApplyDoorActivation(id, peerId);
                return;

            case InteractionType.ZoneActivate:
                enviroment.ApplyZoneActivation(id, peerId, packet.Manual);
                return;

            case InteractionType.VehicleDamage:
                ApplyVehicleDamage(id, peerId, packet.Damage, packet.Collision, packet.VehicleContact);
                return;

            case InteractionType.DroneDamage:
                enviroment.ApplyDroneDamage(id, packet.Damage);
                return;

            case InteractionType.LampBreak:
                enviroment.ApplyClientLampBreak(id, new Vector2(packet.PositionX, packet.PositionY));
                return;

            case InteractionType.WeaponDrop:
            case InteractionType.WeaponPickup:
            case InteractionType.WeaponAmmoGet:
                ApplyWeaponInteraction(peerId, id, packet);
                return;
            case InteractionType.WeaponPickupRequest:
                weapons.HandlePickupRequest(this, peerId, id, packet);
                return;
        }
    }

    private void ApplyWeaponInteraction(ushort peerId, string id, WorldInteractionPacket packet)
    {
        var type = packet.InteractionType;
        var slot = packet.WeaponSlot;
        var remoteBody = NetworkAvatarManager.RemoteBodyForPeer(peerId);
        var requestedPosition = new Vector2(packet.PositionX, packet.PositionY);

        if (type == InteractionType.WeaponDrop)
        {
            ApplyWeaponDrop(remoteBody, slot, packet.PreviousWeaponId, packet.PreviousAmmo, requestedPosition);
            return;
        }

        if (remoteBody == null || !remoteBody.isAlive || !bodies.bodies.TryGetValue(id, out var rigidbody) || rigidbody == null)
            return;

        if (!DroppedWeaponReplication.PickupEnabled && remoteBody.isPlayer && type == InteractionType.WeaponPickup)
            return;

        var dropped = rigidbody.GetComponentInParent<DroppedWeapon>();
        if (dropped == null || (requestedPosition - (Vector2)dropped.transform.position).sqrMagnitude > 25f)
            return;

        if (type == InteractionType.WeaponPickup && (slot < 0 || slot >= remoteBody.weapons.Count || slot >= remoteBody.weaponAmmos.Count || dropped.stats == null))
            return;
        if (type == InteractionType.WeaponPickup && (dropped.stats.slot != slot ||
            !weapons.ConsumePickupReservation(peerId, remoteBody, dropped, packet))) return;
        if (type == InteractionType.WeaponAmmoGet && weapons.IsPickupReserved(dropped)) return;

        if (type == InteractionType.WeaponAmmoGet && packet.ClientOwnsWeapon && dropped.stats != null && slot >= 0 && slot < remoteBody.weapons.Count)
            remoteBody.weapons[slot] = dropped.stats;

        var wasPlayer = remoteBody.isPlayer;
        remoteBody.isPlayer = false;

        try
        {
            if (type == InteractionType.WeaponPickup)
                ApplyWeaponPickup(remoteBody, dropped, slot, packet.PreviousWeaponId, packet.PreviousAmmo);
            else if (packet.ClientOwnsWeapon)
                dropped.AmmoGet(remoteBody);
            else
                weapons.UnloadDroppedWeapon(dropped);
        }
        catch(Exception e)
        {
            GunsawMultiplayerPlugin.LogInfo("Failed to apply weapon interaction: " + e);
        }
        finally
        {
            remoteBody.isPlayer = wasPlayer;
        }
    }

    private void ApplyWeaponDrop(BodyScript remoteBody, int slot, ulong previousWeaponId, int previousAmmo, Vector2 requestedPosition)
    {
        var requestedWeapon = WeaponPresetProvider.FindWeaponPresetByNameHash(previousWeaponId);

        if (remoteBody == null ||
            !remoteBody.isAlive ||
            requestedWeapon == null ||
            slot < 0 ||
            slot >= remoteBody.weapons.Count ||
            slot >= remoteBody.weaponAmmos.Count ||
            (requestedPosition - (Vector2)remoteBody.transform.position).sqrMagnitude > 25f)
            return;

        var weapon = remoteBody.weapons[slot];
        if (weapon != null && NetworkWireId.FromString(weapon.name) != previousWeaponId)
            return;

        remoteBody.weapons[slot] = requestedWeapon;
        remoteBody.weaponAmmos[slot] = Mathf.Max(0, previousAmmo);
        remoteBody.ChangeWeapon(slot);

        if (remoteBody.weapon != null)
            remoteBody.weapon.ammo = remoteBody.weaponAmmos[slot];

        remoteBody.DropWeaponSingle();
    }

    private void ApplyWeaponPickup(BodyScript remoteBody, DroppedWeapon dropped, int slot, ulong prevWeaponId, int prevAmmo)
    {
        var pickedWeapon = dropped.stats;

        remoteBody.weapons[slot] = WeaponPresetProvider.FindWeaponPresetByNameHash(prevWeaponId);
        remoteBody.weaponAmmos[slot] = Mathf.Max(0, prevAmmo);

        weapons.ReplaceDroppedWeaponWithPrevious(dropped, remoteBody, pickedWeapon);

        remoteBody.weapons[slot] = pickedWeapon;
        remoteBody.weaponAmmos[slot] = 0;
        remoteBody.ChangeWeapon(slot);

    }

    private void ApplyRemoteWorldInteraction(WorldInteractionPacket packet)
    {
        if (packet.InteractionType == InteractionType.WeaponPickupDecision)
        {
            weapons.ReceivePickupDecision(packet);
            return;
        }
        if (packet.InteractionType is InteractionType.StationUsed or InteractionType.LogicInteractionUsed)
        {
            StationRuntime.ApplyUsed(packet);
            return;
        }
        if (packet.InteractionType != InteractionType.LampBreak) return;
        var id = ResolveWireId(packet.TargetId);
        enviroment.ApplyRemoteLampBreak(id, new Vector2(packet.PositionX, packet.PositionY));
    }

    private void SendLampHistory(ushort peerId)
    {
        enviroment.CaptureDestroyedLampIds(destroyedLamps);
        foreach (var id in destroyedLamps)
            if (lamps.TryGetValue(id, out var lamp))
                MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.LampBreak, WireId(id), positionX: lamp.Position.x, positionY: lamp.Position.y), peerId);
    }

    internal static void NotifyShotLamp(RaycastHit2D hit)
    {
        if (hit.collider != null) GunsawMultiplayerPlugin.World?.NotifyLocalLampBroken(hit.collider, hit.point);
    }
    
    internal void NotifyLocalLampBroken(Collider2D collider, Vector2 point)
    {
        if (!MultiplayerSession.IsConnected || collider == null || !lampIds.TryGetValue(collider, out var id)) return;
        destroyedLamps.Add(id);
        var packet = new WorldInteractionPacket(InteractionType.LampBreak, WireId(id), positionX: point.x, positionY: point.y);
        if (MultiplayerSession.IsHost) MultiplayerSession.Send(packet);
        else MultiplayerSession.Send(packet, 1);
    }

    private void ApplyVehicleDamage(string id, ushort peerId, float amount, bool collision, VehicleCollisionContact? contact)
    {
        Rigidbody2D body;
        var remoteBody = NetworkAvatarManager.RemoteBodyForPeer(peerId);
        if (remoteBody == null || !remoteBody.isAlive || !bodies.bodies.TryGetValue(id, out body) || body == null)
            return;
        var part = body.GetComponent<VehiclePart>();
        if (part == null || part.vehicle == null || !(amount > 0f) || float.IsInfinity(amount) ||
            (remoteBody.transform.position - part.transform.position).sqrMagnitude > 36f)
            return;
        amount = Mathf.Min(amount, 100f);
        if (collision)
        {
            if (part.isWheel || part.dmgcooldown > 0f || amount <= 6f) return;

            part.dmgcooldown = 0.3f;
            var collisionDamage = amount * part.vehicle.impactDamageMult;
            part.health -= collisionDamage;
            if (contact is { } vehicleContact)
                ApplyVehicleCollisionImpulse(part, remoteBody, vehicleContact, amount, part.health - collisionDamage <= 0f);
            part.Damage(collisionDamage);
            Sound.Play(part.vehicle.crashSound, part.transform.position, false, true, null, amount * 0.04f);
            if (amount > 28f) NetworkAvatarManager.EjectRemoteVehicleOccupants(part.vehicle);
            return;
        }
        part.Damage(amount);
    }

    private static void ApplyVehicleCollisionImpulse(VehiclePart part, BodyScript player, VehicleCollisionContact contact, float impact, bool breaksPart)
    {
        var body = part.rb;
        var chassis = part.vehicle.mainPart?.rb;
        var collider = part.GetComponent<Collider2D>();
        if (body == null || chassis == null || player.rb == null || collider == null || !collider.isActiveAndEnabled ||
            !body.simulated || body.bodyType != RigidbodyType2D.Dynamic || WorldBodyReplication.IsDetachedVehiclePart(body) ||
            !NetworkAvatarUtilities.IsFinite(contact.PointX) || !NetworkAvatarUtilities.IsFinite(contact.PointY) ||
            !NetworkAvatarUtilities.IsFinite(contact.ImpulseX) || !NetworkAvatarUtilities.IsFinite(contact.ImpulseY)) return;

        var rotation = Quaternion.Euler(0f, 0f, body.rotation);
        var point = body.position + (Vector2)(rotation * new Vector2(contact.PointX, contact.PointY));
        var contactTolerance = 2f * Physics2D.defaultContactOffset;
        if (!((collider.ClosestPoint(point) - point).sqrMagnitude <= contactTolerance * contactTolerance)) return;

        var target = breaksPart ? chassis : body;
        if (!target.simulated || target.bodyType != RigidbodyType2D.Dynamic) return;

        var localImpulse = new Vector2(contact.ImpulseX, contact.ImpulseY);
        var direction = (Vector2)(rotation * localImpulse.normalized);
        var lever = point - target.worldCenterOfMass;
        var momentArm = lever.x * direction.y - lever.y * direction.x;
        var inverseContactMass = 1f / player.rb.mass + 1f / body.mass;
        if (!target.freezeRotation && target.inertia > 0f)
            inverseContactMass += momentArm * momentArm / target.inertia;

        var maxImpulse = Mathf.Min(impact, 28f) / inverseContactMass;
        target.AddForceAtPosition(rotation * Vector2.ClampMagnitude(localImpulse, maxImpulse), point, ForceMode2D.Impulse);
    }

    internal static void RegisterRuntimeWorldFire(FireScript fire)
    {
        if (fire == null || !MultiplayerSession.IsHost) return;
        var instance = Instance;
        if (instance == null || !instance.discoveredScene || instance.fireIds.ContainsKey(fire)) return;
        instance.pendingRuntimeFires[fire] = Time.frameCount;
    }

    internal void RegisterLevelLoaderWorldObjects()
    {
        if (!MultiplayerSession.IsInLobby) return;
        var scene = SceneManager.GetActiveScene();
        var isHost = MultiplayerSession.IsHost;
        if (activeSceneHandle != scene.handle)
        {
            if (wasConnected || wasHost) RestoreClientWorld();
            activeSceneHandle = scene.handle;
        }
        if (isHost) bodies.RefreshWorldBodies();
        enviroment.RefreshLamps();
        discoveredScene = false;
        worldHistoryRequestedEpoch = null;
        wasConnected = MultiplayerSession.IsConnected;
        wasHost = isHost;
        nextSnapshot = 0f;
        nextFullWorldSnapshot = 0f;
    }

    internal void QueueDroneDamage(DroneScript drone, float amount)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost || drone == null || amount <= 0f) return;
        var body = drone.GetComponent<Rigidbody2D>();
        if (body == null) return;
        MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.DroneDamage, WireId(Id(body)), damage: Mathf.Min(100f, amount)), 1);
    }

    internal string ButtonId(ButtonScript button)
    {
        string id;
        if (buttonIds.TryGetValue(button, out id)) return id;
        id = ComponentId(button);
        buttonIds[button] = id;
        buttons[id] = button;
        return id;
    }

    internal string ProximityDoorId(QDoorOpen opener)
    {
        string id;
        if (proximityDoorIds.TryGetValue(opener, out id)) return id;
        id = ComponentId(opener);
        proximityDoorIds[opener] = id;
        proximityDoors[id] = opener;
        return id;
    }

    internal string ActivationZoneId(ActivateZoneScript zone)
    {
        string id;
        if (activationZoneIds.TryGetValue(zone, out id)) return id;
        id = ComponentId(zone);
        activationZoneIds[zone] = id;
        activationZones[id] = zone;
        return id;
    }

    internal void ActivateLocalZone(ActivateZoneScript zone, bool manual)
    {
        if (zone == null || !MultiplayerSession.IsHost) return;
        var id = ActivationZoneId(zone);
        if (!manual && activatedZoneIds.Contains(id)) localZonePrompts.Add(id);
        enviroment.ApplyZoneActivation(id, MultiplayerSession.LocalPeerId, manual);
    }

    internal static string CleanCloneName(string name)
    {
        return string.IsNullOrEmpty(name) ? "" : name.Replace("(Clone)", "").Trim();
    }

    internal string ComponentId(Component component)
    {
        var path = new StringBuilder(component.gameObject.scene.name);
        var hierarchy = new List<Transform>();
        for (var current = component.transform; current != null; current = current.parent)
            hierarchy.Add(current);
        for (var index = hierarchy.Count - 1; index >= 0; index--)
        {
            var current = hierarchy[index];
            path.Append('/').Append(current.name).Append('#').Append(SameNameSiblingIndex(current));
        }
        var components = component.GetComponents(component.GetType());
        for (var index = 0; index < components.Length; index++)
            if (components[index] == component) { path.Append(':').Append(component.GetType().Name).Append('#').Append(index); break; }
        return path.ToString();
    }

    private void RegisterCrateDebrisBodies(string crateId, Rigidbody2D[] debrisBodies, bool clientCreated)
    {
        if (string.IsNullOrEmpty(crateId) || debrisBodies == null) return;
        Array.Sort(debrisBodies, CompareCrateDebrisBodies);
        for (var index = 0; index < debrisBodies.Length; index++)
        {
            var body = debrisBodies[index];
            if (body == null) continue;
            var id = crateId + "/debris#" + index;
            bodies.bodies[id] = body;
            bodies.ids[body] = id;
            var wire = NetworkWireId.FromString(id);
            bodies.wireIds[id] = wire;
            bodies.idsByWire[wire] = id;
            droppedWeapons[body] = null;
            if (IsInteractivePropBodyUncached(body))
            {
                bodies.interactivePropBodies.Add(body);
                NetworkAvatarManager.UpdateRemotePlayerPropCollisions(body);
            }
            networkCrateDebrisBodies.Add(body);
            var debrisCrate = body.GetComponentInParent<CrateScript>();
            if (debrisCrate != null)
            {
                networkCrateDebrisDamageUntil[debrisCrate] = Time.unscaledTime + 0.75f;
            }
            if (!clientCreated) continue;
            clientCreatedBodies.Add(body);
            if (debrisCrate != null) debrisCrate.enabled = false;
        }
    }

    internal bool IsNetworkCrateDebris(CrateScript crate)
    {
        if (crate == null) return false;
        foreach (var body in crate.GetComponentsInChildren<Rigidbody2D>(true))
            if (body != null && networkCrateDebrisBodies.Contains(body)) return true;
        return false;
    }

    internal bool TryProtectNetworkCrateDebrisDamage(CrateScript crate, float damageAmount)
    {
        if (crate == null) return false;
        float until;
        if (!networkCrateDebrisDamageUntil.TryGetValue(crate, out until)) return false;
        var now = Time.unscaledTime;
        var protect = now < until;
        if (protect) networkCrateDebrisDamageUntil[crate] = now + 0.75f;
        return protect;
    }

    private static int CompareCrateDebrisBodies(Rigidbody2D left, Rigidbody2D right)
    {
        if (ReferenceEquals(left, right)) return 0;
        if (left == null) return -1;
        if (right == null) return 1;
        var byName = string.CompareOrdinal(left.name, right.name);
        return byName != 0 ? byName : left.transform.GetSiblingIndex().CompareTo(right.transform.GetSiblingIndex());
    }

    private void HideClientObjectHierarchy(GameObject value)
    {
        if (value == null) return;
        var transforms = value.GetComponentsInChildren<Transform>(true);
        foreach (var transform in transforms)
        {
            if (transform == null || transform.gameObject == null) continue;
            var child = transform.gameObject;
            if (!clientHiddenObjects.ContainsKey(child))
                clientHiddenObjects[child] = child.activeSelf;
        }
        for (var index = transforms.Length - 1; index >= 0; index--)
            if (transforms[index] != null) transforms[index].gameObject.SetActive(false);
    }

    internal string Id(Rigidbody2D body)
    {
        if (bodies.ids.TryGetValue(body, out var id)) return id;
        var dropped = body.GetComponentInParent<DroppedWeapon>();
        var crate = body.GetComponentInParent<CrateScript>();
        if ((dropped != null && weapons.IsRuntimeDroppedWeapon(dropped)) ||
            (crate != null && crate.GetComponentInParent<RuntimeSpawnedCrate>() != null))
        {
            id = "runtime/" + (++nextRuntimeId);
            bodies.ids[body] = id;
            return id;
        }
        var path = new StringBuilder(body.gameObject.scene.name);
        var hierarchy = new List<Transform>();
        for (var current = body.transform; current != null; current = current.parent)
            hierarchy.Add(current);
        for (var index = hierarchy.Count - 1; index >= 0; index--)
        {
            var current = hierarchy[index];
            path.Append('/').Append(current.name).Append('#').Append(SameNameSiblingIndex(current));
        }
        var components = body.GetComponents<Rigidbody2D>();
        for (var index = 0; index < components.Length; index++)
            if (components[index] == body) { path.Append(":rb#").Append(index); break; }
        id = path.ToString();
        bodies.ids[body] = id;
        return id;
    }

    private static int SameNameSiblingIndex(Transform transform)
    {
        var ordinal = 0;
        if (transform.parent != null)
        {
            for (var index = 0; index < transform.GetSiblingIndex(); index++)
                if (transform.parent.GetChild(index).name == transform.name) ordinal++;
            return ordinal;
        }

        foreach (var root in transform.gameObject.scene.GetRootGameObjects())
        {
            if (root.transform == transform) break;
            if (root.name == transform.name) ordinal++;
        }
        return ordinal;
    }

    private Rigidbody2D CreateRuntimeCrate(string id, byte prefabId, Vector2 position, float rotation)
    {
        if (GameManager.main == null) return null;
        var prefabName = WorldCratePrefabIds.GetName(prefabId);
        if (prefabName == null) return null;
        var prefab = FindRuntimeCratePrefab(prefabName);
        if (prefab == null) return null;
        var created = Instantiate(prefab, position, Quaternion.Euler(0f, 0f, rotation));
        var body = created.GetComponentInChildren<Rigidbody2D>();
        if (body == null)
        {
            Destroy(created);
            return null;
        }
        bodies.bodies[id] = body;
        bodies.ids[body] = id;
        clientCreatedBodies.Add(body);
        droppedWeapons[body] = null;
        bodies.interactivePropBodies.Add(body);
        bodies.MakeClientControlled(body);
        return body;
    }

    internal static GameObject? FindRuntimeCratePrefab(string prefabName)
    {
        var direct = Resources.Load<GameObject>("Building/" + prefabName);
        if (direct != null && direct.GetComponentInChildren<CrateScript>(true) != null) return direct;
        foreach (var candidate in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (candidate == null || candidate.scene.IsValid() ||
                !string.Equals(CleanCloneName(candidate.name), prefabName, StringComparison.Ordinal) ||
                candidate.GetComponentInChildren<CrateScript>(true) == null) continue;
            return candidate;
        }
        return null;
    }

    internal void RemoveAdvancedCrate(Rigidbody2D body)
    {
        if (!bodies.ids.TryGetValue(body, out var id)) return;
        var wireId = WireId(id);
        bodies.RemoveWorldBody(body);
        lastSerializedBodyStates.Remove(id);
        lastChangedBodyAt.Remove(id);
        if (advancedCrateRemovals.Add(wireId)) pendingAdvancedCrateRemovals.Add(wireId);
    }

    internal struct State
    {
        public float sampleTime;
        public Vector2 position;
        public float rotation;
        public Vector2 velocity;
        public float angularVelocity;
        public bool hasMechanismTarget;
        public Vector2 mechanismTarget;
        public float gravityScale;
        public RigidbodyConstraints2D constraints;
        public RigidbodyType2D bodyType;
        public bool simulated;
        public bool awake;
        public bool safetyRailing;
        public bool safetyRailingAttached;
        public bool vehiclePart;
        public float vehiclePartHealth;
        public float vehicleHealth;
        public bool vehicleEngineDisabled;
        public bool vehicleJointAttached;
    }

    internal sealed class BodyLayout
    {
        public DoorScript Door;
        public RbMoveToObj Mover;
        public CrateScript Crate;
        public string CratePrefabName = "";
        public bool SafetyRailing;
        public Joint2D[] Joints = [];
        public VehiclePart VehiclePart;
        public VehicleBase Vehicle;
        public Joint2D VehicleJoint;
    }
    
    internal sealed class LampState
    {
        internal GameObject Object;
        internal Behaviour Light;
        internal Collider2D Collider;
        internal Vector2 Position;
        internal ToggleableLampRuntime Runtime;
        internal int RuntimeLookupEpoch = -1;
    }

    internal struct ClientBodyState
    {
        public Vector2 position;
        public float rotation;
        public Vector2 velocity;
        public float angularVelocity;
    }

    internal struct PropAuthority
    {
        public ushort peerId;
        public float expiresAt;
    }
}

internal sealed class RuntimeSpawnedCrate : MonoBehaviour;
