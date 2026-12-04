using UnityEngine;

internal static class AdvancedLogicSoundResources
{
    private static readonly Dictionary<uint, string> paths = LoadPaths();
    private static string[]? choices;

    internal static IEnumerable<string> Paths => choices ??= LoadChoices();

    internal static uint Resolve(string value)
    {
        var id = NetworkWireId.FromResourceName(value);
        if (paths.TryGetValue(id, out var path) && string.Equals(path, value, StringComparison.OrdinalIgnoreCase)
            && Resources.Load<AudioClip>(path) != null)
            return id | AdvancedPresentationPacket.SoundPath;

        var clip = NetworkAvatarManager.FindResourceSoundClip(id);
        if (clip != null && string.Equals(clip.name, value, StringComparison.OrdinalIgnoreCase)) return id;
        throw new InvalidOperationException("Choose a sound from the game resources.");
    }

    internal static AudioClip? Find(uint id) => (id & AdvancedPresentationPacket.SoundPath) == 0
        ? NetworkAvatarManager.FindResourceSoundClip(id)
        : paths.TryGetValue(id & NetworkWireId.ResourceIdMask, out var path) ? Resources.Load<AudioClip>(path) : null;

    private static string[] LoadChoices()
    {
        var available = paths.Values.Where(path => Resources.Load<AudioClip>(path) != null).ToArray();
        if (available.Length != 0) return available;

        NetworkAvatarManager.LoadPlayerSoundClips();
        return NetworkAvatarManager.playerSoundClips.Values.Where(clip => clip != null).Select(clip => clip.name).ToArray();
    }

    private static Dictionary<uint, string> LoadPaths()
    {
        var index = Path.Combine(Application.dataPath, "globalgamemanagers");
        if (!File.Exists(index))
            index = Path.Combine(Application.dataPath, "Resources", "Data", "globalgamemanagers");

        try
        {
            using var stream = File.OpenRead(index);
            return UnityResourcePaths.Read(stream, "sounds/").GroupBy(NetworkWireId.FromResourceName)
                .Where(group => group.Count() == 1)
                .ToDictionary(group => group.Key, group => group.Single());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            GunsawMultiplayerPlugin.LogInfo("Could not read the game sound paths: " + error.Message);
            return new Dictionary<uint, string>();
        }
    }
}
