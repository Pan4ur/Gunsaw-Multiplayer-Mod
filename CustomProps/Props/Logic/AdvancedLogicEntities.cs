using UnityEngine;

internal sealed partial class AdvancedLogicUnityWorld
{
    private readonly Dictionary<long, HashSet<string>> entityTags = new();

    public IEnumerable<AdvancedLogicValue> QueryEntities(string operation, AdvancedLogicValue filter, AdvancedLogicValue area)
    {
        if (operation == "ENTITIESINAREA")
        {
            foreach (var target in Overlap(filter.Vector, area, Physics2D.AllLayers)) yield return target;
            yield break;
        }

        var term = operation == "ALLENTITIES" ? "" : filter.String;
        if (operation == "NPCBYUID")
        {
            if (MapNpcUid.Bodies.TryGetValue(term, out var body) && body != null
                && CaptureEntity(body).Entity is AdvancedLogicEntityRef reference)
                yield return AdvancedLogicValue.Npc(reference);
            yield break;
        }

        if (operation is "PROPSBYTYPE" or "PROPSBYUID" or "PROPSBYTAG")
        {
            foreach (var pair in CustomPropEditorController.RuntimeProps)
            {
                var (transform, prop) = (pair.Key, pair.Value);
                if (transform == null || transform.gameObject.scene.handle != scene) continue;
                var match = operation switch
                {
                    "PROPSBYTYPE" => string.Equals(prop.TypeId, term, StringComparison.OrdinalIgnoreCase),
                    "PROPSBYUID" => string.Equals(prop.Uid, term, StringComparison.OrdinalIgnoreCase),
                    _ => HasTag(transform, term)
                };
                if (match && CaptureEntity(transform).Entity is AdvancedLogicEntityRef reference)
                    yield return AdvancedLogicValue.Prop(reference);
            }
            foreach (var screen in MapInfoScreens.Screens)
            {
                var root = screen.Root;
                if (root == null || screen.Label == null || root.gameObject.scene.handle != scene) continue;
                var match = operation switch
                {
                    "PROPSBYTYPE" => string.Equals(MapInfoScreens.Path, term, StringComparison.OrdinalIgnoreCase),
                    "PROPSBYUID" => term.Length != 0 && string.Equals(screen.Uid, term, StringComparison.OrdinalIgnoreCase),
                    _ => HasTag(root, term)
                };
                if (match && CaptureEntity(root).Entity is AdvancedLogicEntityRef reference)
                    yield return AdvancedLogicValue.Prop(reference);
            }
            yield break;
        }

        if (operation == "ENTITIESBYTAG")
        {
            foreach (var pair in entityTags)
                if (pair.Value.Contains(term) && TryEntity(pair.Key, out var entity) && entity is not Transform)
                    yield return new AdvancedLogicValue(new AdvancedLogicEntityRef(map, pair.Key));
            yield break;
        }

        foreach (var body in LogicTickService.SceneBodies)
            if (MatchesEntity(operation, body, term) && CaptureEntity(body) is var target && target.Entity.HasValue)
                yield return target;

        var replication = WorldReplication.Instance;
        IEnumerable<Rigidbody2D> rigidbodies = MultiplayerSession.IsActive && replication != null
            ? replication.bodies.ids.Keys : LogicTickService.SceneRigidbodies;
        foreach (var body in rigidbodies)
            if (MatchesEntity(operation, body, term) && body.GetComponentInParent<BodyScript>() == null
                && CaptureEntity(body) is var target && target.Entity.HasValue)
                yield return target;
    }

    private bool MatchesEntity(string operation, Component entity, string term) =>
        entity != null && entity.gameObject.scene.handle == scene && operation switch
        {
            "ALLENTITIES" => true,
            "ENTITIESBYTYPE" => string.Equals(EntityType(entity), term, StringComparison.OrdinalIgnoreCase),
            _ => false
        };

    public IEnumerable<AdvancedLogicValue> FilterTargets(string operation, AdvancedLogicCollection source,
        AdvancedLogicValue filter, AdvancedLogicValue area)
    {
        if (!source.IsArray || source.Count > 1024)
            throw new InvalidOperationException("Query Filter accepts an array with up to 1024 entries.");
        var term = filter.Type == AdvancedLogicType.String ? filter.String : "";
        var center = filter.Type == AdvancedLogicType.Vector2 ? filter.Vector : default;
        var state = term.ToUpperInvariant();
        var radius = 0d;
        var extent = Vector2.zero;
        if (operation is "WITHINRADIUS" or "WITHINBOX") RequireVector(center, 100000);
        if (operation == "WITHINRADIUS")
        {
            radius = area.Number;
            if (!(radius > 0 && radius <= 10000)) throw new InvalidOperationException("Invalid filter radius.");
        }
        if (operation == "WITHINBOX")
        {
            extent = area.Vector * 0.5f;
            RequireVector(extent, 5000);
            if (extent.x <= 0 || extent.y <= 0) throw new InvalidOperationException("Filter box dimensions must be positive.");
        }
        if (operation == "STATE" && state is not ("ALIVE" or "DEAD" or "CONSCIOUS" or "UNCONSCIOUS" or "ENABLED" or "DISABLED"))
            throw new InvalidOperationException("Invalid object state filter.");
        if (operation == "OWNEDBY" && (!filter.Player.HasValue || !IsValid(filter)))
            throw new InvalidOperationException("OwnedBy requires a current player reference.");
        var ownerBody = operation == "OWNEDBY" ? FindEntity(filter) as BodyScript : null;

        for (var index = 0; index < source.Count; index++)
        {
            var candidate = source.GetArrayItem(index);
            if (FindEntity(candidate) is not Component entity) continue;
            var body = entity as BodyScript;
            var delta = operation is "WITHINRADIUS" or "WITHINBOX"
                ? (body == null ? (Vector2)entity.transform.position : Position(candidate, body)) - center : default;
            var match = operation switch
            {
                "TYPE" => string.Equals(EntityType(entity), term, StringComparison.OrdinalIgnoreCase),
                "TAG" => HasTag(entity, term),
                "TEAM" when body != null => string.Equals(GetProperty("TEAM", candidate).String, term, StringComparison.Ordinal),
                "STATE" => state switch
                {
                    "ALIVE" => body != null && body.isAlive,
                    "DEAD" => body != null && !body.isAlive,
                    "CONSCIOUS" => body != null && body.IsConsc(),
                    "UNCONSCIOUS" => body != null && body.isAlive && !body.IsConsc(),
                    "ENABLED" => entity.gameObject.activeSelf,
                    _ => !entity.gameObject.activeSelf
                },
                "WITHINRADIUS" => delta.sqrMagnitude <= radius * radius,
                "WITHINBOX" => Mathf.Abs(delta.x) <= extent.x && Mathf.Abs(delta.y) <= extent.y,
                "OWNEDBY" => candidate.Equals(filter) || ownerBody != null
                    && (body == ownerBody || entity is VehicleBase vehicle && vehicle.occupant == ownerBody),
                _ => false
            };
            if (match) yield return candidate;
        }
    }

    private AdvancedLogicValue GetEntityPresentationProperty(string property, Component entity)
    {
        switch (property)
        {
            case "OBJECTTYPE": return new AdvancedLogicValue(EntityType(entity));
            case "ENABLED": return new AdvancedLogicValue(entity is BodyScript { isPlayer: false } npc
                ? NpcReplication.NpcRoot(npc).activeSelf : entity.gameObject.activeSelf);
            case "SCALE": return new AdvancedLogicValue((double)entity.transform.localScale.x);
            case "UID" when entity is Transform transform && CustomPropEditorController.RuntimeProps.TryGetValue(transform, out var prop):
                return new AdvancedLogicValue(prop.Uid);
            case "UID" when MapInfoScreens.TryGet(entity, out var screen):
                return new AdvancedLogicValue(screen.Uid);
            case "MESSAGETEXT" when entity.GetComponent<MessageRuntime>() is MessageRuntime message:
                return new AdvancedLogicValue(message.RuntimeText);
            case "INFOSCREENTEXT" when MapInfoScreens.TryGet(entity, out var screen) && screen.Label != null:
                return new AdvancedLogicValue(screen.Label.text ?? "");
            case "VISIBLE":
                var renderer = entity.GetComponentInChildren<Renderer>();
                return new AdvancedLogicValue(renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy);
            case "COLLISIONENABLED":
                var collider = entity.GetComponentInChildren<Collider2D>();
                return new AdvancedLogicValue(collider != null && collider.isActiveAndEnabled);
            case "COLOR":
            case "OPACITY":
                var sprite = entity.GetComponentInChildren<SpriteRenderer>();
                if (sprite != null)
                    return property == "COLOR" ? new AdvancedLogicValue(sprite.color) : new AdvancedLogicValue((double)sprite.color.a);
                break;
        }
        throw new InvalidOperationException("The selected entity does not expose this property.");
    }

    private string EntityType(Component entity)
    {
        if (entity is Transform transform && CustomPropEditorController.RuntimeProps.TryGetValue(transform, out var prop))
            return prop.TypeId;
        if (MapInfoScreens.TryGet(entity, out _)) return MapInfoScreens.Path;
        var spawned = entity.GetComponentInParent<AdvancedSpawnedObject>();
        return spawned != null && spawned.Entity == entity ? spawned.Prefab.name : entity.GetType().Name;
    }

    private bool HasTag(Component entity, string tag) =>
        idsByInstance.TryGetValue(entity.GetInstanceID(), out var id)
        && TryEntity(id, out var stored) && stored == entity
        && entityTags.TryGetValue(id, out var tags) && tags.Contains(tag);

    public IEnumerable<AdvancedLogicValue> QueryTags(AdvancedLogicValue target)
    {
        var entity = ResolveEntity(target);
        if (!idsByInstance.TryGetValue(entity.GetInstanceID(), out var id)
            || !TryEntity(id, out var stored) || stored != entity || !entityTags.TryGetValue(id, out var tags)) yield break;
        foreach (var tag in tags) yield return new AdvancedLogicValue(tag);
    }

    public void SetEntityTag(AdvancedLogicValue target, string tag, bool add)
    {
        var entity = ResolveEntity(target);
        if (tag.Length is 0 or > 64 || tag.Any(char.IsControl))
            throw new InvalidOperationException("Tags require 1 to 64 printable characters.");
        if (CaptureEntity(entity).Entity is not AdvancedLogicEntityRef reference)
            throw new InvalidOperationException("The entity registry is full.");

        if (!add)
        {
            if (entityTags.TryGetValue(reference.Id, out var existing) && existing.Remove(tag) && existing.Count == 0)
                entityTags.Remove(reference.Id);
            return;
        }
        if (!entityTags.TryGetValue(reference.Id, out var tags))
            entityTags.Add(reference.Id, tags = new HashSet<string>(StringComparer.Ordinal));
        if (tags.Count >= 16 && !tags.Contains(tag))
            throw new InvalidOperationException("The entity already has 16 tags.");
        tags.Add(tag);
    }

    public double ChangeEntityHealth(AdvancedLogicValue target, double amount, bool heal)
    {
        var health = (float)amount;
        if (!AdvancedLogicPlayerActions.IsHealthAmount(health))
            throw new InvalidOperationException("The health amount must be positive and within the supported range.");
        var entity = ResolveEntity(target);
        if (entity is BodyScript body)
        {
            if (!body.isAlive || !NpcReplication.IsNpc(body, PlayerScript.player?.bodyScript)
                || !HasNpcAuthority(body))
                throw new InvalidOperationException("Use Player Action for a player or select a living NPC under host control.");
            var before = body.health;
            if (heal)
            {
                if (body.health < body.maxHealth) body.health = Mathf.Min(body.maxHealth, body.health + health);
                return body.health - before;
            }
            body.health -= health;
            body.Damaged();
            return before - body.health;
        }
        if (entity is not Rigidbody2D rigidbody)
            throw new InvalidOperationException("This entity does not expose the requested health action.");
        EnsurePhysicsAuthority(entity, rigidbody);
        var world = MultiplayerSession.IsActive ? WorldReplication.Instance : null;
        var crate = world != null ? world.bodies.BodyLayoutFor(rigidbody).Crate : entity.GetComponentInParent<CrateScript>();
        if (crate == null || crate.health <= 0)
            throw new InvalidOperationException("This action requires an intact crate.");
        var previous = crate.health;
        var limit = AdvancedPlayerActionPacket.MaxHealthAmount;
        if (heal)
        {
            if (previous >= limit) return 0;
            crate.health = Mathf.Min(limit, previous + health);
        }
        else crate.Damage(health);

        var current = crate == null ? 0f : Mathf.Max(0, crate.health);
        if (world != null && previous != current)
        {
            if (current > 0) world.bodies.RecordCrateHealth(rigidbody, Mathf.Min(limit, current));
            world.RefreshBodySnapshot(rigidbody);
        }
        return heal ? current - previous : previous - current;
    }

    public void ApplyProp(string operation, AdvancedLogicValue target, AdvancedLogicValue argument)
    {
        if (target.Type != AdvancedLogicType.PropRef || ResolveEntity(target) is not Transform transform
            || !CustomPropEditorController.RuntimeProps.TryGetValue(transform, out var prop))
            throw new InvalidOperationException("Expected a current custom prop reference.");
        if (prop.TypeId.StartsWith("MP/AdvancedLogic/", StringComparison.Ordinal))
            throw new InvalidOperationException("Prop Action is available for legacy custom props.");
        switch (operation)
        {
            case "SETENABLED":
                transform.gameObject.SetActive(argument.Boolean);
                break;
            case "ACTIVATE":
                var id = argument.Integer;
                if (id < 0 || !transform.gameObject.activeInHierarchy || !transform.CompareTag("Activateable"))
                    throw new InvalidOperationException("Expected an active legacy prop and a nonnegative Activation ID.");
                transform.gameObject.SendMessage("Activate", id, SendMessageOptions.DontRequireReceiver);
                break;
            case "SETMESSAGE":
                var message = transform.GetComponent<MessageRuntime>();
                if (message == null) throw new InvalidOperationException("SetMessage requires a Message prop.");
                message.RuntimeText = argument.String;
                break;
        }
    }
}
