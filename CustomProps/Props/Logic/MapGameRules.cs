using System.Globalization;
using System.Reflection;
using UnityEngine;

[Serializable]
internal sealed class MapGameRuleData
{
    public string rule = "Pvp";
    public string value = "true";
}

[Serializable]
internal sealed class CustomGameModeData
{
    public string disableAutoRestart = "true";
    public string disableGunGame = "true";
    public string disablePropHunt = "true";
    public string disableDefaultScoring = "false";
    public string disableDefaultWinConditions = "false";
}

internal sealed class MapGameRuleDefinition : CustomPropDefinition<MapGameRuleData>
{
    public override string TypeId => "MP/GameRule";
    public override string DisplayName => "Game Rule";
    public override CustomPropCategory EditorCategory => CustomPropCategory.AdvancedLogic;
    public override string Description => "Applies a permitted lobby rule for the lifetime of the map.";
    public override UnityEngine.Sprite Icon => LogicPropIcon.Get("advanced-gamerule");
    public override CustomPropField[] Fields { get; } =
    [
        RuleField(),
        Text("Value", "Rule value, or x,y for GlobalGravity", data => data.value, (data, value) => data.value = value)
    ];
    private static CustomPropField RuleField()
    {
        const string choices = MapGameRules.RuleNames + ", RoundTime, GlobalGravity, WeaponPickupEnabled, FriendlyFire, DefaultScoring, DefaultWinConditions";
        var field = Text("Rule", choices, data => data.rule, (data, value) => data.rule = value);
        field.Choices = CustomPropField.NamedChoices(choices.Split(',').Select(choice => choice.Trim())).ToArray();
        return field;
    }

    public override void CreateRuntime(UnityEngine.GameObject gameObject, MapGameRuleData data) { }
}

internal sealed class CustomGameModeDefinition : CustomPropDefinition<CustomGameModeData>
{
    public override string TypeId => "MP/CustomGameMode";
    public override string DisplayName => "Custom Game Mode";
    public override CustomPropCategory EditorCategory => CustomPropCategory.AdvancedLogic;
    public override string Description => "Lets the map disable standard modes and win conditions with host permission.";
    public override UnityEngine.Sprite Icon => LogicPropIcon.Get("advanced-customgamemode");
    public override CustomPropField[] Fields { get; } =
    [
        Toggle("Disable Auto Restart", data => data.disableAutoRestart, (data, value) => data.disableAutoRestart = value),
        Toggle("Disable Gun Game", data => data.disableGunGame, (data, value) => data.disableGunGame = value),
        Toggle("Disable Prop Hunt", data => data.disablePropHunt, (data, value) => data.disablePropHunt = value),
        Toggle("Disable Scoring", data => data.disableDefaultScoring, (data, value) => data.disableDefaultScoring = value),
        Toggle("Disable Win Conditions", data => data.disableDefaultWinConditions, (data, value) => data.disableDefaultWinConditions = value)
    ];
    private static CustomPropField Toggle(string label, Func<CustomGameModeData, string> read, Action<CustomGameModeData, string> write)
    {
        var field = Text(label, "true or false", read, write);
        field.Choices = [("Off", "false"), ("On", "true")];
        return field;
    }

    public override void CreateRuntime(UnityEngine.GameObject gameObject, CustomGameModeData data) { }
}

internal static class MapGameRules
{
    internal const string RuleNames = "Pvp, CanGrab, GrabOnlyUnconscious, AllowRespawn, RespawnTime, AutoRestart, PlayerCollisions, AllowSwap, AllowScaleChanging, AllowObserver, StartingWeapon, RespawnWeapon, StartingAmmo, RespawnAmmo, NumberOfLives";
    private static readonly Dictionary<string, FieldInfo> fields = RuleNames.Split(',').Select(name => name.Trim())
        .ToDictionary(name => name, name => typeof(LobbySettings).GetField(name)!, StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<FieldInfo, object> overrides = new();
    private static CustomGameModeData? mode;
    private static int scene = int.MinValue;
    private static Vector2? gravity;
    private static Vector2? gravityBefore;
    internal static int RoundTime { get; private set; }
    internal static bool? WeaponPickupEnabled { get; private set; }
    private static bool? friendlyFire;
    private static bool? defaultScoring;
    private static bool? defaultWinConditions;
    internal static bool FriendlyFire => friendlyFire == true;
    internal static bool DefaultScoring => defaultScoring != false && !IsDisabled(mode?.disableDefaultScoring);
    internal static bool DefaultWinConditions => defaultWinConditions != false && !IsDisabled(mode?.disableDefaultWinConditions);

    private static bool IsDisabled(string? setting) => bool.TryParse(setting, out var value) && value;

    internal static void Load(int handle, IEnumerable<CustomPropInstance> instances)
    {
        Clear();
        if (!MultiplayerSession.IsHost || GunsawMultiplayerPlugin.Instance?.AllowsMapGameRules != true) return;
        foreach (var instance in instances)
        {
            if (instance.Data is CustomGameModeData configuration)
            {
                if (mode == null) mode = configuration;
                else GunsawMultiplayerPlugin.LogInfo("Ignoring duplicate Custom Game Mode prop.");
            }
            if (instance.Data is not MapGameRuleData rule) continue;
            var name = rule.rule?.Trim().ToUpperInvariant();
            if (SetMapFlag(name, rule.value)) continue;
            if (name == "ROUNDTIME"
                && int.TryParse(rule.value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
                && seconds <= 3600) RoundTime = seconds;
            else if (name == "GLOBALGRAVITY"
                && TryParseGravity(rule.value, out var vector)) gravity = vector;
            else if (TryParse(rule, out var field, out var value)) overrides[field] = value;
            else GunsawMultiplayerPlugin.LogInfo("Ignoring invalid map game rule " + rule.rule);
        }
        if (!HasSettings && RoundTime == 0 && !gravity.HasValue) return;
        scene = handle;
        if (HasSettings) MultiplayerSession.RefreshMapGameRules();
    }

    private static bool HasSettings => mode != null || overrides.Count != 0 || WeaponPickupEnabled.HasValue
        || friendlyFire.HasValue || defaultScoring.HasValue || defaultWinConditions.HasValue;

    private static bool SetMapFlag(string? name, string? value)
    {
        if (!bool.TryParse(value, out var enabled)) return false;
        switch (name)
        {
            case "WEAPONPICKUPENABLED": WeaponPickupEnabled = enabled; return true;
            case "FRIENDLYFIRE": friendlyFire = enabled; return true;
            case "DEFAULTSCORING": defaultScoring = enabled; return true;
            case "DEFAULTWINCONDITIONS": defaultWinConditions = enabled; return true;
            default: return false;
        }
    }

    private static bool TryParseGravity(string? value, out Vector2 vector)
    {
        vector = default;
        var axes = value?.Split(',');
        if (axes?.Length != 2 || !float.TryParse(axes[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !float.TryParse(axes[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            || !(x is >= -100 and <= 100 && y is >= -100 and <= 100)) return false;
        vector = new Vector2(x, y);
        return true;
    }

    internal static void ApplyGravity(int handle)
    {
        if (scene != handle || !gravity.HasValue) return;
        gravityBefore ??= Physics2D.gravity;
        Physics2D.gravity = gravity.Value;
    }

    private static bool TryParse(MapGameRuleData rule, out FieldInfo field, out object value)
    {
        value = false;
        if (!fields.TryGetValue(rule.rule?.Trim() ?? "", out var selected))
        {
            field = null!;
            return false;
        }
        field = selected;
        var text = rule.value?.Trim() ?? "";
        if (field.FieldType == typeof(bool))
        {
            if (!bool.TryParse(text, out var flag)) return false;
            value = flag;
            return true;
        }
        if (field.Name is nameof(LobbySettings.RespawnTime) or nameof(LobbySettings.NumberOfLives))
        {
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number > (field.Name == nameof(LobbySettings.RespawnTime) ? 3600 : ushort.MaxValue)) return false;
        }
        else if (text.Length is 0 or > 120 || text.Any(char.IsControl)) return false;
        value = text;
        return true;
    }

    internal static LobbySettings Effective(LobbySettings baseline)
    {
        if (mode == null && overrides.Count == 0) return baseline;
        var settings = baseline.Clone();
        foreach (var entry in overrides) entry.Key.SetValue(settings, entry.Value);
        if (mode != null)
        {
            if (bool.TryParse(mode.disableAutoRestart, out var disableAutoRestart) && disableAutoRestart) settings.AutoRestart = false;
            if (bool.TryParse(mode.disableGunGame, out var disableGunGame) && disableGunGame) settings.GunGame = false;
            if (bool.TryParse(mode.disablePropHunt, out var disablePropHunt) && disablePropHunt) settings.PropHunt = false;
        }
        return settings;
    }

    internal static void ObserveScene(int handle)
    {
        if (scene != int.MinValue && (scene != handle || !MultiplayerSession.IsHost
            || GunsawMultiplayerPlugin.Instance?.AllowsMapGameRules != true)) Clear();
        else ApplyGravity(handle);
    }

    private static void Clear()
    {
        var applied = HasSettings;
        if (gravityBefore is Vector2 baseline && gravity is Vector2 appliedGravity && Physics2D.gravity == appliedGravity)
            Physics2D.gravity = baseline;
        gravity = gravityBefore = null;
        RoundTime = 0;
        WeaponPickupEnabled = null;
        friendlyFire = defaultScoring = defaultWinConditions = null;
        scene = int.MinValue;
        overrides.Clear();
        mode = null;
        if (applied) MultiplayerSession.RefreshMapGameRules();
    }
}