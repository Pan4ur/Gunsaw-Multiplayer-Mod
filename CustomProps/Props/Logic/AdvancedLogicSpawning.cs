using UnityEngine;

internal sealed class AdvancedSpawnedObject : MonoBehaviour
{
    internal const int MaxPerMap = 256;
    internal GameObject Prefab = null!;
    internal Component Entity = null!;
    internal bool IsNpc;
    internal long SpawnId;
}

internal sealed partial class AdvancedLogicUnityWorld
{
    private readonly Dictionary<AdvancedLogicNode, GameObject> spawnPrefabs = new();
    private readonly Dictionary<Component, AdvancedSpawnedObject> spawnedObjects = new();
    private int spawnCount;

    public AdvancedLogicValue Spawn(AdvancedLogicNode template, Vector2 position)
    {
        CheckSpawn(position);
        var npc = template.Operation == "NPC";
        if (!spawnPrefabs.TryGetValue(template, out var prefab) || prefab == null)
        {
            if (!npc && !WorldCratePrefabIds.IsVanilla(template.Prefab!))
                throw new InvalidOperationException("Crate templates require a built-in replicated prefab name.");
            prefab = npc ? NpcSpawnerRuntime.SelectNpcPrefab(template.Prefab!)
                : WorldReplication.FindRuntimeCratePrefab(template.Prefab!);
            if (prefab == null)
                throw new InvalidOperationException($"Template {template.TemplateId} has no supported prefab.");
            spawnPrefabs[template] = prefab;
        }
        return SpawnPrefab(prefab, npc, position, 0, template.SpawnTeam);
    }

    public AdvancedLogicValue Clone(AdvancedLogicValue target, Vector2 position)
    {
        CheckSpawn(position);
        var source = GetSpawned(target);
        var team = source.Entity is BodyScript body ? body.team : "";
        return SpawnPrefab(source.Prefab, source.IsNpc, position, source.transform.eulerAngles.z, team);
    }

    public void DestroySpawned(AdvancedLogicValue target)
    {
        var spawned = GetSpawned(target);
        if (MultiplayerSession.IsActive && (!MultiplayerSession.IsHost || WorldReplication.Instance == null))
            throw new InvalidOperationException("The host world is unavailable.");
        if (!spawned.IsNpc && MultiplayerSession.IsActive)
            WorldReplication.Instance.RemoveAdvancedCrate((Rigidbody2D)spawned.Entity);
        else if (spawned.IsNpc && NpcReplication.Instance != null)
            NpcReplication.Instance.RemoveAdvancedNpc((BodyScript)spawned.Entity);
        spawnedObjects.Remove(spawned.Entity);
        var instance = spawned.Entity.GetInstanceID();
        if (idsByInstance.TryGetValue(instance, out var id))
        {
            idsByInstance.Remove(instance);
            bodies.Remove(id);
            entityTags.Remove(id);
        }
        spawned.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(spawned.gameObject);
    }

    private AdvancedSpawnedObject GetSpawned(AdvancedLogicValue target)
    {
        var entity = ResolveEntity(target);
        if (!spawnedObjects.TryGetValue(entity, out var spawned) || spawned == null)
            throw new InvalidOperationException("Expected an object created by an Advanced Logic template.");
        return spawned;
    }

    private void CheckSpawn(Vector2 position)
    {
        RequireVector(position, 100000);
        if (spawnCount >= AdvancedSpawnedObject.MaxPerMap || bodies.Count >= MaxEntities)
            throw new InvalidOperationException("The map spawn or entity limit has been reached.");
        if (MultiplayerSession.IsActive && (!MultiplayerSession.IsHost || WorldReplication.Instance == null))
            throw new InvalidOperationException("The host world is unavailable.");
    }

    private AdvancedLogicValue SpawnPrefab(GameObject prefab, bool npc, Vector2 position, float angle, string? team)
    {
        if (npc && MultiplayerSession.IsActive && MultiplayerSession.NoNpcs)
            throw new InvalidOperationException("The lobby has NPCs disabled.");
        var root = UnityEngine.Object.Instantiate(prefab, position, Quaternion.Euler(0, 0, angle));
        var component = npc ? (Component?)root.GetComponentInChildren<BodyScript>(true) : root.GetComponentInChildren<Rigidbody2D>(true);
        if (component == null || !root.activeSelf || (!npc && root.GetComponentsInChildren<Rigidbody2D>(true).Length != 1))
        {
            UnityEngine.Object.Destroy(root);
            throw new InvalidOperationException("Template requires an active NPC or single-body crate.");
        }
        var spawned = root.AddComponent<AdvancedSpawnedObject>();
        spawned.Prefab = prefab;
        spawned.Entity = component;
        spawned.IsNpc = npc;
        spawned.SpawnId = ++spawnCount;
        if (component is BodyScript character)
        {
            if (!string.IsNullOrEmpty(team)) character.team = team!;
            if (NpcReplication.Instance != null) NpcReplication.Instance.RegisterBody(character);
        }
        else if (MultiplayerSession.IsActive)
        {
            root.AddComponent<RuntimeSpawnedCrate>();
            WorldReplication.Instance.bodies.RegisterRuntimeWorldBodies(root);
            if (!WorldReplication.Instance.bodies.ids.ContainsKey((Rigidbody2D)component))
            {
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
                throw new InvalidOperationException("The crate could not be registered for replication.");
            }
        }
        spawnedObjects.Add(component, spawned);
        return CaptureEntity(component);
    }
}
