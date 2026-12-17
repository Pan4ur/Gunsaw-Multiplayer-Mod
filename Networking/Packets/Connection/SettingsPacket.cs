internal readonly struct SettingsPacket : IGamePacket
{
    internal readonly int SawTunerRevision;
    internal readonly int Revision;
    internal readonly bool WeaponPickupEnabled;
    internal readonly bool FriendlyFire;
    internal readonly bool DefaultScoring;
    internal readonly bool DefaultWinConditions;
    internal readonly string SawTuner;
    internal readonly bool SawTunerPlayers;
    internal readonly bool SawTunerNpcs;
    internal readonly bool PvpEnabled;
    internal readonly bool CanGrabPlayers;
    internal readonly bool GrabOnlyUnconscious;
    internal readonly bool AllowRespawn;
    internal readonly bool RespawnAtStart;
    internal readonly ushort RespawnTimeSeconds;
    internal readonly byte MaxPlayers;
    internal readonly bool PlayerCollisions;
    internal readonly bool CheatsEnabled;
    internal readonly bool AllowSwap;
    internal readonly bool AllowScaleChanging;
    internal readonly float InitialScale;
    internal readonly bool BrutalModeEnabled;
    internal readonly bool AllowObserver;
    internal readonly bool Teams;
    internal readonly bool Racewar;
    internal readonly string TeamsCfg;
    internal readonly string StartingWeapon;
    internal readonly string RespawnWeapon;
    internal readonly string StartingAmmo;
    internal readonly string RespawnAmmo;
    internal readonly ushort NumberOfLives;
    internal readonly bool AutoRestart;
    internal readonly bool UniformHP;
    internal readonly float UHPValue;
    internal readonly float HealthFactor;
    internal readonly float RegenFactor;
    internal readonly bool NoNpcs;
    internal readonly bool BlackoutEnabled;
    internal readonly bool TurnOffLamps;
    internal readonly bool RestrictLightEnabled;
    internal readonly float HeadlampRadius;
    internal readonly float HeadlampAngle;
    internal readonly bool PropHunt;
    internal readonly ushort PropHuntTime;
    internal readonly byte PropHuntHunters;
    internal readonly float PropHuntShotPenalty;
    internal readonly float PropHuntShotHealing;
    internal readonly float PropHuntTelekinesisPenalty;
    internal readonly float PropHuntTelekinesisInterval;
    internal readonly float PropHuntStunCooldown;
    internal readonly float PropHuntChangeCooldown;
    internal readonly bool PropHuntLocator;
    internal readonly float PropHuntLocatorCooldown;
    internal readonly bool GunGame;
    internal readonly string GGSequence;
    internal readonly GunGameDeathMode GGOnDeath;

    internal SettingsPacket(bool pvpEnabled, bool canGrabPlayers, bool grabOnlyUnconscious, bool allowRespawn, bool respawnAtStart, ushort respawnTimeSeconds, byte maxPlayers, bool playerCollisions, bool cheatsEnabled, bool allowSwap, bool allowScaleChanging, float initialScale, bool brutalModeEnabled, bool allowObserver, bool teams = false, string teamsCfg = "", string startingWeapon = "Default", string respawnWeapon = "Default", string startingAmmo = LobbyAmmoRules.StartingDefault, string respawnAmmo = LobbyAmmoRules.RespawnDefault, ushort numberOfLives = 0, bool autoRestart = false, float healthFactor = 1f, float regenFactor = 1f, bool blackoutEnabled = false, bool restrictLightEnabled = false, bool gunGame = false, string ggSequence = "", GunGameDeathMode ggOnDeath = GunGameDeathMode.Reset, bool uniformHP = false, float uhpValue = LobbyHealthRule.DefaultUniformHPValue, bool propHunt = false, ushort propHuntTime = 300, byte propHuntHunters = 1, float propHuntShotPenalty = 5f, float propHuntShotHealing = 15f, float propHuntTelekinesisPenalty = 5f, float propHuntTelekinesisInterval = 0.5f, float propHuntStunCooldown = 30f, float propHuntChangeCooldown = 30f, bool noNpcs = false, bool propHuntLocator = true, float propHuntLocatorCooldown = 30f, float headlampRadius = 12f, float headlampAngle = 64f, int sawTunerRevision = 0, string sawTuner = "", bool sawTunerPlayers = true, bool sawTunerNpcs = false, bool turnOffLamps = true, int revision = 0, bool weaponPickupEnabled = true, bool friendlyFire = false, bool defaultScoring = true, bool defaultWinConditions = true, bool racewar = false)
    {
        Revision = revision;
        WeaponPickupEnabled = weaponPickupEnabled;
        FriendlyFire = friendlyFire;
        DefaultScoring = defaultScoring;
        DefaultWinConditions = defaultWinConditions;
        SawTunerRevision = sawTunerRevision;
        SawTuner = sawTuner ?? "";
        SawTunerPlayers = sawTunerPlayers;
        SawTunerNpcs = sawTunerNpcs;
        PropHuntLocator = propHuntLocator;
        PropHuntLocatorCooldown = LobbySettings.ClampPropHuntValue(propHuntLocatorCooldown, 30f, 0f, 3600f);
        PropHunt = propHunt;
        PropHuntShotPenalty = LobbySettings.ClampPropHuntValue(propHuntShotPenalty, 5f, 0f, 100f);
        PropHuntShotHealing = LobbySettings.ClampPropHuntValue(propHuntShotHealing, 15f, 0f, 100f);
        PropHuntTelekinesisPenalty = LobbySettings.ClampPropHuntValue(propHuntTelekinesisPenalty, 5f, 0f, 100f);
        PropHuntTelekinesisInterval = LobbySettings.ClampPropHuntValue(propHuntTelekinesisInterval, 0.5f, 0.01f, 3600f);
        PropHuntStunCooldown = LobbySettings.ClampPropHuntValue(propHuntStunCooldown, 30f, 0f, 3600f);
        PropHuntChangeCooldown = LobbySettings.ClampPropHuntValue(propHuntChangeCooldown, 30f, 0f, 3600f);

        PropHuntHunters = (byte)Math.Max(1, Math.Min(63, (int)propHuntHunters));
        PropHuntTime = (ushort)Math.Max(1, Math.Min(3600, (int)propHuntTime));
        PvpEnabled = pvpEnabled;
        CanGrabPlayers = canGrabPlayers;
        GrabOnlyUnconscious = grabOnlyUnconscious;
        AllowRespawn = allowRespawn;
        RespawnAtStart = respawnAtStart;
        RespawnTimeSeconds = respawnTimeSeconds;
        MaxPlayers = maxPlayers;
        PlayerCollisions = playerCollisions;
        CheatsEnabled = cheatsEnabled;
        AllowSwap = allowSwap;
        AllowScaleChanging = allowScaleChanging;
        InitialScale = AvatarScaleHandler.Clamp(initialScale);
        BrutalModeEnabled = brutalModeEnabled;
        AllowObserver = allowObserver;
        Teams = teams;
        Racewar = racewar;
        TeamsCfg = teamsCfg ?? "";
        StartingWeapon = startingWeapon ?? "Default";
        RespawnWeapon = respawnWeapon ?? "Default";
        StartingAmmo = startingAmmo ?? LobbyAmmoRules.StartingDefault;
        RespawnAmmo = respawnAmmo ?? LobbyAmmoRules.RespawnDefault;
        NumberOfLives = numberOfLives;
        AutoRestart = autoRestart;
        UniformHP = uniformHP;
        UHPValue = LobbyHealthRule.ClampUniformHPValue(uhpValue);
        HealthFactor = LobbyHealthRule.Clamp(healthFactor);
        RegenFactor = LobbyRegenRule.Clamp(regenFactor);
        NoNpcs = noNpcs;
        BlackoutEnabled = blackoutEnabled;
        TurnOffLamps = turnOffLamps;
        RestrictLightEnabled = restrictLightEnabled;
        HeadlampRadius = LobbySettings.ClampPropHuntValue(headlampRadius, 12f, 1f, 100f);
        HeadlampAngle = LobbySettings.ClampPropHuntValue(headlampAngle, 64f, 1f, 180f);
        GunGame = gunGame;
        GGSequence = ggSequence ?? "";
        GGOnDeath = ggOnDeath;
    }

    public PacketType Type => PacketType.Settings;
    
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteByte(PvpEnabled ? (byte)1 : (byte)0);
        writer.WriteByte(CanGrabPlayers ? (byte)1 : (byte)0);
        writer.WriteByte(GrabOnlyUnconscious ? (byte)1 : (byte)0);
        writer.WriteByte(AllowRespawn ? (byte)1 : (byte)0);
        writer.WriteByte(RespawnAtStart ? (byte)1 : (byte)0);
        writer.WriteUInt16(RespawnTimeSeconds);
        writer.WriteByte(MaxPlayers);
        writer.WriteByte(PlayerCollisions ? (byte)1 : (byte)0);
        writer.WriteByte(CheatsEnabled ? (byte)1 : (byte)0);
        writer.WriteByte(AllowSwap ? (byte)1 : (byte)0);
        writer.WriteByte(AllowScaleChanging ? (byte)1 : (byte)0);
        writer.WriteSingle(InitialScale);
        writer.WriteByte(BrutalModeEnabled ? (byte)1 : (byte)0);
        writer.WriteByte(AllowObserver ? (byte)1 : (byte)0);
        writer.WriteByte(Teams ? (byte)1 : (byte)0);
        writer.WriteBinaryString(TeamsCfg);
        writer.WriteBinaryString(StartingWeapon);
        writer.WriteBinaryString(RespawnWeapon);
        writer.WriteBinaryString(StartingAmmo);
        writer.WriteBinaryString(RespawnAmmo);
        writer.WriteUInt16(NumberOfLives);
        writer.WriteByte(AutoRestart ? (byte)1 : (byte)0);
        writer.WriteSingle(HealthFactor);
        writer.WriteSingle(RegenFactor);
        writer.WriteByte(BlackoutEnabled ? (byte)1 : (byte)0);
        writer.WriteByte(RestrictLightEnabled ? (byte)1 : (byte)0);
        writer.WriteByte(GunGame ? (byte)1 : (byte)0);
        writer.WriteBinaryString(GGSequence);
        writer.WriteByte((byte)GGOnDeath);
        writer.WriteBoolean(UniformHP);
        writer.WriteSingle(UHPValue);
        writer.WriteBoolean(PropHunt);
        writer.WriteUInt16(PropHuntTime);
        writer.WriteByte(PropHuntHunters);
        writer.WriteSingle(PropHuntShotPenalty);
        writer.WriteSingle(PropHuntShotHealing);
        writer.WriteSingle(PropHuntTelekinesisPenalty);
        writer.WriteSingle(PropHuntTelekinesisInterval);
        writer.WriteSingle(PropHuntStunCooldown);
        writer.WriteSingle(PropHuntChangeCooldown);
        writer.WriteBoolean(NoNpcs);
        writer.WriteBoolean(PropHuntLocator);
        writer.WriteSingle(PropHuntLocatorCooldown);
        writer.WriteSingle(HeadlampRadius);
        writer.WriteSingle(HeadlampAngle);
        writer.WriteInt32(SawTunerRevision);
        writer.WriteBinaryString(SawTuner);
        writer.WriteBoolean(SawTunerPlayers);
        writer.WriteBoolean(SawTunerNpcs);
        writer.WriteBoolean(TurnOffLamps);
        if (Revision != 0 || !WeaponPickupEnabled || FriendlyFire || !DefaultScoring || !DefaultWinConditions || Racewar)
        {
            writer.WriteInt32(Revision);
            writer.WriteBoolean(WeaponPickupEnabled);
            writer.WriteByte((byte)((FriendlyFire ? 1 : 0) | (DefaultScoring ? 0 : 2) | (DefaultWinConditions ? 0 : 4) | (Racewar ? 8 : 0)));
        }
    }

    internal static SettingsPacket Read(ref PacketReader reader)
    {
        var pvp = reader.ReadByte() != 0; var grab = reader.ReadByte() != 0; var unconscious = reader.ReadByte() != 0;
        var respawn = reader.ReadByte() != 0; var atStart = reader.ReadByte() != 0; var time = reader.ReadUInt16(); var max = reader.ReadByte();
        var collisions = reader.ReadByte() != 0; var cheats = reader.ReadByte() != 0; var swap = reader.ReadByte() != 0;
        var scaleChanging = reader.ReadByte() != 0; var scale = reader.ReadSingle();
        var brutal = reader.ReadByte() != 0; var observer = reader.ReadByte() != 0;
        var teams = reader.ReadByte() != 0; var cfg = reader.ReadBinaryString();
        var startingWeapon = reader.ReadBinaryString();
        var respawnWeapon = reader.ReadBinaryString();
        var startingAmmo = reader.ReadBinaryString();
        var respawnAmmo = reader.ReadBinaryString();
        var lives = reader.ReadUInt16();
        var autoRestart = reader.ReadByte() != 0;
        var healthFactor = reader.ReadSingle();
        var regenFactor = reader.ReadSingle();
        var blackoutEnabled = reader.ReadByte() != 0;
        var restrictLightEnabled = reader.ReadByte() != 0;
        var gunGame = reader.ReadByte() != 0;
        var ggSequence = reader.ReadBinaryString();
        var ggOnDeath = (GunGameDeathMode)reader.ReadByte();
        if (!System.Enum.IsDefined(typeof(GunGameDeathMode), ggOnDeath)) ggOnDeath = GunGameDeathMode.Reset;
        var uniformHP = reader.ReadBoolean();
        var uhpValue = reader.ReadSingle();
        var propHunt = reader.ReadBoolean();
        var propHuntTime = reader.ReadUInt16();
        var hunters = reader.ReadByte();
        var propHuntShotPenalty = reader.ReadSingle();
        var propHuntShotHealing = reader.ReadSingle();
        var propHuntTelekinesisPenalty = reader.ReadSingle();
        var propHuntTelekinesisInterval = reader.ReadSingle();
        var propHuntStunCooldown = reader.ReadSingle();
        var propHuntChangeCooldown = reader.ReadSingle();
        var noNpcs = reader.ReadBoolean();
        var propHuntLocator = reader.ReadBoolean();
        var propHuntLocatorCooldown = reader.ReadSingle();
        var headlampRadius = reader.ReadSingle();
        var headlampAngle = reader.ReadSingle();
        var sawTunerRevision = 0;
        var sawTuner = "";
        if (reader.Remaining > 0)
        {
            sawTunerRevision = reader.ReadInt32();
            sawTuner = reader.ReadBinaryString();
        }
        var sawTunerPlayers = true;
        var sawTunerNpcs = false;
        if (reader.Remaining > 0)
        {
            sawTunerPlayers = reader.ReadBoolean();
            sawTunerNpcs = reader.ReadBoolean();
        }
        var turnOffLamps = reader.Remaining == 0 || reader.ReadBoolean();
        var revision = reader.Remaining >= sizeof(int) ? reader.ReadInt32() : 0;
        var pickupEnabled = reader.Remaining == 0 || reader.ReadBoolean();
        var gameplayFlags = reader.Remaining == 0 ? 0 : reader.ReadByte();
        if (sawTunerRevision < 0) throw new InvalidDataException("Invalid SawTuner revision.");
        SawTunerValues.Parse(sawTuner);
        return new SettingsPacket(pvp, grab, unconscious, respawn, atStart, time, max, collisions, cheats, swap, scaleChanging, scale, brutal, observer, teams, cfg, startingWeapon, respawnWeapon, startingAmmo, respawnAmmo, lives, autoRestart, healthFactor, regenFactor, blackoutEnabled, restrictLightEnabled, gunGame, ggSequence, ggOnDeath, uniformHP, uhpValue, propHunt, propHuntTime, hunters, propHuntShotPenalty, propHuntShotHealing, propHuntTelekinesisPenalty, propHuntTelekinesisInterval, propHuntStunCooldown, propHuntChangeCooldown, noNpcs, propHuntLocator, propHuntLocatorCooldown, headlampRadius, headlampAngle, sawTunerRevision, sawTuner, sawTunerPlayers, sawTunerNpcs, turnOffLamps, revision, pickupEnabled, (gameplayFlags & 1) != 0, (gameplayFlags & 2) == 0, (gameplayFlags & 4) == 0, (gameplayFlags & 8) != 0);
    }
}
