using UnityEngine;

[Serializable]
internal sealed class PlayerDetectorData
{
    public int outAdd = -1;
    public int outRemove = -1;
    public string team = "";
    public int mode;
    public int targets;
    public string advancedId = "";
}

internal sealed class PlayerDetectorDefinition : CustomPropAreaDefinition<PlayerDetectorData>
{
    private CustomPropField[] fields;
    public override string TypeId => "MP/PlayerDetector";
    public override string DisplayName => "Detector";
    public override string Description => "Mode X: 0 = pulse for each entry/exit; 1 = first entry/last exit; 2 = Out Enter HIGH while occupied, Out Leave HIGH while empty. Mode Y: 0 = players, 1 = NPCs, 2 = both. Append @ID to Mode Y to publish Advanced Logic events. Empty team = everyone.";
    public override CustomPropCategory EditorCategory => CustomPropCategory.Trigger;
    public override Sprite Icon => NoPvpZoneDefinition.Template.sprite;
    public override CustomPropField[] Fields => fields ??= new[]
    {
        Integer("Out Enter", "Activation ID; -1 = disabled", value => value.outAdd, (value, number) => value.outAdd = number, -1),
        Integer("Out Leave", "Activation ID; -1 = disabled", value => value.outRemove, (value, number) => value.outRemove = number, -1),
        Text("Team", "Empty = everyone; ID, color or name", value => value.team, (value, text) => value.team = text.Trim()),
        IntegerChoice("Mode", "0 = each; 1 = first/last; 2 = HIGH", value => value.mode,
            (value, number) => value.mode = Mathf.Clamp(number, 0, 2), "Each entry or exit", "First entry or last exit", "High while occupied or empty"),
        TargetsField()
    };

    private static CustomPropField TargetsField()
    {
        var field = Text("Targets", "0 = players, 1 = NPCs, 2 = both. Example: 0 @12",
            data => TargetValue(data, data.targets), SetTargets);
        field.ChoiceSource = value =>
        {
            var data = (PlayerDetectorData)value;
            return [("0 · Players", TargetValue(data, 0)), ("1 · NPCs", TargetValue(data, 1)), ("2 · Both", TargetValue(data, 2))];
        };
        return field;
    }

    private static string TargetValue(PlayerDetectorData data, int targets) =>
        string.IsNullOrEmpty(data.advancedId) ? targets.ToString() : $"{targets} @{data.advancedId}";

    private static void SetTargets(PlayerDetectorData data, string text)
    {
        var parts = text.Split('@');
        if (parts.Length > 2 || !int.TryParse(parts[0].Trim(), out var number)) return;
        if (parts.Length == 2 && (!int.TryParse(parts[1].Trim(), out var id) || id < 0)) return;
        data.targets = Mathf.Clamp(number, 0, 2);
        data.advancedId = parts.Length == 2 ? parts[1].Trim() : "";
    }

    public override void ConfigureEditorRenderer(SpriteRenderer renderer)
    {
        var template = NoPvpZoneDefinition.Template;
        renderer.sharedMaterial = template.sharedMaterial;
        renderer.color = new Color(1f, 0.55f, 0.15f, template.color.a);
    }

    public override void CreateRuntime(GameObject gameObject, PlayerDetectorData data, Vector2 size) =>
        gameObject.AddComponent<PlayerDetectorRuntime>().Configure(data, size);
}

internal sealed class PlayerDetectorRuntime : LogicRuntimeBase
{
    private PlayerDetectorData data;
    private Vector2 size;
    private HashSet<(ushort Peer, BodyScript? Npc)> inside = new();
    private HashSet<(ushort Peer, BodyScript? Npc)> current = new();
    private AdvancedLogicRuntime? advanced;
    private AdvancedLogicUnityWorld? world;
    private int detectorId;
    private Dictionary<AdvancedLogicValue, AdvancedLogicValue>? advancedInside;
    private Dictionary<AdvancedLogicValue, AdvancedLogicValue>? advancedCurrent;

    internal void Configure(PlayerDetectorData value, Vector2 dimensions)
    {
        data = value;
        size = CustomPropInstance.NormalizeSize(dimensions);
        if (!LogicTickService.CanSimulate || !int.TryParse(data.advancedId, out detectorId) || detectorId < 0) return;
        var runtime = LogicTickService.Advanced;
        if (!runtime.RegisterDetector(detectorId))
        {
            runtime.ReportConfiguration(gameObject.name, $"Conflicting Detector ID {detectorId}.", "PlayerDetector");
            return;
        }
        advanced = runtime;
        world = runtime.GameWorld as AdvancedLogicUnityWorld;
        advancedInside = new Dictionary<AdvancedLogicValue, AdvancedLogicValue>();
        advancedCurrent = new Dictionary<AdvancedLogicValue, AdvancedLogicValue>();
    }

    protected override void OnDestroy()
    {
        advanced?.UnregisterDetector(detectorId);
        base.OnDestroy();
    }

    public override void LogicEvaluate()
    {
        if (data == null || !LogicTickService.CanSimulate)
            return;
        
        current.Clear();
        advancedCurrent?.Clear();
        var localBody = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;
        if (data.targets != 1)
        {
            CheckBody(localBody, MultiplayerSession.LocalPeerId);
            if (MultiplayerSession.IsActive)
                foreach (var pair in NetworkAvatarManager.replicas)
                    if (pair.Value != null && MultiplayerSession.HasPeer(pair.Key))
                        CheckBody(pair.Value.remoteBody, pair.Key);
        }
        if (data.targets is 1 or 2)
        {
            foreach (var body in LogicTickService.SceneBodies)
                CheckBody(body, null, localBody);
            foreach (var body in MultiplayerGameManagerFocusPatch.DistanceDisabledNpcBodies())
                CheckBody(body, null, localBody, distanceDisabled: true);
        }

        PublishAdvancedTransitions();

        switch (data.mode)
        {
            case 2:
                LogicTickService.OutputHigh(current.Count > 0 ? data.outAdd : data.outRemove);
                break;
            case 0:
            {
                foreach (var unused in inside.Where(occupant => !current.Contains(occupant))) Emit(false);
                foreach (var unused in current.Where(occupant => !inside.Contains(occupant))) Emit(true);
                break;
            }
            default:
            {
                if (inside.Count == 0 && current.Count > 0) Emit(true);
                if (inside.Count > 0 && current.Count == 0) Emit(false);
                break;
            }
        }
        
        (inside, current) = (current, inside);
    }

    private void CheckBody(BodyScript? body, ushort? peer, BodyScript? localBody = null, bool distanceDisabled = false)
    {
        if (body == null || !body.isAlive || (!distanceDisabled && !body.gameObject.activeInHierarchy))
            return;
       
        var point = transform.InverseTransformPoint(body.transform.position);
        if (!(Mathf.Abs(point.x) <= size.x * 0.5f && Mathf.Abs(point.y) <= size.y * 0.5f))
            return;
            
        if (!peer.HasValue && !NpcReplication.IsNpc(body, localBody))
            return;
            
        if (!string.IsNullOrWhiteSpace(data.team) && !(peer.HasValue && TeamSystem.Enabled
                ? TeamSystem.MatchesSpawnTeam(peer.Value, data.team)
                : string.Equals(body.team, data.team.Trim(), StringComparison.Ordinal)))
            return;

        current.Add(peer.HasValue ? (peer.Value, null) : ((ushort)0, body));
        if (advancedCurrent == null || world == null) return;
        var entity = world.CaptureEntity(body);
        var identity = peer is ushort peerId ? world.CapturePlayer(peerId, body) : entity;
        if (identity.Type != AdvancedLogicType.Null) advancedCurrent[identity] = entity;
    }

    private void PublishAdvancedTransitions()
    {
        if (advanced == null || advancedInside == null || advancedCurrent == null) return;
        var count = advancedCurrent.Count;
        advanced.UpdateDetector(detectorId, count);
        foreach (var occupant in advancedInside)
            if (!advancedCurrent.ContainsKey(occupant.Key))
                advanced.QueueDetectorEvent(detectorId, false, occupant.Key.Player.HasValue ? occupant.Key : default, occupant.Value, count);
        foreach (var occupant in advancedCurrent)
            if (!advancedInside.ContainsKey(occupant.Key))
                advanced.QueueDetectorEvent(detectorId, true, occupant.Key.Player.HasValue ? occupant.Key : default, occupant.Value, count);
        (advancedInside, advancedCurrent) = (advancedCurrent, advancedInside);
    }

    private void Emit(bool added)
    {
        var id = added ? data.outAdd : data.outRemove;
        if (id < 0)
            return;
        
        foreach (var target in GameObject.FindGameObjectsWithTag("Activateable"))
            target.Let( it => it.SendMessage("Activate", id, SendMessageOptions.DontRequireReceiver));
    }
}