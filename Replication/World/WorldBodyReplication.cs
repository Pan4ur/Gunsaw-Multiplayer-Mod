using UnityEngine;

public class WorldBodyReplication
{
    private readonly Dictionary<Rigidbody2D, WorldBodyProperties> mapProperties = new();
    private readonly Dictionary<Rigidbody2D, (Collider2D Collider, PhysicsMaterial2D Original, PhysicsMaterial2D Local)> mapMaterials = new();

    internal WorldBodyProperties? MapPropertiesFor(Rigidbody2D body) =>
        mapProperties.TryGetValue(body, out var properties) ? properties : null;

    internal WorldBodyProperties? CaptureMapProperties(Rigidbody2D body, CrateScript crate)
    {
        var properties = MapPropertiesFor(body);
        if (crate == null || (crate.breakType != CrateScript.BreakType.Explode && properties?.CrateHealth == null)) return properties;
        var health = Mathf.Clamp(crate.health, 0, AdvancedPlayerActionPacket.MaxHealthAmount);
        if (health == properties?.CrateHealth) return properties;
        return RecordCrateHealth(body, health);
    }

    internal WorldBodyProperties RecordCrateHealth(Rigidbody2D body, float health)
    {
        var updated = MapPropertiesFor(body)?.Copy() ?? new WorldBodyProperties();
        updated.CrateHealth = health;
        mapProperties[body] = updated;
        return updated;
    }

    internal static SpriteRenderer MapSprite(Rigidbody2D body) => body.GetComponentInChildren<SpriteRenderer>(true)
        ?? throw new InvalidOperationException("The selected body has no sprite renderer.");

    internal void ApplyMapProperties(Rigidbody2D body, WorldBodyProperties properties, bool requireComponents = false,
        GameObject? activationTarget = null)
    {
        if (!requireComponents && properties.ContentEquals(MapPropertiesFor(body))) return;
        var sprite = properties.Color.HasValue || properties.Visible.HasValue
            ? body.GetComponentInChildren<SpriteRenderer>(true) : null;
        var collider = properties.CollisionEnabled.HasValue || properties.Friction.HasValue || properties.Bounciness.HasValue
            ? body.GetComponentInChildren<Collider2D>(true) : null;
        var crate = properties.CrateHealth.HasValue ? BodyLayoutFor(body).Crate : null;
        if (requireComponents && ((properties.Color.HasValue || properties.Visible.HasValue) && sprite == null
            || (properties.CollisionEnabled.HasValue || properties.Friction.HasValue || properties.Bounciness.HasValue)
                && collider == null || properties.CrateHealth.HasValue && (crate == null || crate.health <= 0)))
            throw new InvalidOperationException("The selected body does not expose this property.");

        if (properties.Scale is float scale)
        {
            body.transform.localScale = new Vector3(scale, scale, body.transform.localScale.z);
            if (shotCrates.TryGetValue(body, out var shotCrate) && shotCrate.Collider != null)
                CacheShotCrate(body, shotCrate.Collider);
        }
        if (properties.Mass is float mass)
        {
            body.useAutoMass = false;
            body.mass = mass;
        }
        if (crate != null && properties.CrateHealth is float health && crate.health != health)
            crate.health = health;
        if (properties.GravityScale is float gravity) body.gravityScale = gravity;
        if (properties.PhysicsEnabled is bool physics) LoadDistanceSystem.SetMapSimulation(body, physics);
        if (sprite != null)
        {
            if (properties.Color is { } color) sprite.color = new Color(color.R, color.G, color.B, color.A);
            if (properties.Visible is bool visible) sprite.enabled = visible;
        }
        if (collider != null)
        {
            if (properties.CollisionEnabled is bool collision) collider.enabled = collision;
            if (properties.Friction.HasValue || properties.Bounciness.HasValue)
            {
                if (!mapMaterials.TryGetValue(body, out var material) || material.Collider != collider)
                {
                    DisposeMapMaterial(body);
                    var original = collider.sharedMaterial;
                    var local = new PhysicsMaterial2D
                    {
                        friction = original == null ? 0.4f : original.friction,
                        bounciness = original == null ? 0f : original.bounciness
                    };
                    mapMaterials[body] = material = (collider, original, local);
                    collider.sharedMaterial = local;
                }
                if (properties.Friction is float friction) material.Local.friction = friction;
                if (properties.Bounciness is float bounce) material.Local.bounciness = bounce;
            }
        }
        mapProperties[body] = properties;
        if (properties.Enabled is bool enabled)
        {
            var target = activationTarget != null ? activationTarget : body.gameObject;
            if (target.activeSelf != enabled) target.SetActive(enabled);
        }
    }

    internal void ClearMapProperties()
    {
        foreach (var material in mapMaterials.Values) DisposeMapMaterial(material);
        mapMaterials.Clear();
        mapProperties.Clear();
    }

    private static void DisposeMapMaterial((Collider2D Collider, PhysicsMaterial2D Original, PhysicsMaterial2D Local) material)
    {
        if (material.Collider != null && material.Collider.sharedMaterial == material.Local)
            material.Collider.sharedMaterial = material.Original;
        UnityEngine.Object.Destroy(material.Local);
    }

    private void DisposeMapMaterial(Rigidbody2D body)
    {
        if (!mapMaterials.TryGetValue(body, out var material)) return;
        mapMaterials.Remove(body);
        DisposeMapMaterial(material);
    }

    internal void RemoveMapProperties(Rigidbody2D body)
    {
        mapProperties.Remove(body);
        DisposeMapMaterial(body);
    }
    internal readonly Dictionary<string, Rigidbody2D> bodies = new();
    internal readonly Dictionary<Rigidbody2D, string> ids = new();
    internal readonly Dictionary<string, ulong> wireIds = new();
    internal readonly Dictionary<ulong, string> idsByWire = new();
    internal readonly HashSet<Rigidbody2D> interactivePropBodies = new();
    internal readonly HashSet<Rigidbody2D> frozenFarClientProps = new();
    private readonly Dictionary<Rigidbody2D, FrozenCrateIndex.Crate> shotCrates = new();
    private readonly FrozenCrateIndex frozenCrates = new();
    private readonly Dictionary<Rigidbody2D, Vector2> lodPositions = new();
    internal readonly Dictionary<Rigidbody2D, WorldReplication.State> received = new();
    internal readonly Dictionary<Rigidbody2D, WorldReplication.State> authoritativeStates = new();
    internal readonly Dictionary<Rigidbody2D, List<VehiclePathState>> vehiclePaths = new();
    internal float snapshotClockOffset = float.PositiveInfinity;
    internal float snapshotClockWindowOffset = float.PositiveInfinity;
    internal float nextSnapshotClockWindow;
    internal float vehicleInterpolationDelay = 0.15f;
    internal float vehicleInterpolationTargetDelay = 0.15f;
    internal float vehicleRenderTime = float.NegativeInfinity;
    internal readonly Dictionary<Rigidbody2D, Vector2> renderedVelocities = new();
    internal readonly Dictionary<string, WorldReplication.ClientBodyState> pushes = new();
    internal readonly Dictionary<Rigidbody2D, float> locallyControlledUntil = new();
    internal readonly Dictionary<string, WorldReplication.PropAuthority> propAuthorities = new();
    internal readonly Dictionary<Rigidbody2D, LocalSettings> localSettings = new();
    private readonly Dictionary<Rigidbody2D, BodyClassification> classifications = new();
    private readonly Dictionary<Rigidbody2D, NearLocalCache> nearLocal = new();
    internal readonly List<Rigidbody2D> staleVehiclePaths = new();
    internal readonly ContactPoint2D[] contactBuffer = new ContactPoint2D[32];
    internal Rigidbody2D[] localContactBodies = new Rigidbody2D[0];

    internal const float ContactStateInterval = 0.1f;

    
    internal void RefreshWorldBodies()
    {
        foreach (var body in WorldReplication.FindObjectsOfType<Rigidbody2D>())
            RegisterWorldBody(body);
    }

    internal void RegisterRuntimeWorldBodies(GameObject runtimeObject)
    {
        if (!MultiplayerSession.IsHost || runtimeObject == null) return;
        foreach (var body in runtimeObject.GetComponentsInChildren<Rigidbody2D>(true))
            RegisterWorldBody(body);
    }

    internal void RegisterWorldBody(Rigidbody2D body)
    {
        if (!IsWorldBody(body))
        {
            RemoveWorldBody(body);
            return;
        }

        PropHuntDisguise.RegisterWorldBody(body);
        var id = WorldReplication.Instance.Id(body);
        bodies[id] = body;
        lodPositions[body] = body.position;
        classifications[body] = new BodyClassification
        {
            Mechanism = IsMechanismBody(body),
            InteractiveProp = WorldReplication.IsInteractivePropBodyUncached(body),
            ClientPhysicsJoint = IsClientPhysicsJointBody(body)
        };
        LoadDistanceSystem.RegisterWorldBody(body);
        WorldReplication.Instance.WireId(id);
        if (!WorldReplication.Instance.droppedWeapons.ContainsKey(body))
            WorldReplication.Instance.droppedWeapons[body] = body.GetComponentInParent<DroppedWeapon>();
        if (!WorldReplication.Instance.bodyLayouts.ContainsKey(body)) WorldReplication.Instance.bodyLayouts[body] = CreateBodyLayout(body);
        var interactiveProp = classifications[body].InteractiveProp;
        if (interactiveProp) interactivePropBodies.Add(body);
        else interactivePropBodies.Remove(body);
        if (interactiveProp && body.GetComponent<CrateScript>() != null && body.TryGetComponent<BoxCollider2D>(out var box))
            CacheShotCrate(body, box);
        if (!MultiplayerSession.IsHost) 
            MakeClientControlled(body);
        else if (interactiveProp) 
            NetworkAvatarManager.UpdateRemotePlayerPropCollisions(body);
        else
            NetworkAvatarManager.IgnoreRemoteVehicleCollisions(body);
    }

    internal void RemoveWorldBody(Rigidbody2D body)
    {
        if (body == null) return;
        vehiclePaths.Remove(body);
        renderedVelocities.Remove(body);
        LoadDistanceSystem.UnregisterWorldBody(body);
        string id;
        if (ids.TryGetValue(body, out id))
        {
            RemoveMapProperties(body);
            bodies.Remove(id);
            ids.Remove(body);
            propAuthorities.Remove(id);
        }

        WorldReplication.Instance.droppedWeapons.Remove(body);
        WorldReplication.Instance.bodyLayouts.Remove(body);
        interactivePropBodies.Remove(body);
        frozenFarClientProps.Remove(body);
        ForgetShotCrate(body);
        lodPositions.Remove(body);
        received.Remove(body);
        authoritativeStates.Remove(body);
        locallyControlledUntil.Remove(body);
        WorldReplication.Instance.nextContactStateAt.Remove(body);
        localSettings.Remove(body);
        classifications.Remove(body);
        nearLocal.Remove(body);
        WorldReplication.Instance.initializedBodies.Remove(body);
    }

    internal static bool IsWorldBody(Rigidbody2D body)
    {
        if (body == null || !body.gameObject.scene.isLoaded || body.GetComponent<PropHuntHitbox>() != null) return false;
        if (body.GetComponentInParent<BodyScript>() != null ||
            body.GetComponentInParent<PlayerScript>() != null ||
            body.GetComponentInParent<NetworkReplica>() != null ||
            NpcReplication.IsNpcRigBody(body)) return false;


        var localPlayer = PlayerScript.player;
        if (localPlayer != null && localPlayer.bodyScript != null &&
            body.transform.root == localPlayer.bodyScript.transform.root) return false;

        if (WorldReplication.IsInteractivePropBodyUncached(body)) return true;
        if (IsDroneBody(body)) return true;
        return !WorldReplication.IsGameplayOwned(body) && IsMechanismBody(body);
    }

    internal bool IsInteractivePropBody(Rigidbody2D body)
    {
        if (body == null) return false;
        if (interactivePropBodies.Contains(body)) return true;
        BodyClassification classification;
        if (classifications.TryGetValue(body, out classification)) return classification.InteractiveProp;
        return !ids.ContainsKey(body) && WorldReplication.IsInteractivePropBodyUncached(body);
    }
    
    internal static bool IsMechanismBody(Rigidbody2D body)
    {
        return body != null && (body.GetComponentInParent<DoorScript>() != null ||
                                body.GetComponentInParent<VehiclePart>() != null ||
                                IsSafetyRailingBody(body) ||
                                IsChainlinkFenceBody(body));
    }

    internal bool IsDoorBody(Rigidbody2D body)
    {
        return body != null && BodyLayoutFor(body).Door != null;
    }

    internal bool TryGetMechanismTarget(Rigidbody2D body, out Vector2 target)
    {
        target = Vector2.zero;
        if (body == null) return false;
        var layout = BodyLayoutFor(body);
        var door = layout.Door;
        if (door != null)
        {
            var point = door.followingFirstPoint ? door.point1 : door.point2;
            if (point == null) return false;
            target = point.position;
            return true;
        }

        var mover = layout.Mover;
        if (mover == null || mover.TransformToMoveTo == null) return false;
        target = mover.TransformToMoveTo.position;
        return true;
    }
    
    internal static bool IsDroneBody(Rigidbody2D body)
    {
        return body != null && body.GetComponentInParent<DroneScript>() != null;
    }
    
    internal WorldReplication.BodyLayout BodyLayoutFor(Rigidbody2D body)
    {
        WorldReplication.BodyLayout layout;
        if (WorldReplication.Instance.bodyLayouts.TryGetValue(body, out layout)) return layout;
        layout = CreateBodyLayout(body);
        WorldReplication.Instance.bodyLayouts[body] = layout;
        return layout;
    }

    internal static WorldReplication.BodyLayout CreateBodyLayout(Rigidbody2D body)
    {
        var crate = body.GetComponentInParent<CrateScript>();
        var vehiclePart = body.GetComponent<VehiclePart>();
        return new WorldReplication.BodyLayout
        {
            Door = body.GetComponentInParent<DoorScript>(),
            Mover = body.GetComponentInParent<RbMoveToObj>(),
            Crate = crate,
            CratePrefabName = crate == null ? "" : WorldReplication.CleanCloneName(crate.transform.root.name),
            SafetyRailing = IsSafetyRailingBody(body) || IsChainlinkFenceBody(body),
            Joints = body.GetComponents<Joint2D>(),
            VehiclePart = vehiclePart,
            Vehicle = vehiclePart == null ? null : vehiclePart.vehicle ?? vehiclePart.GetComponentInParent<VehicleBase>(),
            VehicleJoint = body.GetComponent<Joint2D>()
        };
    }
    
    internal void MakeClientControlled(Rigidbody2D body)
    {
        if (!localSettings.ContainsKey(body))
        {
            var crate = body.GetComponentInParent<CrateScript>();
            localSettings.Add(body, new LocalSettings
            {
                bodyType = body.bodyType,
                simulated = body.simulated,
                crate = crate,
                crateEnabled = crate != null && crate.enabled,
                droppedWeapon = body.GetComponentInParent<DroppedWeapon>(),
                droppedWeaponEnabled = body.GetComponentInParent<DroppedWeapon>() != null && body.GetComponentInParent<DroppedWeapon>().enabled
            });
        }

        var crateScript = body.GetComponentInParent<CrateScript>();
        if (crateScript != null) crateScript.enabled = false;
        var droppedWeapon = body.GetComponentInParent<DroppedWeapon>();
        if (droppedWeapon != null) droppedWeapon.enabled = false;
        if (IsSafetyRailingBody(body))
            foreach (var joint in body.GetComponents<Joint2D>())
            {
                joint.breakForce = Mathf.Infinity;
                joint.breakTorque = Mathf.Infinity;
            }
        var classification = ClassificationFor(body);
        if (classification.InteractiveProp)
            NetworkAvatarManager.UpdateRemotePlayerPropCollisions(body);
        if (classification.Mechanism && !classification.InteractiveProp && !classification.ClientPhysicsJoint && body.simulated)
            body.bodyType = RigidbodyType2D.Kinematic;
    }
    
    internal void CaptureLocalContacts()
    {
        var player = PlayerScript.player;
        if (player == null || player.bodyScript == null) return;
        var localBody = player.bodyScript;
        if (PlayerCarrySystem.IsLocalTarget) return;
        var root = localBody.transform.root;
        if (root != WorldReplication.Instance.localContactRoot)
        {
            WorldReplication.Instance.localContactRoot = root;
            localContactBodies = root.GetComponentsInChildren<Rigidbody2D>();
            WorldReplication.Instance.nextContactStateAt.Clear();
        }
        var now = Time.unscaledTime;
        if (localBody.isClimbing && localBody.TryGetComponent<FixedJoint2D>(out var climbJoint) && climbJoint.isActiveAndEnabled)
        {
            var prop = climbJoint.connectedBody;
            if (prop != null && prop is { bodyType: RigidbodyType2D.Dynamic, simulated: true } && ids.ContainsKey(prop) && IsInteractivePropBody(prop))
                QueueContactBodyState(prop, now);
        }
        foreach (var localRigidbody in localContactBodies)
        {
            if (localRigidbody == null || !localRigidbody.simulated) continue;
            var count = localRigidbody.GetContacts(contactBuffer);
            for (var index = 0; index < count; index++)
            {
                var contact = contactBuffer[index];
                var other = IsLocalPlayerCollider(contact.collider, localBody)
                    ? contact.otherCollider : contact.collider;
                if (other == null || IsLocalPlayerCollider(other, localBody)) continue;
                var body = other.attachedRigidbody;
                if (body == null || body.bodyType != RigidbodyType2D.Dynamic || !body.simulated ||
                    !ids.ContainsKey(body)) continue;

                QueueContactBodyState(body, now);
            }
        }
    }
    
    private static bool IsLocalPlayerCollider(Collider2D collider, BodyScript localBody)
    {
        return collider != null && collider.transform.root == localBody.transform.root;
    }
    
    internal void QueueContactBodyState(Rigidbody2D body, float now)
    {
        float nextAt;
        if (WorldReplication.Instance.nextContactStateAt.TryGetValue(body, out nextAt) && now < nextAt) return;
        WorldReplication.Instance.nextContactStateAt[body] = now + ContactStateInterval;
        WorldReplication.Instance.QueueBodyState(body);
    }
    
    internal void MaintainMovingLocalAuthorities()
    {
        if (PlayerCarrySystem.IsLocalTarget)
        {
            if (locallyControlledUntil.Count > 0)
            {
                locallyControlledUntil.Clear();
                NetworkAvatarManager.RefreshRemotePropCollisions();
            }
            pushes.Clear();
            WorldReplication.Instance.nextContactStateAt.Clear();
            return;
        }
        if (locallyControlledUntil.Count == 0) return;
        var now = Time.unscaledTime;
        var expired = new List<Rigidbody2D>();
        foreach (var pair in locallyControlledUntil)
            if (pair.Value <= now) expired.Add(pair.Key);
        foreach (var body in expired)
        {
            if (body != null &&
                (IsInteractivePropBody(body) || WorldReplication.Instance.droneBodies.Contains(body) || IsClientAuthorityJointBody(body)) &&
                (body.velocity.sqrMagnitude > 0.0004f || Mathf.Abs(body.angularVelocity) > 1f))
            {
                locallyControlledUntil[body] = now + WorldReplication.ClientAuthorityGrace;
                continue;
            }
            locallyControlledUntil.Remove(body!);
            if (body == null) continue;
            pushes.Remove(WorldReplication.Instance.Id(body));
            if (IsInteractivePropBody(body))
            {
                NetworkAvatarManager.UpdateRemotePlayerPropCollisions(body);
                if (authoritativeStates.TryGetValue(body, out var state) && !state.awake) body.Sleep();
            }
        }
        WorldReplication.Instance.clientFastSerializeState = WorldReplication.ClientAuthorityGrace;
    }
    
    internal static WorldReplication.ClientBodyState CaptureBodyState(Rigidbody2D body)
    {
        return new WorldReplication.ClientBodyState
        {
            position = body.position,
            rotation = body.rotation,
            velocity = body.velocity,
            angularVelocity = body.angularVelocity
        };
    }
    
    internal void ApplyAuthoritativeState(Rigidbody2D body, WorldReplication.State state)
    {
        if (!MultiplayerSession.IsHost && IsDoorBody(body)) return;
        authoritativeStates[body] = state;
        lodPositions[body] = state.position;
        if (MapPropertiesFor(body)?.Enabled == false) return;
        if (state.safetyRailing && !state.safetyRailingAttached) DetachSafetyRailing(body);
        
        ApplyVehicleState(body, state);
        
        if (!MultiplayerSession.IsHost && !state.vehiclePart && frozenFarClientProps.Contains(body))
        {
            body.position = state.position;
            body.rotation = state.rotation;
            if (UpdateShotCratePosition(body, state.position))
            {
                var worldPosition = body.transform.position;
                body.transform.SetPositionAndRotation(new Vector3(state.position.x, state.position.y, worldPosition.z),Quaternion.Euler(0f, 0f, state.rotation));
            }
            if (body.simulated) body.simulated = false;
            return;
        }

        var classification = ClassificationFor(body);
        var mechanism = classification.Mechanism && !classification.InteractiveProp && !classification.ClientPhysicsJoint;
        if (!mechanism && locallyControlledUntil.TryGetValue(body, out var controlUntil))
        {
            if (state.simulated && state.bodyType != RigidbodyType2D.Kinematic && Time.unscaledTime < controlUntil)
            {
                body.simulated = true;
                body.bodyType = RigidbodyType2D.Dynamic;
                body.WakeUp();
                return;
            }
            locallyControlledUntil.Remove(body);
            if (classification.InteractiveProp)
                NetworkAvatarManager.UpdateRemotePlayerPropCollisions(body);
        }
        body.gravityScale = state.gravityScale;
        if (body.constraints != state.constraints) body.constraints = state.constraints;
        if (body.simulated != state.simulated) body.simulated = state.simulated;
        var bodyType = mechanism && state.simulated ? RigidbodyType2D.Kinematic : state.bodyType;
        if (body.bodyType != bodyType) body.bodyType = bodyType;
        if (!state.simulated)
        {
            body.position = state.position;
            body.rotation = state.rotation;
            return;
        }

        if (mechanism)
        {
            if (!WorldReplication.Instance.initializedBodies.Contains(body) || (state.position - body.position).sqrMagnitude > 256f)
            {
                WorldReplication.Instance.initializedBodies.Add(body);
                vehiclePaths.Remove(body);
                body.position = state.position;
                body.rotation = state.rotation;
                body.velocity = Vector2.zero;
                body.angularVelocity = 0f;
            }

            if (body.interpolation != RigidbodyInterpolation2D.Interpolate)
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
            List<VehiclePathState> path;
            if (!vehiclePaths.TryGetValue(body, out path))
                vehiclePaths[body] = path = new List<VehiclePathState>(12);
            path.Add(new VehiclePathState
            {
                position = state.position,
                rotation = state.rotation,
                velocity = state.velocity,
                arrivedAt = state.sampleTime
            });
            while (path.Count > 2 && path[0].arrivedAt < state.sampleTime - 0.5f) path.RemoveAt(0);
            return;
        }

        if (state.bodyType != RigidbodyType2D.Dynamic || !WorldReplication.Instance.initializedBodies.Contains(body))
        {
            body.position = state.position;
            body.rotation = state.rotation;
            body.velocity = state.velocity;
            body.angularVelocity = state.angularVelocity;
                WorldReplication.Instance.initializedBodies.Add(body);
        }
        else
        {
            body.position = state.position;
            body.rotation = state.rotation;
            body.velocity = state.velocity;
            body.angularVelocity = state.angularVelocity;
        }
        if (state.awake) body.WakeUp();
        else if (classification.InteractiveProp || state.bodyType != RigidbodyType2D.Dynamic) body.Sleep();
    }
    
    internal static void ApplyVehicleState(Rigidbody2D body, WorldReplication.State state)
    {
        if (!state.vehiclePart || body == null) return;
        var part = body.GetComponent<VehiclePart>();
        if (part == null) return;
        part.health = state.vehiclePartHealth;
        var vehicle = part.vehicle ?? part.GetComponentInParent<VehicleBase>();
        if (vehicle != null)
        {
            vehicle.health = state.vehicleHealth;
            vehicle.engineDisabled = state.vehicleEngineDisabled;
        }
        var joint = body.GetComponent<Joint2D>();
        if (joint != null) joint.enabled = state.vehicleJointAttached;
    }
    
    private void DetachSafetyRailing(Rigidbody2D body)
    {
        if (!IsSafetyRailingBody(body) && !IsChainlinkFenceBody(body)) return;
        foreach (var joint in body.GetComponents<Joint2D>())
            if (joint != null) WorldReplication.Destroy(joint);
    }
    
    internal static bool IsSafetyRailingBody(Rigidbody2D body)
    {
        if (body == null) return false;
        for (var current = body.transform; current != null; current = current.parent)
            if (current.name.StartsWith("SafetyRailing", StringComparison.Ordinal)) return true;
        return false;
    }

    internal static bool IsChainlinkFenceBody(Rigidbody2D body)
    {
        if (body == null || body.GetComponent<SoundOnJointBreak>() == null) return false;
        for (var current = body.transform; current != null; current = current.parent)
            if (current.name.IndexOf("chainlink", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    internal static bool IsDetachedChainlinkFenceBody(Rigidbody2D body)
    {
        if (!IsChainlinkFenceBody(body)) return false;
        foreach (var joint in body.GetComponents<Joint2D>())
            if (joint != null && joint.enabled) return false;
        return true;
    }

    internal static bool IsClientAuthorityJointBody(Rigidbody2D body)
    {
        return IsSafetyRailingBody(body) || IsChainlinkFenceBody(body) || IsDetachedVehiclePart(body);
    }

    internal static bool IsDetachedVehiclePart(Rigidbody2D body)
    {
        if (body == null)
            return false;
            
        var part = body.GetComponent<VehiclePart>();
        if (part == null)
            return false;
            
        var vehicle = part.vehicle ?? part.GetComponentInParent<VehicleBase>();
        if (vehicle == null || vehicle.mainPart == part)
            return false;
            
        foreach (var joint in body.GetComponents<Joint2D>())
            if (joint != null && joint.enabled && joint.connectedBody != null)
                return false;
                
        return true;
    }

    private static bool IsClientPhysicsJointBody(Rigidbody2D body)
    {
        return IsSafetyRailingBody(body) || IsChainlinkFenceBody(body) || IsDetachedVehiclePart(body);
    }

    private BodyClassification ClassificationFor(Rigidbody2D body)
    {
        BodyClassification classification;
        if (classifications.TryGetValue(body, out classification))
        {
            if (body.GetComponent<VehiclePart>() != null)
                classification.ClientPhysicsJoint = IsDetachedVehiclePart(body);
            return classification;
        }
        classification = new BodyClassification
        {
            Mechanism = IsMechanismBody(body),
            InteractiveProp = WorldReplication.IsInteractivePropBodyUncached(body),
            ClientPhysicsJoint = IsClientPhysicsJointBody(body)
        };
        classifications[body] = classification;
        return classification;
    }

    private bool IsNearLocalPlayer(Rigidbody2D body)
    {
        NearLocalCache cached;
        var now = Time.unscaledTime;
        if (nearLocal.TryGetValue(body, out cached) && now < cached.NextSampleAt) return cached.Near;
        cached.Near = LoadDistanceSystem.IsWorldNearLocalPlayer(body);
        cached.NextSampleAt = now + 0.1f;
        nearLocal[body] = cached;
        return cached.Near;
    }

    private struct BodyClassification
    {
        public bool Mechanism;
        public bool InteractiveProp;
        public bool ClientPhysicsJoint;
    }

    private struct NearLocalCache
    {
        public bool Near;
        public float NextSampleAt;
    }

    internal void ObserveSnapshotTime(float sampleTime)
    {
        var offset = Time.fixedTime - sampleTime;
        if (Time.realtimeSinceStartup >= nextSnapshotClockWindow)
        {
            if (!float.IsPositiveInfinity(snapshotClockWindowOffset) && snapshotClockWindowOffset > snapshotClockOffset + 0.05f)
            {
                snapshotClockOffset = snapshotClockWindowOffset;
                vehicleInterpolationTargetDelay = 0.15f;
            }
            snapshotClockWindowOffset = offset;
            nextSnapshotClockWindow = Time.realtimeSinceStartup + 0.5f;
        }
     
        snapshotClockWindowOffset = Mathf.Min(snapshotClockWindowOffset, offset);
        snapshotClockOffset = Mathf.Min(snapshotClockOffset, offset);
        vehicleInterpolationTargetDelay = Mathf.Min(0.4f, Mathf.Max(vehicleInterpolationTargetDelay, offset - snapshotClockOffset + 0.1f));
    }

    internal void TickVehiclePaths()
    {
        if (vehiclePaths.Count == 0) return;
        vehicleInterpolationDelay = Mathf.MoveTowards(vehicleInterpolationDelay, vehicleInterpolationTargetDelay, Time.fixedDeltaTime * 0.1f);
        var renderTime = Mathf.Max(vehicleRenderTime, Time.fixedTime - (float.IsPositiveInfinity(snapshotClockOffset) ? 0f : snapshotClockOffset) - vehicleInterpolationDelay);
        vehicleRenderTime = renderTime;
        staleVehiclePaths.Clear();
        foreach (var pair in vehiclePaths)
        {
            var body = pair.Key;
            if (body == null) { staleVehiclePaths.Add(body); continue; }
            var path = pair.Value;
            if (!body.simulated || body.bodyType != RigidbodyType2D.Kinematic)
            {
                staleVehiclePaths.Add(body);
                continue;
            }
            if (path.Count == 0) continue;
            var segment = Math.Max(0, path.Count - 2);
            while (segment > 0 && path[segment].arrivedAt > renderTime) segment--;
            var from = path[segment];
            var to = path[Math.Min(segment + 1, path.Count - 1)];
            var span = Mathf.Max(0.001f, to.arrivedAt - from.arrivedAt);
            var alpha = Mathf.Clamp01((renderTime - from.arrivedAt) / span);
            var targetPosition = Vector2.Lerp(from.position, to.position, alpha);
            var targetRotation = from.rotation +
                                 Mathf.DeltaAngle(from.rotation, to.rotation) * alpha;
            renderedVelocities[body] = Vector2.Lerp(from.velocity, to.velocity, alpha);
            body.MovePosition(targetPosition);
            body.MoveRotation(targetRotation);
        }
        foreach (var body in staleVehiclePaths)
        {
            vehiclePaths.Remove(body);
            renderedVelocities.Remove(body);
        }
    }

    private void CacheShotCrate(Rigidbody2D body, BoxCollider2D box)
    {
        var scale = body.transform.lossyScale;
        var extents = box.size * 0.5f + new Vector2(Mathf.Abs(box.offset.x), Mathf.Abs(box.offset.y));
        var radius = Vector2.Scale(extents, scale).magnitude + box.edgeRadius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        if (!shotCrates.TryGetValue(body, out var crate))
            shotCrates[body] = crate = new FrozenCrateIndex.Crate(body, box);
        crate.Collider = box;
        var host = MultiplayerSession.IsHost;
        var frozen = host ? LoadDistanceSystem.IsSimulationCulled(body) && LoadDistanceSystem.IsSimulationEnabled(body)
            : frozenFarClientProps.Contains(body);
        frozenCrates.Update(crate, host ? body.position : lodPositions[body], radius, frozen);
    }

    private bool UpdateShotCratePosition(Rigidbody2D body, Vector2 position)
    {
        if (!shotCrates.TryGetValue(body, out var crate) || crate.Position.Equals(position)) return false;
        frozenCrates.Update(crate, position, crate.Radius, crate.Frozen);
        return true;
    }

    internal void SetShotCrateFrozen(Rigidbody2D body, bool frozen)
    {
        if (!shotCrates.TryGetValue(body, out var crate)) return;
        var position = frozen
            ? (MultiplayerSession.IsHost ? body.position : lodPositions[body])
            : crate.Position;
        frozenCrates.Update(crate, position, crate.Radius, frozen);
    }

    internal void ClearShotCrates()
    {
        shotCrates.Clear();
        frozenCrates.Clear();
    }

    internal void ForgetShotCrate(Rigidbody2D? body)
    {
        if (body is null) return;
        SetShotCrateFrozen(body, false);
        shotCrates.Remove(body);
    }

    internal static RaycastHit2D[] RaycastShot(Vector2 origin, Vector2 direction, float distance, int mask)
    {
        var world = GunsawMultiplayerPlugin.World;
        if (world == null || world.bodies.frozenCrates.Count == 0 || !MultiplayerSession.IsInLobby)
            return Physics2D.RaycastAll(origin, direction, distance, mask);

        var bodies = world.bodies;
        var host = MultiplayerSession.IsHost;
        var unitDirection = direction.normalized;
        var (crates, start, end) = bodies.frozenCrates.Candidates(origin, unitDirection, distance);
        List<Rigidbody2D>? enabled = null;
        try
        {
            for (var index = start; index < end; index++)
            {
                var crate = crates[index];
                var body = crate.Body;
                var offset = crate.Position - origin;
                var alongRay = Mathf.Clamp(Vector2.Dot(offset, unitDirection), 0f, distance);
                if ((offset - unitDirection * alongRay).sqrMagnitude > crate.RadiusSquared) continue;

                if (!host && (bodies.authoritativeStates.TryGetValue(body, out var state)
                    ? !state.simulated
                    : bodies.localSettings.TryGetValue(body, out var settings) && !settings.simulated))
                    continue;

                if (body == null || body.simulated) continue;
                var collider = crate.Collider;
                if (collider == null || !collider.isActiveAndEnabled || (mask & (1 << collider.gameObject.layer)) == 0) continue;
                (enabled ??= new List<Rigidbody2D>()).Add(body);
                body.simulated = true;
            }

            if (enabled != null) Physics2D.SyncTransforms();
            return Physics2D.RaycastAll(origin, direction, distance, mask);
        }
        finally
        {
            if (enabled != null)
                foreach (var body in enabled)
                    if (body != null) body.simulated = false;
        }
    }

    internal void FreezeFarClientProps()
    {
        if (MultiplayerSession.IsHost) return;
        Vector2 localPosition;
        if (!LoadDistanceSystem.TryGetLocalViewPosition(out localPosition)) return;
        foreach (var body in interactivePropBodies)
        {
            if (body == null)
            {
                ForgetShotCrate(body);
                continue;
            }
            Vector2 position;
            float controlledUntil;
            if (locallyControlledUntil.TryGetValue(body, out controlledUntil) && Time.unscaledTime < controlledUntil)
            {
                position = body.position;
                lodPositions[body] = position;
                if (frozenFarClientProps.Contains(body)) UpdateShotCratePosition(body, position);
            }
            else if (!lodPositions.TryGetValue(body, out position))
            {
                position = body.position;
                lodPositions[body] = position;
            }
            if ((position - localPosition).sqrMagnitude < LoadDistanceSystem.WorldDistanceSqr)
            {
                if (frozenFarClientProps.Remove(body))
                {
                    SetShotCrateFrozen(body, false);
                    if (authoritativeStates.TryGetValue(body, out var state))
                        ApplyAuthoritativeState(body, state);
                    else if (localSettings.TryGetValue(body, out var settings))
                    {
                        body.bodyType = settings.bodyType;
                        body.simulated = settings.simulated;
                    }
                }
                continue;
            }
            if (frozenFarClientProps.Add(body) || body.simulated || body.bodyType != RigidbodyType2D.Static)
            {
                SetShotCrateFrozen(body, true);
                if (body.velocity != Vector2.zero) body.velocity = Vector2.zero;
                if (!Mathf.Approximately(body.angularVelocity, 0f)) body.angularVelocity = 0f;
                if (body.bodyType != RigidbodyType2D.Static) body.bodyType = RigidbodyType2D.Static;
                body.simulated = false;
            }
        }
    }
    
    internal class VehiclePathState
    {
        public Vector2 position;
        public float rotation;
        public float arrivedAt;
        public Vector2 velocity;
    }
    
    internal struct LocalSettings
    {
        public RigidbodyType2D bodyType;
        public bool simulated;
        public CrateScript crate;
        public bool crateEnabled;
        public DroppedWeapon droppedWeapon;
        public bool droppedWeaponEnabled;
    }
}
