using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class AdvancedLogicUnityWorld : IAdvancedLogicWorld
{
    public int RoundDuration => MapGameRules.RoundTime;
    private const int MaxEntities = 4096;
    private static long nextMap;
    private static long nextCommand;
    private const float PlayerActionTimeout = 5f;
    private readonly long map = Interlocked.Increment(ref nextMap);
    private readonly int scene = SceneManager.GetActiveScene().handle;
    private readonly Dictionary<int, long> idsByInstance = new();
    private readonly Dictionary<long, (int Instance, WeakReference<Component> Component)> bodies = new();
    private readonly List<long> expiredBodies = new();
    private readonly Dictionary<ushort, PendingAction> pendingActions = new();
    private readonly List<ushort> expiredActions = new();
    private readonly Dictionary<AdvancedLogicPlayerRef, Dictionary<AdvancedPlayerModifier, float>> remoteModifiers = new();
    private readonly Dictionary<AdvancedLogicPlayerRef, bool> playerLife = new();
    private readonly Dictionary<AdvancedLogicPlayerRef,
        (int Body, bool Alive, bool Conscious, bool InVehicle, float Health, string Species, string Team, string Weapon,
            ushort Carrier, AdvancedLogicPlayerRef? Grabber)> observedPlayers = new();
    private readonly Dictionary<AdvancedLogicPlayerRef, (int Body, string?[] Slots)> observedInventories = new();
    private readonly Dictionary<AdvancedLogicPlayerRef, uint> lastDamageSamples = new();
    private AdvancedLogicRuntime? playerEventRuntime;
    private readonly List<AdvancedLogicPlayerRef> departedPlayers = new();
    private readonly Dictionary<AdvancedLogicPlayerRef, (AdvancedLogicValue Killer, string Weapon, PlayerDeathCause Cause, float Deadline)> pendingKills = new();
    private readonly HashSet<AdvancedLogicPlayerRef> publishedKills = new();
    private long nextEntity;

    private sealed class PendingAction
    {
        internal readonly AdvancedLogicPlayerRef Player;
        internal readonly AdvancedPlayerActionPacket Packet;
        internal readonly AdvancedPlayerActionTicket Ticket = new();
        internal readonly float Deadline = Time.realtimeSinceStartup + PlayerActionTimeout;

        internal PendingAction(AdvancedLogicPlayerRef player, AdvancedPlayerActionPacket packet)
        {
            Player = player;
            Packet = packet;
        }
    }


    internal AdvancedLogicValue CapturePlayer(ushort peer, BodyScript? expected = null)
    {
        if (peer == MultiplayerSession.LocalPeerId)
            return HeadlessLobbyService.IsHeadlessMode
                ? default : new AdvancedLogicValue(new AdvancedLogicPlayerRef(map, peer, MultiplayerSession.LocalSessionSequence));
        if (MultiplayerSession.TryGetPeerSession(peer, out var connection, out var session)
            && (expected == null || RemoteBody(peer, connection) == expected))
            return new AdvancedLogicValue(new AdvancedLogicPlayerRef(map, peer, session));
        return default;
    }

    internal AdvancedLogicValue CaptureInputPlayer(ushort peer)
    {
        if (!MultiplayerSession.TryGetPeerSession(peer, out var connection, out var session)) return default;
        var body = RemoteBody(peer, connection);
        return body != null && body.isAlive && body.gameObject.scene.handle == scene
            ? new AdvancedLogicValue(new AdvancedLogicPlayerRef(map, peer, session)) : default;
    }

    internal void ObservePlayerLifecycle(AdvancedLogicRuntime runtime, ushort peer, BodyScript body, PlayerDamageSample[]? damage = null)
    {
        if (!runtime.HasPlayerEvents) return;
        if (body == null || body.gameObject.scene.handle != scene) return;
        var target = CapturePlayer(peer, body);
        if (target.Player is not AdvancedLogicPlayerRef player) return;
        if (!body.isAlive && !playerLife.ContainsKey(player)) return;
        playerEventRuntime = runtime;
        if (runtime.ObservesPlayerChanges)
        {
            if (peer == MultiplayerSession.LocalPeerId && runtime.HasPlayerEvent("DAMAGED"))
                damage = LocalPlayerReplication.Instance?.DamageSamples(body);
            ObservePlayerChanges(runtime, player, target, body, damage);
        }
        if (playerLife.TryGetValue(player, out var wasAlive))
        {
            if (wasAlive == body.isAlive) return;
            playerLife[player] = body.isAlive;
            if (!body.isAlive)
            {
                PublishLifecycle(runtime, "DIED", target, body, target, current: DeathCauseOf(body).ToString());
                if (pendingKills.TryGetValue(player, out var kill))
                {
                    pendingKills.Remove(player);
                    if (Time.realtimeSinceStartup <= kill.Deadline)
                        ConfirmPlayerKill(runtime, player, kill.Killer, target, body, kill.Weapon, kill.Cause);
                }
                return;
            }
            publishedKills.Remove(player);
            pendingKills.Remove(player);
            PublishLifecycle(runtime, "RESPAWNED", target, body);
        }
        else
        {
            if (!body.isAlive) return;
            playerLife.Add(player, true);
            PublishLifecycle(runtime, "JOINED", target, body);
        }
        PublishLifecycle(runtime, "SPAWNED", target, body);
    }

    private void ObservePlayerChanges(AdvancedLogicRuntime runtime, AdvancedLogicPlayerRef player, AdvancedLogicValue target,
        BodyScript body, PlayerDamageSample[]? damage)
    {
        var current = (Body: body.GetInstanceID(), Alive: body.isAlive, Conscious: body.IsConsc(), InVehicle: body.inVehicle,
            Health: body.health, Species: body.speciesName ?? "",
            Team: TeamSystem.Enabled ? TeamSystem.Name(player.Peer) : body.team ?? "", Weapon: WeaponOf(body),
            Carrier: PlayerCarrySystem.CarrierOf(player.Peer), Grabber: GrabberOf(body).Player);
        var known = observedPlayers.TryGetValue(player, out var previous);
        observedPlayers[player] = current;
        if (!Nullable.Equals(previous.Grabber, current.Grabber) || previous.Body != current.Body && current.Grabber.HasValue)
        {
            var entity = CaptureEntity(body);
            var position = new AdvancedLogicValue(Position(target, body));
            if (previous.Grabber is AdvancedLogicPlayerRef releasedBy && previous.Body == current.Body)
                runtime.QueuePlayerEvent("RELEASED", target, entity, position, new AdvancedLogicValue(releasedBy));
            if (current.Grabber is AdvancedLogicPlayerRef grabbedBy)
                runtime.QueuePlayerEvent("GRABBED", target, entity, position, new AdvancedLogicValue(grabbedBy));
        }
        var sameLife = known && previous.Body == current.Body && previous.Alive;
        ObserveHealth(runtime, player, target, body, previous.Health, sameLife, damage);
        if (!known) return;
        if (previous.Species != current.Species)
            PublishLifecycle(runtime, "SPECIESCHANGED", target, body, previous: previous.Species, current: current.Species);
        if (previous.Team != current.Team)
            PublishLifecycle(runtime, "TEAMCHANGED", target, body, previous: previous.Team, current: current.Team);
        if (!sameLife) return;
        if (!current.Alive) return;
        if (previous.Conscious != current.Conscious)
            PublishLifecycle(runtime, current.Conscious ? "RECOVERED" : "UNCONSCIOUS", target, body);
        if (previous.InVehicle != current.InVehicle)
            PublishLifecycle(runtime, current.InVehicle ? "VEHICLEENTERED" : "VEHICLEEXITED", target, body);
        if (previous.Weapon != current.Weapon)
            PublishLifecycle(runtime, "WEAPONCHANGED", target, body, previous: previous.Weapon, current: current.Weapon);
        if (previous.Carrier != current.Carrier)
        {
            if (previous.Carrier != 0) PublishCarryEvent(runtime, target, body, previous.Carrier, "DROPPED");
            if (current.Carrier != 0) PublishCarryEvent(runtime, target, body, current.Carrier, "CARRIED");
        }
    }

    private void ObserveHealth(AdvancedLogicRuntime runtime, AdvancedLogicPlayerRef player, AdvancedLogicValue target,
        BodyScript body, float health, bool sameLife, PlayerDamageSample[]? damage)
    {
        if (damage != null && runtime.HasPlayerEvent("DAMAGED"))
        {
            foreach (var sample in damage)
            {
                if (lastDamageSamples.TryGetValue(player, out var seen) && unchecked((int)(sample.Sequence - seen)) <= 0) continue;
                lastDamageSamples[player] = sample.Sequence;
                if (!sameLife) continue;
                PublishHealthChange(runtime, target, body, health, sample.Before);
                var part = sample.Limb >= 0 && body.limbs != null && sample.Limb < body.limbs.Count
                    ? body.limbs[sample.Limb]?.name ?? "" : "";
                var attacker = sample.Attacker == 0 ? default
                    : sample.Attacker == MultiplayerSession.LocalPeerId || MultiplayerSession.CanReceivePeerState(sample.Attacker, sample.AttackerSession)
                        ? CapturePlayer(sample.Attacker) : default;
                runtime.QueuePlayerEvent("DAMAGED", target, CaptureEntity(body), new AdvancedLogicValue(Position(target, body)),
                    target, (double)sample.Before - sample.After, attacker: attacker,
                    weapon: sample.Weapon, bodyPart: part, attackerName: sample.AttackerName);
                health = sample.After;
            }
        }
        if (sameLife && (body.isAlive || health >= body.health))
            PublishHealthChange(runtime, target, body, health, body.health);
    }

    private void PublishHealthChange(AdvancedLogicRuntime runtime, AdvancedLogicValue target, BodyScript body, float before, float after)
    {
        var difference = (double)after - before;
        if (difference != 0 && !double.IsNaN(difference) && !double.IsInfinity(difference))
            PublishLifecycle(runtime, difference < 0 ? "DAMAGED" : "HEALED", target, body, target, Math.Abs(difference));
    }

    private void PublishCarryEvent(AdvancedLogicRuntime runtime, AdvancedLogicValue player, BodyScript body, ushort carrier, string operation) =>
        runtime.QueuePlayerEvent(operation, player, CaptureEntity(body), new AdvancedLogicValue(Position(player, body)), CapturePlayer(carrier));

    private AdvancedLogicValue GrabberOf(BodyScript body)
    {
        var peer = body == PlayerScript.player?.bodyScript
            ? LocalPlayerReplication.Instance?.AppliedGrabber(body) ?? 0
            : NetworkAvatarManager.ReplicaForBody(body)?.Grabber ?? 0;
        return peer != 0 ? CapturePlayer(peer) : default;
    }

    internal void ObserveInventory(AdvancedLogicRuntime runtime, ushort peer, BodyScript body)
    {
        if (!runtime.ObservesInventory || body == null || body.gameObject.scene.handle != scene || body.weapons == null) return;
        var target = CapturePlayer(peer, body);
        if (target.Player is not AdvancedLogicPlayerRef player) return;
        var id = body.GetInstanceID();
        var previousKnown = observedInventories.TryGetValue(player, out var previous) && previous.Body == id;
        var slots = previousKnown ? previous.Slots : new string?[AdvancedPlayerActionPacket.MaxWeapons];
        for (var index = 0; index < slots.Length; index++)
        {
            var name = index < body.weapons.Count && body.weapons[index] != null ? body.weapons[index].name : null;
            if (previousKnown && slots[index] != name)
            {
                if (slots[index] is string removed) PublishLifecycle(runtime, "ITEMREMOVED", target, body, current: removed);
                if (name != null) PublishLifecycle(runtime, "ITEMADDED", target, body, current: name);
            }
            slots[index] = name;
        }
        if (!previousKnown) observedInventories[player] = (id, slots);
    }

    internal void PublishWeaponActivity(AdvancedLogicRuntime runtime, ushort peer, string operation, string weapon, Vector2? position)
    {
        if (!runtime.HasPlayerEvent(operation)) return;
        var target = CapturePlayer(peer);
        var body = peer == MultiplayerSession.LocalPeerId ? PlayerScript.player?.bodyScript : NetworkAvatarManager.RemoteBodyForPeer(peer);
        if (!target.Player.HasValue || body == null || body.gameObject.scene.handle != scene) return;
        if (operation == "WEAPONFIRED" && peer != MultiplayerSession.LocalPeerId && body.weapon != null
            && body.weapon.stats is WeaponPreset preset && preset.sprite != null
            && NetworkAvatarUtilities.SpriteId(preset.sprite) == weapon)
            weapon = preset.name;
        runtime.QueuePlayerEvent(operation, target, CaptureEntity(body),
            new AdvancedLogicValue(position ?? Position(target, body)), current: weapon);
    }

    private static string WeaponOf(BodyScript body) =>
        body.unarmed || body.weapon == null || body.weapon.stats == null ? "" : body.weapon.stats.name;

    internal void PublishWeaponHit(AdvancedLogicRuntime runtime, ushort attacker, BodyScript victim, string weapon)
    {
        if (!runtime.HasPlayerEvent("WEAPONHIT") || victim == null || victim.gameObject.scene.handle != scene) return;
        var player = CapturePlayer(attacker);
        if (!player.Player.HasValue) return;
        var target = victim == PlayerScript.player?.bodyScript ? CapturePlayer(MultiplayerSession.LocalPeerId, victim)
            : victim.isPlayer ? CapturePlayer(NetworkAvatarManager.PeerIdOfBody(victim), victim) : default;
        runtime.QueuePlayerEvent("WEAPONHIT", player, CaptureEntity(victim),
            new AdvancedLogicValue(Position(target, victim)), target, current: weapon);
    }

    internal void PublishNpcActivity(AdvancedLogicRuntime runtime, string operation, BodyScript body)
    {
        var destroyed = operation == "SPAWNED" && runtime.HasNpcEvent("DESTROYED");
        var observed = runtime.HasNpcEvent(operation);
        if ((!destroyed && !observed) || !NpcReplication.IsNpc(body, PlayerScript.player?.bodyScript)
            || MultiplayerSession.IsActive && !NpcReplication.IsHostNpc(body)
            || CaptureEntity(body).Entity is not AdvancedLogicEntityRef reference) return;
        var npc = AdvancedLogicValue.Npc(reference);
        if (destroyed && body.GetComponent<AdvancedLogicNpcLifetime>() == null)
            body.gameObject.AddComponent<AdvancedLogicNpcLifetime>().Bind(runtime, npc);
        if (observed) runtime.QueueNpcEvent(operation, npc, new AdvancedLogicValue((Vector2)body.transform.position));
    }

    private static PlayerDeathCause DeathCauseOf(BodyScript body) =>
        NetworkAvatarManager.ReplicaForBody(body)?.DeathCause ?? NetworkAvatarManager.DeathCauseFor(body);

    internal void PublishPlayerKill(AdvancedLogicRuntime runtime, ushort killer, ushort victim, string weapon, PlayerDeathCause cause)
    {
        if (!runtime.HasPlayerEvent("KILLED")) return;
        var player = CapturePlayer(killer);
        var target = CapturePlayer(victim);
        if (!player.Player.HasValue || target.Player is not AdvancedLogicPlayerRef victimRef || publishedKills.Contains(victimRef)) return;
        var body = victim == MultiplayerSession.LocalPeerId ? PlayerScript.player?.bodyScript
            : MultiplayerSession.TryGetPeerSession(victim, out var connection, out var session) && session == victimRef.Session
                ? RemoteBody(victim, connection) : null;
        if (body == null || body.gameObject.scene.handle != scene) return;
        if (!body.isAlive) ConfirmPlayerKill(runtime, victimRef, player, target, body, weapon, cause);
        else if (!pendingKills.ContainsKey(victimRef)) pendingKills.Add(victimRef, (player, weapon, cause, Time.realtimeSinceStartup + 2f));
    }

    private void ConfirmPlayerKill(AdvancedLogicRuntime runtime, AdvancedLogicPlayerRef victimRef, AdvancedLogicValue killer,
        AdvancedLogicValue victim, BodyScript body, string weapon, PlayerDeathCause cause)
    {
        if (cause == PlayerDeathCause.Unknown) cause = DeathCauseOf(body);
        if (IsValid(killer) && publishedKills.Add(victimRef))
            PublishLifecycle(runtime, "KILLED", killer, body, victim, previous: weapon, current: cause.ToString());
    }

    private void PublishLifecycle(AdvancedLogicRuntime runtime, string name, AdvancedLogicValue player, BodyScript body,
        AdvancedLogicValue victim = default, double amount = 0, string previous = "", string current = "")
    {
        if (!runtime.HasPlayerEvent(name)) return;
        var position = Position(victim.Player.HasValue ? victim : player, body);
        runtime.QueuePlayerEvent(name, player, CaptureEntity(body), new AdvancedLogicValue(position), victim, amount, previous, current);
    }

    internal AdvancedLogicValue CaptureEntity(Component? body)
    {
        if (body == null || body.gameObject.scene.handle != scene) return default;
        var instance = body.GetInstanceID();
        if (idsByInstance.TryGetValue(instance, out var id) && TryEntity(id, out var existing) && body == existing)
            return new AdvancedLogicValue(new AdvancedLogicEntityRef(map, id));

        if (bodies.Count >= MaxEntities) return default;
        id = ++nextEntity;
        idsByInstance[instance] = id;
        bodies.Add(id, (instance, new WeakReference<Component>(body)));
        return new AdvancedLogicValue(new AdvancedLogicEntityRef(map, id));
    }

    public bool IsValid(AdvancedLogicValue target)
    {
        if (target.Player is AdvancedLogicPlayerRef player)
            return IsValidPlayer(player);
        return target.BodyReference is AdvancedLogicEntityRef entity && entity.Map == map && TryEntity(entity.Id, out _);
    }

    internal bool IsValidPlayer(AdvancedLogicPlayerRef player) =>
        player.Map == map && (player.Peer == MultiplayerSession.LocalPeerId
            ? !HeadlessLobbyService.IsHeadlessMode && player.Session == MultiplayerSession.LocalSessionSequence
            : MultiplayerSession.CanReceivePeerState(player.Peer, player.Session));

    private static BodyScript? RemoteBody(ushort peer, PeerState connection) =>
        NetworkAvatarManager.replicas.TryGetValue(peer, out var replica) && replica != null
            && ReferenceEquals(connection, replica.remotePeer) ? replica.remoteBody : null;

    private bool TryEntity(long id, out Component? body)
    {
        body = null;
        return bodies.TryGetValue(id, out var entry) && entry.Component.TryGetTarget(out body)
            && body != null && body.gameObject.scene.handle == scene;
    }

    private Component ResolveEntity(AdvancedLogicValue target) => FindEntity(target)
        ?? throw new InvalidOperationException("The player or entity has no body in this map.");

    private Component? FindEntity(AdvancedLogicValue target)
    {
        Component? body = null;
        if (target.Player is AdvancedLogicPlayerRef player && IsValidPlayer(player))
        {
            if (player.Peer == MultiplayerSession.LocalPeerId) body = PlayerScript.player?.bodyScript;
            else if (MultiplayerSession.TryGetPeerSession(player.Peer, out var connection, out var session) && session == player.Session)
                body = RemoteBody(player.Peer, connection);
        }
        else if (target.BodyReference is AdvancedLogicEntityRef entity && entity.Map == map)
            TryEntity(entity.Id, out body);
        return body == null || body.gameObject.scene.handle != scene ? null : body;
    }

    private BodyScript ResolveBody(AdvancedLogicValue target) => ResolveEntity(target) as BodyScript
        ?? throw new InvalidOperationException("Expected a character body.");

    public IEnumerable<AdvancedLogicValue> QueryNpcs()
    {
        var local = PlayerScript.player?.bodyScript;
        foreach (var body in LogicTickService.SceneBodies)
        {
            if (!NpcReplication.IsNpc(body, local)) continue;
            if (CaptureEntity(body).Entity is AdvancedLogicEntityRef entity)
                yield return AdvancedLogicValue.Npc(entity);
        }
    }

    public AdvancedLogicValue GetProperty(string property, AdvancedLogicValue target)
    {
        if (property is "SPEEDMULTIPLIER" or "JUMPMULTIPLIER" or "GRAVITYMULTIPLIER" or "DAMAGEMULTIPLIER"
            or "DAMAGERECEIVEDMULTIPLIER" or "INPUTENABLED" or "INVULNERABLE"
            && AdvancedPlayerModifiers.TryParse(property, out var modifier))
        {
            if (target.Player is not AdvancedLogicPlayerRef owner || !IsValidPlayer(owner))
                throw new InvalidOperationException("The modifier requires a current player reference.");
            var value = owner.Peer == MultiplayerSession.LocalPeerId ? AdvancedLogicOwnerModifiers.Get(modifier)
                : remoteModifiers.TryGetValue(owner, out var modifiers) && modifiers.TryGetValue(modifier, out var stored)
                    ? stored : AdvancedPlayerModifiers.Initial(modifier);
            return AdvancedPlayerModifiers.Value(modifier, value);
        }
        if (property is "TEAM" or "NAME" && target.Player is AdvancedLogicPlayerRef player && IsValidPlayer(player))
        {
            if (property == "NAME")
            {
                var name = !MultiplayerSession.IsActive && player.Peer == MultiplayerSession.LocalPeerId ? GunsawMultiplayerPlugin.Instance?.playerName : null;
                return new AdvancedLogicValue(string.IsNullOrWhiteSpace(name) ? MultiplayerSession.PlayerName(player.Peer) ?? "" : name!.Trim());
            }
            if (TeamSystem.Enabled) return new AdvancedLogicValue(TeamSystem.Name(player.Peer));
        }
        if (property is "KILLS" or "DEATHS" or "HEADSHOTS" or "ISCARRIED" or "CARRIER"
            && target.Player is AdvancedLogicPlayerRef member && IsValidPlayer(member))
        {
            var score = ScoreboardSystem.ForPlayer(member.Peer);
            return property switch
            {
                "KILLS" => new AdvancedLogicValue(score.Kills),
                "DEATHS" => new AdvancedLogicValue(score.Deaths),
                "HEADSHOTS" => new AdvancedLogicValue(score.Heads),
                "ISCARRIED" => new AdvancedLogicValue(PlayerCarrySystem.IsCarriedPeer(member.Peer)),
                _ => (PlayerCarrySystem.CarrierOf(member.Peer) is ushort carrier && carrier != 0
                    ? CapturePlayer(carrier) : default).ConvertTo(AdvancedLogicType.PlayerRef)
            };
        }
        var entity = ResolveEntity(target);
        if (entity is BodyScript character && NetworkAvatarManager.ReplicaForBody(character)?.LogicMotion is PlayerMotionSample motion)
        {
            switch (property)
            {
                case "POSITION": return new AdvancedLogicValue(motion.Position);
                case "VELOCITY": return new AdvancedLogicValue(motion.Velocity);
                case "ROTATION": return new AdvancedLogicValue((double)motion.Rotation);
                case "ANGULARVELOCITY": return new AdvancedLogicValue((double)motion.AngularVelocity);
            }
        }
        if (property is "OBJECTTYPE" or "ENABLED" or "SCALE" or "UID" or "MESSAGETEXT" or "INFOSCREENTEXT" or "VISIBLE" or "COLLISIONENABLED" or "COLOR" or "OPACITY")
            return GetEntityPresentationProperty(property, entity);
        if (property is "MASS" or "GRAVITYSCALE" or "ANGULARVELOCITY" or "PHYSICSENABLED" or "FRICTION" or "BOUNCINESS"
            || entity is not BodyScript)
            return GetPhysicsProperty(property, entity);
        var body = (BodyScript)entity;
        if (property is "ISGRABBED" or "GRABBEDBY")
        {
            var grabber = GrabberOf(body);
            return property == "ISGRABBED" ? new AdvancedLogicValue(grabber.Player.HasValue)
                : CaptureEntity(FindEntity(grabber)).ConvertTo(AdvancedLogicType.EntityRef);
        }
        if (property == "ISOBSERVER")
            return new AdvancedLogicValue(body == PlayerScript.player?.bodyScript ? PlayerScript.player?.observed == true
                : NetworkAvatarManager.ReplicaForBody(body)?.IsObserver == true);
        if (property == "LIVESREMAINING")
            return new AdvancedLogicValue(body == PlayerScript.player?.bodyScript ? LocalPlayerReplication.MapReadableLives
                : NetworkAvatarManager.ReplicaForBody(body)?.LivesRemaining ?? -1);
        if (property is "AIMPOSITION" or "AIMDIRECTION")
        {
            var replica = NetworkAvatarManager.ReplicaForBody(body);
            var aim = replica == null ? body.targetLookPos : replica.AimPosition
                ?? throw new InvalidOperationException("The player's owner has not sent an aim sample.");
            return new AdvancedLogicValue(property == "AIMPOSITION" ? aim : (aim - Position(target, body)).normalized);
        }
        return property switch
        {
            "HEALTH" => new AdvancedLogicValue((double)body.health),
            "MAXHEALTH" => new AdvancedLogicValue((double)body.maxHealth),
            "ISALIVE" => new AdvancedLogicValue(body.isAlive),
            "ISCONSCIOUS" => new AdvancedLogicValue(body.IsConsc()),
            "POSITION" => new AdvancedLogicValue(Position(target, body)),
            "VELOCITY" => new AdvancedLogicValue(body.rb == null ? Vector2.zero : body.rb.velocity),
            "ROTATION" => new AdvancedLogicValue((double)body.transform.eulerAngles.z),
            "ISGROUNDED" => new AdvancedLogicValue(body.grounded),
            "ISINVEHICLE" => new AdvancedLogicValue(body.inVehicle),
            "CURRENTWEAPON" => new AdvancedLogicValue(WeaponOf(body)),
            "SPECIES" => new AdvancedLogicValue(body.speciesName ?? ""),
            "FACINGDIRECTION" => new AdvancedLogicValue(body.isRight ? 1d : -1d),
            "CURRENTVEHICLE" => CaptureEntity(body.inVehicle && body.curVehicle != null ? body.curVehicle : null!).ConvertTo(AdvancedLogicType.EntityRef),
            "MAGAZINEAMMO" => new AdvancedLogicValue(body.unarmed || body.weapon == null ? 0 : body.weapon.ammo),
            "TEAM" => new AdvancedLogicValue(body.team ?? ""),
            "NAME" => new AdvancedLogicValue(body.name),
            _ => throw new InvalidOperationException("Unsupported game property.")
        };
    }

    public IEnumerable<AdvancedLogicValue> QueryInventory(AdvancedLogicValue target)
    {
        var body = ResolveBody(target);
        if (body.weapons == null) yield break;
        foreach (var weapon in body.weapons)
            yield return weapon == null ? default : new AdvancedLogicValue(weapon.name);
    }

    public AdvancedPlayerActionTicket StartPlayerAction(AdvancedPlayerOperation operation, AdvancedLogicValue target,
        AdvancedLogicValue argument, AdvancedLogicValue amount)
    {
        if (target.Player is not AdvancedLogicPlayerRef player || !IsValidPlayer(player))
            throw new InvalidOperationException("The action requires a current player reference.");
        var body = ResolveBody(target);
        if (!body.isAlive && AdvancedLogicPlayerOperations.RequiresLivingBody(operation, argument.Type == AdvancedLogicType.String ? argument.String : null))
            throw new InvalidOperationException("The action requires a living player.");

        var number = 0f;
        var text = "";
        var source = default(AdvancedLogicPlayerRef);
        var attribution = operation == AdvancedPlayerOperation.Kill ? argument : amount;
        if (operation is AdvancedPlayerOperation.Kill or AdvancedPlayerOperation.Damage)
        {
            var detail = attribution.Type == AdvancedLogicType.Dictionary
                ? attribution.Collection.Evaluate("GETORDEFAULT",
                    new AdvancedLogicValue(operation == AdvancedPlayerOperation.Kill ? "killer" : "attacker"), default)
                : attribution.Type == AdvancedLogicType.PlayerRef ? attribution : default;
            if (detail.Player is AdvancedLogicPlayerRef actor)
            {
                if (!IsValidPlayer(actor) || actor.Equals(player))
                    throw new InvalidOperationException("The attacker must be a different current player.");
                source = actor;
            }
            else if (detail.Type is not (AdvancedLogicType.Null or AdvancedLogicType.PlayerRef))
                throw new InvalidOperationException("The attacker must be a player reference.");
            if (attribution.Type == AdvancedLogicType.Dictionary)
                attribution = attribution.Collection.Evaluate("GETORDEFAULT",
                    new AdvancedLogicValue(operation == AdvancedPlayerOperation.Kill ? "cause" : "part"), default);
        }
        switch (operation)
        {
            case AdvancedPlayerOperation.Teleport:
                RequireVector(argument.Vector, 100000);
                text = argument.ToString();
                number = amount.Boolean ? 1 : 0;
                break;
            case AdvancedPlayerOperation.Kill:
                if (attribution.Type == AdvancedLogicType.String)
                {
                    if (!Enum.TryParse<PlayerDeathCause>(attribution.String, true, out var cause)
                        || !string.Equals(cause.ToString(), attribution.String, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Specify a supported death cause.");
                    text = cause.ToString();
                }
                else if (attribution.Type is not (AdvancedLogicType.Null or AdvancedLogicType.PlayerRef))
                    throw new InvalidOperationException("Expected a killer, death cause or null.");
                break;
            case AdvancedPlayerOperation.Damage:
                if (attribution.Type is AdvancedLogicType.Integer or AdvancedLogicType.String)
                {
                    text = attribution.ToString();
                    if (!AdvancedPlayerActionPacket.IsShortName(text))
                        throw new InvalidOperationException("Specify a valid body part.");
                }
                else if (attribution.Type is not (AdvancedLogicType.Null or AdvancedLogicType.PlayerRef))
                    throw new InvalidOperationException("Expected an attacker, body part or null.");
                goto case AdvancedPlayerOperation.Heal;
            case AdvancedPlayerOperation.Heal:
            case AdvancedPlayerOperation.SetHealth:
                number = (float)argument.Number;
                if (!AdvancedLogicPlayerActions.IsHealthAmount(number))
                    throw new InvalidOperationException($"Health amount must be positive and at most {AdvancedPlayerActionPacket.MaxHealthAmount}.");
                break;
            case AdvancedPlayerOperation.ApplyImpulse:
            case AdvancedPlayerOperation.SetVelocity:
                RequireVector(argument.Vector, 10000);
                text = argument.ToString();
                break;
            case AdvancedPlayerOperation.SetRotation:
                number = PropertyNumber(argument, -36000, 36000);
                break;
            case AdvancedPlayerOperation.SetAngularVelocity:
                number = PropertyNumber(argument, -10000, 10000);
                break;
            case AdvancedPlayerOperation.SetConsciousness:
            case AdvancedPlayerOperation.SetObserver:
                number = argument.Boolean ? 1 : 0;
                break;
            case AdvancedPlayerOperation.SetLives:
                number = argument.Integer;
                if (number < 0 || number > ushort.MaxValue) throw new InvalidOperationException("Invalid number of lives.");
                break;
            case AdvancedPlayerOperation.SetModifier:
                if (!AdvancedPlayerModifiers.TryParse(argument.String.Trim(), out var modifier))
                    throw new InvalidOperationException("Unknown player modifier.");
                number = AdvancedPlayerModifiers.IsBoolean(modifier) ? (amount.Boolean ? 1f : 0f) : (float)amount.Number;
                if (!AdvancedPlayerModifiers.Valid(modifier, number))
                    throw new InvalidOperationException("The modifier must be a Boolean or a multiplier from 0 to 10.");
                text = modifier.ToString();
                break;
            case AdvancedPlayerOperation.DamageBodyPart:
                number = (float)amount.Number;
                text = argument.Type == AdvancedLogicType.Integer ? argument.ToString() : argument.String.Trim();
                if (!AdvancedLogicPlayerActions.IsHealthAmount(number) || !AdvancedPlayerActionPacket.IsShortName(text))
                    throw new InvalidOperationException("Specify a valid body part and positive damage amount.");
                break;
            case AdvancedPlayerOperation.GiveItem:
            case AdvancedPlayerOperation.RemoveItem:
                number = amount.Integer;
                if (number <= 0 || number > AdvancedPlayerActionPacket.MaxAmmoAmount)
                    throw new InvalidOperationException($"Item amount must be from 1 to {AdvancedPlayerActionPacket.MaxAmmoAmount}.");
                text = WeaponArgument(argument);
                break;
            case AdvancedPlayerOperation.Respawn:
                if (argument.Type == AdvancedLogicType.Null) break;
                RequireVector(argument.Vector, 100000);
                text = argument.ToString();
                break;
            case AdvancedPlayerOperation.ChangeSpecies:
                text = argument.String.Trim();
                if (text.Length is 0 or > 96 || text.Any(char.IsControl))
                    throw new InvalidOperationException("Specify a valid character name.");
                break;
            case AdvancedPlayerOperation.ChangeTeam:
                text = argument.String.Trim();
                if (text.Length is 0 or > 64 || text.Any(char.IsControl))
                    throw new InvalidOperationException("Specify a valid team name.");
                break;
            case AdvancedPlayerOperation.SetAmmo:
                number = amount.Integer;
                if (number < 0 || number > AdvancedPlayerActionPacket.MaxAmmoAmount)
                    throw new InvalidOperationException($"Ammo amount must be between 0 and {AdvancedPlayerActionPacket.MaxAmmoAmount}.");
                goto case AdvancedPlayerOperation.EquipWeapon;
            case AdvancedPlayerOperation.GiveWeapon:
            case AdvancedPlayerOperation.RemoveWeapon:
            case AdvancedPlayerOperation.EquipWeapon:
                text = WeaponArgument(argument);
                break;
            case AdvancedPlayerOperation.SetLoadout:
                var collection = argument.Collection;
                if (argument.Type != AdvancedLogicType.Array || collection.Count > AdvancedPlayerActionPacket.MaxWeapons)
                    throw new InvalidOperationException($"Loadout must be an array of up to {AdvancedPlayerActionPacket.MaxWeapons} slots.");
                var slots = new string[collection.Count];
                for (var index = 0; index < slots.Length; index++)
                {
                    var slot = collection.GetArrayItem(index);
                    slots[index] = slot.Type == AdvancedLogicType.Null ? "" : WeaponArgument(slot);
                }
                text = string.Join("\n", slots);
                break;
        }
        var epoch = MultiplayerSession.CurrentSceneEpoch;
        if (!LogicTickService.IsLoadedMapEpoch(epoch, scene))
            throw new InvalidOperationException("The player's map is changing.");
        if (operation == AdvancedPlayerOperation.ChangeTeam)
        {
            if (MultiplayerSession.IsActive && !TeamSystem.SetFromMap(player.Peer, text))
                throw new InvalidOperationException("The team is not configured in the host lobby.");
            if (!MultiplayerSession.IsActive) body.team = text;
            return new AdvancedPlayerActionTicket(AdvancedPlayerActionStatus.Applied);
        }
        if (operation == AdvancedPlayerOperation.ForceRelease)
            PlayerCarrySystem.ReleaseFromMap(player.Peer);
        var packet = new AdvancedPlayerActionPacket(epoch, player.Session,
            Interlocked.Increment(ref nextCommand), operation, number, text, sourcePeer: source.Peer,
            sourceSession: source.Peer == MultiplayerSession.LocalPeerId ? 0 : source.Session);
        if (player.Peer == MultiplayerSession.LocalPeerId)
            return new AdvancedPlayerActionTicket(AdvancedLogicPlayerActions.Apply(body, packet));

        if (!MultiplayerSession.IsHost)
            throw new InvalidOperationException("Player actions require the host.");
        if (pendingActions.TryGetValue(player.Peer, out var previous))
        {
            if (previous.Player.Equals(player) && Time.realtimeSinceStartup < previous.Deadline)
                throw new InvalidOperationException("The player already has a pending action.");
            previous.Ticket.Status = previous.Player.Equals(player) ? AdvancedPlayerActionStatus.TimedOut : AdvancedPlayerActionStatus.Stale;
            pendingActions.Remove(player.Peer);
        }
        var pending = new PendingAction(player, packet);
        try
        {
            if (!MultiplayerSession.Send(packet, player.Peer, targetSession: player.Session))
                throw new InvalidOperationException("The player action could not be sent.");
        }
        catch (IOException failure)
        {
            throw new InvalidOperationException("The player action connection closed.", failure);
        }
        pendingActions.Add(player.Peer, pending);
        return pending.Ticket;
    }

    private static string WeaponArgument(AdvancedLogicValue argument)
    {
        var name = argument.String.Trim();
        if (!AdvancedPlayerActionPacket.IsShortName(name))
            throw new InvalidOperationException("Expected a weapon preset name.");
        return name;
    }

    internal void ReceivePlayerActionResult(ushort peer, AdvancedPlayerActionPacket packet)
    {
        if (!pendingActions.TryGetValue(peer, out var pending) || pending.Packet.Id != packet.Id
            || pending.Packet.Epoch != packet.Epoch || pending.Player.Session != packet.TargetSession || !IsValidPlayer(pending.Player)
            || !LogicTickService.IsLoadedMapEpoch(packet.Epoch, scene)) return;
        pendingActions.Remove(peer);
        if (packet.Status == AdvancedPlayerActionStatus.Applied && pending.Packet.Operation == AdvancedPlayerOperation.SetModifier
            && AdvancedPlayerModifiers.TryParse(pending.Packet.Text, out var modifier))
        {
            if (!remoteModifiers.TryGetValue(pending.Player, out var modifiers))
                remoteModifiers.Add(pending.Player, modifiers = new Dictionary<AdvancedPlayerModifier, float>());
            modifiers[modifier] = pending.Packet.Number;
        }
        if (packet.Status == AdvancedPlayerActionStatus.Applied
            && NetworkAvatarManager.replicas.TryGetValue(peer, out var replica) && replica != null)
        {
            if (pending.Packet.Operation == AdvancedPlayerOperation.SetObserver) replica.SetObserverState(pending.Packet.Number == 1);
            if (pending.Packet.Operation == AdvancedPlayerOperation.SetLives) replica.SetLivesState((int)pending.Packet.Number);
            if (pending.Packet.Operation >= AdvancedPlayerOperation.Teleport && replica.remoteBody != null)
                ConfirmMotion(replica, pending.Packet);
        }
        pending.Ticket.Status = packet.Status;
    }

    private static void ConfirmMotion(NetworkAvatarReplication replica, AdvancedPlayerActionPacket packet)
    {
        var body = replica.remoteBody;
        var motion = replica.LogicMotion ?? new PlayerMotionSample(
            replica.hasAuthoritativePosition ? replica.lastAuthoritativePosition : (Vector2)body.transform.position,
            body.rb == null ? Vector2.zero : body.rb.velocity, body.transform.eulerAngles.z, body.rb == null ? 0f : body.rb.angularVelocity);
        var position = motion.Position;
        var velocity = motion.Velocity;
        var rotation = motion.Rotation;
        var angularVelocity = motion.AngularVelocity;
        switch (packet.Operation)
        {
            case AdvancedPlayerOperation.Teleport:
                position = AdvancedLogicPlayerActions.ParseVector(packet.Text, 100000);
                if (packet.Number == 1)
                {
                    velocity = Vector2.zero;
                    angularVelocity = 0f;
                }
                break;
            case AdvancedPlayerOperation.SetVelocity:
                velocity = AdvancedLogicPlayerActions.ParseVector(packet.Text, 10000);
                break;
            case AdvancedPlayerOperation.SetRotation:
                rotation = Mathf.Repeat(packet.Number, 360f);
                break;
            case AdvancedPlayerOperation.SetAngularVelocity:
                angularVelocity = packet.Number;
                break;
        }
        replica.LogicMotion = new PlayerMotionSample(position, velocity, rotation, angularVelocity);
    }

    internal static Vector2 Position(AdvancedLogicValue target, BodyScript body) =>
        target.Player is AdvancedLogicPlayerRef player && player.Peer != MultiplayerSession.LocalPeerId
            && NetworkAvatarManager.replicas.TryGetValue(player.Peer, out var replica) && replica != null
            && replica.remoteBody == body && replica.hasAuthoritativePosition
            ? replica.lastAuthoritativePosition : (Vector2)body.transform.position;

    public IEnumerable<AdvancedLogicValue> QueryPlayers(string query, string? team)
    {
        if (!HeadlessLobbyService.IsHeadlessMode && PlayerScript.player != null)
        {
            var local = MultiplayerSession.LocalPeerId;
            if (MatchesPlayer(local, PlayerScript.player.bodyScript, query, team))
                yield return CapturePlayer(local);
        }
        if (!MultiplayerSession.IsActive) yield break;
        var peers = MultiplayerSession.PeerIds();
        Array.Sort(peers);
        foreach (var peer in peers)
        {
            if (peer == MultiplayerSession.LocalPeerId) continue;
            if (MultiplayerSession.TryGetPeerSession(peer, out var connection, out var session)
                && MatchesPlayer(peer, RemoteBody(peer, connection), query, team))
                yield return new AdvancedLogicValue(new AdvancedLogicPlayerRef(map, peer, session));
        }
    }

    private bool MatchesPlayer(ushort peer, BodyScript? body, string query, string? team) => query switch
    {
        "ALIVEPLAYERS" => body != null && body.gameObject.scene.handle == scene && body.isAlive,
        "PLAYERSINTEAM" => TeamSystem.Enabled ? TeamSystem.MatchesSpawnTeam(peer, team ?? "")
            : body != null && string.Equals(body.team?.Trim(), team, StringComparison.Ordinal),
        _ => true
    };

    internal bool IsHudTeam(AdvancedLogicPlayerRef player, string team)
    {
        if (!IsValidPlayer(player)) return false;
        var body = player.Peer == MultiplayerSession.LocalPeerId ? PlayerScript.player?.bodyScript
            : MultiplayerSession.TryGetPeerSession(player.Peer, out var connection, out _) ? RemoteBody(player.Peer, connection) : null;
        return MatchesPlayer(player.Peer, body, "PLAYERSINTEAM", team);
    }

    public void ApplyHud(AdvancedLogicNode node, AdvancedLogicValue recipient, AdvancedLogicValue value) =>
        LogicTickService.RegisterHud().Apply(this, node, recipient, value);

    public void ApplyPresentation(AdvancedLogicNode node, AdvancedLogicValue first, AdvancedLogicValue second, AdvancedLogicValue third) =>
        LogicTickService.RegisterPresentation().Apply(this, node, first, second, third);

    public void ResetPresentationCamera() => LogicTickService.Presentation?.ResetCamera();

    public void ApplyGameAction(string operation, AdvancedLogicValue target, AdvancedLogicValue score)
    {
        switch (operation)
        {
            case "RESTARTLEVEL":
                RestartLevelRuntime.Restart(false);
                break;
            case "CHANGEMAP":
                var plugin = GunsawMultiplayerPlugin.Instance ?? throw new InvalidOperationException("The host is unavailable.");
                plugin.ChangeMapFromLogic(target.String);
                break;
            case "RESETSCORES":
                ScoreboardSystem.ResetMapScores();
                break;
            case "SETSCORE":
            case "ADDSCORE":
                ScoreboardSystem.ChangeMapScore(GameActionPlayer(target).Peer, score.Integer, operation == "ADDSCORE");
                break;
            case "SETWINNER":
                MultiplayerSession.BroadcastSystemChat(WinnerMessage(target));
                break;
        }
    }

    private AdvancedLogicPlayerRef GameActionPlayer(AdvancedLogicValue value) =>
        value.Player is AdvancedLogicPlayerRef player && IsValidPlayer(player)
            ? player : throw new InvalidOperationException("Game Action requires a current player reference.");

    private string WinnerMessage(AdvancedLogicValue winner)
    {
        if (winner.Type == AdvancedLogicType.Null) return "Round result: draw";
        if (winner.Player.HasValue) return "Winner: " + MultiplayerSession.PlayerName(GameActionPlayer(winner).Peer);
        if (winner.Type == AdvancedLogicType.String)
        {
            var team = winner.String.Trim();
            if (string.IsNullOrEmpty(team) || !QueryPlayers("PLAYERSINTEAM", team).Any())
                throw new InvalidOperationException("The winning team has no current players.");
            return "Winning team: " + team;
        }
        if (winner.Type != AdvancedLogicType.Array || winner.Collection.Count is 0 or > 64)
            throw new InvalidOperationException("Set Winner accepts a player, team, array of up to 64 players or null for a draw.");
        var players = winner.Collection.Snapshot().Select(entry => GameActionPlayer(entry.Value).Peer).Distinct();
        return "Winners: " + string.Join(", ", players.Select(MultiplayerSession.PlayerName));
    }

    internal bool TryPresentationPosition(AdvancedLogicValue target, out Vector2 position)
    {
        Component? body;
        if (target.Player is AdvancedLogicPlayerRef player && IsValidPlayer(player))
            body = player.Peer == MultiplayerSession.LocalPeerId ? PlayerScript.player?.bodyScript
                : MultiplayerSession.TryGetPeerSession(player.Peer, out var connection, out _) ? RemoteBody(player.Peer, connection) : null;
        else if (target.BodyReference is AdvancedLogicEntityRef entity && entity.Map == map)
            TryEntity(entity.Id, out body);
        else body = null;
        position = default;
        if (body == null || body.gameObject.scene.handle != scene) return false;
        var current = body is BodyScript character ? Position(target, character) : (Vector2)body.transform.position;
        if (!AdvancedPresentationPacket.ValidPosition(current)) return false;
        position = current;
        return true;
    }

    public AdvancedPlayerActionTicket Teleport(AdvancedLogicValue target, Vector2 position, bool resetVelocity) =>
        StartPlayerAction(AdvancedPlayerOperation.Teleport, target, new AdvancedLogicValue(position), new AdvancedLogicValue(resetVelocity));

    public void Prune()
    {
        PruneJoints();
        PruneMaterials();
        departedPlayers.Clear();
        foreach (var player in playerLife.Keys)
            if (!IsValidPlayer(player)) departedPlayers.Add(player);
        foreach (var player in departedPlayers)
        {
            playerLife.Remove(player);
            observedPlayers.Remove(player);
            observedInventories.Remove(player);
            lastDamageSamples.Remove(player);
            playerEventRuntime?.QueuePlayerEvent("LEFT", new AdvancedLogicValue(player), default,
                new AdvancedLogicValue(Vector2.zero));
        }
        publishedKills.RemoveWhere(player => !IsValidPlayer(player));
        departedPlayers.Clear();
        foreach (var kill in pendingKills)
            if (Time.realtimeSinceStartup > kill.Value.Deadline || !IsValidPlayer(kill.Key)) departedPlayers.Add(kill.Key);
        foreach (var player in departedPlayers) pendingKills.Remove(player);
        departedPlayers.Clear();
        foreach (var player in remoteModifiers.Keys)
            if (!IsValidPlayer(player)) departedPlayers.Add(player);
        foreach (var player in departedPlayers) remoteModifiers.Remove(player);
        expiredActions.Clear();
        foreach (var entry in pendingActions)
        {
            var pending = entry.Value;
            var current = IsValidPlayer(pending.Player) && LogicTickService.IsLoadedMapEpoch(pending.Packet.Epoch, scene);
            if (current && Time.realtimeSinceStartup < pending.Deadline) continue;
            pending.Ticket.Status = current ? AdvancedPlayerActionStatus.TimedOut : AdvancedPlayerActionStatus.Stale;
            expiredActions.Add(entry.Key);
        }
        foreach (var peer in expiredActions) pendingActions.Remove(peer);
        expiredBodies.Clear();
        foreach (var entry in bodies)
            if (!TryEntity(entry.Key, out _)) expiredBodies.Add(entry.Key);
        foreach (var id in expiredBodies)
        {
            var instance = bodies[id].Instance;
            bodies.Remove(id);
            entityTags.Remove(id);
            if (idsByInstance.TryGetValue(instance, out var mapped) && mapped == id)
                idsByInstance.Remove(instance);
        }
    }
}
