using UnityEngine;
using UnityEngine.SceneManagement;

internal readonly struct PlayerPerformance
{
    internal readonly int Hits, Misses, Heads, Kills, Deaths;
    internal readonly float DamageDealt, DamageReceived;

    internal PlayerPerformance(int hits, int misses, int heads, float dealt, float received, int kills, int deaths)
    {
        Hits = hits;
        Misses = misses;
        Heads = heads;
        DamageDealt = dealt;
        DamageReceived = received;
        Kills = kills;
        Deaths = deaths;
    }
    
    internal float Accuracy => Ratio(Hits, Misses);
    
    internal float HeadshotRatio => Hits == 0 ? 0f : Mathf.Clamp01((float)Heads / Hits);
    
    internal float DamageRatio => DamageDealt + DamageReceived <= 0f ? 0f : DamageDealt > DamageReceived ? 1f - DamageReceived / (DamageDealt + DamageReceived) : DamageDealt / (DamageDealt + DamageReceived);
    
    private static float Ratio(int hits, int misses) { var total = hits + misses; return total <= 0 ? 0f : (hits > misses ? 1f - (float)misses / total : (float)hits / total); }
}

internal static class ScoreboardSystem
{
    private static readonly Dictionary<ushort, PlayerPerformance> scores = [];
    private static readonly Dictionary<ushort, int> hostKills = [];
    private static readonly Dictionary<ushort, int> hostKillStreaks = [];
    private static readonly Dictionary<string, int> teamKills = [];
    private static readonly Dictionary<string, int> teamDeaths = [];
    private static readonly HashSet<ushort> hostPvpVictims = [];
    private static readonly Dictionary<ushort, (int Value, int Revision)> mapScores = [];
    private static int mapScoreScene = int.MinValue;
    private static int mapScoreRevision;
    private static int teamScoreRevision;
    private static int scene = int.MinValue, localDeaths;
    private static int localPvpHeadShots, localPvpKills;
    private static float localDamageDealt, localDamageReceived, localPvpDamageDealt;
    private static bool localWasAlive;
    private static float nextSend;
    private static bool preserveForNextScene;

    internal static PlayerPerformance ForPlayer(ushort peerId) => scores.TryGetValue(peerId, out var score) ? score : default;

    internal static int? MapScore(ushort peer) => mapScoreScene == SceneManager.GetActiveScene().handle
        && mapScores.TryGetValue(peer, out var score) ? score.Value : null;

    private static void EnsureMapScores()
    {
        var handle = SceneManager.GetActiveScene().handle;
        if (mapScoreScene == handle) return;
        mapScoreScene = handle;
        mapScores.Clear();
        mapScoreRevision = 0;
    }

    internal static void ChangeMapScore(ushort peer, int amount, bool add)
    {
        EnsureMapScores();
        var next = (add ? (long)(MapScore(peer) ?? 0) : 0L) + amount;
        if (next is < -999999 or > 999999) throw new InvalidOperationException("Map scores must be between -999999 and 999999.");
        SetMapScore(peer, (int)next);
    }

    internal static void ResetMapScores()
    {
        EnsureMapScores();
        foreach (var peer in mapScores.Keys.ToArray()) SetMapScore(peer, 0);
    }

    private static void SetMapScore(ushort peer, int value)
    {
        mapScores[peer] = (value, ++mapScoreRevision);
        if (MultiplayerSession.IsHost) MultiplayerSession.Send(ToPacket(peer, ForPlayer(peer)));
    }

    internal static void ForgetPeer(ushort peerId)
    {
        scores.Remove(peerId);
        hostKills.Remove(peerId);
        hostKillStreaks.Remove(peerId);
        hostPvpVictims.Remove(peerId);
        mapScores.Remove(peerId);
    }

    internal static void PreserveForNextScene() => preserveForNextScene = true;

    internal static void Tick()
    {
        if (!MultiplayerSession.IsActive)
        {
            EnsureMapScores();
            scores.Clear();
            hostKills.Clear();
            hostKillStreaks.Clear();
            teamKills.Clear();
            teamDeaths.Clear();
            teamScoreRevision = 0;
            hostPvpVictims.Clear();
            scene = int.MinValue;
            preserveForNextScene = false;
            localDeaths = 0;
            localPvpHeadShots = localPvpKills = 0;
            localDamageDealt = localDamageReceived = localPvpDamageDealt = 0f;
            return;
        }
        
        var currentScene = SceneManager.GetActiveScene().handle;
        EnsureMapScores();
        if (scene != currentScene)
        {
            scene = currentScene;
            if (!preserveForNextScene)
            {
                ReportTeamScores();
                scores.Clear();
                hostKills.Clear();
                hostKillStreaks.Clear();
                if (MultiplayerSession.IsHost) teamKills.Clear();
                teamDeaths.Clear();
                hostPvpVictims.Clear();
                localDeaths = 0;
                localPvpHeadShots = localPvpKills = 0;
                localDamageDealt = localDamageReceived = localPvpDamageDealt = 0f;
            }
            preserveForNextScene = false;
            localWasAlive = PlayerScript.player?.bodyScript != null && PlayerScript.player.bodyScript.isAlive;
        }
        
        var body = PlayerScript.player?.bodyScript;
        if (body != null)
        {
            if (localWasAlive && !body.isAlive)
            {
                localDeaths++;
                NoteHostPlayerDeath(MultiplayerSession.LocalPeerId);
            }
            if (MultiplayerSession.IsHost && !localWasAlive && body.isAlive)
                NoteHostPlayerRespawn(MultiplayerSession.LocalPeerId);
            localWasAlive = body.isAlive;
        }

        ushort senderId; 
        PlayerPerformancePacket packet;
        while (MultiplayerSession.TryTakePlayerPerformance(out senderId, out packet))
        {
            if (MultiplayerSession.IsHost)
            {
                if (senderId == 0 || (packet.PlayerId != 0 && packet.PlayerId != senderId)) continue;
                var score = new PlayerPerformance(packet.HitShots, packet.MissedShots, packet.HeadShots, packet.DamageDealt, packet.DamageReceived, KillsFor(senderId), packet.Deaths);
                scores[senderId] = score;
                MultiplayerSession.Send(ToPacket(senderId, score));
            }
            else if (senderId == MultiplayerSession.HostPeerId && packet.PlayerId != 0)
            {
                scores[packet.PlayerId] = FromPacket(packet);
                if (packet.MapScore is >= -999999 and <= 999999 && packet.MapEpoch == MultiplayerSession.CurrentSceneEpoch
                    && (!mapScores.TryGetValue(packet.PlayerId, out var previous) || packet.ScoreRevision > previous.Revision))
                    mapScores[packet.PlayerId] = (packet.MapScore.Value, packet.ScoreRevision);
            }
        }

        PlayerKillPacket killPacket;
        while (MultiplayerSession.TryTakePlayerKill(out senderId, out killPacket))
        {
            if (!MultiplayerSession.IsHost || senderId == 0
                || killPacket.Epoch is int epoch && epoch != MultiplayerSession.CurrentSceneEpoch) continue;
            if (killPacket.KillerName != null)
                KillMessageService.Announce(killPacket.Cause, MultiplayerSession.PlayerName(senderId), killPacket.KillerId == 0 ? killPacket.KillerName : MultiplayerSession.PlayerName(killPacket.KillerId), killPacket.Weapon);
            
            if (killPacket.KillerId == 0 || killPacket.KillerId == senderId)
                continue;
            RecordHostKill(killPacket.KillerId, true);
            LogicTickService.PublishPlayerKill(killPacket.KillerId, senderId, killPacket.Weapon, killPacket.Cause);
            NetworkAvatarManager.RoutePlayerKillScreenEffect(killPacket.KillerId);
        }

        if (Time.unscaledTime < nextSend) return;
        nextSend = Time.unscaledTime + 1f;
        if (MultiplayerSession.IsHost && TeamSystem.Enabled)
            MultiplayerSession.Send(new TeamScoresPacket(++teamScoreRevision, teamKills));
        var mission = MissionManager.main;
        var localKills = MultiplayerSession.IsHost ? KillsFor(MultiplayerSession.LocalPeerId) : ForPlayer(MultiplayerSession.LocalPeerId).Kills;
       
        var local = mission == null ? 
            new PlayerPerformance(0, 0, localPvpHeadShots, localDamageDealt + localPvpDamageDealt, localDamageReceived, localKills, localDeaths) : 
            new PlayerPerformance(mission.hitShots, mission.missedShots, mission.headShots + localPvpHeadShots, Mathf.Max(localDamageDealt, mission.damageDealt) + localPvpDamageDealt, Mathf.Max(localDamageReceived, Mathf.Max(0f, mission.damageReceived - localPvpDamageDealt)), localKills, localDeaths);
       
        scores[MultiplayerSession.LocalPeerId] = local;
        
        if (MultiplayerSession.IsHost) 
            MultiplayerSession.Send(ToPacket(MultiplayerSession.LocalPeerId, local));
        else 
            MultiplayerSession.Send(ToPacket(0, new PlayerPerformance(local.Hits, local.Misses, local.Heads, local.DamageDealt, local.DamageReceived, 0, local.Deaths)), 1);
    }

    private static void ReportTeamScores()
    {
        if (!MultiplayerSession.IsHost || !TeamSystem.Enabled) return;
        var lines = TeamSystem.Names().Select(team => (team, kills: GetTeamKills(team), deaths: GetTeamDeaths(team)))
            .Where(item => item.kills > 0 || item.deaths > 0)
            .OrderByDescending(item => item.kills).ThenBy(item => item.deaths).ThenBy(item => item.team)
            .Select(item => $"{item.kills}K - {item.deaths}D - <color=#{TeamSystem.Hex(item.team)}>{item.team}</color>").ToArray();
        
        if (lines.Length == 0) 
            return;
            
        var report = "<size=25>Team Score Report</size>\n" + string.Join("\n", lines);
        MultiplayerHud.AddSystemMessage(report);
        if (ChatService.TryCreate(report, true, out var packet)) MultiplayerSession.Send(packet);
    }

    internal static void ReceiveTeamScores(ushort sender, TeamScoresPacket packet)
    {
        if (MultiplayerSession.IsHost || sender != MultiplayerSession.HostPeerId || packet.Revision <= teamScoreRevision) return;
        teamScoreRevision = packet.Revision;
        teamKills.Clear();
        foreach (var score in packet.Scores) teamKills.Add(score.Key, score.Value);
    }

    internal static int GetTeamKills(string team) => teamKills.TryGetValue(team, out var value) ? value : 0;
    private static int GetTeamDeaths(string team) => teamDeaths.TryGetValue(team, out var value) ? value : 0;

    internal static void RecordHostNpcKill(BodyScript victim)
    {
        if (!MultiplayerSession.IsHost || victim == null || victim.isPlayer) return;
        var peerId = NetworkAvatarManager.DamageSourcePeerIdFor(victim);
        if (peerId != 0) RecordHostKill(peerId, false);
    }

    internal static void RecordHostPvpKill(ushort killerPeerId, ushort victimPeerId, string weapon, PlayerDeathCause cause)
    {
        if (!MultiplayerSession.IsHost || !MultiplayerSession.PvpEnabled || killerPeerId == 0 ||
            victimPeerId == 0 || killerPeerId == victimPeerId || !hostPvpVictims.Add(victimPeerId)) return;
        RecordHostKill(killerPeerId, true);
        LogicTickService.PublishPlayerKill(killerPeerId, victimPeerId, weapon, cause);
    }

    private static void RecordHostKill(ushort peerId, bool playerKill)
    {
        if (peerId == MultiplayerSession.LocalPeerId) GunGameRule.RecordKill();
        if (!MultiplayerSession.DefaultScoring) return;
        hostKills[peerId] = KillsFor(peerId) + 1;
        if (!playerKill) return;
        var team = TeamSystem.Name(peerId);
        if (TeamSystem.Enabled && team != "") teamKills[team] = GetTeamKills(team) + 1;
        var streak = hostKillStreaks.TryGetValue(peerId, out var previous) ? previous + 1 : 1;
        hostKillStreaks[peerId] = streak;
        if (streak >= 3)
        {
            var name = NetworkAvatarUtilities.SanitizePlayerName(MultiplayerSession.PlayerName(peerId));
            MultiplayerSession.BroadcastSystemChat($"<color=#75E06B>Watch out, {name} is on a kill streak: {streak}!</color>", richText: true);
        }
    }

    internal static void NoteHostPlayerDeath(ushort peerId)
    {
        if (!MultiplayerSession.IsHost) return;
        hostKillStreaks.Remove(peerId);
        var team = TeamSystem.Name(peerId);
        if (TeamSystem.Enabled && team != "") teamDeaths[team] = GetTeamDeaths(team) + 1;
    }

    internal static void NoteHostPlayerRespawn(ushort peerId)
    {
        if (MultiplayerSession.IsHost && peerId != 0) hostPvpVictims.Remove(peerId);
    }

    internal static void RecordLocalDamageDealt(float amount)
    {
        if (MultiplayerSession.IsActive && amount > 0f) localDamageDealt += Mathf.Min(amount, 1000f);
    }

    internal static void RecordLocalDamageReceived(float amount)
    {
        if (MultiplayerSession.IsActive && amount > 0f) localDamageReceived += Mathf.Min(amount, 1000f);
    }

    internal static void RecordLocalPvpHit(float amount, bool critical)
    {
        if (!MultiplayerSession.PvpEnabled || amount <= 0f) return;
        localPvpDamageDealt += Mathf.Min(amount, 1000f);
        if (critical) localPvpHeadShots++;
    }

    internal static bool IsMvp(ushort peerId)
    {
        if (!scores.TryGetValue(peerId, out var candidate) || candidate.Kills <= 0) return false;
        var candidateAimScore = (candidate.Accuracy + candidate.HeadshotRatio) / 2f;
        foreach (var pair in scores)
        {
            if (pair.Value.Kills > candidate.Kills) return false;
            if (pair.Value.Kills == candidate.Kills && (pair.Value.Accuracy + pair.Value.HeadshotRatio) / 2f > candidateAimScore) return false;
        }
        return true;
    }

    internal static string Rank(PlayerPerformance score)
    {
        var total = PerformanceValue(score);
        var mission = MissionManager.main;
        var kills = mission == null || mission.totalEnemyCount <= 0 ? 0f : Mathf.Clamp01((float)mission.killAmount / mission.totalEnemyCount);
        switch (total)
        {
            case < .75f:
                return "D";
            case < .85f:
                return "C";
            case < .9f:
                return "B";
            case < .95f:
                return "A";
        }

        if (kills >= 1f && GameManager.main != null && GameManager.main.swapAmount > 0)
            return GameManager.main.hardMode ? "X" : "U";
        return "S";
    }

    internal static string RankColor(string rank) => rank switch
    {
        "X" => "#F05CFF", "U" => "#FFE35A", "S" => "#FFD34D", "A" => "#75E06B", "B" => "#5EC8FF", "C" => "#C9C9C9",
        _ => "#FF6B6B"
    };

    internal static float PerformanceValue(PlayerPerformance score)
    {
        var mission = MissionManager.main;
        var kills = mission == null || mission.totalEnemyCount <= 0 ? 0f : Mathf.Clamp01((float)mission.killAmount / mission.totalEnemyCount);
        var headshotForRank = score.Hits == 0 ? 1f : score.HeadshotRatio;
        return kills * Mathf.Clamp01(score.Accuracy * .86f + headshotForRank * .26f + score.DamageRatio * .86f);
    }

    private static int KillsFor(ushort peerId) => hostKills.TryGetValue(peerId, out var kills) ? kills : 0;

    private static PlayerPerformance FromPacket(PlayerPerformancePacket packet) => 
        new(packet.HitShots, packet.MissedShots, packet.HeadShots, packet.DamageDealt, packet.DamageReceived, packet.Kills, packet.Deaths);

    private static PlayerPerformancePacket ToPacket(ushort peerId, PlayerPerformance score) =>
        mapScores.TryGetValue(peerId, out var mapScore)
            ? new(peerId, score.Hits, score.Misses, score.Heads, score.DamageDealt, score.DamageReceived, score.Kills,
                score.Deaths, mapScore.Value, MultiplayerSession.CurrentSceneEpoch, mapScore.Revision)
            : new(peerId, score.Hits, score.Misses, score.Heads, score.DamageDealt, score.DamageReceived, score.Kills, score.Deaths);
}
