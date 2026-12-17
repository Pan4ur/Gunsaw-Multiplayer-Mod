using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static partial class TeamSystem
{
    private static readonly List<Team> teams = new();
    private static readonly Dictionary<ushort, string> playerTeams = new();
    private static readonly Dictionary<ushort, int> teamRevisions = new();
    private static readonly Dictionary<string, TMP_Text> teamHeaders = new();
    private static readonly Dictionary<string, TMP_Text> teamPlayers = new();
    private static GameObject panel;
    private static bool cursorVisible;
    private static CursorLockMode cursorLock;
    private static bool cursorWrite;
    private static int panelClosedFrame = -1;
    private static Button changeTeamButton;
    private static RectTransform[] pauseButtons;
    private static Vector2 pauseButtonOffset;
    internal static bool Racewar { get; private set; }
    internal static bool Enabled { get; private set; }
    private static bool configuredEnabled, configuredRacewar;
    private static string configuredSettings, configuredLobby;
    internal static bool BlocksPlayerInput => panel != null || Time.frameCount == panelClosedFrame;

    internal static void Configure(bool enabled, string cfg, bool racewar)
    {
        cfg ??= "";
        if (configuredEnabled == enabled && configuredRacewar == racewar && configuredSettings == cfg && configuredLobby == MultiplayerSession.LobbyId) return;
        configuredEnabled = enabled;
        configuredRacewar = racewar;
        configuredSettings = cfg;
        configuredLobby = MultiplayerSession.LobbyId;
        Enabled = enabled;
        Racewar = enabled && racewar;
        teams.Clear();
        playerTeams.Clear();
        teamRevisions.Clear();
        ClosePanel();
        panel = null;
        if (!enabled) return;
        if (Racewar)
        {
            foreach (var species in NetworkAvatarManager.SwapCharacterNames())
                if (species != "Abomination")
                    teams.Add(new Team { Name = species, Color = SpeciesColor(species) });
            teams.Add(new Team { Name = "Abomination", Color = UnityEngine.Color.white });
            return;
        }
        foreach (var item in (cfg ?? "").Split(';'))
        {
            var pair = item.Split(':');
            if (pair.Length != 2 || string.IsNullOrWhiteSpace(pair[0]) ||
                !ColorUtility.TryParseHtmlString(pair[1].Trim(), out var color)) continue;
            teams.Add(new Team { Name = pair[0].Trim(), Color = color });
        }

        if (teams.Count < 2) Enabled = false;
    }

    internal static void Tick()
    {
        UpdatePauseButton();
        if (!MultiplayerSession.IsActive)
        {
            if (Enabled) Configure(false, "", false);
            return;
        }
        if (!Enabled || !MultiplayerSession.IsInLobby || SceneManager.GetActiveScene().name == "LevelSelect") return;
        if (Racewar || playerTeams.ContainsKey(MultiplayerSession.LocalPeerId)) return;
        if (panel == null) CreatePanel();
        else
        {
            SetCursor(true, CursorLockMode.None);
            UpdatePanel();
        }
    }

    internal static void Choose(string name)
    {
        if (!MultiplayerSession.IsInLobby || !Enabled || Racewar || !HasTeam(name)) return;
        if (MultiplayerSession.IsHost) Set(MultiplayerSession.LocalPeerId, name);
        else MultiplayerSession.Send(new TeamPacket(MultiplayerSession.LocalPeerId, name));
    }

    internal static void ChangeTeam()
    {
        if (!MultiplayerSession.IsInLobby || !Enabled || Racewar) return;
        Set(MultiplayerSession.LocalPeerId, "");
        if (!MultiplayerSession.IsHost)
            MultiplayerSession.Send(new TeamPacket(MultiplayerSession.LocalPeerId, ""));
        Tick();
    }

    internal static void BalanceTeams()
    {
        if (!MultiplayerSession.IsInLobby || !MultiplayerSession.IsHost || !Enabled)
            return;
            
        if (Racewar) return;
        var players = MultiplayerSession.PeerIds().ToList();
        if (!HeadlessLobbyService.IsHeadlessServer) 
            players.Add(MultiplayerSession.LocalPeerId);
            
        var groups = teams
                        .Select(team => team.Name)
                        .Distinct()
                        .ToDictionary(name => name, name => players
                                                                .Where(id => Name(id) == name)
                                                                .ToList()
                                      );
                                      
        foreach (var id in players.Where(id => !HasTeam(Name(id))))
        {
            var smallest = groups
                                .OrderBy(g => g.Value.Count)
                                .First();
                                 
            smallest.Value.Add(id);
            Set(id, smallest.Key);
        }

        while (groups.Count > 1)
        {
            var ordered = groups
                            .OrderBy(group => group.Value.Count)
                            .ToArray();
                            
            var smallest = ordered[0];
            var largest = ordered[ordered.Length - 1];
            if (largest.Value.Count - smallest.Value.Count <= 1)
                break;
                
            var id = largest.Value[largest.Value.Count - 1];
            largest.Value.RemoveAt(largest.Value.Count - 1);
            smallest.Value.Add(id);
            Set(id, smallest.Key);
        }
    }

    internal static void Receive(ushort sender, TeamPacket packet)
    {
        if (!Enabled) return;
        if (MultiplayerSession.IsHost)
        {
            if (Racewar)
            {
                if (sender == packet.PlayerId) SendAll(sender);
                return;
            }
            if (sender != packet.PlayerId || (packet.Team != "" && !HasTeam(packet.Team))) return;
            Set(sender, packet.Team);
            return;
        }

        if (sender != MultiplayerSession.HostPeerId) return;
        if (packet.Revision > 0 && teamRevisions.TryGetValue(packet.PlayerId, out var revision) && packet.Revision <= revision) return;
        if (packet.Revision > 0) teamRevisions[packet.PlayerId] = packet.Revision;
        Set(packet.PlayerId, packet.Team);
    }

    internal static void ForgetPeer(ushort peerId)
    {
        playerTeams.Remove(peerId);
        teamRevisions.Remove(peerId);
    }

    internal static bool SetFromMap(ushort peerId, string name)
    {
        if (!MultiplayerSession.IsHost || !Enabled || Racewar || !HasTeam(name)) return false;
        if (Name(peerId) != name) Set(peerId, name);
        return true;
    }

    internal static void SendAll(ushort peerId)
    {
        if (!MultiplayerSession.IsHost || !Enabled) return;
        foreach (var item in playerTeams) MultiplayerSession.Send(new TeamPacket(item.Key, item.Value, teamRevisions.TryGetValue(item.Key, out var revision) ? revision : 0), peerId);
    }

    public static bool Same(ushort first, ushort second) => PropHuntSystem.FriendlyHunters(first, second) || Enabled && first != 0 &&
                                                              playerTeams.TryGetValue(first, out var a) &&
                                                              playerTeams.TryGetValue(second, out var b) && a == b;

    public static bool IsTeammate(BodyScript other) => IsTeammate(NetworkAvatarManager.PeerIdOfBody(other));

    public static bool IsTeammate(ushort other) => Same(MultiplayerSession.LocalPeerId, other);

    internal static bool BlocksFriendlyDamage(ushort source, ushort target) =>
        source != target && (PropHuntSystem.Enabled || !MultiplayerSession.FriendlyFire) && Same(source, target);

    
    internal static string Name(ushort id) => playerTeams.TryGetValue(id, out var value) ? value : "";

    internal static bool MatchesSpawnTeam(ushort id, string value)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(value) || !playerTeams.TryGetValue(id, out var playerTeam))
            return false;
            
        if (int.TryParse(value, out var teamId))
            return teamId >= 0 && teamId < teams.Count && teams[teamId].Name == playerTeam;
            
        foreach (var team in teams)
        {
            if (!string.Equals(team.Name, playerTeam, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(team.Name, value.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            Color color;
            return ColorUtility.TryParseHtmlString(value.Trim(), out color) && color == team.Color;
        }
        return false;
    }

    internal static Color Color(ushort id)
    {
        foreach (var item in teams)
            if (item.Name == Name(id))
                return item.Color;
        return UnityEngine.Color.white;
    }

    internal static IEnumerable<string> Names()
    {
        foreach (var item in teams) yield return item.Name;
    }

    internal static string Hex(string name)
    {
        foreach (var item in teams)
            if (item.Name == name)
                return UnityEngine.ColorUtility.ToHtmlStringRGB(item.Color);
        return "FFFFFF";
    }

    private static void Set(ushort id, string name)
    {
        var firstSelection = !playerTeams.ContainsKey(id);
       
        if (name == "") 
            playerTeams.Remove(id);
        else 
            playerTeams[id] = name;
        
        if (id == MultiplayerSession.LocalPeerId && name != "")
        {
            ClosePanel();
            if (firstSelection && MultiplayerSession.RespawnAtStart)
                TeleportToTeamSpawn();
        }
        
        if (MultiplayerSession.IsHost)
        {
            var revision = teamRevisions.TryGetValue(id, out var previous) ? previous + 1 : 1;
            teamRevisions[id] = revision;
            MultiplayerSession.Send(new TeamPacket(id, name, revision));
        }
    }

    private static void TeleportToTeamSpawn()
    {
        var body = PlayerScript.player?.bodyScript;
        if (body == null || !body.isAlive || !CustomLevelSpawnSelection.TryGetRandomSpawnPosition(out var pos)) 
            return;
        
        body.transform.position = pos;
        CameraFollow.cam?.CenterToPlayer();
        foreach (var u in UnityEngine.Object.FindObjectsOfType<ObjectUnloader>()) 
            u?.CheckDistance();
    }

    private static int Count(string name)
    {
        var count = 0;
        foreach (var value in playerTeams.Values)
            if (value == name)
                count++;
        return count;
    }

    private static bool HasTeam(string name) => teams.Exists(item => item.Name == name);

    internal static void UpdateRacewarSpecies(ushort peerId, string prefabPath)
    {
        if (!Racewar || !MultiplayerSession.IsHost || peerId == 0 || string.IsNullOrWhiteSpace(prefabPath)) 
            return;
            
        var name = prefabPath.Substring(prefabPath.LastIndexOf('/') + 1);
        
        if (!NetworkAvatarManager.TryResolveCharacterPrefab(name, out _, out var species) || !HasTeam(species))
            species = "Abomination";
      
        if (Name(peerId) != species) 
            Set(peerId, species);
    }

    // compatibility with custom characted mods
    private static Color SpeciesColor(string species)
    {
        // built-in colors are bad for this species
        if (species == "Experiment") return new Color(0.17f, 0.17f, 0.17f);
        if (species == "Icke") return new Color(0.70f, 0.47f, 0.48f);
       
        if (!NetworkAvatarManager.TryResolveCharacterPrefab(species, out var path, out _)) return UnityEngine.Color.white;
        var prefab = Resources.Load<GameObject>(path);
        try
        {
            var chatter = prefab == null ? null : prefab.GetComponentInChildren<Chatter>(true);
            return chatter != null && chatter.TextPrefab != null && chatter.TextPrefab.TryGetComponent<TMP_Text>(out var text) ? text.color : UnityEngine.Color.white;
        }
        finally { NetworkAvatarUtilities.ReleaseCustomCharacterTemplate(path, prefab); }
    }

    private static void UpdatePauseButton()
    {
        var visible = Enabled && !Racewar && MultiplayerSession.IsInLobby;
        var manager = GameManager.main;
        if (changeTeamButton == null)
        {
            if (!visible || manager == null || !manager.paused || manager.pauseMenu == null)
                return;
                
            var buttons = manager.pauseMenu.GetComponentsInChildren<Button>(true);
            var template = buttons
                            .FirstOrDefault(button => Enumerable.Range(0, button.onClick.GetPersistentEventCount())
                            .Any(index => button.onClick.GetPersistentMethodName(index) == nameof(GameManager.UnPause)));
           
            if (template == null) 
                return;
                
            pauseButtons = buttons
                            .Where(button => button.transform.parent == template.transform.parent)
                            .Select(button => (RectTransform)button.transform)
                            .ToArray();
                            
            var bottom = pauseButtons
                            .OrderBy(rect => rect.anchoredPosition.y)
                            .First();
            
            pauseButtonOffset = Vector2.up * (((RectTransform)template.transform).rect.height + 10f) * 0.5f;
            changeTeamButton = UnityEngine.Object.Instantiate(template, template.transform.parent);
            changeTeamButton.name = "Change Team";
            ((RectTransform)changeTeamButton.transform).anchoredPosition = bottom.anchoredPosition - pauseButtonOffset;
            changeTeamButton.GetComponentInChildren<TMP_Text>(true).text = "Change team";
            changeTeamButton.onClick = new Button.ButtonClickedEvent();
            changeTeamButton.onClick.AddListener(() =>
            {
                manager.UnPause();
                ChangeTeam();
            });
            changeTeamButton.gameObject.SetActive(false);
        }

        if (changeTeamButton.gameObject.activeSelf == visible)
            return;
            
        foreach (var rect in pauseButtons)
            if (rect != null)
                rect.anchoredPosition += visible ? pauseButtonOffset : -pauseButtonOffset;
       
        changeTeamButton.gameObject.SetActive(visible);
    }

    private static void CreatePanel()
    {
        var root = new GameObject("TeamSelect", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        var image = root.AddComponent<Image>();
        image.color = new UnityEngine.Color(0f, 0f, 0f, 0.78f);
        var rect = root.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        var title = Text(root.transform, "CHOOSE TEAM", new Vector2(0f, 255f), 30);
        title.fontStyle = FontStyles.Bold;
        var columnWidth = Mathf.Clamp((1720f - 18f * (teams.Count - 1)) / teams.Count, 150f, 400f);
        for (var i = 0; i < teams.Count; i++)
        {
            var team = teams[i];
            var column = new GameObject("TeamColumn", typeof(RectTransform), typeof(Image));
            column.transform.SetParent(root.transform, false);
            var columnRect = column.GetComponent<RectTransform>();
            columnRect.anchoredPosition = new Vector2((i - (teams.Count - 1) * 0.5f) * (columnWidth + 18f), -24f);
            columnRect.sizeDelta = new Vector2(columnWidth, 410f);
            var columnColor = team.Color;
            columnColor.a = 0.18f;
            column.GetComponent<Image>().color = columnColor;

            var header = Text(column.transform, team.Name.ToUpperInvariant(), new Vector2(0f, 160f), 21);
            header.color = team.Color;
            header.fontStyle = FontStyles.Bold;
            header.rectTransform.sizeDelta = new Vector2(columnWidth - 24f, 38f);
            teamHeaders[team.Name] = header;

            var button = new GameObject("Join", typeof(RectTransform), typeof(Image), typeof(Button));
            button.transform.SetParent(column.transform, false);
            var buttonRect = button.GetComponent<RectTransform>();
            buttonRect.anchoredPosition = new Vector2(0f, 108f);
            buttonRect.sizeDelta = new Vector2(columnWidth - 28f, 42f);
            button.GetComponent<Image>().color = team.Color;
            var label = Text(button.transform, "JOIN", Vector2.zero, 18);
            label.rectTransform.sizeDelta = buttonRect.sizeDelta;
            label.color = UnityEngine.Color.white;
            var name = team.Name;
            button.GetComponent<Button>().onClick.AddListener(() => Choose(name));

            var players = Text(column.transform, "", new Vector2(0f, -76f), 16);
            players.alignment = TextAlignmentOptions.TopLeft;
            players.enableWordWrapping = true;
            players.rectTransform.sizeDelta = new Vector2(columnWidth - 34f, 240f);
            teamPlayers[team.Name] = players;
        }

        panel = root;
        cursorVisible = Cursor.visible;
        cursorLock = Cursor.lockState;
        SetCursor(true, CursorLockMode.None);
        UpdatePanel();
    }

    private static TMP_Text Text(Transform parent, string value, Vector2 pos, float size)
    {
        var obj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(600f, 54f);
        var text = obj.GetComponent<TextMeshProUGUI>();
        TMP_Text source = PlayerScript.player == null ? null : PlayerScript.player.ammoText;
        if (source == null)
            foreach (var candidate in Resources.FindObjectsOfTypeAll<TMP_Text>())
                if (candidate != null && candidate.font != null)
                {
                    source = candidate;
                    break;
                }

        if (source != null)
        {
            text.font = source.font;
            text.fontSharedMaterial = source.fontSharedMaterial;
            text.fontStyle = source.fontStyle;
        }

        text.text = value;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        return text;
    }

    private static void UpdatePanel()
    {
        foreach (var team in teams)
        {
            var count = Count(team.Name);
            if (teamHeaders.TryGetValue(team.Name, out var header) && header != null)
                header.text = team.Name.ToUpperInvariant() + "\n<size=14>" + count + " PLAYER" + (count == 1 ? "" : "S") + "</size>";
            if (teamPlayers.TryGetValue(team.Name, out var players) && players != null)
                players.text = PlayersText(team.Name);
        }
    }

    private static string PlayersText(string team)
    {
        var values = new List<string>();
        if (Name(MultiplayerSession.LocalPeerId) == team)
            values.Add(MultiplayerSession.LocalPlayerName + " <size=13>(YOU)</size>");
        foreach (var remote in NetworkAvatarManager.RemotePlayers())
            if (Name(remote.PeerId) == team) values.Add(remote.Name);
        return values.Count == 0 ? "<color=#FFFFFF99>NO PLAYERS</color>" : string.Join("\n", values);
    }

    private static void ClosePanel()
    {
        if (panel == null) return;
        panelClosedFrame = Time.frameCount;
        UnityEngine.Object.Destroy(panel);
        panel = null;
        teamHeaders.Clear();
        teamPlayers.Clear();
        SetCursor(cursorVisible, cursorLock);
    }

    private static void SetCursor(bool visible, CursorLockMode mode)
    {
        cursorWrite = true;
        Cursor.visible = visible;
        Cursor.lockState = mode;
        cursorWrite = false;
    }





    private sealed class Team
    {
        internal string Name;
        internal Color Color;
    }
}
