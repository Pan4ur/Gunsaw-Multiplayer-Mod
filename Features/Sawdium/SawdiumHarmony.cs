using HarmonyLib;

namespace GunsawMultiplayer.Sawdium;

internal static class SawdiumHarmony
{
    public const string PluginGuid = GunsawMultiplayerPlugin.PluginGuid + ".performance";
    public static readonly Harmony Instance = new(PluginGuid);

    public static void Unpatch(Type patchType)
    {
        foreach (var original in Instance.GetPatchedMethods().ToArray())
        {
            var patches = Harmony.GetPatchInfo(original);
            if (patches == null)
                continue;

            var methods = patches.Prefixes.Concat(patches.Postfixes)
                .Concat(patches.Transpilers).Concat(patches.Finalizers)
                .Where(patch => patch.owner == PluginGuid && patch.PatchMethod.DeclaringType == patchType)
                .Select(patch => patch.PatchMethod).Distinct();
            foreach (var method in methods)
                Instance.Unpatch(original, method);
        }
    }
}
