using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed partial class CustomPropEditorController : MonoBehaviour
{
    private const string RootPath = "MP/CustomProp";
    private static readonly FieldInfo loadStringField = AccessTools.Field(typeof(LevelEditor), "loadString");
    private static readonly FieldInfo selectedField = AccessTools.Field(typeof(LevelEditor), "currentlySelected");
    private static readonly List<CustomPropInstance> runtimeInstances = [];
    internal static readonly Dictionary<Transform, CustomPropInstance> RuntimeProps = new();
    private static int runtimePropScene = int.MinValue;
    private static string runtimeSourceJson = string.Empty;

    private readonly List<CustomPropInstance> instances = [];
    private readonly List<CustomPropMarker> markers = [];

    private LevelEditor editor;
    private GameObject ghost;
    private ICustomPropDefinition placingDefinition;
    private CustomPropMarker shownMarker;
    private ScrollRect advancedLogicPalette;
    private bool listenersInstalled;
    private bool nativeInspectorCaptured;
    private readonly List<NativeInputState> nativeInputs = [];
    private readonly List<NativeLabelState> nativeLabels = [];
    private TMP_Text[]? logicInspectorLabels;
    private CustomPropField[]? logicInspectorFields;
    private RectTransform? logicHelpButton;
    private RectTransform? noteHelpButton;
    private RectTransform? propDetailsButton;
    private LevelPartGame editingLamp;
    private LevelPartGame editingLampAngle;
    private LevelPartGame? editingNote;
    private string? noteValue;

    internal static CustomPropEditorController Ensure(LevelEditor value)
    {
        CustomPropBootstrap.EnsureRegistered();
        if (value == null) return null;
        var controller = value.GetComponent<CustomPropEditorController>();
        if (controller == null) controller = value.gameObject.AddComponent<CustomPropEditorController>();
        controller.editor = value;
        return controller;
    }

    internal static void ReadLevel(LevelEditor value)
    {
        var controller = Ensure(value);
        if (controller == null) return;
        var json = loadStringField == null ? string.Empty : loadStringField.GetValue(value) as string;
        controller.Load(json ?? string.Empty);
        if (loadStringField != null) loadStringField.SetValue(value, RemoveCustomParts(json ?? string.Empty));
    }

    internal static void FinishLevelLoad(LevelEditor value)
    {
        var controller = Ensure(value);
        if (controller != null) controller.RebuildMarkers();
    }

    internal static string WriteLevel(LevelEditor value, string vanilla)
    {
        var controller = Ensure(value);
        return controller == null ? vanilla : controller.Append(vanilla);
    }

    internal static void PrepareRuntime(LevelLoader loader)
    {
        CustomPropBootstrap.EnsureRegistered();
        LogicTickService.ResetRuntime();
        runtimeInstances.Clear();
        RuntimeProps.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= OnRuntimeSceneUnloaded;
        if (loader != null)
        {
            runtimePropScene = loader.gameObject.scene.handle;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += OnRuntimeSceneUnloaded;
        }
        var json = SceneLoader.main == null
            ? (loader == null ? string.Empty : loader.levelCode)
            : SceneLoader.main.levelEditString;
        runtimeSourceJson = json ?? string.Empty;
        WeaponPropRespawnSystem.Prepare(runtimeSourceJson);
        ToggleableLampSystem.PrepareRuntime(runtimeSourceJson);
        runtimeInstances.AddRange(ReadInstances(runtimeSourceJson));
        if (loader != null) MapGameRules.Load(loader.gameObject.scene.handle, runtimeInstances);
        var cleaned = RemoveCustomParts(runtimeSourceJson);
        if (SceneLoader.main != null) SceneLoader.main.levelEditString = cleaned;
        if (loader != null) loader.levelCode = cleaned;
    }

    internal static void CreateRuntime()
    {
        foreach (var instance in runtimeInstances)
        {
            if (instance == null) continue;
            if (instance.UnsupportedConfiguration)
            {
                GunsawMultiplayerPlugin.LogInfo($"Unsupported custom prop configuration: {instance.TypeId} ({instance.Uid}).");
                continue;
            }
            ICustomPropDefinition definition;
            if (!CustomPropRegistry.TryGet(instance.TypeId, out definition))
            {
                GunsawMultiplayerPlugin.LogInfo("Unknown custom prop type: " + instance.TypeId);
                continue;
            }

            var display = string.IsNullOrEmpty(instance.Name) ? definition.DisplayName : instance.Name;
            var gameObject = new GameObject("Custom Prop: " + display + " " + instance.Uid);
            if (definition is not AdvancedLogicDefinition) gameObject.tag = "Activateable";
            gameObject.transform.position = instance.Position;
            gameObject.transform.rotation = Quaternion.Euler(0f, 0f, instance.Rotation);
            if (LogicTickService.CanSimulate) RuntimeProps.Add(gameObject.transform, instance);
            if (definition is ICustomPropAreaDefinition area)
                area.CreateRuntime(gameObject, instance.Data, instance.Size);
            else
                definition.CreateRuntime(gameObject, instance.Data);
        }

        if (SceneLoader.main != null && !string.IsNullOrEmpty(runtimeSourceJson))
            SceneLoader.main.levelEditString = runtimeSourceJson;
    }

    private static void OnRuntimeSceneUnloaded(UnityEngine.SceneManagement.Scene scene)
    {
        if (scene.handle != runtimePropScene) return;
        AdvancedLogicPlayerActions.ResetMap();
        RuntimeProps.Clear();
        runtimeInstances.Clear();
        runtimePropScene = int.MinValue;
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= OnRuntimeSceneUnloaded;
    }

    private void Start()
    {
        if (editor == null) editor = GetComponent<LevelEditor>();
        if (editor == null || editor.spawnButtonPrefab == null) return;
        InstallFieldListeners();
        CaptureNativeInspector();
        CreateButtons();
        CreatePropInspectorButtons();
    }

    private void Load(string json)
    {
        instances.Clear();
        instances.AddRange(ReadInstances(json));
    }

    private string Append(string vanilla)
    {
        SyncInstances();
        Level level;
        try { level = JsonUtility.FromJson<Level>(vanilla); }
        catch { return vanilla; }
        if (level == null) return vanilla;

        var parts = new List<LevelPart>();
        if (level.parts != null)
        {
            foreach (var part in level.parts)
                if (part != null && part.path != RootPath) parts.Add(part);
        }

        foreach (var instance in instances)
            parts.Add(ToPart(instance));

        level.parts = parts.ToArray();
        return JsonUtility.ToJson(level);
    }

    private static List<CustomPropInstance> ReadInstances(string json)
    {
        var result = new List<CustomPropInstance>();
        Level level;
        try { level = JsonUtility.FromJson<Level>(json); }
        catch { return result; }
        if (level == null || level.parts == null) return result;

        foreach (var part in level.parts)
        {
            var instance = ReadInstance(part);
            if (instance != null) result.Add(instance);
        }

        return result;
    }

    private static CustomPropInstance ReadInstance(LevelPart part)
    {
        if (part == null || part.path != RootPath || string.IsNullOrEmpty(part.team)) return null;
        CustomPropPayload payload;
        try { payload = JsonUtility.FromJson<CustomPropPayload>(part.team); }
        catch { return null; }
        if (payload == null || string.IsNullOrEmpty(payload.type)) return null;
        object data = payload.data;
        var unsupported = payload.version is < 0 or > CustomPropPayload.CurrentVersion;
        if (!unsupported && CustomPropRegistry.TryGet(payload.type, out var definition))
        {
            if (definition is AdvancedLogicDefinition)
            {
                var advanced = ParseAdvancedConfiguration(payload.data);
                unsupported = advanced == null;
                if (!unsupported) data = advanced!;
            }
            else data = definition.DeserializeData(payload.data);
        }

        return new CustomPropInstance
        {
            Uid = string.IsNullOrEmpty(payload.uid) ? Guid.NewGuid().ToString("N") : payload.uid,
            TypeId = payload.type,
            Data = data,
            PayloadVersion = unsupported ? payload.version : CustomPropPayload.CurrentVersion,
            UnsupportedConfiguration = unsupported,
            Name = LimitPropText(payload.name, 64).Replace('\r', ' ').Replace('\n', ' '),
            Note = LimitPropText(payload.note, 512),
            Position = part.pos,
            Rotation = part.rot,
            Size = CustomPropInstance.NormalizeSize(part.size)
        };
    }

    private static AdvancedLogicData? ParseAdvancedConfiguration(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var data = JsonUtility.FromJson<AdvancedLogicData>(json);
            if (data == null || data.version is < 0 or > AdvancedLogicData.CurrentVersion) return null;
            data.version = AdvancedLogicData.CurrentVersion;
            return data;
        }
        catch (ArgumentException) { return null; }
    }

    private static string RemoveCustomParts(string json)
    {
        Level level;
        try { level = JsonUtility.FromJson<Level>(json); }
        catch { return json; }
        if (level == null || level.parts == null) return json;

        var parts = new List<LevelPart>();
        foreach (var part in level.parts)
            if (part != null && part.path != RootPath) parts.Add(part);
        level.parts = parts.ToArray();
        return JsonUtility.ToJson(level);
    }

    private static LevelPart ToPart(CustomPropInstance instance)
    {
        string serializedData;
        if (!instance.UnsupportedConfiguration && CustomPropRegistry.TryGet(instance.TypeId, out var definition))
            serializedData = definition.SerializeData(instance.Data);
        else
            serializedData = instance.Data as string ?? string.Empty;

        var payload = new CustomPropPayload
        {
            version = instance.PayloadVersion,
            uid = instance.Uid,
            type = instance.TypeId,
            data = serializedData,
            name = instance.Name,
            note = instance.Note
        };

        var part = new LevelPart(instance.Position, instance.Rotation, RootPath)
        {
            team = JsonUtility.ToJson(payload),
            size = instance.Size
        };
        return part;
    }

    private void RebuildMarkers()
    {
        foreach (var marker in markers)
            if (marker != null)
            {
                marker.gameObject.SetActive(false);
                marker.transform.SetParent(null);
                Destroy(marker.gameObject);
            }
        markers.Clear();
        foreach (var instance in instances) CreateMarker(instance);
    }

    private CustomPropMarker CreateMarker(CustomPropInstance instance)
    {
        CustomPropRegistry.TryGet(instance.TypeId, out var definition);
        if (instance.UnsupportedConfiguration) definition = null;

        var go = new GameObject(definition == null ? "Unknown Custom Prop" : definition.DisplayName);
        go.transform.SetParent(editor == null ? null : editor.transform);
        go.transform.position = instance.Position;
        go.transform.rotation = Quaternion.Euler(0f, 0f, instance.Rotation);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = definition == null ? null : definition.Icon;
        renderer.sortingLayerName = "Foreground";
        renderer.sortingOrder = 250;

        if (definition is ICustomPropAreaDefinition area)
        {
            area.ConfigureEditorRenderer(renderer);
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.size = instance.Size;
            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = renderer.sprite != null ? (Vector2)renderer.sprite.bounds.size : instance.Size;
            collider.autoTiling = true;
        }
        else
        {
            go.AddComponent<CircleCollider2D>().radius = 0.7f;
        }

        var levelPart = go.AddComponent<LevelPartGame>();
        levelPart.part = ToPart(instance);
        levelPart.showId = true;
        levelPart.showActiveId = true;
        levelPart.showTeam = true;
        levelPart.showForce = true;
        levelPart.showSize = true;
        var marker = go.AddComponent<CustomPropMarker>();
        marker.Instance = instance;
        marker.Definition = definition;
        UpdatePropCaption(marker);
        markers.Add(marker);
        return marker;
    }

    private void SyncInstances()
    {
        var known = new HashSet<CustomPropMarker>(markers);
        var duplicates = new List<CustomPropMarker>();
        var copies = new List<(string OriginalUid, CustomPropInstance Copy)>();
        foreach (Transform child in editor.transform)
        {
            var marker = child.GetComponent<CustomPropMarker>();
            if (marker == null || known.Contains(marker)) continue;
            var source = ReadInstance(marker.GetComponent<LevelPartGame>().part) ?? marker.Instance;
            if (source == null) throw new InvalidOperationException("Invalid duplicated custom prop.");
            if (source.UnsupportedConfiguration) marker.Definition = null;
            else if (marker.Definition == null) CustomPropRegistry.TryGet(source.TypeId, out marker.Definition);
            marker.Instance = CloneInstance(source, marker.Definition);
            copies.Add((source.Uid, marker.Instance));
            UpdatePropCaption(marker);
            duplicates.Add(marker);
        }
        RemapAdvancedCopies(copies);
        markers.AddRange(duplicates);
        instances.Clear();
        for (var index = markers.Count - 1; index >= 0; index--)
        {
            var marker = markers[index];
            if (marker == null)
            {
                markers.RemoveAt(index);
                continue;
            }

            marker.Instance.Position = marker.transform.position;
            marker.Instance.Rotation = marker.transform.eulerAngles.z;
            if (marker.Definition is ICustomPropAreaDefinition)
                marker.Instance.Size = CustomPropInstance.NormalizeSize(marker.GetComponent<SpriteRenderer>().size);
            marker.GetComponent<LevelPartGame>().part = ToPart(marker.Instance);
            instances.Add(marker.Instance);
        }
    }

    internal void SynchronizeForReplication()
    {
        SyncInstances();
    }

    internal static bool CanReplicate(LevelPart part)
    {
        try
        {
            var payload = JsonUtility.FromJson<CustomPropPayload>(part.team);
            if (payload == null || string.IsNullOrEmpty(payload.uid))
                return false;
                
            var instance = ReadInstance(part);
            return instance != null && CustomPropRegistry.TryGet(instance.TypeId, out _);
        }
        catch { 
            return false; 
        }
    }

    internal LevelPartGame ApplyReplicatedPart(LevelPartGame? existing, LevelPart part)
    {
        var instance = ReadInstance(part);
        if (instance == null)
            throw new InvalidOperationException("Invalid custom prop payload.");
            
        var marker = existing == null ? null : existing.GetComponent<CustomPropMarker>();
        if (marker != null)
        {
            CustomPropRegistry.TryGet(instance.TypeId, out var definition);
            if (marker.Definition != definition ||
                !string.Equals(marker.Instance.TypeId, instance.TypeId, StringComparison.OrdinalIgnoreCase))
            {
                var replacement = CreateMarker(instance);
                ForgetReplicatedPart(existing!);
                LevelEditorPlusCompatibility.ForgetSelection(editor, marker.gameObject);
                marker.gameObject.SetActive(false);
                marker.transform.SetParent(null);
                Destroy(marker.gameObject);
                marker = replacement;
            }
        }
     
        if (marker == null)
            marker = CreateMarker(instance);
        else
        {
            marker.Instance = instance;
            UpdatePropCaption(marker);
            if (marker.Definition is ICustomPropAreaDefinition)
                marker.GetComponent<SpriteRenderer>().size = instance.Size;
        }
       
        marker.transform.position = instance.Position;
        marker.transform.rotation = Quaternion.Euler(0f, 0f, instance.Rotation);
        var component = marker.GetComponent<LevelPartGame>();
        component.part = part;
        return component;
    }

    internal void RefreshReplicatedInspector(LevelPartGame component)
    {
        if (component.part.path == PaperNoteData.Path)
        {
            if (editingNote != component || noteValue != component.part.team) ShowNoteFields(component);
            return;
        }
        var marker = component.GetComponent<CustomPropMarker>();
        if (marker != null)
        {
            if (marker.Definition == null) return;
            shownMarker = marker;
            ShowGenericFields(marker, false);
            return;
        }
        if (!editor.teamField.isFocused) EnableTeamFieldForPlayerSpawn();
        if (!editor.idField.isFocused) EnableIdFieldForColoredLamp();
        if (!editor.sizeXField.isFocused) EnableSizeFieldForLampAngle();
        if (!editor.forceXField.isFocused) EnableRespawnTimeForWeapon();
    }

    internal void ForgetReplicatedPart(LevelPartGame component)
    {
        var marker = component.GetComponent<CustomPropMarker>();
        if (marker == null) 
            return;
            
        markers.Remove(marker);
        instances.Remove(marker.Instance);
        
        if (shownMarker == marker) 
            shownMarker = null;
    }

    internal void DuplicateSelected()
    {
        SyncInstances();
        RefreshInspectorImmediate();
    }

    internal GameObject[] PasteCustomParts(IEnumerable<LevelPart> parts, Vector3 center)
    {
        var sources = parts.Select(part => ReadInstance(part) ?? throw new InvalidOperationException("Invalid pasted custom prop.")).ToArray();
        var copies = new List<(string OriginalUid, CustomPropInstance Copy)>(sources.Length);
        foreach (var source in sources)
        {
            CustomPropRegistry.TryGet(source.TypeId, out var definition);
            var instance = CloneInstance(source, source.UnsupportedConfiguration ? null : definition);
            instance.Position = (Vector2)center + source.Position;
            copies.Add((source.Uid, instance));
        }
        RemapAdvancedCopies(copies);
        var created = new List<GameObject>();
        try
        {
            foreach (var (_, instance) in copies)
                created.Add(CreateMarker(instance).gameObject);
            return created.ToArray();
        }
        catch
        {
            foreach (var value in created)
            {
                ForgetReplicatedPart(value.GetComponent<LevelPartGame>());
                value.SetActive(false);
                value.transform.SetParent(null);
                Destroy(value);
            }
            throw;
        }
    }

    private void RemapAdvancedCopies(List<(string OriginalUid, CustomPropInstance Copy)> copies)
    {
        static IEnumerable<(AdvancedLogicKind, AdvancedLogicData)> Advanced(IEnumerable<CustomPropInstance> props)
        {
            foreach (var prop in props)
                if (prop.Data is AdvancedLogicData data && CustomPropRegistry.TryGet(prop.TypeId, out var definition)
                    && definition is AdvancedLogicDefinition advanced)
                    yield return (advanced.Kind, data);
        }

        if (copies.Count == 0) return;
        var pasted = copies.Select(entry => entry.Copy).ToArray();
        var programs = Advanced(pasted).ToArray();
        if (programs.Length == 0 && !pasted.Any(prop => prop.Data is PlayerDetectorData detector
                && !string.IsNullOrEmpty(detector.advancedId))) return;
        var existing = markers.Where(marker => marker != null).Select(marker => marker.Instance).ToArray();
        var detectorIds = new HashSet<int>();
        foreach (var prop in existing.Concat(pasted))
        {
            if (prop.Data is PlayerDetectorData detector && int.TryParse(detector.advancedId, out var detectorId))
                detectorIds.Add(detectorId);
            if (prop.Data is AdvancedLogicData data && data.detectorId >= 0)
                detectorIds.Add(data.detectorId);
        }
        var detectorCopies = new Dictionary<int, int>();
        var next = 0;
        foreach (var prop in pasted)
        {
            if (prop.Data is not PlayerDetectorData detector || !int.TryParse(detector.advancedId, out var original) || original < 0) continue;
            if (!detectorCopies.TryGetValue(original, out var replacement))
            {
                while (!detectorIds.Add(next)) next++;
                detectorCopies.Add(original, replacement = next++);
            }
            detector.advancedId = replacement.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        foreach (var (kind, data) in programs)
            if (kind is AdvancedLogicKind.DetectorEvent or AdvancedLogicKind.DetectorState
                && detectorCopies.TryGetValue(data.detectorId, out var replacement))
                data.detectorId = replacement;
        AdvancedLogicCopy.Remap(programs, Advanced(existing));
        var uniqueUids = copies.GroupBy(entry => entry.OriginalUid, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Copy.Uid, StringComparer.OrdinalIgnoreCase);
        foreach (var (kind, data) in programs)
        {
            if (kind != AdvancedLogicKind.QueryEntities || !string.Equals(data.operation?.Trim(), "PropsByUID", StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                var input = AdvancedLogicInput.Parse(data.a);
                if (input.Literal.Type == AdvancedLogicType.String && uniqueUids.TryGetValue(input.Literal.String.Trim(), out var replacement))
                    data.a = "\"" + replacement + "\"";
            }
            catch (InvalidOperationException) { }
        }
    }

    internal void PrepareDuplicate()
    {
        if (editor == null || selectedField == null) return;
        var selected = selectedField.GetValue(editor) as GameObject;
        var marker = selected == null ? null : selected.GetComponent<CustomPropMarker>();
        if (marker == null || marker.Instance == null) return;

        if (marker.Definition is ICustomPropAreaDefinition)
            marker.Instance.Size = CustomPropInstance.NormalizeSize(marker.GetComponent<SpriteRenderer>().size);
        if (shownMarker == marker)
            foreach (var input in GetInputs())
                if (input != null && input.isFocused) CommitField(input);
        marker.GetComponent<LevelPartGame>().part = ToPart(marker.Instance);
    }

    private static CustomPropInstance CloneInstance(CustomPropInstance source, ICustomPropDefinition? definition)
    {
        var serializedData = definition == null
            ? source.Data as string ?? string.Empty
            : definition.SerializeData(source.Data);

        return new CustomPropInstance
        {
            Uid = Guid.NewGuid().ToString("N"),
            TypeId = source.TypeId,
            Data = definition == null ? serializedData : definition.DeserializeData(serializedData),
            PayloadVersion = source.PayloadVersion,
            UnsupportedConfiguration = source.UnsupportedConfiguration,
            Name = source.Name,
            Note = source.Note,
            Position = source.Position,
            Rotation = source.Rotation,
            Size = source.Size
        };
    }

    private void CreateButtons()
    {
        advancedLogicPalette = CreateAdvancedLogicTab();
        var previousByCategory = new Dictionary<CustomPropCategory, RectTransform>();

        foreach (var definition in CustomPropRegistry.All)
        {
            var captured = definition;
            var category = captured.EditorCategory;
            if (category == CustomPropCategory.AdvancedLogic && advancedLogicPalette == null)
                category = CustomPropCategory.Trigger;
            var menu = CategoryMenu(category);
            if (menu == null) continue;
            RectTransform previous;
            if (!previousByCategory.TryGetValue(category, out previous) && menu != advancedLogicPalette?.content.gameObject)
                previous = LastSpawnButton(menu);

            previousByCategory[category] = CreatePaletteButton(menu, previous, captured.DisplayName,
                captured.Description, captured.Icon, () => BeginPlacement(captured));
        }

        if (advancedLogicPalette != null && previousByCategory.TryGetValue(CustomPropCategory.AdvancedLogic, out var last))
            advancedLogicPalette.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, last.anchoredPosition.x + 121f);
        if (advancedLogicPalette != null) CreatePaletteSearch();
    }

    private ScrollRect CreateAdvancedLogicTab()
    {
        var template = editor.triggerMenu?.GetComponentInParent<ScrollRect>(true);
        var viewParent = template?.transform.parent;
        if (viewParent == null || viewParent.parent == null) return null;

        var nativeTabs = new List<Button>();
        TMP_Text heading = null;
        foreach (var button in viewParent.parent.GetComponentsInChildren<Button>(true))
        {
            for (var index = 0; index < button.onClick.GetPersistentEventCount(); index++)
            {
                if (button.onClick.GetPersistentMethodName(index) != "set_text"
                    || button.onClick.GetPersistentTarget(index) is not TMP_Text label || label.transform.parent != viewParent) continue;
                nativeTabs.Add(button);
                heading = label;
                break;
            }
        }
        if (heading == null) return null;

        var palette = CreateEmptyPalette(template, "Advanced Logic Palette");

        var source = nativeTabs.OrderByDescending(button => ((RectTransform)button.transform).anchoredPosition.x).First();
        var sourceRect = (RectTransform)source.transform;
        var tab = Instantiate(source, source.transform.parent);
        tab.name = "Advanced Logic Tab";
        var rect = (RectTransform)tab.transform;
        var tabWidth = sourceRect.rect.width;
        rect.anchoredPosition = sourceRect.anchoredPosition + Vector2.right * tabWidth;
        var icon = tab.GetComponentsInChildren<Image>(true).FirstOrDefault(image =>
            image.transform != tab.transform && image.rectTransform.anchorMin == image.rectTransform.anchorMax);
        if (icon != null)
        {
            icon.sprite = LogicPropIcon.Get("advanced-tab");
            icon.type = Image.Type.Simple;
            icon.color = Color.white;
            icon.preserveAspect = true;
        }
        heading.rectTransform.offsetMin += Vector2.right * tabWidth;

        tab.onClick = new Button.ButtonClickedEvent();
        var nativeViews = Enumerable.Range(0, source.onClick.GetPersistentEventCount())
            .Where(index => source.onClick.GetPersistentMethodName(index) == nameof(GameObject.SetActive))
            .Select(index => source.onClick.GetPersistentTarget(index))
            .OfType<GameObject>().Where(view => view.transform.parent == viewParent).ToArray();
        tab.onClick.AddListener(() =>
        {
            foreach (var view in nativeViews) view.SetActive(false);
            palette.gameObject.SetActive(true);
            heading.text = "Advanced Logic";
        });
        foreach (var nativeTab in nativeTabs)
            nativeTab.onClick.AddListener(() => palette.gameObject.SetActive(false));
        paletteTabs = nativeTabs.Append(tab).ToArray();
        paletteHeading = heading;
        return palette;
    }

    private RectTransform CreatePaletteButton(GameObject menu, RectTransform previous, string name, string description, Sprite sprite, Action onClick)
    {
        var buttonObject = Instantiate(editor.spawnButtonPrefab, menu.transform);
        var rect = buttonObject.GetComponent<RectTransform>();
        if (rect != null)
            rect.anchoredPosition = previous == null ? Vector2.zero : Mathf.Abs(previous.anchoredPosition.y) < 1f
                ? previous.anchoredPosition + Vector2.down * 102f
                : new Vector2(previous.anchoredPosition.x + 121f, 0f);

        var label = buttonObject.GetComponent<TextMeshProUGUI>();
        if (label != null) label.text = name;
        var image = buttonObject.transform.childCount > 1 ? buttonObject.transform.GetChild(1).GetComponent<Image>() : null;
        if (image != null)
        {
            image.sprite = sprite;
            image.preserveAspect = true;
        }
        var click = buttonObject.GetComponent<Button>();
        if (click != null)
        {
            click.onClick.RemoveAllListeners();
            click.onClick.AddListener(() => onClick());
        }
        var icon = buttonObject.GetComponent<SpawnIcon>();
        if (icon != null) icon.descrption = description;
        return rect != null ? rect : previous;
    }

    private GameObject CategoryMenu(CustomPropCategory category)
    {
        switch (category)
        {
            case CustomPropCategory.Basic: return editor.basicMenu;
            case CustomPropCategory.Obstacle: return editor.obstacleMenu;
            case CustomPropCategory.Enemy: return editor.enemyMenu;
            case CustomPropCategory.Decor: return editor.decorMenu;
            case CustomPropCategory.Trigger: return editor.triggerMenu;
            case CustomPropCategory.AdvancedLogic: return advancedLogicPalette.content.gameObject;
            default: return editor.miscMenu;
        }
    }

    private static RectTransform LastSpawnButton(GameObject menu)
    {
        if (menu == null) return null;
        RectTransform previous = null;
        foreach (var existing in menu.GetComponentsInChildren<SpawnIcon>(true))
            if (existing != null) previous = existing.GetComponent<RectTransform>();
        return previous;
    }

    private void InstallFieldListeners()
    {
        if (listenersInstalled) return;
        listenersInstalled = true;
        SetEditable(editor.idField);
        SetEditable(editor.tarIdField);
        SetEditable(editor.teamField);
        SetEditable(editor.forceXField);
        SetEditable(editor.forceYField);
        SetEditable(editor.sizeXField);
        SetEditable(editor.sizeYField);

        if (editor.idField != null)
        {
            editor.idField.onEndEdit.AddListener(value => CommitField(editor.idField));
            editor.idField.onSelect.AddListener(value => BeginColoredLampIdEdit());
            editor.idField.onEndEdit.AddListener(value => CommitColoredLampId(editingLamp, value));
        }
        if (editor.tarIdField != null) editor.tarIdField.onEndEdit.AddListener(value => CommitField(editor.tarIdField));
        editor.idField?.onValueChanged.AddListener(value => CommitNote(value, false));
        editor.tarIdField?.onValueChanged.AddListener(value => CommitNote(value, true));
        if (editor.teamField != null)
        {
            editor.teamField.onEndEdit.AddListener(value => CommitField(editor.teamField));
            editor.teamField.onEndEdit.AddListener(value => CommitPlayerSpawnTeam());
        }
        if (editor.forceXField != null)
        {
            editor.forceXField.onEndEdit.AddListener(value => CommitField(editor.forceXField));
            editor.forceXField.onEndEdit.AddListener(value => CommitWeaponRespawnTime());
        }
        if (editor.forceYField != null) editor.forceYField.onEndEdit.AddListener(value => CommitField(editor.forceYField));
        if (editor.sizeXField != null)
        {
            editor.sizeXField.onEndEdit.AddListener(value => CommitField(editor.sizeXField));
            editor.sizeXField.onSelect.AddListener(value => BeginLampAngleEdit());
            editor.sizeXField.onEndEdit.AddListener(value => CommitLampAngle(editingLampAngle, value));
        }
        if (editor.sizeYField != null) editor.sizeYField.onEndEdit.AddListener(value => CommitField(editor.sizeYField));
    }

    private static void SetEditable(TMP_InputField field)
    {
        if (field == null) return;
        field.interactable = true;
        field.readOnly = false;
        field.contentType = TMP_InputField.ContentType.Standard;
        field.inputType = TMP_InputField.InputType.Standard;
    }

    internal void EnableTeamFieldForPlayerSpawn()
    {
        if (editor == null || editor.teamField == null) return;
        var selected = selectedField == null ? null : selectedField.GetValue(editor) as GameObject;
        var levelPart = selected == null ? null : selected.GetComponent<LevelPartGame>();
        if (levelPart == null || levelPart.part == null || levelPart.part.path != "Building/PlayerSpawn") return;
        levelPart.showTeam = true;
        editor.teamField.text = levelPart.part.team ?? "";
        SetEditable(editor.teamField);
        var label = FindNativeFieldLabel(editor.teamField, "Team");
        if (label != null) label.text = "Team";
        SetPlaceholder(editor.teamField, "ID, name or color (empty = any)");
    }

    internal void CommitPlayerSpawnTeam()
    {
        if (!LevelEditorReplication.CanEdit) return;
        if (editor == null || editor.teamField == null) return;
        var selected = selectedField == null ? null : selectedField.GetValue(editor) as GameObject;
        var levelPart = selected == null ? null : selected.GetComponent<LevelPartGame>();
        if (levelPart == null || levelPart.part == null || levelPart.part.path != "Building/PlayerSpawn") return;
        levelPart.part.team = editor.teamField.text.Trim();
    }

    internal void EnableIdFieldForColoredLamp()
    {
        if (editor == null || editor.idField == null) return;
        var selected = selectedField == null ? null : selectedField.GetValue(editor) as GameObject;
        var levelPart = selected == null ? null : selected.GetComponent<LevelPartGame>();
        if (!IsColoredLamp(levelPart)) return;
        levelPart.showId = true;
        levelPart.idNameOverride = "Activation ID";
        editor.idField.SetTextWithoutNotify(levelPart.part.id.ToString());
        if (editor.idName != null) editor.idName.text = "Activation ID";
        SetEditable(editor.idField);
    }

    private void BeginColoredLampIdEdit()
    {
        var selected = selectedField == null ? null : selectedField.GetValue(editor) as GameObject;
        var levelPart = selected == null ? null : selected.GetComponent<LevelPartGame>();
        editingLamp = IsColoredLamp(levelPart) ? levelPart : null;
    }

    internal void CommitColoredLampId()
    {
        if (editor != null && editor.idField != null && editor.idField.isFocused && editingLamp != null)
            CommitColoredLampId(editingLamp, editor.idField.text);
    }

    private void CommitColoredLampId(LevelPartGame levelPart, string value)
    {
        if (!LevelEditorReplication.CanEdit) return;
        if (!IsColoredLamp(levelPart)) return;
        int id;
        if (!int.TryParse(value, out id)) return;
        levelPart.part.id = Mathf.Max(0, id);
    }

    internal void EnableSizeFieldForLampAngle()
    {
        if (editor == null || editor.sizeXField == null) return;
        var selected = selectedField == null ? null : selectedField.GetValue(editor) as GameObject;
        var levelPart = selected == null ? null : selected.GetComponent<LevelPartGame>();
        if (!IsColoredLamp(levelPart)) return;
        levelPart.showSize = true;
        editor.sizeXField.SetTextWithoutNotify(LampAngle(levelPart.part.size).ToString());
        SetEditable(editor.sizeXField);
        if (editor.sizeYField != null) editor.sizeYField.gameObject.SetActive(false);
        var sizeName = FindNativeFieldLabel(editor.sizeXField, "Size");
        if (sizeName != null) sizeName.text = "Angle";
    }

    private void BeginLampAngleEdit()
    {
        var selected = selectedField == null ? null : selectedField.GetValue(editor) as GameObject;
        var levelPart = selected == null ? null : selected.GetComponent<LevelPartGame>();
        editingLampAngle = IsColoredLamp(levelPart) ? levelPart : null;
    }

    private void CommitLampAngle(LevelPartGame levelPart, string value)
    {
        if (!LevelEditorReplication.CanEdit) return;
        if (!IsColoredLamp(levelPart)) return;
        float angle;
        if (!float.TryParse(value, out angle)) return;
        levelPart.part.size.x = Mathf.Clamp(angle, 1f, 360f);
    }

    private static float LampAngle(Vector2 size)
    {
        return size.x <= 1f ? 360f : Mathf.Clamp(size.x, 1f, 360f);
    }
    
    internal void EnableRespawnTimeForWeapon()
    {
        if (editor == null || editor.forceXField == null) return;
        var selected = selectedField == null ? null : selectedField.GetValue(editor) as GameObject;
        var levelPart = selected == null ? null : selected.GetComponent<LevelPartGame>();
        if (!WeaponPropRespawnSystem.IsWeaponSpawn(levelPart)) return;
        levelPart.showForce = true;
        editor.forceXField.text = WeaponPropRespawnSystem.EditorTime(levelPart.part).ToString();
        SetEditable(editor.forceXField);
       
        if (editor.forceYField != null)
            editor.forceYField.gameObject.SetActive(false);
            
        if (editor.forceName != null)
            editor.forceName.text = "Respawn time";
    }

    internal void CommitWeaponRespawnTime()
    {
        if (!LevelEditorReplication.CanEdit) return;
        if (editor == null || editor.forceXField == null)
            return;
            
        var selected = selectedField == null ? null : selectedField.GetValue(editor) as GameObject;
        var levelPart = selected == null ? null : selected.GetComponent<LevelPartGame>();
        if (!WeaponPropRespawnSystem.IsWeaponSpawn(levelPart)) 
            return;
            
        float value;
        if (float.TryParse(editor.forceXField.text, out value)) 
            WeaponPropRespawnSystem.SetEditorTime(levelPart.part, value);
    }
    
    private static bool IsColoredLamp(LevelPartGame levelPart)
    {
        return levelPart != null && levelPart.part != null &&
               (levelPart.fullName == "Colored Lamp" ||
                (!string.IsNullOrEmpty(levelPart.part.path) &&
                 levelPart.part.path.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0));
    }

    private void Update()
    {
        UpdateInspector();
        UpdateAdvancedSettings();
        UpdatePropDetails();
        if (AdvancedSettingsOpen || PaletteSearchFocused) return;
        if (!LevelEditorReplication.CanEdit)
        {
            EndPlacement();
            return;
        }
        if (placingDefinition == null || editor == null || Camera.main == null) return;
        var position = editor.alignToGrid(Camera.main.ScreenToWorldPoint(Input.mousePosition));
        if (ghost != null) ghost.transform.position = position;
        if (!Input.GetMouseButtonDown(0) || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return;

        var instance = new CustomPropInstance
        {
            Uid = Guid.NewGuid().ToString("N"),
            TypeId = placingDefinition.TypeId,
            Data = placingDefinition.CreateDefaultData(),
            Position = position,
            Rotation = 0f
        };
        instances.Add(instance);
        var marker = CreateMarker(instance);
        editor.SelectPart(marker.GetComponent<Collider2D>());
        EndPlacement();
    }

    internal void RefreshInspectorImmediate()
    {
        shownMarker = null;
        UpdateInspector();
        UpdateAdvancedSettings();
    }

    internal void RestoreNativeInspector()
    {
        editingNote = null;
        if (!nativeInspectorCaptured) CaptureNativeInspector();
        RestoreLogicInspectorLayout();
        foreach (var state in nativeInputs)
        {
            if (state.Input == null) continue;
            SetFieldPicker(state.Input, null);
            state.Input.gameObject.SetActive(state.Active);
            state.Input.interactable = state.Interactable;
            state.Input.readOnly = state.ReadOnly;
            state.Input.contentType = state.ContentType;
            state.Input.inputType = state.InputType;
            state.Input.lineType = state.LineType;
            state.Input.characterLimit = state.CharacterLimit;
            state.Input.richText = state.RichText;
            SetPlaceholder(state.Input, state.Placeholder);
        }
        foreach (var state in nativeLabels)
        {
            if (state.Label == null) continue;
            state.Label.gameObject.SetActive(state.Active);
            state.Label.text = state.Text;
        }
        shownMarker = null;
        if (logicHelpButton != null) logicHelpButton.gameObject.SetActive(false);
        if (noteHelpButton != null) noteHelpButton.gameObject.SetActive(false);
        if (propDetailsButton != null) propDetailsButton.gameObject.SetActive(false);
    }

    private void UpdateInspector()
    {
        if (editor == null || selectedField == null) return;
        var selected = selectedField.GetValue(editor) as GameObject;
        var marker = selected == null ? null : selected.GetComponent<CustomPropMarker>();
        if (logicHelpButton != null)
            logicHelpButton.gameObject.SetActive(marker != null && marker.Definition?.EditorCategory == CustomPropCategory.AdvancedLogic);
        if (propDetailsButton != null)
            propDetailsButton.gameObject.SetActive(marker != null);
        var part = selected == null ? null : selected.GetComponent<LevelPartGame>();
        var note = part != null && part.part?.path == PaperNoteData.Path ? part : null;
        if (noteHelpButton != null) noteHelpButton.gameObject.SetActive(note != null);
        if (note != null)
        {
            RefreshReplicatedInspector(note);
            editor.idField.interactable = editor.tarIdField.interactable = LevelEditorReplication.CanEdit;
            return;
        }
        if (!ReferenceEquals(editingNote, null)) RestoreNativeInspector();
        if (marker == null || marker.Definition == null)
        {
            if (logicInspectorFields != null) RestoreNativeInspector();
            shownMarker = null;
            return;
        }

        var selectionChanged = marker != shownMarker;
        shownMarker = marker;
        if (selectionChanged || !HasGenericInspectorLayout(marker))
            ShowGenericFields(marker, selectionChanged);
    }

    private void CaptureNativeInspector()
    {
        if (nativeInspectorCaptured || editor == null) return;
        nativeInspectorCaptured = true;
        foreach (var input in GetInputs())
        {
            if (input == null) continue;
            var rect = input.GetComponent<RectTransform>();
            nativeInputs.Add(new NativeInputState
            {
                Input = input,
                AnchorMin = rect.anchorMin,
                AnchorMax = rect.anchorMax,
                Pivot = rect.pivot,
                Position = rect.anchoredPosition,
                Size = rect.sizeDelta,
                Active = input.gameObject.activeSelf,
                Interactable = input.interactable,
                ReadOnly = input.readOnly,
                ContentType = input.contentType,
                InputType = input.inputType,
                LineType = input.lineType,
                CharacterLimit = input.characterLimit,
                RichText = input.richText,
                Placeholder = PlaceholderText(input)
            });
        }
        var seen = new HashSet<TMP_Text>();
        foreach (var label in GetLabels())
        {
            if (label == null || !seen.Add(label)) continue;
            nativeLabels.Add(new NativeLabelState
            {
                Label = label,
                Active = label.gameObject.activeSelf,
                Text = label.text
            });
        }
    }

    private void ShowNoteFields(LevelPartGame note)
    {
        editingNote = note;
        noteValue = note.part.team;
        var data = PaperNoteData.Read(noteValue);
        var inputs = GetInputs();
        var labels = GetLabels();
        for (var i = 0; i < inputs.Length; i++)
        {
            var li = i;
            inputs[i].Let(it => it.gameObject.SetActive(li < 2));
            labels[i].Let(it => it.gameObject.SetActive(li < 2));
        }

        editor.idName.text = "Text";
        editor.tarIdName.text = "Thumbnail";
        SetEditable(editor.idField);
        SetEditable(editor.tarIdField);
        editor.idField.interactable = editor.tarIdField.interactable = LevelEditorReplication.CanEdit;
        editor.idField.lineType = TMP_InputField.LineType.MultiLineNewline;
        editor.tarIdField.lineType = TMP_InputField.LineType.SingleLine;
        editor.idField.characterLimit = editor.tarIdField.characterLimit = 0;
        editor.idField.richText = editor.tarIdField.richText = false;
        SetPlaceholder(editor.idField, @"Text, \n, [stop], TMP tags");
        SetPlaceholder(editor.tarIdField, "54 x 114, grayscale, zlib + Base64");
        editor.idField.SetTextWithoutNotify(data.text);
        editor.tarIdField.SetTextWithoutNotify(data.thumbnail);
    }

    private void CommitNote(string value, bool thumbnail)
    {
        if (editingNote == null || !LevelEditorReplication.CanEdit || selectedField.GetValue(editor) as GameObject != editingNote.gameObject)
            return;
        var data = PaperNoteData.Read(editingNote.part.team);
        if (thumbnail)
            data.thumbnail = value;
        else data.text = value;
        editingNote.part.team = noteValue = data.Write();
    }

    private bool HasGenericInspectorLayout(CustomPropMarker marker)
    {
        if (marker.Instance.Data is NoPvpZoneData || marker.Instance.Data is PlayerDetectorData) return true;
        var inputs = GetInputs();
        var fields = DisplayedFields(marker);
        var logicLayout = UsesLogicInspectorLayout(marker);
        if (logicLayout && !ReferenceEquals(logicInspectorFields, fields)) return false;
        var labels = logicLayout ? logicInspectorLabels! : GetLabels();
        var fieldIndex = 0;
        var secondary = false;
        var hasSize = marker.Definition is ICustomPropAreaDefinition;
        var fieldSlots = hasSize ? inputs.Length - 2 : inputs.Length;

        for (var index = 0; index < fieldSlots; index++)
        {
            var shouldBeVisible = fieldIndex < VisibleFieldCount(marker, fields.Length);
            if (inputs[index] != null && inputs[index].gameObject.activeSelf != shouldBeVisible) return false;
            if (shouldBeVisible && !secondary && labels[index] != null && labels[index].text != fields[fieldIndex].Label) return false;
            AdvanceField(fields, ref fieldIndex, ref secondary);
        }
        return !hasSize || (editor.sizeXField.gameObject.activeSelf && editor.sizeYField.gameObject.activeSelf);
    }

    private void ShowGenericFields(CustomPropMarker marker, bool selectionChanged)
    {
        var logicLayout = UsesLogicInspectorLayout(marker);
        if (!logicLayout && logicInspectorFields != null)
        {
            RestoreNativeInspector();
            shownMarker = marker;
        }
        if (marker.Instance.Data is NoPvpZoneData zone)
        {
            RestoreNativeInspector();
            shownMarker = marker;
            foreach (var input in GetInputs())
                if (input != null) input.interactable = false;
            SetEditable(editor.teamField);
            SetEditable(editor.idField);
            var idLabel = FindNativeFieldLabel(editor.idField, "ID");
            if (idLabel != null) idLabel.text = "Activation ID";
            if (!editor.idField.isFocused) editor.idField.SetTextWithoutNotify(zone.activationId.ToString());
            SetPlaceholder(editor.idField, "0 = no activation");
            if (!editor.teamField.isFocused) editor.teamField.SetTextWithoutNotify(zone.team);
            ShowAreaSize(marker);
            SetPlaceholder(editor.teamField, "ID, name or color (empty = everyone)");
            return;
        }
        var detector = marker.Instance.Data is PlayerDetectorData;
        if (detector)
        {
            RestoreNativeInspector();
            shownMarker = marker;
        }
        var inputs = GetInputs();
        var fields = DisplayedFields(marker);
        var definition = marker.Definition as AdvancedLogicDefinition;
        var reference = definition != null && marker.Instance.Data is AdvancedLogicData data
            ? MapUidField(definition, data, fields) ?? fields.FirstOrDefault(IsReferenceInput) : null;
        var labels = logicLayout ? PrepareLogicInspector(inputs, fields) : GetLabels();
        var fieldIndex = 0;
        var secondary = false;
        var hasSize = marker.Definition is ICustomPropAreaDefinition;
        var fieldSlots = hasSize ? inputs.Length - 2 : inputs.Length;

        for (var index = 0; index < fieldSlots; index++)
        {
            var visible = fieldIndex < VisibleFieldCount(marker, fields.Length);
            if (detector && !visible) break;
            var input = inputs[index];
            input.Let(it => it.gameObject.SetActive(visible));
            if (!visible)
            {
                SetFieldPicker(input, null);
                if ((logicLayout || marker.Definition is AdvancedLogicDefinition) && labels[index] != null)
                    labels[index].gameObject.SetActive(false);
                continue;
            }

            var field = fields[fieldIndex];
            SetEditable(input);
            SetFieldPicker(input, !secondary && (field.HasChoices || field == reference)
                ? () => OpenInspectorFieldPicker(marker, field) : null);
            if (!secondary && labels[index] != null)
            {
                labels[index].gameObject.SetActive(true);
                labels[index].text = field.Label;
            }
            SetPlaceholder(input, secondary ? field.SecondaryPlaceholder : field.Placeholder);
            if (input != null && ((!detector && selectionChanged) || !input.isFocused)) input.SetTextWithoutNotify(secondary
                ? field.ReadSecondary(marker.Instance.Data)
                : field.Read(marker.Instance.Data));
            AdvanceField(fields, ref fieldIndex, ref secondary);
        }

        if (detector)
        {
            ShowAreaSize(marker);
        }
        if (hasSize)
            ShowAreaSize(marker);
    }

    private static bool UsesLogicInspectorLayout(CustomPropMarker marker) =>
        marker.Definition?.EditorCategory == CustomPropCategory.AdvancedLogic && marker.Definition is not ICustomPropAreaDefinition;

    private void CreatePropInspectorButtons()
    {
        var delete = editor.objMenu?.GetComponentsInChildren<Button>(true).FirstOrDefault(button =>
            Enumerable.Range(0, button.onClick.GetPersistentEventCount()).Any(index =>
                button.onClick.GetPersistentTarget(index) == editor && button.onClick.GetPersistentMethodName(index) == "DeleteObject"));
        if (delete == null) return;
        var source = (RectTransform)delete.transform;
        var side = source.rect.height;
        var left = source.rect.xMin - side * (1f - source.pivot.x) - 4f;
        var right = source.rect.xMax + side * source.pivot.x + 4f;
        propDetailsButton = AddButton("Prop details", "//", left, OpenPropDetails);
        noteHelpButton = AddButton("Note help", "?", right, () => Application.OpenURL("https://note.expie.fun/"));
        logicHelpButton = AddButton("Advanced Logic help", "?", right, () =>
            Application.OpenURL("https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN"));

        RectTransform AddButton(string name, string label, float offset, Action action)
        {
            var rect = EditorPanelButton(source.parent, label, new Vector2(side, side), action);
            rect.name = name;
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.anchoredPosition = source.anchoredPosition + Vector2.right * offset;
            rect.gameObject.SetActive(false);
            return rect;
        }
    }

    private TMP_Text[] PrepareLogicInspector(TMP_InputField[] inputs, CustomPropField[] fields)
    {
        if (!nativeInspectorCaptured) CaptureNativeInspector();
        foreach (var state in nativeLabels)
            if (state.Label != null) state.Label.gameObject.SetActive(false);

        if (logicInspectorLabels == null)
        {
            logicInspectorLabels = new TMP_Text[inputs.Length];
            for (var index = 0; index < inputs.Length; index++)
            {
                var label = SettingsText(editor.objMenu.transform, "", Vector2.zero, Vector2.zero, 18);
                label.name = "Logic field label";
                label.alignment = TextAlignmentOptions.MidlineLeft;
                FitInspectorLabel(label, 18f);
                logicInspectorLabels[index] = label;
            }
        }
        for (var index = 0; index < inputs.Length; index++)
        {
            var top = 120f + index * 46f;
            PlaceLogicInspectorRow(logicInspectorLabels[index].rectTransform, 0f, 0.64f, 9f, -5f, top);
            if (inputs[index] != null)
                PlaceLogicInspectorRow(inputs[index].GetComponent<RectTransform>(), 0.64f, 1f, 4f, -10f, top);
        }
        logicInspectorFields = fields;
        return logicInspectorLabels;
    }

    private static void FitInspectorLabel(TMP_Text label, float maxSize)
    {
        label.enableWordWrapping = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12f;
        label.fontSizeMax = maxSize;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }

    private static void PlaceLogicInspectorRow(RectTransform rect, float left, float right, float leftInset, float rightInset, float top)
    {
        rect.anchorMin = new Vector2(left, 1f);
        rect.anchorMax = new Vector2(right, 1f);
        rect.offsetMin = new Vector2(leftInset, -top - 38f);
        rect.offsetMax = new Vector2(rightInset, -top);
    }

    private void RestoreLogicInspectorLayout()
    {
        if (logicInspectorFields == null) return;
        foreach (var label in logicInspectorLabels!) label.gameObject.SetActive(false);
        foreach (var state in nativeInputs)
        {
            if (state.Input == null) continue;
            var rect = state.Input.GetComponent<RectTransform>();
            rect.anchorMin = state.AnchorMin;
            rect.anchorMax = state.AnchorMax;
            rect.pivot = state.Pivot;
            rect.anchoredPosition = state.Position;
            rect.sizeDelta = state.Size;
        }
        logicInspectorFields = null;
    }

    private void ShowAreaSize(CustomPropMarker marker)
    {
        var size = marker.GetComponent<SpriteRenderer>().size;
        editor.sizeXField.gameObject.SetActive(true);
        editor.sizeYField.gameObject.SetActive(true);
        SetEditable(editor.sizeXField);
        SetEditable(editor.sizeYField);
        if (!editor.sizeXField.isFocused) editor.sizeXField.SetTextWithoutNotify(size.x.ToString());
        if (!editor.sizeYField.isFocused) editor.sizeYField.SetTextWithoutNotify(size.y.ToString());
    }

    private void CommitField(TMP_InputField input)
    {
        if (!LevelEditorReplication.CanEdit) return;
        if (shownMarker == null || shownMarker.Definition == null) return;

        if (shownMarker.Instance.Data is NoPvpZoneData zone)
        {
            if (input == editor.teamField) zone.team = input.text.Trim();
            if (input == editor.idField && int.TryParse(input.text, out var activationId))
                zone.activationId = Mathf.Max(0, activationId);
            return;
        }
        var fields = DisplayedFields(shownMarker);
        var inputs = GetInputs();
        var fieldIndex = 0;
        var secondary = false;
        var fieldSlots = shownMarker.Definition is ICustomPropAreaDefinition ? inputs.Length - 2 : inputs.Length;
        for (var index = 0; index < fieldSlots && fieldIndex < VisibleFieldCount(shownMarker, fields.Length); index++)
        {
            if (inputs[index] == input)
            {
                if (secondary) fields[fieldIndex].WriteSecondary(shownMarker.Instance.Data, input.text);
                else fields[fieldIndex].Write(shownMarker.Instance.Data, input.text);
                ValidateAdvanced(shownMarker);
                return;
            }
            AdvanceField(fields, ref fieldIndex, ref secondary);
        }
    }

    private static void AdvanceField(CustomPropField[] fields, ref int fieldIndex, ref bool secondary)
    {
        if (fieldIndex >= fields.Length) return;
        if (!secondary && fields[fieldIndex].ReadSecondary != null)
        {
            secondary = true;
            return;
        }
        secondary = false;
        fieldIndex++;
    }

    private TMP_InputField[] GetInputs()
    {
        return new[]
        {
            editor.idField,
            editor.tarIdField,
            editor.teamField,
            editor.forceXField,
            editor.forceYField,
            editor.sizeXField,
            editor.sizeYField
        };
    }

    private TMP_Text[] GetLabels()
    {
        return new TMP_Text[]
        {
            editor.idName,
            editor.tarIdName,
            FindNativeFieldLabel(editor.teamField, "Team"),
            editor.forceName,
            null,
            FindNativeFieldLabel(editor.sizeXField, "Size"),
            null
        };
    }

    private TMP_Text FindNativeFieldLabel(TMP_InputField input, string nativeName)
    {
        if (input == null || editor == null || editor.objMenu == null) return null;

        var inputTransform = input.transform;
        TMP_Text closest = null;
        var closestScore = float.MaxValue;
        var inputPosition = inputTransform.position;
        foreach (var candidate in editor.objMenu.GetComponentsInChildren<TMP_Text>(true))
        {
            if (candidate == null || candidate.transform.IsChildOf(inputTransform)) continue;
            if (logicInspectorLabels != null && Array.IndexOf(logicInspectorLabels, candidate) >= 0) continue;
            if (candidate.GetComponentInParent<TMP_InputField>() != null) continue;
            if (!string.IsNullOrEmpty(nativeName) && candidate.text == nativeName) return candidate;

            var delta = candidate.transform.position - inputPosition;
            if (delta.x > 1f || Mathf.Abs(delta.y) > 35f) continue;
            var score = Mathf.Abs(delta.y) * 10f + Mathf.Abs(delta.x);
            if (score >= closestScore) continue;
            closest = candidate;
            closestScore = score;
        }
        return closest;
    }

    private static void SetPlaceholder(TMP_InputField input, string text)
    {
        if (input == null || input.placeholder == null) return;
        var label = input.placeholder.GetComponent<TextMeshProUGUI>();
        if (label != null) label.text = text ?? string.Empty;
    }

    private static string PlaceholderText(TMP_InputField input)
    {
        if (input == null || input.placeholder == null) return string.Empty;
        var label = input.placeholder.GetComponent<TextMeshProUGUI>();
        return label == null ? string.Empty : label.text;
    }

    private sealed class NativeInputState
    {
        internal TMP_InputField Input;
        internal Vector2 AnchorMin, AnchorMax, Pivot, Position, Size;
        internal bool Active;
        internal bool Interactable;
        internal bool ReadOnly;
        internal TMP_InputField.ContentType ContentType;
        internal TMP_InputField.InputType InputType;
        internal TMP_InputField.LineType LineType;
        internal int CharacterLimit;
        internal bool RichText;
        internal string Placeholder;
    }

    private sealed class NativeLabelState
    {
        internal TMP_Text Label;
        internal bool Active;
        internal string Text;
    }

    private void BeginPlacement(ICustomPropDefinition definition)
    {
        if (!LevelEditorReplication.CanEdit) return;
        EndPlacement();
        editor.curSpawnPath = string.Empty;
        editor.miniHeldObj.sprite = null;
        placingDefinition = definition;
        ghost = new GameObject(definition.DisplayName + " Preview");
        var renderer = ghost.AddComponent<SpriteRenderer>();
        renderer.sprite = definition.Icon;
        renderer.color = new Color(1f, 1f, 1f, 0.55f);
        renderer.sortingLayerName = "Foreground";
        renderer.sortingOrder = 300;
    }

    private void EndPlacement()
    {
        placingDefinition = null;
        if (ghost != null) Destroy(ghost);
        ghost = null;
    }

    private void OnDestroy()
    {
        CloseAdvancedSettings();
        CloseLogicPicker();
        ClosePropDetails();
        EndPlacement();
    }
}
