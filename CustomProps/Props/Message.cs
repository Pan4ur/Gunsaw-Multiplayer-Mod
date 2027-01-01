using UnityEngine;

[Serializable]
internal sealed class MessageData
{
    public int activationId;
    public string message = "";
    public string recipient = "";
    public string display = "Chat";
    public float duration = 3;

    internal bool IsScreen => string.Equals(display, "Screen", StringComparison.OrdinalIgnoreCase);
}

internal sealed class MessageDefinition : CustomPropDefinition<MessageData>
{
    private CustomPropField[] fields;
    private CustomPropField[]? chatFields;
    public override string TypeId => "MP/Message";
    public override string DisplayName => "Message";
    public override string Description => "On activation, sends a system chat message or a timed screen message.";
    public override CustomPropCategory EditorCategory => CustomPropCategory.Trigger;
    public override Sprite Icon => EmbeddedSpriteLoader.Load("GunsawMultiplayer.CustomProps.Assets.message.png", 28f, new Vector2(0.5f, 0.15f));
    public override CustomPropField[] Fields => fields ??= new[]
    {
        Integer("Activation ID", "Input signal ID", value => value.activationId, (value, number) => value.activationId = number, 0),
        Text("Message", "System message text", value => value.message, (value, text) => value.message = text),
        DisplayField(),
        Text("Recipient", "Blank for all, exact player name, #peer ID, or team:NAME", value => value.recipient, (value, text) => value.recipient = text.Trim()),
        Float("Duration", "Screen seconds, 0.25–30", value => value.duration, (value, number) => value.duration = Mathf.Min(number, 30f), 0.25f)
    };

    internal CustomPropField[] DisplayedFields(MessageData data) =>
        data.IsScreen ? Fields : chatFields ??= Fields.Take(Fields.Length - 1).ToArray();

    private static CustomPropField DisplayField()
    {
        var field = Text("Display", "Chat or Screen", value => value.display, (value, text) =>
        {
            if (string.Equals(text, "Chat", StringComparison.OrdinalIgnoreCase)) value.display = "Chat";
            else if (string.Equals(text, "Screen", StringComparison.OrdinalIgnoreCase)) value.display = "Screen";
        });
        field.Choices = [("Chat", "Chat"), ("Screen", "Screen")];
        return field;
    }

    public override void CreateRuntime(GameObject gameObject, MessageData data) =>
        gameObject.AddComponent<MessageRuntime>().Configure(data);
}

internal sealed class MessageRuntime : MonoBehaviour, IActivationIdReceiver
{
    private MessageData data;
    private string? runtimeText;
    internal string RuntimeText { get => runtimeText ?? data.message; set => runtimeText = value; }
    public int ActivationId => data != null ? data.activationId : -1;

    internal void Configure(MessageData value)
    {
        data = value;
        if (data.IsScreen) LogicTickService.RegisterPresentation();
    }

    private void Activate(int id)
    {
        if (data == null || id != ActivationId || !LogicTickService.CanSimulate || string.IsNullOrWhiteSpace(RuntimeText))
            return;

        if (!string.IsNullOrWhiteSpace(data.display) && !data.IsScreen
            && !string.Equals(data.display, "Chat", StringComparison.OrdinalIgnoreCase)) return;
        var filtered = !string.IsNullOrWhiteSpace(data.recipient);
        if (!filtered && !data.IsScreen)
        {
            MultiplayerSession.BroadcastSystemChat(RuntimeText, richText: true);
            return;
        }
        var world = (AdvancedLogicUnityWorld)LogicTickService.Advanced.GameWorld!;
        var selector = data.recipient?.Trim() ?? "";
        var team = selector.StartsWith("team:", StringComparison.OrdinalIgnoreCase) ? selector.Substring(5).Trim() : null;
        var byPeer = selector.StartsWith("#", StringComparison.Ordinal);
        ushort.TryParse(byPeer ? selector.Substring(1) : "", out var peer);
        var targets = world.QueryPlayers(team == null ? "ALLPLAYERS" : "PLAYERSINTEAM", team);
        foreach (var target in targets)
        {
            if (target.Player is not AdvancedLogicPlayerRef player) continue;
            if (team == null && filtered && (byPeer
                ? (peer == 0 || player.Peer != peer)
                : !string.Equals(MultiplayerSession.PlayerName(player.Peer), selector, StringComparison.OrdinalIgnoreCase))) continue;
            if (data.IsScreen)
            {
                var seconds = data.duration is >= 0.25f and <= 30 ? data.duration : 3;
                LogicTickService.RegisterPresentation().ShowMessage(player, RuntimeText.Trim(), Color.white, seconds);
                continue;
            }
            foreach (var line in MultiplayerSession.FormatColorSystemChat(RuntimeText))
                if (player.Peer == MultiplayerSession.LocalPeerId) MultiplayerHud.AddSystemMessage(line);
                else if (ChatService.TryCreate(line, true, out var packet))
                    MultiplayerSession.Send(packet, player.Peer, targetSession: player.Session);
        }
    }
}
