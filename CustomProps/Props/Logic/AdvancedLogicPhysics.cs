using UnityEngine;

internal sealed partial class AdvancedLogicUnityWorld
{
    private readonly RaycastHit2D[] rayHits = new RaycastHit2D[1];
    private readonly Collider2D[] overlapHits = new Collider2D[129];
    private readonly HashSet<AdvancedLogicValue> overlapEntities = new();
    private readonly Dictionary<Rigidbody2D, (FixedJoint2D Joint, Rigidbody2D? Anchor)> logicJoints = new();
    private readonly HashSet<Rigidbody2D> jointBodies = new();
    private readonly List<Rigidbody2D> expiredJoints = new();
    private readonly HashSet<AdvancedLogicCollisionRelay> collisionRelays = new();
    private readonly Dictionary<Collider2D, (PhysicsMaterial2D? Original, PhysicsMaterial2D Local)> materials = new();
    private readonly List<Collider2D> expiredMaterials = new();

    internal bool IsJointBody(Rigidbody2D body) => jointBodies.Contains(body);

    public AdvancedLogicRayHit Raycast(Vector2 origin, Vector2 direction, float distance, int layers)
    {
        RequireVector(origin, 100000);
        RequireVector(direction, 100000);
        if (direction.sqrMagnitude < 0.000001f || !(distance > 0 && distance <= 10000))
            throw new InvalidOperationException("Raycast requires a nonzero direction and distance up to 10000.");
        if (Physics2D.Raycast(origin, direction.normalized, Filter(layers), rayHits, distance) == 0) return default;
        var hit = rayHits[0];
        var entity = CaptureCollider(hit.collider);
        rayHits[0] = default;
        return new AdvancedLogicRayHit(entity, hit.point, hit.normal, hit.distance);
    }

    public IEnumerable<AdvancedLogicValue> Overlap(Vector2 center, AdvancedLogicValue size, int layers)
    {
        RequireVector(center, 100000);
        var filter = Filter(layers);
        int count;
        if (size.Type == AdvancedLogicType.Vector2)
        {
            var dimensions = size.Vector;
            RequireVector(dimensions, 10000);
            if (dimensions.x <= 0 || dimensions.y <= 0) throw new InvalidOperationException("Overlap dimensions must be positive.");
            count = Physics2D.OverlapBox(center, dimensions, 0, filter, overlapHits);
        }
        else
        {
            var radius = size.Number;
            if (!(radius > 0 && radius <= 10000)) throw new InvalidOperationException("Overlap radius must be positive and at most 10000.");
            count = Physics2D.OverlapCircle(center, (float)radius, filter, overlapHits);
        }
        try
        {
            if (count == overlapHits.Length) throw new InvalidOperationException("Overlap exceeded 128 colliders.");
            overlapEntities.Clear();
            for (var index = 0; index < count; index++)
            {
                var entity = CaptureCollider(overlapHits[index]);
                if (entity.Entity.HasValue && overlapEntities.Add(entity)) yield return entity;
            }
        }
        finally { Array.Clear(overlapHits, 0, count); }
    }

    private static ContactFilter2D Filter(int layers)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(layers);
        return filter;
    }

    internal AdvancedLogicValue CaptureCollider(Collider2D collider)
    {
        if (collider == null) return default;
        Component entity = collider.GetComponentInParent<BodyScript>();
        if (entity == null) entity = collider.attachedRigidbody;
        return CaptureEntity(entity == null ? collider : entity);
    }

    private static Rigidbody2D? RigidbodyFor(Component entity) => entity switch
    {
        BodyScript body => body.rb,
        Rigidbody2D rigidbody => rigidbody,
        _ => null
    };

    private static AdvancedLogicValue GetPhysicsProperty(string property, Component entity)
    {
        var body = RigidbodyFor(entity);
        return property switch
        {
            "NAME" => new AdvancedLogicValue(entity.name),
            "POSITION" => new AdvancedLogicValue((Vector2)entity.transform.position),
            "ROTATION" => new AdvancedLogicValue((double)entity.transform.eulerAngles.z),
            "HEALTH" when entity.GetComponentInParent<CrateScript>() is CrateScript crate => new AdvancedLogicValue((double)crate.health),
            "PHYSICSENABLED" => new AdvancedLogicValue(LoadDistanceSystem.IsSimulationEnabled(body)),
            "VELOCITY" when body != null => new AdvancedLogicValue(body.velocity),
            "MASS" when body != null => new AdvancedLogicValue((double)body.mass),
            "ANGULARVELOCITY" when body != null => new AdvancedLogicValue((double)body.angularVelocity),
            "GRAVITYSCALE" when body != null => new AdvancedLogicValue((double)body.gravityScale),
            "FRICTION" => new AdvancedLogicValue((double)PhysicsMaterial(entity).friction),
            "BOUNCINESS" => new AdvancedLogicValue((double)PhysicsMaterial(entity).bounciness),
            _ => throw new InvalidOperationException("The selected entity does not expose this property.")
        };
    }

    private static PhysicsMaterial2D PhysicsMaterial(Component entity)
    {
        var collider = entity as Collider2D ?? entity.GetComponentInChildren<Collider2D>();
        if (collider != null && collider.sharedMaterial != null) return collider.sharedMaterial;
        throw new InvalidOperationException("The selected entity has no explicit physics material.");
    }

    public AdvancedPlayerActionTicket? SetProperty(string property, AdvancedLogicValue target, AdvancedLogicValue value)
    {
        var descriptor = AdvancedLogicGameProperties.Require(property, write: true);
        if (descriptor.Write == AdvancedLogicGameProperties.WriteMode.InfoScreen)
        {
            if (target.Type != AdvancedLogicType.PropRef)
                throw new InvalidOperationException("InfoScreenText requires a PropRef.");
            MapInfoScreens.SetText(ResolveEntity(target), value.String);
            return null;
        }
        if (descriptor.Write is AdvancedLogicGameProperties.WriteMode.LegacyProp or AdvancedLogicGameProperties.WriteMode.Enabled
            && target.Type == AdvancedLogicType.PropRef)
        {
            ApplyProp(property == "ENABLED" ? "SETENABLED" : "SETMESSAGE", target, value);
            return null;
        }
        var entity = ResolveEntity(target);
        if (descriptor.Write == AdvancedLogicGameProperties.WriteMode.Health && entity is BodyScript healthTarget)
        {
            if (healthTarget.isPlayer)
                return StartPlayerAction(AdvancedPlayerOperation.SetHealth, CaptureCharacterPlayer(target, healthTarget), value, default);
            var health = (float)value.Number;
            if (!AdvancedLogicPlayerActions.IsHealthAmount(health) || !healthTarget.isAlive
                || !NpcReplication.IsNpc(healthTarget, PlayerScript.player?.bodyScript) || !HasNpcAuthority(healthTarget))
                throw new InvalidOperationException("Set Health requires positive health within the supported range and a living NPC under host control.");
            healthTarget.health = Mathf.Min(healthTarget.maxHealth, health);
            return null;
        }
        if (descriptor.Write == AdvancedLogicGameProperties.WriteMode.HostPhysics)
        {
            if (entity is BodyScript character && character.isPlayer)
            {
                var operation = property switch
                {
                    "POSITION" => AdvancedPlayerOperation.Teleport,
                    "VELOCITY" => AdvancedPlayerOperation.SetVelocity,
                    "ROTATION" => AdvancedPlayerOperation.SetRotation,
                    "ANGULARVELOCITY" => AdvancedPlayerOperation.SetAngularVelocity,
                    _ => throw new InvalidOperationException("Unsupported motion property.")
                };
                return StartPlayerAction(operation, CaptureCharacterPlayer(target, character), value, new AdvancedLogicValue(false));
            }
            if (entity is BodyScript npc)
            {
                var physicalBody = npc.rb;
                if (physicalBody == null) throw new InvalidOperationException("Character has no rigidbody.");
                EnsurePhysicsAuthority(npc, physicalBody);
                LoadDistanceSystem.WakeForMapAction(physicalBody);
                switch (property)
                {
                    case "POSITION":
                        RequireVector(value.Vector, 100000);
                        SetCharacterPosition(npc, value.Vector);
                        break;
                    case "VELOCITY":
                        RequireVector(value.Vector, 10000);
                        if (!SetCharacterVelocity(npc, value.Vector))
                            throw new InvalidOperationException("The selected character is not using dynamic physics.");
                        break;
                    case "ROTATION":
                        SetCharacterRotation(npc, PropertyNumber(value, -36000, 36000));
                        break;
                    case "ANGULARVELOCITY":
                        if (!SetCharacterAngularVelocity(npc, PropertyNumber(value, -10000, 10000)))
                            throw new InvalidOperationException("The selected character is not using dynamic physics.");
                        break;
                }
                return null;
            }
            if (entity is not Rigidbody2D body)
                throw new InvalidOperationException("Motion requires a character or rigidbody.");
            EnsurePhysicsAuthority(entity, body);
            LoadDistanceSystem.WakeForMapAction(body);
            switch (property)
            {
                case "POSITION":
                    RequireVector(value.Vector, 100000);
                    body.position = value.Vector;
                    break;
                case "VELOCITY":
                    RequireVector(value.Vector, 10000);
                    body.velocity = value.Vector;
                    break;
                case "ROTATION":
                    body.rotation = PropertyNumber(value, -36000, 36000);
                    break;
                case "ANGULARVELOCITY":
                    body.angularVelocity = PropertyNumber(value, -10000, 10000);
                    break;
            }
            body.WakeUp();
            return null;
        }
        var physical = RigidbodyFor(entity);
        WorldReplication? world = null;
        if (MultiplayerSession.IsActive)
        {
            if (descriptor.Write is AdvancedLogicGameProperties.WriteMode.WorldPhysics or AdvancedLogicGameProperties.WriteMode.Enabled
                && entity is BodyScript npc
                && !npc.isPlayer && physical != null && HasNpcAuthority(npc) && WorldReplication.Instance is { } npcWorld
                && NpcReplication.Instance is { } npcReplication)
            {
                var options = npcWorld.bodies.MapPropertiesFor(physical)?.Copy() ?? new WorldBodyProperties();
                SetReplicatedBodyProperty(options, physical, property, value);
                npcWorld.bodies.ApplyMapProperties(physical, options, requireComponents: true, activationTarget: NpcReplication.NpcRoot(npc));
                npcReplication.RefreshMapProperties(npc);
                return null;
            }
            if (descriptor.Write is not (AdvancedLogicGameProperties.WriteMode.WorldPhysics or AdvancedLogicGameProperties.WriteMode.Health
                or AdvancedLogicGameProperties.WriteMode.Enabled)
                || entity is not Rigidbody2D worldBody)
                throw new InvalidOperationException("This property requires a registered world body in multiplayer.");
            EnsurePhysicsAuthority(worldBody, worldBody);
            world = WorldReplication.Instance;
            if (world == null || !world.bodies.ids.TryGetValue(worldBody, out var worldId)
                || !world.bodies.bodies.TryGetValue(worldId, out var registeredBody) || registeredBody != worldBody
                || world.bodies.IsDoorBody(worldBody))
                throw new InvalidOperationException("The selected body does not use world snapshots.");
            if (property is not ("GRAVITYSCALE" or "PHYSICSENABLED"))
            {
                var crate = world.bodies.BodyLayoutFor(worldBody).Crate;
                var properties = world.bodies.CaptureMapProperties(worldBody, crate)?.Copy() ?? new WorldBodyProperties();
                SetReplicatedBodyProperty(properties, worldBody, property, value);
                world.bodies.ApplyMapProperties(worldBody, properties, requireComponents: true);
                world.RefreshBodySnapshot(worldBody);
                return null;
            }
        }
        else if (descriptor.Write is AdvancedLogicGameProperties.WriteMode.LegacyProp
            || descriptor.Write == AdvancedLogicGameProperties.WriteMode.Enabled && entity is BodyScript { isPlayer: true })
            throw new InvalidOperationException("The selected target does not support this property write.");

        switch (property)
        {
            case "HEALTH" when entity.GetComponentInParent<CrateScript>() is CrateScript crate && crate != null && crate.health > 0:
                crate.health = PropertyNumber(value, float.Epsilon, AdvancedPlayerActionPacket.MaxHealthAmount);
                return null;
            case "ENABLED":
                (entity is BodyScript npc ? NpcReplication.NpcRoot(npc) : entity.gameObject).SetActive(value.Boolean);
                return null;
            case "SCALE":
                var scale = PropertyNumber(value, 0.1f, 10);
                entity.transform.localScale = new Vector3(scale, scale, entity.transform.localScale.z);
                return null;
            case "COLOR":
            case "OPACITY":
            case "VISIBLE":
                var sprite = entity.GetComponentInChildren<SpriteRenderer>(true);
                if (sprite == null) break;
                if (property == "COLOR") sprite.color = value.Color;
                else if (property == "VISIBLE") sprite.enabled = value.Boolean;
                else
                {
                    var color = sprite.color;
                    color.a = PropertyNumber(value, 0, 1);
                    sprite.color = color;
                }
                return null;
            case "COLLISIONENABLED":
                var collider = entity as Collider2D ?? entity.GetComponentInChildren<Collider2D>(true);
                if (collider == null) break;
                collider.enabled = value.Boolean;
                return null;
            case "PHYSICSENABLED" when physical != null:
                LoadDistanceSystem.SetMapSimulation(physical, value.Boolean);
                world?.RefreshBodySnapshot(physical);
                return null;
            case "MASS" when physical != null:
                var mass = PropertyNumber(value, 0.001f, 10000);
                physical.useAutoMass = false;
                physical.mass = mass;
                return null;
            case "GRAVITYSCALE" when physical != null:
                physical.gravityScale = PropertyNumber(value, -100, 100);
                world?.RefreshBodySnapshot(physical);
                return null;
            case "FRICTION":
            case "BOUNCINESS":
                var surface = entity as Collider2D ?? entity.GetComponentInChildren<Collider2D>(true);
                if (surface == null) break;
                var coefficient = PropertyNumber(value, 0, 1);
                if (!materials.TryGetValue(surface, out var material))
                {
                    if (materials.Count >= 256) throw new InvalidOperationException("Physics material limit reached.");
                    var original = surface.sharedMaterial;
                    var local = new PhysicsMaterial2D
                    {
                        friction = original == null ? 0.4f : original.friction,
                        bounciness = original == null ? 0f : original.bounciness
                    };
                    materials.Add(surface, material = (original, local));
                    surface.sharedMaterial = local;
                }
                if (property == "FRICTION") material.Local.friction = coefficient;
                else material.Local.bounciness = coefficient;
                return null;
        }
        throw new InvalidOperationException("The selected target does not support this property write.");
    }

    internal static void SetCharacterPosition(BodyScript body, Vector2 position)
    {
        var transform = body.transform;
        SetCharacterPose(body, new Vector3(position.x, position.y, transform.position.z), transform.rotation);
    }

    internal static void SetCharacterRotation(BodyScript body, float rotation) =>
        SetCharacterPose(body, body.transform.position, Quaternion.Euler(0, 0, rotation));

    private static void SetCharacterPose(BodyScript body, Vector3 position, Quaternion rotation)
    {
        var transform = body.transform;
        var origin = transform.position;
        var delta = rotation * Quaternion.Inverse(transform.rotation);
        transform.SetPositionAndRotation(position, rotation);
        var movedTail = false;
        foreach (var tail in body.tails ?? [])
        {
            if (tail == null || tail.IsChildOf(transform)) continue;
            tail.SetPositionAndRotation(position + delta * (tail.position - origin), delta * tail.rotation);
            movedTail = true;
        }
        if (movedTail) Physics2D.SyncTransforms();
    }

    internal static bool SetCharacterVelocity(BodyScript body, Vector2 velocity)
    {
        if (!IsDynamic(body.rb)) return false;
        var difference = velocity - body.rb.velocity;
        foreach (var rigidbody in body.GetComponentsInChildren<Rigidbody2D>())
            if (IsDynamic(rigidbody)) rigidbody.velocity += difference;
        body.lastMoveDir = velocity;
        return true;
    }

    internal static bool SetCharacterAngularVelocity(BodyScript body, float velocity)
    {
        if (!IsDynamic(body.rb)) return false;
        if (velocity != 0) body.rb.freezeRotation = false;
        var difference = velocity - body.rb.angularVelocity;
        foreach (var rigidbody in body.GetComponentsInChildren<Rigidbody2D>())
            if (IsDynamic(rigidbody)) rigidbody.angularVelocity += difference;
        return true;
    }

    private static bool IsDynamic(Rigidbody2D body) =>
        body != null && body.simulated && body.bodyType == RigidbodyType2D.Dynamic;

    private static float PropertyNumber(AdvancedLogicValue value, float minimum, float maximum)
    {
        var number = value.Number;
        if (!(number >= minimum && number <= maximum))
            throw new InvalidOperationException($"Property expects a number from {minimum} to {maximum}.");
        return (float)number;
    }

    public void ApplyPhysics(string operation, AdvancedLogicValue target, AdvancedLogicValue argument)
    {
        var entity = ResolveEntity(target);
        var body = RigidbodyFor(entity);
        if (operation == "WATCHCOLLISIONS")
        {
            if (body == null) throw new InvalidOperationException("Collision observation requires a rigidbody.");
            EnsurePhysicsAuthority(entity, body);
            var relay = body.GetComponent<AdvancedLogicCollisionRelay>();
            if (!argument.Boolean)
            {
                if (relay != null)
                {
                    relay.enabled = false;
                    StopObservingCollisions(relay);
                }
                return;
            }
            if (collisionRelays.Count >= 128 && (relay == null || !collisionRelays.Contains(relay)))
                throw new InvalidOperationException("Collision observer limit reached.");
            var entityRef = CaptureEntity(entity);
            if (!entityRef.Entity.HasValue) throw new InvalidOperationException("The selected rigidbody has no current entity reference.");
            relay ??= body.gameObject.AddComponent<AdvancedLogicCollisionRelay>();
            relay.Configure(LogicTickService.Advanced, this, entityRef);
            relay.enabled = true;
            collisionRelays.Add(relay);
            return;
        }
        if (operation == "DETACH")
        {
            if (body == null || !RemoveJoint(body))
                throw new InvalidOperationException("The selected body has no Advanced Logic joint.");
            return;
        }
        if (body == null || body.bodyType != RigidbodyType2D.Dynamic)
            throw new InvalidOperationException("Physics action requires a simulated dynamic body.");
        EnsurePhysicsAuthority(entity, body);
        LoadDistanceSystem.WakeForMapAction(body);
        if (!body.simulated)
            throw new InvalidOperationException("The selected body has physics disabled.");
        if (operation == "ATTACH")
        {
            Rigidbody2D? anchor = null;
            if (argument.Type != AdvancedLogicType.Null)
            {
                var anchorEntity = ResolveEntity(argument);
                anchor = RigidbodyFor(anchorEntity);
                if (anchor == null || anchor == body)
                    throw new InvalidOperationException("Attach requires a different simulated anchor body or null for a world anchor.");
                EnsurePhysicsAuthority(anchorEntity, anchor);
                LoadDistanceSystem.WakeForMapAction(anchor);
                if (!anchor.simulated)
                    throw new InvalidOperationException("The selected anchor has physics disabled.");
            }
            if (logicJoints.Count >= 128 || jointBodies.Contains(body) || (anchor != null && jointBodies.Contains(anchor)))
                throw new InvalidOperationException("Joint limit reached or the body already belongs to an Advanced Logic joint.");
            var joint = body.gameObject.AddComponent<FixedJoint2D>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = anchor;
            joint.anchor = body.centerOfMass;
            joint.connectedAnchor = anchor == null ? body.worldCenterOfMass
                : (Vector2)anchor.transform.InverseTransformPoint(body.worldCenterOfMass);
            logicJoints.Add(body, (joint, anchor));
            jointBodies.Add(body);
            if (anchor != null) jointBodies.Add(anchor);
            return;
        }
        if (operation == "APPLYTORQUE")
        {
            var torque = argument.Number;
            if (Math.Abs(torque) > 10000) throw new InvalidOperationException("Torque exceeds 10000.");
            body.AddTorque((float)torque);
            return;
        }
        var vector = argument.Vector;
        RequireVector(vector, 10000);
        body.AddForce(vector, operation == "APPLYIMPULSE" ? ForceMode2D.Impulse : ForceMode2D.Force);
    }

    internal void StopObservingCollisions(AdvancedLogicCollisionRelay relay) => collisionRelays.Remove(relay);

    private AdvancedLogicValue CaptureCharacterPlayer(AdvancedLogicValue target, BodyScript character) =>
        target.Player.HasValue ? target : CapturePlayer(NetworkAvatarManager.PeerIdOfBody(character), character);

    private static (float R, float G, float B, float A) SnapshotColor(Color color, float? alpha = null) =>
        (Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), alpha ?? Mathf.Clamp01(color.a));

    private static void SetReplicatedBodyProperty(WorldBodyProperties properties, Rigidbody2D body,
        string property, AdvancedLogicValue value)
    {
        switch (property)
        {
            case "MASS": properties.Mass = PropertyNumber(value, 0.001f, 10000); break;
            case "SCALE": properties.Scale = PropertyNumber(value, 0.1f, 10); break;
            case "FRICTION": properties.Friction = PropertyNumber(value, 0, 1); break;
            case "BOUNCINESS": properties.Bounciness = PropertyNumber(value, 0, 1); break;
            case "VISIBLE": properties.Visible = value.Boolean; break;
            case "COLLISIONENABLED": properties.CollisionEnabled = value.Boolean; break;
            case "GRAVITYSCALE": properties.GravityScale = PropertyNumber(value, -100, 100); break;
            case "PHYSICSENABLED": properties.PhysicsEnabled = value.Boolean; break;
            case "ENABLED": properties.Enabled = value.Boolean; break;
            case "HEALTH": properties.CrateHealth = PropertyNumber(value, float.Epsilon, AdvancedPlayerActionPacket.MaxHealthAmount); break;
            case "COLOR": properties.Color = SnapshotColor(value.Color); break;
            case "OPACITY":
                properties.Color = SnapshotColor(WorldBodyReplication.MapSprite(body).color, PropertyNumber(value, 0, 1));
                break;
            default: throw new InvalidOperationException("Unsupported physics property.");
        }
    }

    private static void EnsurePhysicsAuthority(Component entity, Rigidbody2D body)
    {
        if (MultiplayerSession.IsActive)
        {
            var replication = WorldReplication.Instance;
            if (!MultiplayerSession.IsHost || (entity is BodyScript character && NetworkAvatarManager.IsRemoteReplicaBody(character))
                || (entity is Rigidbody2D && (replication == null || !replication.bodies.ids.TryGetValue(body, out var id)
                    || (replication.bodies.propAuthorities.TryGetValue(id, out var owner)
                        && owner.peerId != MultiplayerSession.LocalPeerId && owner.expiresAt >= Time.unscaledTime))))
                throw new InvalidOperationException("The host does not currently control this body.");
        }
    }

    private bool RemoveJoint(Rigidbody2D body)
    {
        if (!logicJoints.TryGetValue(body, out var attachment)) return false;
        logicJoints.Remove(body);
        jointBodies.Remove(body);
        if (attachment.Anchor is Rigidbody2D anchor) jointBodies.Remove(anchor);
        if (attachment.Joint != null)
        {
            attachment.Joint.enabled = false;
            UnityEngine.Object.Destroy(attachment.Joint);
        }
        return true;
    }

    private void PruneJoints(bool clear = false)
    {
        expiredJoints.Clear();
        foreach (var pair in logicJoints)
            if (clear || pair.Key == null || pair.Value.Joint == null
                || (!ReferenceEquals(pair.Value.Anchor, null) && pair.Value.Anchor == null)) expiredJoints.Add(pair.Key);
        foreach (var expired in expiredJoints) RemoveJoint(expired);
        expiredJoints.Clear();
    }

    internal void ClearPhysics()
    {
        AdvancedLogicNpcLook.Clear();
        PruneJoints(clear: true);
        foreach (var relay in collisionRelays)
        {
            if (relay == null) continue;
            relay.enabled = false;
            UnityEngine.Object.Destroy(relay);
        }
        collisionRelays.Clear();
        PruneMaterials(clear: true);
    }

    private void PruneMaterials(bool clear = false)
    {
        if (materials.Count == 0) return;
        foreach (var pair in materials)
        {
            if (!clear && pair.Key != null) continue;
            if (pair.Key != null && pair.Key.sharedMaterial == pair.Value.Local) pair.Key.sharedMaterial = pair.Value.Original;
            UnityEngine.Object.Destroy(pair.Value.Local);
            expiredMaterials.Add(pair.Key);
        }
        foreach (var collider in expiredMaterials) materials.Remove(collider);
        expiredMaterials.Clear();
    }

    public void ApplyNpc(string operation, AdvancedLogicValue target, AdvancedLogicValue argument, Func<AdvancedLogicValue>? follow,
        (float Duration, CameraCurve Curve) transition)
    {
        var body = ResolveBody(target);
        if (!NpcReplication.IsNpc(body, PlayerScript.player?.bodyScript))
            throw new InvalidOperationException("The selected body is not an NPC.");
        if (!HasNpcAuthority(body))
            throw new InvalidOperationException("The host does not currently control this NPC.");
        if (!body.isAlive)
            throw new InvalidOperationException("NPC action requires a living body.");
        switch (operation)
        {
            case "LOOKAT":
            case "LOOKATSMOOTH":
                AdvancedLogicNpcLook.LockPoint(body, argument.Vector, follow, transition);
                return;
            case "LOOKATANGLE":
            case "LOOKATANGLESMOOTH":
                AdvancedLogicNpcLook.LockAngle(body, argument.Number, transition);
                return;
            case "LOOKUNLOCK":
                AdvancedLogicNpcLook.Unlock(body);
                return;
        }
        if (operation == "SETFACINGDIRECTION")
        {
            var direction = argument.Number;
            if (direction is not (-1 or 1))
                throw new InvalidOperationException("Facing direction must be -1 (left) or 1 (right).");
            if (body.isRight != (direction > 0)) body.SwitchDir(true);
            return;
        }
        if (operation == "SETTEAM")
        {
            var team = argument.String;
            if (team.Length > 64) throw new InvalidOperationException("NPC team exceeds 64 characters.");
            body.team = team;
            return;
        }
        if (operation == "SETWEAPON")
        {
            NpcSpawnerRuntime.EnsureWeapon(body);
            if (body.weapon == null) throw new InvalidOperationException("The selected NPC has no weapon controller.");
            var status = AdvancedLogicPlayerActions.Apply(body, new AdvancedPlayerActionPacket(0, 0, 0,
                AdvancedPlayerOperation.GiveWeapon, 0, argument.String));
            if (status != AdvancedPlayerActionStatus.Applied)
                throw new InvalidOperationException($"The NPC weapon action returned {status}.");
            return;
        }
        var ai = body.GetComponentInParent<AIScript>();
        if (ai == null || ai.body != body)
        {
            if (spawnedObjects.TryGetValue(body, out var spawned) && spawned != null)
                ai = spawned.GetComponentsInChildren<AIScript>(true).FirstOrDefault(candidate => candidate.body == body);
            else
            {
                NpcReplication.GetSimulationComponents(body, out var controllers, out _);
                ai = controllers.FirstOrDefault(candidate => candidate != null && candidate.body == body);
            }
        }
        if (ai == null || ai.body != body) throw new InvalidOperationException("The NPC has no compatible AI controller.");
        var movement = body.GetComponent<AdvancedLogicNpcMovement>();
        switch (operation)
        {
            case "SETTARGET":
                var destination = ResolveBody(argument);
                if (destination == body || !destination.isAlive) throw new InvalidOperationException("Expected a different living target.");
                movement?.Release();
                ai.targetBody = destination;
                break;
            case "CLEARTARGET":
                ai.targetBody = null!;
                break;
            case "SETAIENABLED":
                (movement ?? body.gameObject.AddComponent<AdvancedLogicNpcMovement>()).SetAi(ai, argument.Boolean);
                break;
            case "SETAGGRESSION":
                ai.alerted = argument.Boolean;
                break;
            case "MOVETO":
            case "MOVETOWITHAI":
            case "STOPMOVING":
                var location = operation == "STOPMOVING" ? (Vector2)body.transform.position : argument.Vector;
                RequireVector(location, 100000);
                (movement ?? body.gameObject.AddComponent<AdvancedLogicNpcMovement>())
                    .Move(ai, location.x, keepAi: operation == "MOVETOWITHAI");
                break;
        }
    }

    private bool HasNpcAuthority(BodyScript body)
    {
        if (!MultiplayerSession.IsActive) return true;
        if (!MultiplayerSession.IsHost) return false;
        if (NpcReplication.IsHostNpc(body)) return true;
        return spawnedObjects.TryGetValue(body, out var spawned) && spawned != null && spawned.IsNpc;
    }

    private static void RequireVector(Vector2 vector, float limit)
    {
        if (!(Mathf.Abs(vector.x) <= limit && Mathf.Abs(vector.y) <= limit))
            throw new InvalidOperationException($"Vector components must be finite and within ±{limit}.");
    }
}
