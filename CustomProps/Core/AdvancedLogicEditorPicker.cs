using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed partial class CustomPropEditorController
{
    private GameObject? logicPickerDialog;
    private CustomPropMarker? logicPickerMarker;

    private void UpdateLogicPicker()
    {
        if (logicPickerDialog != null)
        {
            if (!LevelEditorReplication.CanEdit || shownMarker != logicPickerMarker || Input.GetKeyDown(KeyCode.Escape))
                CloseLogicPicker();
            return;
        }
        if (AdvancedSettingsOpen || !LevelEditorReplication.CanEdit || Controls.IsTextInputSelected
            || !(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            || !(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            || shownMarker is not CustomPropMarker marker || marker.Definition is not AdvancedLogicDefinition definition
            || marker.Instance.Data is not AdvancedLogicData data) return;
        var fields = DisplayedFields(marker);
        if (Input.GetKeyDown(KeyCode.U))
        {
            var field = MapUidField(definition, data, fields) ?? fields.FirstOrDefault(IsReferenceInput);
            if (field != null) OpenInspectorFieldPicker(marker, field);
        }
        else if (Input.GetKeyDown(KeyCode.O) && fields.FirstOrDefault(field => field.HasChoices) is { } operation)
            OpenInspectorFieldPicker(marker, operation);
    }

    private static CustomPropField? MapUidField(AdvancedLogicDefinition definition, AdvancedLogicData data, CustomPropField[] fields) =>
        definition.Kind == AdvancedLogicKind.QueryEntities
            && AdvancedLogicGameOperations.NormalizeOperation(definition.Kind, data.operation) is "PROPSBYUID" or "NPCBYUID"
            ? fields.FirstOrDefault(field => field.Write == definition.Fields[2].Write)
            : null;

    private void OpenInspectorFieldPicker(CustomPropMarker marker, CustomPropField field)
    {
        if (AdvancedSettingsOpen || !LevelEditorReplication.CanEdit || shownMarker != marker) return;
        var data = marker.Instance.Data;
        if (field.HasChoices)
        {
            OpenChoicePicker(marker, field, value => field.Write(data, value));
            return;
        }
        if (marker.Definition is not AdvancedLogicDefinition definition || data is not AdvancedLogicData advanced) return;
        if (field == MapUidField(definition, advanced, DisplayedFields(marker)))
        {
            void WriteUid(string value) => field.Write(data, QuoteLogicString(value));
            void SubmitUid(string value)
            {
                if (value[0] is '"' or '@' or '$') field.Write(data, value);
                else WriteUid(value);
            }
            if (AdvancedLogicGameOperations.NormalizeOperation(definition.Kind, advanced.operation) == "NPCBYUID")
            {
                MapPartUid.ClearCopiedUids(editor);
                var npcs = new Dictionary<string, LevelPartGame>();
                foreach (Transform child in editor.transform)
                {
                    var component = child.GetComponent<LevelPartGame>();
                    if (component == null || !child.gameObject.activeSelf || component.part is not { } part || !MapNpcUid.IsNpc(part))
                        continue;
                    npcs.Add(MapPartUid.Read(part) ?? child.GetInstanceID().ToString(), component);
                }
                OpenLogicPicker(marker, "Select a map NPC", npcs.Select(entry =>
                {
                    var npc = entry.Value;
                    var position = npc.transform.position;
                    return ($"{npc.fullName} ({position.x:0.##}, {position.y:0.##})", entry.Key);
                }), value =>
                {
                    var npc = npcs[value];
                    if (npc != null) WriteUid(MapPartUid.Assign(npc.part, LevelEditorReplication.ObjectId(npc)));
                }, submit: SubmitUid);
                return;
            }
            var choices = markers.Where(other => other != null && other != marker && other.Definition != null)
                .Select(other => (Name: string.IsNullOrEmpty(other.Instance.Name) ? other.Definition.DisplayName : other.Instance.Name,
                    Value: other.Instance.Uid));
            MapPartUid.ClearCopiedUids(editor);
            var screens = editor.transform.Cast<Transform>().Where(child => child.gameObject.activeSelf)
                .Select(child => child.GetComponent<LevelPartGame>())
                .Where(component => component != null && component.part?.path == MapInfoScreens.Path)
                .ToDictionary(component => MapPartUid.Read(component.part) ?? component.GetInstanceID().ToString());
            OpenLogicPicker(marker, "Select a map prop", choices.Concat(screens.Select(entry =>
            {
                var position = entry.Value.transform.position;
                return ($"Info Screen ({position.x:0.##}, {position.y:0.##})", entry.Key);
            })), value =>
            {
                if (!screens.TryGetValue(value, out var screen)) WriteUid(value);
                else if (screen != null) WriteUid(MapPartUid.Assign(screen.part, LevelEditorReplication.ObjectId(screen)));
            }, submit: SubmitUid);
            return;
        }
        OpenReferencePicker(marker, field, value => field.Write(data, value));
    }

    private void OpenChoicePicker(CustomPropMarker marker, CustomPropField field, Action<string> select, bool draft = false)
    {
        var choices = field.ChoiceSource?.Invoke(marker.Instance.Data) ?? field.Choices!;
        OpenLogicPicker(marker, $"Select {field.Label.ToLowerInvariant()}", choices,
            value => select(field.IsValueInput ? QuoteLogicString(value) : value), draft,
            submit: value => select(field.IsValueInput && value[0] is not ('"' or '@' or '$') ? QuoteLogicString(value) : value));
    }

    private static string QuoteLogicString(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t") + "\"";

    private static void SetFieldPicker(TMP_InputField? input, Action? open)
    {
        if (input == null) return;
        var click = input.GetComponentInChildren<LogicFieldPickerClick>(true);
        if (click == null && open != null)
        {
            var rect = SettingsRect(input.transform, "Open field picker", Vector2.zero, Vector2.zero);
            Stretch(rect);
            var surface = OverlayUi.Fill(rect, Color.clear, true);
            surface.canvasRenderer.cullTransparentMesh = false;
            click = rect.gameObject.AddComponent<LogicFieldPickerClick>();
            click.Input = input;
            input.onEndEdit.AddListener(_ => click.gameObject.SetActive(click.Open != null));
        }
        if (click == null) return;
        click.Open = open;
        click.gameObject.SetActive(open != null && !input.isFocused);
    }

    private static readonly AdvancedLogicType[] referenceTypes =
        [AdvancedLogicType.PlayerRef, AdvancedLogicType.EntityRef, AdvancedLogicType.NpcRef, AdvancedLogicType.PropRef];

    private static bool IsReferenceInput(CustomPropField field) =>
        field.IsValueInput && referenceTypes.Any(type => AcceptsReference(field, type));

    private static bool AcceptsReference(CustomPropField field, AdvancedLogicType type) =>
        field.ExpectedType?.IndexOf(type.ToString(), StringComparison.Ordinal) >= 0;

    private void OpenReferencePicker(CustomPropMarker marker, CustomPropField field, Action<string> select, bool draft = false)
    {
        var candidates = new List<(int Id, AdvancedLogicType? Type, string Name, bool Own)>();
        foreach (var other in markers)
        {
            if (other == null || other.Definition is not AdvancedLogicDefinition definition
                || other.Instance.Data is not AdvancedLogicData data) continue;
            try
            {
                var node = new AdvancedLogicNode(other.Instance.Uid, definition.Kind, data);
                var name = string.IsNullOrWhiteSpace(other.Instance.Name) ? definition.DisplayName : other.Instance.Name;
                foreach (var (id, slot) in node.ValueOutputs())
                    candidates.Add((id, node.OutputType(slot), slot >= 0 ? name + " / " + node.Parameters[slot].Name : name, other == marker));
            }
            catch (Exception error) when (error is InvalidOperationException or ArithmeticException) { }
        }
        var choices = candidates.GroupBy(item => item.Id).Where(group => group.Count() == 1)
            .Select(group => group.First()).Where(item => !item.Own && item.Type is AdvancedLogicType type && AcceptsReference(field, type))
            .Select(item => (Name: $"{item.Name} · {item.Type} · @{item.Id}", Value: $"@{item.Id}"));
        OpenLogicPicker(marker, "Select a reference source", choices, select, draft);
    }

    private void OpenLogicPicker(CustomPropMarker marker, string title, IEnumerable<(string Name, string Value)> choices,
        Action<string> select, bool draft = false, Action<string>? submit = null)
    {
        EndPlacement();
        logicPickerMarker = marker;
        const float width = 456f;
        const float rowHeight = 34f;
        const float rowStep = 38f;
        const int pageSize = 128;
        var candidates = choices.OrderBy(choice => choice.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var viewHeight = Mathf.Clamp(candidates.Length, 3, 8) * rowStep;
        var panel = CreateSettingsPanel(title, new Vector2(width + 24f, viewHeight + 134f), out logicPickerDialog);
        if (draft) logicPickerDialog.GetComponent<Canvas>().sortingOrder++;
        var top = panel.sizeDelta.y / 2f;
        var heading = SettingsText(panel, title, new Vector2(0, top - 20f), new Vector2(width, 34f), 23f);
        FitInspectorLabel(heading, 23f);
        var query = DetailsTextBox(panel, "", new Vector2(0, top - 59f), new Vector2(width, 34f), 128, false);
        if (query.placeholder is TMP_Text placeholder) placeholder.text = "Value";

        var viewport = SettingsRect(panel, "Results", new Vector2(0, top - 84f - viewHeight / 2f), new Vector2(width, viewHeight));
        OverlayUi.Fill(viewport, Color.clear, true).canvasRenderer.cullTransparentMesh = false;
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = SettingsRect(viewport, "Options", Vector2.zero, Vector2.zero);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 1f);
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 2f * rowStep;

        void Apply(string value, Action<string> write)
        {
            if (!LevelEditorReplication.CanEdit || shownMarker != marker || logicPickerMarker != marker) return;
            write(value);
            CloseLogicPicker();
            if (!draft)
            {
                ShowGenericFields(marker, true);
                ValidateAdvanced(marker);
            }
        }

        var page = 0;
        Button? previous = null;
        Button? next = null;
        TMP_Text? pageLabel = null;
        if (candidates.Length > pageSize)
        {
            previous = EditorPanelButton(panel, "<", new Vector2(40, 34), () => { page--; Refresh(query.text); }).GetComponent<Button>();
            next = EditorPanelButton(panel, ">", new Vector2(40, 34), () => { page++; Refresh(query.text); }).GetComponent<Button>();
            ((RectTransform)previous.transform).anchoredPosition = new Vector2(-width / 2 + 20, -top + 22);
            ((RectTransform)next.transform).anchoredPosition = new Vector2(width / 2 - 20, -top + 22);
            pageLabel = SettingsText(panel, "", new Vector2(-126, -top + 22), new Vector2(100, 34), 16);
        }

        void Refresh(string term)
        {
            foreach (Transform child in content)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            var matches = candidates.Where(choice => choice.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                || choice.Value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            var pageCount = Math.Max(1, (matches.Length + pageSize - 1) / pageSize);
            page = Mathf.Clamp(page, 0, pageCount - 1);
            if (pageLabel != null)
            {
                var showPages = pageCount > 1;
                pageLabel.gameObject.SetActive(showPages);
                previous!.gameObject.SetActive(showPages);
                next!.gameObject.SetActive(showPages);
                previous.interactable = page > 0;
                next.interactable = page + 1 < pageCount;
                pageLabel.text = $"{page + 1} / {pageCount}";
            }
            var visible = matches.Skip(page * pageSize).Take(pageSize).ToArray();
            content.sizeDelta = new Vector2(width, Mathf.Max(viewHeight, rowStep * visible.Length));
            if (visible.Length == 0)
            {
                var empty = SettingsText(content, "No matches", Vector2.zero, new Vector2(width, rowHeight), 16f);
                PlaceRow(empty.rectTransform, 0, -rowHeight / 2f);
            }
            for (var index = 0; index < visible.Length; index++)
            {
                var choice = visible[index];
                var row = EditorPanelButton(content, choice.Name, new Vector2(width, rowHeight), () => Apply(choice.Value, select));
                var label = row.GetComponentInChildren<TMP_Text>();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.margin = new Vector4(9f, 0f, 9f, 0f);
                FitInspectorLabel(label, 17f);
                PlaceRow(row, 0, -rowHeight / 2f - rowStep * index);
            }
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        query.onValueChanged.AddListener(term =>
        {
            page = 0;
            Refresh(term);
        });
        query.onSubmit.AddListener(value =>
        {
            var text = value.Trim();
            if (text.Length > 0) Apply(text, submit ?? select);
        });
        Refresh("");
        var cancel = EditorPanelButton(panel, "Cancel", new Vector2(132f, 34f), CloseLogicPicker);
        cancel.anchoredPosition = new Vector2(0, -top + 22f);
    }

    private void CloseLogicPicker()
    {
        CloseSettingsPanel(ref logicPickerDialog);
        logicPickerMarker = null;
    }
}

internal sealed class LogicFieldPickerClick : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    internal TMP_InputField Input = null!;
    internal Action? Open;

    public void OnPointerDown(PointerEventData eventData) { }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!Input.IsInteractable() || Open == null) return;
        if (eventData.button == PointerEventData.InputButton.Left) Open();
        else if (eventData.button == PointerEventData.InputButton.Right && LevelEditorReplication.CanEdit)
        {
            gameObject.SetActive(false);
            Input.Select();
            Input.ActivateInputField();
        }
    }
}
