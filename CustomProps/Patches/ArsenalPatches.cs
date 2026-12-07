using HarmonyLib;

[HarmonyPatch(typeof(GameManager), nameof(GameManager.Pause))]
internal static class ArsenalPausePatch
{
    private static bool Prefix() => !ArsenalMenu.BlocksPause && !PaperNoteMenu.BlocksInput;
}
[HarmonyPatch(typeof(PlayerScript), "FixedUpdate")]
internal static class PaperNoteCursorPatch
{
    private static bool Prefix(PlayerScript __instance) =>
        !PaperNoteMenu.BlocksInput && (__instance != PlayerScript.player || !LogicTickService.HudCapturesInput);
}