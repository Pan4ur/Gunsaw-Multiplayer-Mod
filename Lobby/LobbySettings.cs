using System.Globalization;
using UnityEngine;

internal enum GunGameDeathMode : byte
{
    Reset,
    Rollback,
    None
}

[Serializable]
internal sealed class LobbySettings
{
    [LobbySetting("Password", "Password required to join new lobbies. Leave empty for an open lobby.", "--password")]
    public string Password = "";
    [LobbySetting("SawTuner", "Per-specie stat overrides.")]
    public string SawTuner = "";
    [LobbySetting("SawTunerPlayers", "Apply SawTuner overrides to players.")]
    public bool SawTunerPlayers = true;
    [LobbySetting("SawTunerNpcs", "Apply SawTuner overrides to NPCs.")]
    public bool SawTunerNpcs;
    [LobbySetting("Pvp", "Enable PvP in new lobbies.", "--pvp")]
    public bool Pvp;
    [LobbySetting("CanGrab", "Allow player grabbing in new lobbies.", "--can-grab")]
    public bool CanGrab = true;
    [LobbySetting("GrabOnlyUnconscious", "Limit grabbing to unconscious players in new lobbies.", "--grab-only-unconscious")]
    [LobbySettingVisibleWhen(nameof(CanGrab))]
    public bool GrabOnlyUnconscious = true;
    [LobbySetting("AllowRespawn", "Allow respawning in new lobbies.", "--allow-respawn")]
    public bool AllowRespawn = true;
    [LobbySetting("AutoRestart", "Restart the level after every player or team but one is eliminated.", "--auto-restart")]
    public bool AutoRestart;
    [LobbySetting("RespawnAtStart", "Respawn players at level start in new lobbies.", "--respawn-at-start")]
    [LobbySettingVisibleWhen(nameof(AllowRespawn))]
    public bool RespawnAtStart = true;
    [LobbySetting("PlayerCollisions", "Allow players to collide with each other in new lobbies.", "--player-collisions")]
    public bool PlayerCollisions = true;
    [LobbySetting("Cheats", "Allow built-in cheats in new lobbies.", "--cheats")]
    public bool Cheats;
    [LobbySetting("AllowSwap", "Allow changing character with /swap while playing.", "--allow-swap")]
    public bool AllowSwap = true;
    [LobbySetting("AllowScaleChanging", "Allow players to change their character scale.", "--allow-scale-changing")]
    public bool AllowScaleChanging = true;
    [LobbySetting("AllowObserver", "Allow players to activate Observer.", "--allow-observer")]
    public bool AllowObserver = true;
    [LobbySetting("Teams", "Enable teams in new lobbies.", "--teams")]
    public bool Teams;
    
    // Author https://gitgud.io/anon92382/Gunsaw-Multiplayer-Mod
    [LobbySetting("Racewar", "Automatically assign teams by character species.", "--racewar")]
    [LobbySettingVisibleWhen(nameof(Teams))]
    public bool Racewar;
    
    [LobbySetting("TeamsCfg", "Teams in Name:color format.", "--teams-cfg")]
    [LobbySettingVisibleWhen(nameof(Teams))]
    [LobbySettingVisibleWhen(nameof(Racewar), false)]
    public string TeamsCfg = "Milkies:blue;Expies:red";
    [LobbySetting("InitialScale", "Character scale assigned when a player joins or respawns.", "--initial-scale")]
    public string InitialScale = "1.0";
    [LobbySetting("StartingWeapon", "Weapons assigned when a player joins, in Slot1;Slot2;Slot3 format. Also supports random: Random, Random[in=Name;Name], and Random[ex=Name;Name].", "--starting-weapon")]
    public string StartingWeapon = "Default";
    [LobbySetting("RespawnWeapon", "Weapons assigned when a player respawns, in Slot1;Slot2;Slot3 format. Also supports random: Random, Random[in=Name;Name], and Random[ex=Name;Name].", "--respawn-weapon")]
    [LobbySettingVisibleWhen(nameof(AllowRespawn))]
    public string RespawnWeapon = "Default";
    [LobbySetting("StartingAmmo", "Ammo assigned when a player joins, in Pistol;Rifle;Heavy;Grenade format.", "--starting-ammo")]
    public string StartingAmmo = LobbyAmmoRules.StartingDefault;
    [LobbySetting("RespawnAmmo", "Ammo assigned when a player respawns, in Pistol;Rifle;Heavy;Grenade format.", "--respawn-ammo")]
    [LobbySettingVisibleWhen(nameof(AllowRespawn))]
    public string RespawnAmmo = LobbyAmmoRules.RespawnDefault;
    [LobbySetting("RespawnTime", "Default respawn delay in seconds.", "--respawn-seconds")]
    [LobbySettingVisibleWhen(nameof(AllowRespawn))]
    public string RespawnTime = "5";
    [LobbySetting("NumberOfLives", "Lives available to each player per level. Zero means unlimited lives.", "--lives")]
    [LobbySettingVisibleWhen(nameof(AllowRespawn))]
    public string NumberOfLives = "0";
    [LobbySetting("UniformHP", "Give every character species the same maximum health, overriding HealthFactor.", "--uniform-hp")]
    public bool UniformHP;
    [LobbySetting("UHPValue", "Maximum health when Uniform HP is enabled. Allowed range: 1 to 10000.", "--uhp-value")]
    [LobbySettingVisibleWhen(nameof(UniformHP))]
    public string UHPValue = "100";
    [LobbySetting("HealthFactor", "Multiplier for each player's maximum health. Allowed range: 0.01 to 10.", "--health-factor")]
    [LobbySettingVisibleWhen(nameof(UniformHP), false)]
    public string HealthFactor = "1.0";
    [LobbySetting("RegenFactor", "Multiplier for each player's health regeneration speed. Allowed range: 0 to 10.", "--regen-factor")]
    public string RegenFactor = "1.0";
    [LobbySetting("NoNpcs", "Prevent NPCs from spawning in levels.", "--no-npcs")]
    public bool NoNpcs;
    [LobbySetting("Blackout", "Enables darkness with a headlamp on every player.")]
    public bool Blackout;
    [LobbySetting("TurnOffLamps", "Turns off level lamps during blackout.")]
    [LobbySettingVisibleWhen(nameof(Blackout))]
    public bool TurnOffLamps = true;
    [LobbySetting("HeadlampRadius", "Headlamp radius.")]
    [LobbySettingVisibleWhen(nameof(Blackout))]
    public string HeadlampRadius = "12";
    [LobbySetting("HeadlampAngle", "Headlamp cone angle in degrees.")]
    [LobbySettingVisibleWhen(nameof(Blackout))]
    public string HeadlampAngle = "64";
    [LobbySetting("RestrictLight", "Makes headlamp light stop at obstacles.")]
    [LobbySettingVisibleWhen(nameof(Blackout))]
    public bool RestrictLight;
    [LobbySetting("MaxPlayers", "Default maximum player count.", "--max-players")]
    public string MaxPlayers = "4";
    [LobbySetting("ConnectionMode", "Transport for new lobbies.", "--connection")]
    public ConnectionMode ConnectionMode = ConnectionMode.Relay;
    
    [LobbySetting("GunGame", "Advance through GG Sequence after each kill.", "--gungame")]
    public bool GunGame;
    [LobbySetting("GGSequence", "Weapon names in kill order, separated by semicolons.", "--gg-sequence")]
    [LobbySettingVisibleWhen(nameof(GunGame))]
    public string GGSequence = "Derringer;Vitya;Sniper rifle";
    [LobbySetting("GGOnDeath", "GunGame progression after death: Reset, Rollback, or None.", "--gg-on-death")]
    [LobbySettingVisibleWhen(nameof(GunGame))]
    public GunGameDeathMode GGOnDeath = GunGameDeathMode.Reset;

    [LobbySetting("PropHunt", "Enable Prop Hunt rounds.", "--prop-hunt")]
    public bool PropHunt;
    [LobbySetting("PropHuntTime", "Hunting time in seconds, after the 30 second hiding period.", "--prop-hunt-time")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public string PropHuntTime = "300";

    [LobbySetting("PropHuntHunters", "Number of hunters.", "--prop-hunt-hunters")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public string PropHuntHunters = "1";

    [LobbySetting("PropHuntShotPenalty", "Maximum health percentage lost when a hunter misses a shot/kick.", "--prop-hunt-shot-penalty")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public string PropHuntShotPenalty = "5";

    [LobbySetting("PropHuntShotHealing", "Maximum health percentage restored when a hunter shoots a prop.", "--prop-hunt-shot-healing")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public string PropHuntShotHealing = "15";

    [LobbySetting("PropHuntTelekinesisPenalty", "Maximum health percentage lost per interval while holding an ordinary object with telekinesis.", "--prop-hunt-telekinesis-penalty")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public string PropHuntTelekinesisPenalty = "5";

    [LobbySetting("PropHuntTelekinesisInterval", "Seconds between telekinesis penalties.", "--prop-hunt-telekinesis-interval")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public string PropHuntTelekinesisInterval = "0.5";

    [LobbySetting("PropHuntStunCooldown", "Seconds before a prop can stun again.", "--prop-hunt-stun-cooldown")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public string PropHuntStunCooldown = "30";

    [LobbySetting("PropHuntChangeCooldown", "Seconds before a prop can change disguise again.", "--prop-hunt-change-cooldown")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public string PropHuntChangeCooldown = "30";

    [LobbySetting("PropHuntLocator", "Allow hunters to reveal props with J.", "--prop-hunt-locator")]
    [LobbySettingVisibleWhen(nameof(PropHunt))]
    public bool PropHuntLocator = true;

    [LobbySetting("PropHuntLocatorCooldown", "Seconds before a hunter can use the locator again.", "--prop-hunt-locator-cooldown")]
    [LobbySettingVisibleWhen(nameof(PropHuntLocator))]
    public string PropHuntLocatorCooldown = "30";

    internal static float ClampPropHuntValue(float value, float fallback, float minimum, float maximum)
        => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, minimum, maximum);

    internal static float ParsePropHuntValue(string value, float fallback, float minimum, float maximum)
        => float.TryParse((value ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? ClampPropHuntValue(parsed, fallback, minimum, maximum) : fallback;

    internal LobbySettings Clone() => (LobbySettings)MemberwiseClone();

    internal ParsedLobbySettings Parse(int defaultMaxPlayers)
    {
        SawTuner = global::SawTuner.Normalize(SawTuner, clampToRange: true);
        if (!int.TryParse(PropHuntTime, out var propHuntTime)) propHuntTime = 300;
        PropHuntTime = Mathf.Clamp(propHuntTime, 1, 3600).ToString();
        if (!int.TryParse(PropHuntHunters, out var hunters)) hunters = 1;
        PropHuntHunters = Mathf.Clamp(hunters, 1, 63).ToString();
        PropHuntShotPenalty = ParsePropHuntValue(PropHuntShotPenalty, 5f, 0f, 100f).ToString("0.##", CultureInfo.InvariantCulture);
        PropHuntShotHealing = ParsePropHuntValue(PropHuntShotHealing, 15f, 0f, 100f).ToString("0.##", CultureInfo.InvariantCulture);
        PropHuntTelekinesisPenalty = ParsePropHuntValue(PropHuntTelekinesisPenalty, 5f, 0f, 100f).ToString("0.##", CultureInfo.InvariantCulture);
        PropHuntTelekinesisInterval = ParsePropHuntValue(PropHuntTelekinesisInterval, 0.5f, 0.01f, 3600f).ToString("0.##", CultureInfo.InvariantCulture);
        PropHuntStunCooldown = ParsePropHuntValue(PropHuntStunCooldown, 30f, 0f, 3600f).ToString("0.##", CultureInfo.InvariantCulture);
        PropHuntChangeCooldown = ParsePropHuntValue(PropHuntChangeCooldown, 30f, 0f, 3600f).ToString("0.##", CultureInfo.InvariantCulture);
        PropHuntLocatorCooldown = ParsePropHuntValue(PropHuntLocatorCooldown, 30f, 0f, 3600f).ToString("0.##", CultureInfo.InvariantCulture);
        GGSequence = (GGSequence ?? "").Trim();
        if (!Enum.IsDefined(typeof(GunGameDeathMode), GGOnDeath)) GGOnDeath = GunGameDeathMode.Reset;
        if (!int.TryParse(RespawnTime, out var respawnTime)) respawnTime = 5;
        respawnTime = Mathf.Clamp(respawnTime, 0, 3600);
        RespawnTime = respawnTime.ToString();
        if (!int.TryParse(NumberOfLives, out var numberOfLives)) numberOfLives = 0;
        numberOfLives = Mathf.Clamp(numberOfLives, 0, ushort.MaxValue);
        NumberOfLives = numberOfLives.ToString();
        if (!int.TryParse(MaxPlayers, out var maxPlayers)) maxPlayers = defaultMaxPlayers;
        maxPlayers = Mathf.Clamp(maxPlayers, 2, 64);
        MaxPlayers = maxPlayers.ToString();
        if (!float.TryParse(InitialScale, NumberStyles.Float, CultureInfo.InvariantCulture, out var initialScale)) initialScale = 1f;
        initialScale = AvatarScaleHandler.Clamp(initialScale);
        InitialScale = initialScale.ToString("0.##", CultureInfo.InvariantCulture);
        if (!float.TryParse((HealthFactor ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var healthFactor))
            healthFactor = LobbyHealthRule.DefaultFactor;
        healthFactor = LobbyHealthRule.Clamp(healthFactor);
        HealthFactor = healthFactor.ToString("0.##", CultureInfo.InvariantCulture);
        if (!float.TryParse((RegenFactor ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var regenFactor))
            regenFactor = LobbyRegenRule.DefaultFactor;
        regenFactor = LobbyRegenRule.Clamp(regenFactor);
        RegenFactor = regenFactor.ToString("0.##", CultureInfo.InvariantCulture);
        if (!float.TryParse((UHPValue ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var uhpValue))
            uhpValue = LobbyHealthRule.DefaultUniformHPValue;
        uhpValue = LobbyHealthRule.ClampUniformHPValue(uhpValue);
        UHPValue = uhpValue.ToString("0.##", CultureInfo.InvariantCulture);
        var headlampRadius = ParsePropHuntValue(HeadlampRadius, 12f, 1f, 100f);
        var headlampAngle = ParsePropHuntValue(HeadlampAngle, 64f, 1f, 180f);
        HeadlampRadius = headlampRadius.ToString("0.##", CultureInfo.InvariantCulture);
        HeadlampAngle = headlampAngle.ToString("0.##", CultureInfo.InvariantCulture);
        return new ParsedLobbySettings(respawnTime, numberOfLives, maxPlayers, initialScale, healthFactor, regenFactor, uhpValue, headlampRadius, headlampAngle);
    }
}

internal readonly struct ParsedLobbySettings
{
    internal readonly int RespawnTime;
    internal readonly int NumberOfLives;
    internal readonly int MaxPlayers;
    internal readonly float InitialScale;
    internal readonly float HealthFactor;
    internal readonly float RegenFactor;
    internal readonly float UHPValue;
    internal readonly float HeadlampRadius;
    internal readonly float HeadlampAngle;

    internal ParsedLobbySettings(int respawnTime, int numberOfLives, int maxPlayers, float initialScale, float healthFactor, float regenFactor, float uhpValue, float headlampRadius, float headlampAngle)
    {
        RespawnTime = respawnTime;
        NumberOfLives = numberOfLives;
        MaxPlayers = maxPlayers;
        InitialScale = initialScale;
        HealthFactor = healthFactor;
        RegenFactor = regenFactor;
        UHPValue = uhpValue;
        HeadlampRadius = headlampRadius;
        HeadlampAngle = headlampAngle;
    }
}
