using UnityEngine;

internal sealed class PaperNoteRuntime : MonoBehaviour
{
    private static PaperNoteRuntime? instance;
    private readonly List<(SpriteRenderer Prompt, LevelPart Part)> notes = [];
    private SpriteRenderer? shownPrompt;

    internal static void Attach(LevelLoader loader)
    {
        if (HeadlessLobbyService.IsHeadlessServer || loader.level?.parts == null) return;
        var parts = loader.level.parts.Where(part => part?.path == PaperNoteData.Path && PaperNoteData.Read(part.team).text?.Trim() is not (null or "" or "--")).ToArray();
        if (parts.Length == 0) return;

        instance = loader.gameObject.AddComponent<PaperNoteRuntime>();
        var icon = EmbeddedSpriteLoader.Load("GunsawMultiplayer.CustomProps.Assets.pickup-b.png", 28f, new Vector2(0.5f, 0.5f));
        foreach (var part in parts)
        {
            var prompt = new GameObject("Paper note prompt").AddComponent<SpriteRenderer>();
            prompt.transform.SetParent(loader.transform, false);
            prompt.transform.position = (Vector3)part.pos + Vector3.up * 0.85f;
            prompt.sprite = icon;
            prompt.sortingLayerName = "Foreground";
            prompt.sortingOrder = 999;
            prompt.enabled = false;
            instance.notes.Add((prompt, part));
        }
    }

    internal static bool CanOpen => instance != null && instance.isActiveAndEnabled && instance.Nearest().Part != null;

    private (SpriteRenderer? Prompt, LevelPart? Part) Nearest()
    {
        var body = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;
        if (body == null || !body.isAlive || (GameManager.main != null && GameManager.main.paused) ||
            MultiplayerHud.IsTyping || Controls.IsTextInputSelected || MultiplayerLobbyUi.IsOpenInGame ||
            ArsenalMenu.IsOpen || PaperNoteMenu.BlocksInput || LogicTickService.HudCapturesInput) return default;

        var position = (Vector2)body.transform.position;
        var distance = 2.5f * 2.5f;
        (SpriteRenderer? Prompt, LevelPart? Part) closest = default;
        foreach (var note in notes)
        {
            var squared = (note.Part.pos - position).sqrMagnitude;
            if (squared > distance) continue;
            closest = note;
            distance = squared;
        }
        return closest;
    }

    private void Update()
    {
        var (prompt, part) = Nearest();
        if (part != null && Input.GetKeyDown(KeyCode.B))
        {
            PaperNoteMenu.Open(PaperNoteData.Read(part.team), transform);
            if (PaperNoteMenu.BlocksInput) prompt = null;
        }
        if (prompt == shownPrompt) return;
        if (shownPrompt != null) shownPrompt.enabled = false;
        shownPrompt = prompt;
        if (shownPrompt != null) shownPrompt.enabled = true;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}