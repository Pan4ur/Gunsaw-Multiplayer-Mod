using UnityEngine;

internal static class AdvancedLogicEffectResources
{
    private static Dictionary<uint, GameObject>? prefabs;

    private static Dictionary<uint, GameObject> Prefabs => prefabs ??= Resources.LoadAll<GameObject>("Spawnables")
        .Where(prefab => prefab != null && prefab.GetComponentInChildren<ParticleSystem>(true) != null
            && prefab.GetComponentsInChildren<Component>(true).All(component => component is Transform or ParticleSystem or ParticleSystemRenderer))
        .GroupBy(prefab => NetworkWireId.FromResourceName(prefab.name))
        .Where(group => group.Count() == 1)
        .ToDictionary(group => group.Key, group => group.Single());

    internal static IEnumerable<string> Names => Prefabs.Values.Select(prefab => prefab.name);

    internal static GameObject? Find(uint id) => Prefabs.TryGetValue(id, out var prefab) ? prefab : null;
}
