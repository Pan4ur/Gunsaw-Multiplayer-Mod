using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

internal sealed class CustomLevelBrowserUi
{
    private const string CoversUrl = "https://raw.githubusercontent.com/jimmyking9999999/gunsaw-level-editor-plus/main/Images/";
    private readonly GunsawMultiplayerPlugin plugin;
    private readonly TMP_Text template;
    private readonly Button buttonTemplate;
    private readonly GameObject panel;
    private readonly RectTransform panelRect;
    private readonly TMP_InputField search;
    private readonly TMP_Text sortText;
    private readonly TMP_Text stateText;
    private readonly Transform rows;
    private readonly Sprite playIcon;
    private readonly Sprite binIcon;
    private readonly Sprite editIcon;
    private readonly Sprite configureIcon;
    private readonly Button onlineButton;
    private readonly Button localButton;
    private readonly Button addLocalButton;
    private readonly GameObject addLocalPanel;
    private readonly TMP_InputField localName;
    private readonly TMP_InputField localDescription;
    private readonly TMP_Text localCodeStatus;
    private readonly Dictionary<string, Sprite> covers = new Dictionary<string, Sprite>(System.StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> coverFiles = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
    private readonly List<LevelCard> levelCards = new List<LevelCard>();
    private readonly Queue<string> coverQueue = new Queue<string>();
    private readonly HashSet<string> queuedCovers = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    private static CatalogEntry[] cachedLevels = new CatalogEntry[0];
    private CatalogEntry[] onlineLevels = new CatalogEntry[0];
    private CatalogEntry[] localLevels = new CatalogEntry[0];
    private CatalogEntry[] levels = new CatalogEntry[0];
    private SortMode sortMode;
    private bool open;
    private bool loading;
    private bool localMode;
    private string localCode = "";
    private GameObject editLocalPanel;
    private GameObject deleteLocalPanel;
    private CatalogEntry deletingEntry;
    private TMP_InputField editName;
    private TMP_Text editCodeStatus;
    private CatalogEntry editingEntry;
    private string editCode = "";
    private string renderedSearch = "\u0000";
    private SortMode renderedSort = (SortMode)(-1);
    private bool renderedLocalMode;
    private Coroutine rebuildRoutine;
    private Coroutine coverLoadRoutine;
    private bool editorSaveDialog;
    private LevelEditor editorSaveTarget;

    private enum SortMode { Date, Size, Difficulty, Length, Type }

    [System.Serializable]
    private sealed class CatalogEntry
    {
        public string name;
        public string author;
        public string code;
        public string length;
        public string difficulty;
        public string type;
        public string info;
        public string date;
        public bool local;
    }

    private sealed class LevelCard
    {
        internal GameObject root;
        internal Image image;
        internal MultiplayerLobbyUi.CyclingLabel title;
        internal MultiplayerLobbyUi.CyclingLabel author;
        internal TMP_Text details;
        internal TMP_Text rank;
        internal GameObject localActions;
        internal CatalogEntry entry;
    }

    internal static void CacheCatalog(string source)
    {
        var parsed = ParseCatalog(source);
        if (parsed.Length == 0) throw new System.InvalidOperationException("The catalog contains no levels.");
        cachedLevels = parsed;
    }

    internal static string[] CatalogLevelNames() => cachedLevels.Select(level => level.name).Distinct().ToArray();

    internal static string? CatalogLevelCode(string name) =>
        cachedLevels.FirstOrDefault(level => string.Equals(level.name, name, StringComparison.OrdinalIgnoreCase))?.code;

    internal static void OpenEditorSaveDialog(GunsawMultiplayerPlugin plugin, LevelEditor editor, Button buttonTemplate, TMP_Text textTemplate)
    {
        if (plugin == null || editor == null || buttonTemplate == null || textTemplate == null || textTemplate.canvas == null) return;
       
        if (!LevelEditorReplication.CanSave(editor))
        {
            editor.SetInfoText("Wait for the editor to sync before saving.");
            return;
        }
       
        foreach (var existing in Resources.FindObjectsOfTypeAll<Transform>())
            if (existing != null && existing.name == "Editor Local Level Save" && existing.gameObject.scene == editor.gameObject.scene) return;
        var dialog = new CustomLevelBrowserUi(plugin, textTemplate.canvas.transform, textTemplate, buttonTemplate);
        dialog.panel.name = "Editor Local Level Save";
        dialog.editorSaveDialog = true;
        dialog.editorSaveTarget = editor;
        dialog.panelRect.anchoredPosition = Vector2.zero;
        dialog.panelRect.sizeDelta = new Vector2(510f, 430f);
        foreach (Transform child in dialog.panel.transform)
            if (child.gameObject != dialog.addLocalPanel) child.gameObject.SetActive(false);
        dialog.panel.SetActive(true);
        dialog.localName.text = "";
        dialog.localDescription.text = "";
        dialog.localCode = Compression.Compress(editor.GetLevelCode());
        dialog.localCodeStatus.text = "Level code is ready to save.";
        dialog.addLocalPanel.SetActive(true);
        dialog.localName.ActivateInputField();
    }

    internal CustomLevelBrowserUi(GunsawMultiplayerPlugin owner, Transform parent, TMP_Text textTemplate, Button sourceButton)
    {
        plugin = owner;
        template = textTemplate;
        buttonTemplate = sourceButton;
        playIcon = EmbeddedSpriteLoader.Load("GunsawMultiplayer.Assets.UI.play.png", 16f, new Vector2(0.5f, 0.5f));
        binIcon = EmbeddedSpriteLoader.Load("GunsawMultiplayer.Assets.UI.delete.png", 16f, new Vector2(0.5f, 0.5f));
        editIcon = EmbeddedSpriteLoader.Load("GunsawMultiplayer.Assets.UI.edit.png", 16f, new Vector2(0.5f, 0.5f));
        configureIcon = EmbeddedSpriteLoader.Load("GunsawMultiplayer.Assets.UI.configure.png", 16f, new Vector2(0.5f, 0.5f));
        panel = CreatePanel(parent, new Vector2(100f, 0f), new Vector2(600f, 900f));
        panel.transform.SetSiblingIndex(Mathf.Max(0, parent.childCount - 2));
        panel.name = "Custom Level Browser";
        panelRect = panel.GetComponent<RectTransform>();
        CreateText(panel.transform, "CUSTOM LEVEL BROWSER", new Vector2(-30f, 410f), new Vector2(460f, 38f), 21, TextAlignmentOptions.Left, FontStyles.UpperCase);
        var close = CreateButton(panel.transform, "", new Vector2(250f, 410f), new Vector2(36f, 36f));
        close.name = "Close level browser";
        MultiplayerLobbyUi.CreateIcon(close.transform, MultiplayerLobbyUi.LobbyIcon.Close, new Color(0.88f, 0.89f, 0.91f));
        close.onClick.AddListener(() => SetOpen(false));
        search = CreateInput(panel.transform, new Vector2(-128f, 360f), new Vector2(284f, 40f), "Search levels");
        search.onValueChanged.AddListener(_ => Rebuild());
        var diceIcon = EmbeddedSpriteLoader.Load("GunsawMultiplayer.Assets.UI.dice.png", 16f, new Vector2(0.5f, 0.5f));
        var random = CreateIconButton(panel.transform, new Vector2(42f, 360f), new Vector2(40f, 40f), diceIcon, new Color(0.55f, 0.38f, 0.08f, 1f), "Random level");
        random.onClick.AddListener(StartRandomLevel);
        var sort = CreateButton(panel.transform, "SORT: DATE", new Vector2(170f, 360f), new Vector2(200f, 40f));
        sortText = sort.GetComponentInChildren<TMP_Text>();
        sort.onClick.AddListener(NextSort);
        stateText = CreateText(panel.transform, "Open the browser to load levels.", new Vector2(0f, 318f), new Vector2(540f, 28f), 13, TextAlignmentOptions.Center);
        rows = CreateScroll(panel.transform, new Vector2(0f, -25f), new Vector2(550f, 648f));
        onlineButton = CreateButton(panel.transform, "ONLINE", new Vector2(-145f, -397f), new Vector2(170f, 38f));
        localButton = CreateButton(panel.transform, "LOCAL", new Vector2(38f, -397f), new Vector2(170f, 38f));
        addLocalButton = CreateButton(panel.transform, "ADD LEVEL", new Vector2(195f, -397f), new Vector2(112f, 38f));
        onlineButton.onClick.AddListener(() => SetMode(false));
        localButton.onClick.AddListener(() => SetMode(true));
        addLocalButton.onClick.AddListener(OpenAddLevel);
        addLocalPanel = CreatePanel(panel.transform, Vector2.zero, new Vector2(510f, 430f));
        addLocalPanel.name = "Add Local Level";
        CreateText(addLocalPanel.transform, "SAVE LOCAL LEVEL", new Vector2(0f, 172f), new Vector2(460f, 32f), 21, TextAlignmentOptions.Center, FontStyles.UpperCase);
        localName = CreateInput(addLocalPanel.transform, new Vector2(0f, 118f), new Vector2(440f, 40f), "Level name", 80);
        localDescription = CreateInput(addLocalPanel.transform, new Vector2(0f, 62f), new Vector2(440f, 40f), "Description", 240);
        localCodeStatus = CreateText(addLocalPanel.transform, "No level code pasted.", new Vector2(0f, -2f), new Vector2(440f, 28f), 13, TextAlignmentOptions.Center);
        var paste = CreateButton(addLocalPanel.transform, "PASTE", new Vector2(-76f, -48f), new Vector2(140f, 40f));
        var copy = CreateButton(addLocalPanel.transform, "COPY", new Vector2(76f, -48f), new Vector2(140f, 40f));
        paste.onClick.AddListener(PasteLocalCode);
        copy.onClick.AddListener(CopyLocalCode);
        var save = CreateButton(addLocalPanel.transform, "SAVE", new Vector2(-75f, -158f), new Vector2(130f, 40f));
        var cancel = CreateButton(addLocalPanel.transform, "CANCEL", new Vector2(75f, -158f), new Vector2(130f, 40f));
        save.onClick.AddListener(SaveLocalLevel);
        cancel.onClick.AddListener(CloseAddLocalLevel);
        addLocalPanel.SetActive(false);
        CreateEditLocalPanel();
        CreateDeleteLocalPanel();
        LoadLocalLevels();
        SetMode(false);
        panel.SetActive(false);
    }

    internal void Toggle() => SetOpen(!open);

    internal bool IsOpen => open;

    internal bool IsReady => panel != null && panelRect != null && addLocalPanel != null && localName != null && localDescription != null && localCodeStatus != null;

    internal void SetOpen(bool value)
    {
        if (!IsReady) return;
        open = value;
        if (!value)
        {
            panelRect.anchoredPosition = new Vector2(100f, 0f);
            if (rebuildRoutine != null) plugin.StopCoroutine(rebuildRoutine);
            rebuildRoutine = null;
            if (coverLoadRoutine != null) plugin.StopCoroutine(coverLoadRoutine);
            coverLoadRoutine = null;
            coverQueue.Clear();
            queuedCovers.Clear();
            addLocalPanel.SetActive(false);
            if (editLocalPanel != null) editLocalPanel.SetActive(false);
            if (deleteLocalPanel != null) deleteLocalPanel.SetActive(false);
        }
        panel.SetActive(value);
        if (value)
        {
            if (!localMode && !loading && onlineLevels.Length == 0) plugin.StartCoroutine(LoadCatalog());
            if (localMode) Rebuild(true);
        }
    }

    internal void Tick()
    {
        if (!panel.activeSelf) return;
        var target = open ? 650f : 100f;
        panelRect.anchoredPosition = new Vector2(Mathf.Lerp(panelRect.anchoredPosition.x, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime)), 0f);
        if (!open && Mathf.Abs(panelRect.anchoredPosition.x - target) < 1f) panel.SetActive(false);
    }

    private IEnumerator LoadCatalog()
    {
        loading = true;
        stateText.text = "Loading custom levels...";
        while (!plugin.customLevelCatalogReady && string.IsNullOrEmpty(plugin.customLevelCatalogError)) yield return null;
        if (!plugin.customLevelCatalogReady)
        {
            stateText.text = "Could not load levels: " + plugin.customLevelCatalogError;
            loading = false;
            yield break;
        }
        onlineLevels = cachedLevels;
        if (!localMode) levels = onlineLevels;
        yield return LoadCoverManifest();
        stateText.text = onlineLevels.Length == 0 ? "No levels found." : onlineLevels.Length + " levels loaded.";
        Rebuild(true);
        loading = false;
    }

    private void SetMode(bool useLocal)
    {
        if (!useLocal)
        {
            addLocalPanel?.SetActive(false);
            editLocalPanel?.SetActive(false);
            deleteLocalPanel?.SetActive(false);
        }
        
        localMode = useLocal;
        levels = localMode ? localLevels : onlineLevels;
        renderedSearch = "\u0000";
        renderedLocalMode = !localMode;
        MultiplayerLobbyUi.SetModeButton(onlineButton, !localMode);
        MultiplayerLobbyUi.SetModeButton(localButton, localMode);
        addLocalButton.gameObject.SetActive(true);
        onlineButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(-145f, -397f);
        localButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(38f, -397f);
        if (!localMode && open && !loading && onlineLevels.Length == 0) plugin.StartCoroutine(LoadCatalog());
        if (open) Rebuild(true);
    }

    private void OpenAddLevel()
    {
        if (localMode)
            OpenAddLocalLevel();
        else
            Application.OpenURL("https://gunsaw-level-codes.jimmyking.dev/");
    }

    private void OpenAddLocalLevel()
    {
        localName.text = "";
        localDescription.text = "";
        localCode = "";
        localCodeStatus.text = "No level code pasted.";
        addLocalPanel.SetActive(true);
        localName.ActivateInputField();
    }

    private void SaveLocalLevel()
    {
        var name = localName.text.Trim();
        var description = localDescription.text.Trim();
        var code = localCode.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code))
        {
            stateText.text = "Enter a level name and code.";
            return;
        }
        try
        {
            CustomLevelCode.DecodeAndValidateLevelCode(code);
            var entry = new CatalogEntry
            {
                name = name,
                author = "LOCAL",
                code = code,
                info = description,
                date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                type = "LOCAL",
                local = true
            };
            var saved = new List<CatalogEntry>(localLevels) { entry };
            localLevels = saved.ToArray();
            SaveLocalLevels();
            levels = localLevels;
            if (editorSaveDialog)
            {
                editorSaveTarget?.SetInfoText("Saved new local level: " + name + ".");
                UnityEngine.Object.Destroy(panel);
                return;
            }
            addLocalPanel.SetActive(false);
            Rebuild(true);
        }
        catch (System.Exception exception)
        {
            stateText.text = "Could not save level: " + exception.Message;
        }
    }

    private void CloseAddLocalLevel()
    {
        if (editorSaveDialog)
        {
            UnityEngine.Object.Destroy(panel);
            return;
        }
        addLocalPanel.SetActive(false);
    }

    private void PasteLocalCode()
    {
        localCode = (GUIUtility.systemCopyBuffer ?? "").Trim();
        localCodeStatus.text = string.IsNullOrEmpty(localCode) ? "Clipboard does not contain a level code." :
            "Level code pasted: " + FormatSize(Encoding.UTF8.GetByteCount(localCode));
    }

    private void CopyLocalCode()
    {
        if (string.IsNullOrEmpty(localCode))
        {
            localCodeStatus.text = "Paste a level code first.";
            return;
        }
        GUIUtility.systemCopyBuffer = localCode;
        localCodeStatus.text = "Level code copied.";
    }

    private void CreateEditLocalPanel()
    {
        editLocalPanel = CreatePanel(panel.transform, Vector2.zero, new Vector2(510f, 400f));
        editLocalPanel.name = "Edit Local Level";
        CreateText(editLocalPanel.transform, "EDIT LOCAL LEVEL", new Vector2(0f, 150f), new Vector2(460f, 32f),
            21, TextAlignmentOptions.Center, FontStyles.UpperCase);
        editName = CreateInput(editLocalPanel.transform, new Vector2(0f, 94f), new Vector2(440f, 40f), "Level name", 80);
        editCodeStatus = CreateText(editLocalPanel.transform, "", new Vector2(0f, 30f), new Vector2(440f, 44f),
            13, TextAlignmentOptions.Center);
        editCodeStatus.enableWordWrapping = true;
        var paste = CreateButton(editLocalPanel.transform, "REPLACE CODE", new Vector2(-92f, -28f), new Vector2(170f, 40f));
        var copy = CreateButton(editLocalPanel.transform, "COPY CODE", new Vector2(92f, -28f), new Vector2(170f, 40f));
        var save = CreateButton(editLocalPanel.transform, "SAVE", new Vector2(-75f, -136f), new Vector2(130f, 40f));
        var cancel = CreateButton(editLocalPanel.transform, "CANCEL", new Vector2(75f, -136f), new Vector2(130f, 40f));
        paste.onClick.AddListener(ReplaceEditedCode);
        copy.onClick.AddListener(CopyEditedCode);
        save.onClick.AddListener(SaveEditedLevel);
        cancel.onClick.AddListener(() => editLocalPanel.SetActive(false));
        editLocalPanel.SetActive(false);
    }

    private void CreateDeleteLocalPanel()
    {
        deleteLocalPanel = CreatePanel(panel.transform, Vector2.zero, new Vector2(420f, 220f));
        deleteLocalPanel.name = "Delete Local Level";
        CreateText(deleteLocalPanel.transform, "DELETE LEVEL?", new Vector2(0f, 66f), new Vector2(380f, 32f),
            21, TextAlignmentOptions.Center, FontStyles.UpperCase);
        var message = CreateText(deleteLocalPanel.transform, "", new Vector2(0f, 20f), new Vector2(360f, 32f),
            14, TextAlignmentOptions.Center);
        message.name = "Message";
        var confirm = CreateButton(deleteLocalPanel.transform, "DELETE", new Vector2(-78f, -58f), new Vector2(130f, 40f));
        confirm.GetComponent<Image>().color = new Color(0.55f, 0.1f, 0.1f, 1f);
        var cancel = CreateButton(deleteLocalPanel.transform, "CANCEL", new Vector2(78f, -58f), new Vector2(130f, 40f));
        confirm.onClick.AddListener(ConfirmDeleteLocalLevel);
        cancel.onClick.AddListener(CloseDeleteLocalLevel);
        deleteLocalPanel.SetActive(false);
    }

    private void OpenDeleteLocalLevel(CatalogEntry entry)
    {
        if (entry == null) return;
        deletingEntry = entry;
        foreach (var text in deleteLocalPanel.GetComponentsInChildren<TMP_Text>(true))
            if (text.name == "Message") text.text = "Delete \"" + (entry.name ?? "Untitled") + "\"?";
        addLocalPanel.SetActive(false);
        editLocalPanel.SetActive(false);
        deleteLocalPanel.SetActive(true);
    }

    private void ConfirmDeleteLocalLevel()
    {
        var entry = deletingEntry;
        CloseDeleteLocalLevel();
        DeleteLocalLevel(entry);
    }

    private void CloseDeleteLocalLevel()
    {
        deletingEntry = null;
        deleteLocalPanel.SetActive(false);
    }

    private void OpenEditLocalLevel(CatalogEntry entry)
    {
        if (entry == null) return;
        editingEntry = entry;
        editName.text = entry.name ?? "";
        editCode = entry.code ?? "";
        editCodeStatus.text = "Current code: " + FormatSize(Encoding.UTF8.GetByteCount(editCode));
        addLocalPanel.SetActive(false);
        editLocalPanel.SetActive(true);
        editName.ActivateInputField();
    }

    private void ReplaceEditedCode()
    {
        editCode = (GUIUtility.systemCopyBuffer ?? "").Trim();
        editCodeStatus.text = string.IsNullOrEmpty(editCode) ? "Clipboard does not contain a level code." :
            "Replacement code pasted: " + FormatSize(Encoding.UTF8.GetByteCount(editCode));
    }

    private void CopyEditedCode()
    {
        if (string.IsNullOrEmpty(editCode))
        {
            editCodeStatus.text = "No level code to copy.";
            return;
        }
        GUIUtility.systemCopyBuffer = editCode;
        editCodeStatus.text = "Level code copied.";
    }

    private void SaveEditedLevel()
    {
        if (editingEntry == null) return;
        var name = editName.text.Trim();
        var code = editCode.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code))
        {
            editCodeStatus.text = "Enter a level name and code.";
            return;
        }
        try
        {
            CustomLevelCode.DecodeAndValidateLevelCode(code);
            editingEntry.name = name;
            editingEntry.code = code;
            editingEntry.date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            SaveLocalLevels();
            editLocalPanel.SetActive(false);
            Rebuild(true);
        }
        catch (System.Exception exception)
        {
            editCodeStatus.text = "Could not save level: " + exception.Message;
        }
    }

    private static string LocalLevelsPath => Path.Combine(Paths.ConfigPath, "GunsawMultiplayer.LocalLevels.txt");

    private void LoadLocalLevels()
    {
        try
        {
            if (File.Exists(LocalLevelsPath)) localLevels = ReadLocalLevels().ToArray();
        }
        catch (System.Exception e)
        {
            localLevels = new CatalogEntry[0];
            GunsawMultiplayerPlugin.LogInfo("Could not load local levels: " + e.GetType().Name + ": " + e.Message);
        }
    }

    internal static string? LocalLevelCode(string name)
    {
        if (!File.Exists(LocalLevelsPath)) return null;
        var matches = ReadLocalLevels().Where(level => string.Equals(level.name, name, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0].code : null;
    }

    private static IEnumerable<CatalogEntry> ReadLocalLevels()
    {
        foreach (var line in File.ReadLines(LocalLevelsPath))
        {
            var fields = line.Split(new[] { '|' }, 4);
            if (fields.Length != 4) continue;
            var name = DecodeLocalValue(fields[0]);
            var code = DecodeLocalValue(fields[2]);
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code)) continue;
            yield return new CatalogEntry
            {
                name = name,
                info = DecodeLocalValue(fields[1]),
                code = code,
                date = DecodeLocalValue(fields[3]),
                author = "LOCAL",
                type = "LOCAL",
                local = true
            };
        }
    }

    private void SaveLocalLevels()
    {
        Directory.CreateDirectory(Paths.ConfigPath);
        var lines = new List<string>(localLevels.Length);
        foreach (var entry in localLevels)
            lines.Add(EncodeLocalValue(entry.name) + "|" + EncodeLocalValue(entry.info) + "|" +
                EncodeLocalValue(entry.code) + "|" + EncodeLocalValue(entry.date));
        File.WriteAllLines(LocalLevelsPath, lines.ToArray());
    }

    private static string EncodeLocalValue(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));

    private static string DecodeLocalValue(string value)
    {
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); }
        catch (System.Exception e)
        {
            GunsawMultiplayerPlugin.LogInfo("Invalid encoded local-level value: " + e.Message);
            return "";
        }
    }

    private static CatalogEntry[] ParseCatalog(string source)
    {
        var matches = Regex.Matches(source ?? "", "\\{\\s*\\\"name\\\"\\s*:\\s*\\\"(?<name>(?:\\\\.|[^\\\"])*)\\\"\\s*,\\s*\\\"author\\\"\\s*:\\s*\\\"(?<author>(?:\\\\.|[^\\\"])*)\\\"\\s*,\\s*\\\"code\\\"\\s*:\\s*\\\"(?<code>(?:\\\\.|[^\\\"])*)\\\"\\s*,\\s*\\\"length\\\"\\s*:\\s*\\\"(?<length>(?:\\\\.|[^\\\"])*)\\\"\\s*,\\s*\\\"difficulty\\\"\\s*:\\s*\\\"(?<difficulty>(?:\\\\.|[^\\\"])*)\\\"\\s*,\\s*\\\"type\\\"\\s*:\\s*\\\"(?<type>(?:\\\\.|[^\\\"])*)\\\"\\s*,\\s*\\\"info\\\"\\s*:\\s*\\\"(?<info>(?:\\\\.|[^\\\"])*)\\\"\\s*,\\s*\\\"date\\\"\\s*:\\s*\\\"(?<date>(?:\\\\.|[^\\\"])*)\\\"", RegexOptions.Singleline);
        var result = new List<CatalogEntry>(matches.Count);
        foreach (Match match in matches)
            result.Add(new CatalogEntry
            {
                name = Decode(match, "name"), author = Decode(match, "author"), code = Decode(match, "code"),
                length = Decode(match, "length"), difficulty = Decode(match, "difficulty"), type = Decode(match, "type"),
                info = Decode(match, "info"), date = Decode(match, "date")
            });
        return result.ToArray();
    }

    private static string Decode(Match match, string name) => Regex.Unescape(match.Groups[name].Value);

    private IEnumerator LoadCoverManifest()
    {
        using (var request = UnityWebRequest.Get("https://api.github.com/repos/jimmyking9999999/gunsaw-level-editor-plus/git/trees/main?recursive=1"))
        {
            yield return request.SendWebRequest();
            if (request.isNetworkError || request.isHttpError) yield break;
            var matches = Regex.Matches(request.downloadHandler.text ?? "", "\\\"path\\\"\\s*:\\s*\\\"Images/(?<name>(?:\\\\.|[^\\\"])*)\\.png\\\"", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            foreach (Match match in matches)
            {
                var name = Regex.Unescape(match.Groups["name"].Value);
                var key = NormalizeName(name);
                if (!string.IsNullOrEmpty(key) && !coverFiles.ContainsKey(key)) coverFiles.Add(key, name);
            }
        }
    }

    private string FindCoverName(string levelName)
    {
        var key = NormalizeName(levelName);
        string fileName;
        if (coverFiles.TryGetValue(key, out fileName)) return fileName;
        foreach (var pair in coverFiles)
            if (pair.Key.Contains(key) || key.Contains(pair.Key)) return pair.Value;
        return levelName;
    }

    private static string NormalizeName(string value)
    {
        var source = Regex.Replace(value ?? "", "\\s*\\([^)]*\\)", "");
        var builder = new StringBuilder(source.Length);
        foreach (var character in source)
            if (char.IsLetterOrDigit(character)) builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private void StartRandomLevel()
    {
        var query = search.text.Trim();
        var filtered = levels.Where(entry => entry != null && Matches(entry, query)).ToArray();
        if (filtered.Length == 0) return;
        var entry = filtered[UnityEngine.Random.Range(0, filtered.Length)];
        plugin.StartCatalogCustomLevel(entry.code, entry.name ?? "Untitled");
    }

    private void NextSort()
    {
        sortMode = (SortMode)(((int)sortMode + 1) % 5);
        sortText.text = "SORT: " + sortMode.ToString().ToUpperInvariant();
        Rebuild();
    }

    private void Rebuild(bool force = false)
    {
        if (rows == null) return;
        var query = search == null ? "" : search.text.Trim();
        if (!force && query == renderedSearch && sortMode == renderedSort && localMode == renderedLocalMode) return;
        renderedSearch = query;
        renderedSort = sortMode;
        renderedLocalMode = localMode;
        var filtered = new List<CatalogEntry>();
        foreach (var entry in levels)
            if (entry != null && Matches(entry, query)) filtered.Add(entry);
        filtered.Sort(Compare);
        if (rebuildRoutine != null) plugin.StopCoroutine(rebuildRoutine);
        rebuildRoutine = plugin.StartCoroutine(RebuildRows(filtered));
    }

    private IEnumerator RebuildRows(List<CatalogEntry> filtered)
    {
        foreach (var card in levelCards) card.root.SetActive(false);
        for (var index = 0; index < filtered.Count; index++)
        {
            var card = index < levelCards.Count ? levelCards[index] : CreateLevelCard();
            BindLevelCard(card, filtered[index]);
            card.root.SetActive(true);
            if ((index & 3) == 3) yield return null;
        }
        if (!loading) stateText.text = filtered.Count + " of " + levels.Length + " levels";
        rebuildRoutine = null;
    }

    private bool Matches(CatalogEntry entry, string query)
    {
        if (string.IsNullOrEmpty(query)) return true;
        return Contains(entry.name, query) || Contains(entry.author, query) || Contains(entry.info, query) || Contains(entry.type, query) || Contains(entry.difficulty, query) || Contains(entry.length, query);
    }

    private static bool Contains(string value, string query) => (value ?? "").IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0;

    private int Compare(CatalogEntry left, CatalogEntry right)
    {
        var comparison = sortMode == SortMode.Size ? CodeSize(right).CompareTo(CodeSize(left)) :
            sortMode == SortMode.Date ? string.Compare(right.date, left.date, System.StringComparison.OrdinalIgnoreCase) :
            string.Compare(SortValue(left), SortValue(right), System.StringComparison.OrdinalIgnoreCase);
        return comparison != 0 ? comparison : string.Compare(left.name, right.name, System.StringComparison.OrdinalIgnoreCase);
    }

    private string SortValue(CatalogEntry entry)
    {
        if (sortMode == SortMode.Difficulty) return entry.difficulty ?? "";
        if (sortMode == SortMode.Length) return entry.length ?? "";
        return entry.type ?? "";
    }

    private static int CodeSize(CatalogEntry entry) => Encoding.UTF8.GetByteCount(entry.code ?? "");

    private LevelCard CreateLevelCard()
    {
        var root = new GameObject("Level", typeof(RectTransform), typeof(LayoutElement), typeof(Image), typeof(Outline));
        root.transform.SetParent(rows, false);
        root.GetComponent<LayoutElement>().preferredHeight = 118f;
        var image = root.GetComponent<Image>();
        var outline = root.GetComponent<Outline>();
        outline.effectColor = new Color(0.25f, 0.235f, 0.28f, 1f);
        outline.effectDistance = new Vector2(1f, -1f);
        var shade = new GameObject("Shade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); shade.transform.SetParent(root.transform, false); var shadeRect = shade.GetComponent<RectTransform>(); shadeRect.anchorMin = Vector2.zero; shadeRect.anchorMax = Vector2.one; shadeRect.offsetMin = Vector2.zero; shadeRect.offsetMax = Vector2.zero; shade.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.62f);
        var title = CreateText(root.transform, "", new Vector2(-50f, 35f), new Vector2(390f, 30f), 18, TextAlignmentOptions.Left, FontStyles.Bold);
        title.margin = new Vector4(12f, 0f, 0f, 0f);
        var author = CreateText(root.transform, "", new Vector2(-50f, 10f), new Vector2(390f, 22f), 13, TextAlignmentOptions.Left);
        author.margin = new Vector4(12f, 0f, 0f, 0f);
        var details = CreateText(root.transform, "", new Vector2(-50f, -32f), new Vector2(390f, 42f), 12, TextAlignmentOptions.Left);
        details.margin = new Vector4(12f, 0f, 0f, 0f);
        details.enableWordWrapping = true;
        var rank = CreateText(root.transform, "", new Vector2(145f, 0f), new Vector2(42f, 50f), 42, TextAlignmentOptions.Center, FontStyles.Bold);
        var card = new LevelCard { root = root, image = image, title = title.gameObject.AddComponent<MultiplayerLobbyUi.CyclingLabel>(), author = author.gameObject.AddComponent<MultiplayerLobbyUi.CyclingLabel>(), details = details, rank = rank };
        var play = CreatePlayButton(root.transform, new Vector2(220f, 0f), new Vector2(50f, 50f));
        play.onClick.AddListener(() => { if (card.entry != null) plugin.StartCatalogCustomLevel(card.entry.code, card.entry.name ?? "Untitled"); });
        var actions = new GameObject("Local Actions", typeof(RectTransform));
        actions.transform.SetParent(root.transform, false);
        var configure = CreateIconButton(actions.transform, new Vector2(90f, 0f), new Vector2(50f, 50f),
            configureIcon, new Color(0.1f, 0.24f, 0.48f, 1f), "Configure");
        configure.onClick.AddListener(() => { if (card.entry != null) plugin.OpenCustomLevelEditor(card.entry.code, card.entry.name ?? "Untitled"); });
        configure.GetComponent<RectTransform>().sizeDelta = new Vector2(34f, 34f);
        var edit = CreateIconButton(actions.transform, new Vector2(130f, 0f), new Vector2(50f, 50f), editIcon,
            new Color(0.55f, 0.38f, 0.08f, 1f), "Edit");
        edit.onClick.AddListener(() => OpenEditLocalLevel(card.entry));
        edit.GetComponent<RectTransform>().sizeDelta = new Vector2(34f, 34f);
        var remove = CreateDeleteButton(actions.transform, new Vector2(170f, 0f), new Vector2(50f, 50f));
        remove.onClick.AddListener(() => OpenDeleteLocalLevel(card.entry));
        remove.GetComponent<RectTransform>().sizeDelta = new Vector2(34f, 34f);
        card.localActions = actions;
        levelCards.Add(card);
        return card;
    }

    private void BindLevelCard(LevelCard card, CatalogEntry entry)
    {
        card.entry = entry;
        card.image.sprite = null;
        card.image.color = entry.local ? new Color(0.3f, 0.3f, 0.3f, 0.96f) : CoverColor(entry.type);
        card.title.SetValue(entry.name ?? "Untitled");
        card.author.SetValue(entry.local ? "LOCAL" : "BY " + (entry.author ?? "Unknown"));
        card.details.text = entry.local ? (string.IsNullOrWhiteSpace(entry.info) ? "No description." : entry.info) + "\n" +
            (entry.date ?? "Unknown date") + "  |  " + FormatSize(CodeSize(entry)) :
            (entry.difficulty ?? "?").ToUpperInvariant() + "  |  " + (entry.length ?? "?").ToUpperInvariant() + "  |  " + (entry.type ?? "?").ToUpperInvariant() + "\n" + (entry.date ?? "Unknown date") + "  |  " + FormatSize(CodeSize(entry));
        var rank = CustomLevelProgress.Rank(entry.code);
        card.rank.gameObject.SetActive(!string.IsNullOrEmpty(rank));
        if (!string.IsNullOrEmpty(rank))
        {
            card.rank.text = rank;
            card.rank.color = CustomLevelProgress.RankColor(entry.code);
        }
        card.localActions.SetActive(entry.local);
        if (!entry.local)
        {
            Sprite cover;
            if (covers.TryGetValue(entry.name, out cover))
            {
                card.image.sprite = cover;
                card.image.color = Color.white;
            }
            else QueueCover(entry.name);
        }
    }

    private void DeleteLocalLevel(CatalogEntry entry)
    {
        var saved = new List<CatalogEntry>(localLevels);
        if (!saved.Remove(entry)) return;
        localLevels = saved.ToArray();
        levels = localLevels;
        SaveLocalLevels();
        Rebuild(true);
    }

    internal bool SaveLocalLevelFromEditor(string originalCode, string levelName, string replacementCode)
    {
        if (string.IsNullOrWhiteSpace(originalCode) || string.IsNullOrWhiteSpace(replacementCode)) return false;
        CatalogEntry target = null;
        foreach (var entry in localLevels)
            if (entry != null && entry.code == originalCode && entry.name == levelName)
            {
                target = entry;
                break;
            }
        if (target == null)
            foreach (var entry in localLevels)
                if (entry != null && entry.code == originalCode)
                {
                    target = entry;
                    break;
                }
        if (target == null) return false;
        target.code = replacementCode;
        target.date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        SaveLocalLevels();
        if (panel != null && localMode) Rebuild(true);
        return true;
    }

    private void QueueCover(string levelName)
    {
        if (string.IsNullOrWhiteSpace(levelName) || covers.ContainsKey(levelName) || !queuedCovers.Add(levelName)) return;
        coverQueue.Enqueue(levelName);
        if (coverLoadRoutine == null) coverLoadRoutine = plugin.StartCoroutine(LoadCovers());
    }

    private IEnumerator LoadCovers()
    {
        while (coverQueue.Count > 0)
        {
            if (panel == null || !open) break;
            var levelName = coverQueue.Dequeue();
            yield return LoadCover(levelName);
        }
        coverLoadRoutine = null;
    }

    private IEnumerator LoadCover(string levelName)
    {
        Sprite cover;
        if (covers.TryGetValue(levelName, out cover))
        {
            yield break;
        }
        var fileName = FindCoverName(levelName);
        using (var request = UnityWebRequest.Get(CoversUrl + Uri.EscapeDataString(fileName) + ".png"))
        {
            yield return request.SendWebRequest();
            if (panel == null || !open) yield break;
            if (request.isNetworkError || request.isHttpError) yield break;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, request.downloadHandler.data)) { UnityEngine.Object.Destroy(texture); yield break; }
            cover = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            covers[levelName] = cover;
            foreach (var card in levelCards)
                if (card.root != null && card.root.activeInHierarchy && card.image != null && card.entry != null && !card.entry.local &&
                    string.Equals(card.entry.name, levelName, System.StringComparison.OrdinalIgnoreCase))
                {
                    card.image.sprite = cover;
                    card.image.color = Color.white;
                }
        }
    }

    private static string FormatSize(int bytes) => bytes < 1024 ? bytes + " B" : (bytes / 1024f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " KiB";

    private static Color CoverColor(string type)
    {
        var value = (type ?? "").ToLowerInvariant();
        if (value.Contains("elimination")) return new Color(0.36f, 0.12f, 0.12f, 0.96f);
        if (value.Contains("parkour")) return new Color(0.12f, 0.28f, 0.36f, 0.96f);
        if (value.Contains("hybrid")) return new Color(0.28f, 0.2f, 0.36f, 0.96f);
        return new Color(0.18f, 0.28f, 0.18f, 0.96f);
    }

    private GameObject CreatePanel(Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = new Color(0.075f, 0.071f, 0.086f, 1f);
        var outline = go.GetComponent<Outline>(); outline.effectColor = new Color(0.25f, 0.235f, 0.28f, 1f); outline.effectDistance = new Vector2(1f, -1f);
        Rect(go.GetComponent<RectTransform>(), position, size);
        return go;
    }

    private Button CreateButton(Transform parent, string label, Vector2 position, Vector2 size)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        var source = buttonTemplate.targetGraphic as Image;
        image.sprite = source == null ? null : source.sprite; image.material = source == null ? null : source.material; image.color = Color.white;
        var button = go.GetComponent<Button>(); button.targetGraphic = image; button.colors = MultiplayerLobbyUi.MenuButtonColors(buttonTemplate.colors);
        image.CrossFadeColor(button.colors.normalColor * button.colors.colorMultiplier, 0f, true, true);
        Rect(go.GetComponent<RectTransform>(), position, size);
        CreateText(go.transform, label, Vector2.zero, size, label == "▶" ? 28 : 14, TextAlignmentOptions.Center).raycastTarget = false;
        return button;
    }

    private Button CreatePlayButton(Transform parent, Vector2 position, Vector2 size)
    {
        return CreateIconButton(parent, position, size, playIcon, new Color(0.1f, 0.45f, 0.1f, 1f), "Play");
    }

    private Button CreateDeleteButton(Transform parent, Vector2 position, Vector2 size)
    {
        return CreateIconButton(parent, position, size, binIcon, new Color(0.62f, 0.1f, 0.1f, 1f), "Delete");
    }

    private Button CreateIconButton(Transform parent, Vector2 position, Vector2 size, Sprite sprite, Color color,
        string label)
    {
        var button = CreateButton(parent, "", position, size);
        var background = button.GetComponent<Image>();
        background.sprite = null;
        background.material = null;
        background.color = Color.white;
        var colors = button.colors;
        colors.highlightedColor = Color.Lerp(colors.highlightedColor, color, 0.3f);
        button.colors = colors;
        if (sprite == null) return button;
        var icon = new GameObject(label + " Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        icon.transform.SetParent(button.transform, false);
        Rect(icon.GetComponent<RectTransform>(), Vector2.zero, new Vector2(32f, 32f));
        var iconImage = icon.GetComponent<Image>();
        iconImage.sprite = sprite;
        iconImage.color = Color.white;
        iconImage.raycastTarget = false;
        return button;
    }

    private TMP_InputField CreateInput(Transform parent, Vector2 position, Vector2 size, string placeholder, int characterLimit = 80)
    {
        var go = new GameObject("Search", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline), typeof(TMP_InputField));
        go.transform.SetParent(parent, false); Rect(go.GetComponent<RectTransform>(), position, size);
        var image = go.GetComponent<Image>(); image.color = new Color(0.058f, 0.054f, 0.068f, 1f);
        var outline = go.GetComponent<Outline>(); outline.effectColor = new Color(0.3f, 0.28f, 0.33f, 1f); outline.effectDistance = new Vector2(1f, -1f);
        var field = go.GetComponent<TMP_InputField>(); field.targetGraphic = image; field.characterLimit = characterLimit;
        field.caretColor = new Color(1f, 0.56f, 0.3f);
        field.selectionColor = new Color(0.75f, 0.38f, 0.17f, 0.45f);
        if (size.y > 60f) field.lineType = TMP_InputField.LineType.MultiLineNewline;
        var text = CreateText(go.transform, "", Vector2.zero, new Vector2(size.x - 16f, size.y), 15, TextAlignmentOptions.Left); text.margin = new Vector4(8f, 0f, 8f, 0f); text.enableWordWrapping = size.y > 60f; field.textViewport = text.rectTransform; field.textComponent = text;
        var hint = CreateText(go.transform, placeholder, Vector2.zero, new Vector2(size.x - 16f, size.y), 15, TextAlignmentOptions.Left); hint.margin = new Vector4(8f, 0f, 8f, 0f); hint.color = new Color(0.7f, 0.7f, 0.7f, 0.55f); hint.enableWordWrapping = size.y > 60f; field.placeholder = hint;
        return field;
    }

    private Transform CreateScroll(Transform parent, Vector2 position, Vector2 size)
    {
        var view = new GameObject("Level Scroll", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask), typeof(ScrollRect)); view.transform.SetParent(parent, false); Rect(view.GetComponent<RectTransform>(), position, size);
        view.GetComponent<Image>().color = new Color(0.058f, 0.054f, 0.068f, 1f); view.GetComponent<Mask>().showMaskGraphic = true;
        var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)); content.transform.SetParent(view.transform, false);
        var contentRect = content.GetComponent<RectTransform>(); contentRect.anchorMin = new Vector2(0f, 1f); contentRect.anchorMax = new Vector2(1f, 1f); contentRect.pivot = new Vector2(0.5f, 1f); contentRect.anchoredPosition = new Vector2(0f, -5f); contentRect.sizeDelta = new Vector2(-18f, 0f);
        var layout = content.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(7, 7, 7, 7); layout.spacing = 7; layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = view.GetComponent<ScrollRect>(); scroll.viewport = view.GetComponent<RectTransform>(); scroll.content = contentRect; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 28f;
        var barObject = new GameObject("Scrollbar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Scrollbar)); barObject.transform.SetParent(view.transform, false);
        var barRect = barObject.GetComponent<RectTransform>(); barRect.anchorMin = new Vector2(1f, 0f); barRect.anchorMax = new Vector2(1f, 1f); barRect.pivot = new Vector2(1f, 0.5f); barRect.anchoredPosition = new Vector2(-4f, 0f); barRect.sizeDelta = new Vector2(11f, -10f); barObject.GetComponent<Image>().color = new Color(0.12f, 0.11f, 0.14f, 0.9f);
        var handle = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); handle.transform.SetParent(barObject.transform, false); var handleRect = handle.GetComponent<RectTransform>(); handleRect.anchorMin = Vector2.zero; handleRect.anchorMax = Vector2.one; handleRect.offsetMin = new Vector2(2f, 2f); handleRect.offsetMax = new Vector2(-2f, -2f); handle.GetComponent<Image>().color = new Color(0.65f, 0.65f, 0.65f, 0.95f);
        var bar = barObject.GetComponent<Scrollbar>(); bar.targetGraphic = handle.GetComponent<Image>(); bar.handleRect = handleRect; bar.direction = Scrollbar.Direction.BottomToTop; scroll.verticalScrollbar = bar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        return content.transform;
    }

    private TMP_Text CreateText(Transform parent, string value, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false); Rect(go.GetComponent<RectTransform>(), position, size);
        var text = go.GetComponent<TextMeshProUGUI>(); text.font = template.font; text.fontSharedMaterial = template.fontSharedMaterial; text.color = new Color(0.88f, 0.89f, 0.91f); text.fontSize = fontSize; text.alignment = alignment; text.fontStyle = style; text.text = value; text.enableWordWrapping = false; return text;
    }

    private static void Rect(RectTransform rect, Vector2 position, Vector2 size) { rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f); rect.pivot = new Vector2(0.5f, 0.5f); rect.anchoredPosition = position; rect.sizeDelta = size; }
}
