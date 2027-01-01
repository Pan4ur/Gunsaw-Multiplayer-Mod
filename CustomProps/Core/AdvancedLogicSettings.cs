using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed partial class CustomPropEditorController
{
    private RectTransform? advancedSettingsPanel;
    private CustomPropMarker? advancedSettingsMarker;
    private AdvancedLogicData? advancedSettingsData;
    private (string Operation, string Scope, string Audience, string Playback, bool InteractionVisible) advancedPanelLayout;
    private CustomPropMarker? fieldMarker;
    private string? fieldOperation;
    private string? fieldScope;
    private string? fieldPresentationMode;
    private CustomPropField[] displayedFields = [];
    private int advancedSettingsClosedFrame = -1;
    private const int InlineAdvancedFieldCount = 6;

    private static bool UsesExtendedFields(AdvancedLogicDefinition? definition) =>
        definition?.Kind is AdvancedLogicKind.CustomInput or AdvancedLogicKind.Hud or AdvancedLogicKind.Sound
            or AdvancedLogicKind.Effect or AdvancedLogicKind.AddonQuery or AdvancedLogicKind.Interaction or AdvancedLogicKind.PlayerAction;

    private static bool UsesExtendedFields(CustomPropMarker marker, int total) =>
        UsesExtendedFields(marker.Definition as AdvancedLogicDefinition) || marker.Definition is AdvancedLogicDefinition && total > 7;

    private static int VisibleFieldCount(CustomPropMarker marker, int total) =>
        marker.Definition is AdvancedLogicDefinition { Kind: AdvancedLogicKind.PlayerAction } ? 4
        : marker.Definition is AdvancedLogicDefinition { Kind: AdvancedLogicKind.CustomInput } ? 5
        : UsesExtendedFields(marker, total) ? Math.Min(InlineAdvancedFieldCount, total) : total;

    private CustomPropField[] DisplayedFields(CustomPropMarker marker)
    {
        if (marker.Definition is MessageDefinition messageDefinition && marker.Instance.Data is MessageData message)
            return messageDefinition.DisplayedFields(message);
        var fields = marker.Definition?.Fields ?? [];
        if (marker.Definition is not AdvancedLogicDefinition definition || marker.Instance.Data is not AdvancedLogicData data)
            return fields;
        var presentationMode = definition.Kind switch
        {
            AdvancedLogicKind.Sound => data.soundMode,
            AdvancedLogicKind.Hud => data.hudAudience,
            _ => null
        };
        if (fieldMarker == marker && fieldOperation == data.operation && fieldScope == data.scope
            && fieldPresentationMode == presentationMode) return displayedFields;
        fieldMarker = marker;
        fieldOperation = data.operation;
        fieldScope = data.scope;
        fieldPresentationMode = presentationMode;
        if (definition.Kind == AdvancedLogicKind.PlayerAction && AdvancedLogicGameOperations.TryGet(definition.Kind, data.operation, out var action))
        {
            var actionFields = new List<CustomPropField>
            {
                fields[0], fields[1], WithLogicHint(fields[2], "Player", action.Inputs[0].Expected), fields[5]
            };
            for (var index = 1; index < action.Inputs.Length; index++)
            {
                var input = action.Inputs[index];
                actionFields.Add(input.Optional
                    ? new CustomPropField(input.Label, input.Expected, CustomPropFieldType.Text,
                        value => ((AdvancedLogicData)value).attribution, (value, text) => ((AdvancedLogicData)value).attribution = text)
                        { ExpectedType = input.Expected, IsValueInput = true }
                    : WithLogicHint(fields[index + 2], input.Label, input.Expected));
            }
            actionFields.Add(fields[6]);
            return displayedFields = actionFields.ToArray();
        }
        if (AdvancedLogicGameOperations.TryGetFamily(definition.Kind, out var family)
            && AdvancedLogicGameOperations.TryGet(definition.Kind, data.operation, out var registered))
        {
            var operationFields = new List<CustomPropField>(fields.Length);
            var argumentCount = AdvancedLogicGameOperations.ArgumentCount(definition.Kind, registered, data);
            for (var index = 0; index < fields.Length; index++)
            {
                var argumentIndex = Array.IndexOf(family.ArgumentFields, index);
                if (argumentIndex >= 0)
                {
                    if (argumentIndex < argumentCount)
                    {
                        var input = registered.Inputs[argumentIndex];
                        var hint = definition.Kind == AdvancedLogicKind.Hud && argumentIndex == 0
                            ? presentationMode?.Trim().ToUpperInvariant() switch
                            {
                                "PLAYER" => "PlayerRef",
                                "TEAM" => "String (team name)",
                                _ => "Null (all players)"
                            }
                            : input.Expected;
                        operationFields.Add(WithLogicHint(fields[index], input.Label, hint));
                    }
                }
                else if (index != family.ResultField)
                {
                    if (definition.Kind == AdvancedLogicKind.Hud && (argumentCount == 0 && index == 4
                        || argumentCount < 2 && index is 3 or >= 7 and <= 12)) continue;
                    if (fields[index].DataBinding is { Name: nameof(AdvancedLogicData.cameraDuration) or nameof(AdvancedLogicData.cameraCurve) }
                        && !AdvancedLogicNode.HasTransitionSettings(definition.Kind, registered.Id)) continue;
                    if (definition.Kind == AdvancedLogicKind.Sound && registered.Id != "PLAY" && index >= 7) continue;
                    if (definition.Kind == AdvancedLogicKind.Effect && registered.Id == "DESTROY" && index == 7) continue;
                    operationFields.Add(fields[index]);
                }
                else if (registered.Result is AdvancedLogicType result)
                    operationFields.Add(WithLogicHint(fields[index], $"{result} result", fields[index].Placeholder));
                else if (registered.HasResult)
                    operationFields.Add(fields[index]);
            }
            if (definition.Kind is AdvancedLogicKind.Sound or AdvancedLogicKind.Effect && operationFields.Remove(fields[7]))
                operationFields.Insert(3, fields[7]);
            return displayedFields = operationFields.ToArray();
        }
        var operation = AdvancedLogicGameOperations.NormalizeOperation(definition.Kind, data.operation);
        if (definition.Kind == AdvancedLogicKind.Math)
        {
            var count = AdvancedLogicOperations.MathArgumentCount(operation);
            return displayedFields = count switch
            {
                1 => [fields[0], fields[1], fields[4]],
                2 => [fields[0], fields[1], fields[2], fields[4]],
                _ => [fields[0], fields[1], fields[2], WithLogicHint(fields[3], operation == "CLAMP" ? "C (Maximum)" : "C (Fraction)", "Float"), fields[4]]
            };
        }
        int[] omitted = definition.Kind switch
        {
            AdvancedLogicKind.Boolean when operation == "NOT" => [2],
            AdvancedLogicKind.ModifyVariable when operation is "RESET" or "TOGGLE" => [3, 7, 8],
            AdvancedLogicKind.ModifyVariable when operation != "COMPAREEXCHANGE" => [7, 8],
            AdvancedLogicKind.Debug when operation is "CONTEXT" or "VARIABLES" => [2, 3],
            AdvancedLogicKind.Debug when operation != "FORMAT" => [3],
            AdvancedLogicKind.BeforeEvent when operation == "DAMAGE" => [4, 5],
            AdvancedLogicKind.BeforeEvent when operation == "DEATH" => [3, 4, 5],
            AdvancedLogicKind.BeforeEvent when operation != "ITEMPICKUP" => [3, 5],
            AdvancedLogicKind.BeforeEvent => [3],
            AdvancedLogicKind.EventControl when operation == "CANCEL" => [2],
            AdvancedLogicKind.EntityEvent when operation is not ("DAMAGED" or "HEALED") => [3],
            AdvancedLogicKind.VariableEvent when !string.Equals(data.scope?.Trim(), "Player", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(data.scope?.Trim(), "Entity", StringComparison.OrdinalIgnoreCase) => [7],
            _ => []
        };
        return displayedFields = omitted.Length == 0 ? fields : fields.Where((_, index) => !omitted.Contains(index)).ToArray();
    }

    private static CustomPropField WithLogicHint(CustomPropField field, string label, string hint) =>
        new(label, hint, field.Type, field.Read, field.Write)
        {
            ExpectedType = hint,
            IsValueInput = field.IsValueInput,
            ChoiceSource = label switch
            {
                "Weapon" => _ => CustomPropField.NamedChoices(WeaponPresetProvider.AllWeapons()
                    .Where(preset => AdvancedPlayerActionPacket.IsShortName(preset.name)).Select(preset => preset.name)),
                "Species" => _ => CustomPropField.NamedChoices(NetworkAvatarManager.SwapCharacterNames()),
                _ => field.ChoiceSource
            },
            Choices = field.Choices
        };

    internal bool AdvancedSettingsOpen => logicPickerDialog != null || propDetailsDialog != null
        || Time.frameCount == advancedSettingsClosedFrame;

    private void UpdateAdvancedSettings()
    {
        UpdateLogicPicker();
        var marker = shownMarker;
        if (!LevelEditorReplication.CanEdit || editor.objMenu == null || marker == null
            || marker.Definition is not AdvancedLogicDefinition definition || marker.Instance.Data is not AdvancedLogicData data)
        {
            CloseAdvancedSettings();
            return;
        }
        var fields = DisplayedFields(marker);
        var extended = VisibleFieldCount(marker, fields.Length) < fields.Length;
        if (!extended && definition.Kind is not (AdvancedLogicKind.Sequence or AdvancedLogicKind.Function or AdvancedLogicKind.CallFunction
            or AdvancedLogicKind.CustomEvent or AdvancedLogicKind.EmitEvent or AdvancedLogicKind.Switch))
        {
            CloseAdvancedSettings();
            return;
        }
        var layout = (data.operation, data.scope, data.hudAudience, data.soundMode, data.interactionVisible);
        if (advancedSettingsPanel != null && (marker != advancedSettingsMarker || !ReferenceEquals(data, advancedSettingsData)
            || layout != advancedPanelLayout)) CloseAdvancedSettings();
        if (advancedSettingsPanel == null)
        {
            advancedPanelLayout = layout;
            BuildAdvancedSettings(marker, definition, data, fields, extended);
        }
        var panel = advancedSettingsPanel!;
        if (editor.objMenu.transform.parent is RectTransform canvas && editor.objMenu.transform is RectTransform inspector)
        {
            var width = canvas.rect.width - inspector.rect.width - 16f;
            var height = canvas.rect.height - 280f;
            var scale = Mathf.Clamp(Mathf.Min(width / panel.rect.width, height / panel.rect.height), 0.4f, 1f);
            panel.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private void BuildAdvancedSettings(CustomPropMarker marker, AdvancedLogicDefinition definition, AdvancedLogicData data,
        CustomPropField[] fields, bool extended)
    {
        advancedSettingsMarker = marker;
        advancedSettingsData = data;
        var sequence = definition.Kind == AdvancedLogicKind.Sequence;
        var extraFields = extended ? fields.Skip(VisibleFieldCount(marker, fields.Length))
            .Where(field => data.interactionVisible || field.DataBinding?.Name is
                not (nameof(AdvancedLogicData.interactionColor) or nameof(AdvancedLogicData.interactionCooldownColor)))
            .ToArray() : [];
        var switchCases = definition.Kind == AdvancedLogicKind.Switch;
        var declaresArguments = definition.Kind is AdvancedLogicKind.Function or AdvancedLogicKind.CustomEvent;
        var limit = sequence ? 64 : AdvancedLogicNode.MaxArguments;
        var storedArgumentsValid = data.TryGetArguments(out var storedArguments);
        var draft = extended ? extraFields.Select(field => new[] { field.Label, field.Read(data) }).ToList() : sequence
            ? (string.IsNullOrWhiteSpace(data.a) ? new List<string[]>() : data.a.Split(',').Select(step => new[] { step.Trim() }).ToList())
            : storedArguments.Select(argument => declaresArguments
                ? new[] { argument?.value ?? "", argument?.type ?? "", (argument?.result ?? -1).ToString() }
                : switchCases ? new[] { argument?.value ?? "", (argument?.result ?? -1).ToString() }
                : new[] { argument?.value ?? "" }).ToList();
        var inspector = (RectTransform)editor.objMenu.transform;
        var panelSize = inspector.rect.size;
        const float gap = 4f;
        const float removeWidth = 68f;
        var viewWidth = panelSize.x - 16f;
        var rowWidth = viewWidth - 8f;
        var dataWidth = extended ? rowWidth : rowWidth - removeWidth - gap;
        var propertyWidth = Mathf.Round(dataWidth * 0.39f);
        var nameWidth = Mathf.Round(dataWidth * 0.37f);
        var idWidth = declaresArguments ? 61f : 88f;
        var columnLabels = extended ? new[] { "Property", "Value" } : declaresArguments ? new[] { "Name", "Type", "Value ID" }
            : switchCases ? new[] { "Literal value", "Execution ID" } : new[] { sequence ? "Execution ID" : "Value input" };
        var columnWidths = extended ? new[] { propertyWidth, dataWidth - propertyWidth - gap }
            : declaresArguments ? new[] { nameWidth, dataWidth - nameWidth - idWidth - 2f * gap, idWidth }
            : switchCases ? new[] { dataWidth - idWidth - gap, idWidth } : new[] { dataWidth };
        var panel = SettingsRect(inspector, "Additional prop fields", Vector2.zero, panelSize);
        panel.anchorMin = panel.anchorMax = Vector2.up;
        panel.pivot = Vector2.one;
        panel.anchoredPosition = new Vector2(-6, 0);
        advancedSettingsPanel = panel;
        var backdrop = panel.gameObject.AddComponent<Image>();
        StyleInspectorSurface(panel, backdrop);
        var title = definition.Kind switch
        {
            AdvancedLogicKind.Sequence => "Sequence steps",
            AdvancedLogicKind.Function => "Function parameters",
            AdvancedLogicKind.CustomEvent => "Event parameters",
            AdvancedLogicKind.EmitEvent => "Event arguments",
            AdvancedLogicKind.Switch => "Switch cases",
            AdvancedLogicKind.CustomInput => "Input outputs",
            AdvancedLogicKind.Hud => "HUD properties",
            AdvancedLogicKind.Sound => "Sound properties",
            AdvancedLogicKind.Effect => "Effect properties",
            AdvancedLogicKind.AddonQuery => "Addon query outputs",
            AdvancedLogicKind.Interaction => "Interaction settings",
            AdvancedLogicKind.PlayerAction => "Player action arguments",
            _ => extended ? "Properties" : "Function arguments"
        };
        var top = panelSize.y / 2f;
        var heading = SettingsText(panel, title, new Vector2(0, top - 17f), new Vector2(viewWidth, 32), 22);
        FitInspectorLabel(heading, 22f);
        var rowStart = -rowWidth / 2f;
        var headingX = rowStart;
        for (var index = 0; index < columnWidths.Length; index++)
        {
            var width = columnWidths[index];
            var column = SettingsText(panel, columnLabels[index], new Vector2(headingX + width / 2f, top - 49f), new Vector2(width, 20), 15);
            FitInspectorLabel(column, 15f);
            headingX += width + gap;
        }
        var error = SettingsText(panel, sequence || storedArgumentsValid ? "" : "Invalid stored arguments. Edit them to replace them.",
            new Vector2(0, -top + (extended ? 25f : 66f)), new Vector2(viewWidth, 38), 15);
        error.color = new Color(1f, 0.59f, 0.43f);

        var viewHeight = panelSize.y - (extended ? 112f : 153f);
        var view = SettingsRect(panel, "Entries", new Vector2(0, top - 62f - viewHeight / 2f), new Vector2(viewWidth, viewHeight));
        view.gameObject.AddComponent<Image>().color = Color.clear;
        view.gameObject.AddComponent<RectMask2D>();
        var content = SettingsRect(view, "Step list", Vector2.zero, Vector2.zero);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 1f);
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 32;

        void Rebuild()
        {
            foreach (Transform child in content)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            content.sizeDelta = new Vector2(viewWidth, Mathf.Max(viewHeight, 44 * draft.Count));
            for (var index = 0; index < draft.Count; index++)
            {
                var row = index;
                var y = -22 - 44 * index;
                var left = rowStart;
                for (var column = 0; column < columnWidths.Length; column++)
                {
                    var cell = column;
                    var width = columnWidths[column];
                    if (extended && column == 0)
                    {
                        var hint = extraFields[index].ExpectedType;
                        var propertyY = hint == null ? y : y + 8;
                        var property = SettingsText(content, draft[index][0], new Vector2(left + width / 2, propertyY), new Vector2(width, 20), 16);
                        property.alignment = TextAlignmentOptions.Left;
                        FitInspectorLabel(property, 16f);
                        property.rectTransform.anchorMin = property.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                        property.rectTransform.anchoredPosition = new Vector2(left + width / 2, propertyY);
                        if (hint != null)
                        {
                            var type = SettingsText(content, hint, Vector2.zero, new Vector2(width, 17), 12);
                            type.alignment = TextAlignmentOptions.Left;
                            FitInspectorLabel(type, 12f);
                            type.color = new Color(0.72f, 0.71f, 0.76f);
                            type.rectTransform.anchorMin = type.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                            type.rectTransform.anchoredPosition = new Vector2(left + width / 2, y - 10);
                        }
                        left += width + gap;
                        continue;
                    }
                    if (extended && extraFields[index].Type == CustomPropFieldType.Boolean)
                    {
                        var layout = SettingsRect(content, "Checkbox", Vector2.zero, new Vector2(24, 24));
                        layout.anchorMin = layout.anchorMax = new Vector2(0.5f, 1f);
                        layout.anchoredPosition = new Vector2(left + 12, y);
                        var toggle = layout.gameObject.AddComponent<Toggle>();
                        toggle.targetGraphic = OverlayUi.Fill(layout, Color.clear, true);
                        toggle.transition = Selectable.Transition.None;
                        toggle.toggleTransition = Toggle.ToggleTransition.None;
                        var gray = new Color(0.64f, 0.64f, 0.64f);
                        OverlayUi.Fill(SettingsRect(layout, "Top", new Vector2(0, 11), new Vector2(24, 2)), gray);
                        OverlayUi.Fill(SettingsRect(layout, "Bottom", new Vector2(0, -11), new Vector2(24, 2)), gray);
                        OverlayUi.Fill(SettingsRect(layout, "Left", new Vector2(-11, 0), new Vector2(2, 20)), gray);
                        OverlayUi.Fill(SettingsRect(layout, "Right", new Vector2(11, 0), new Vector2(2, 20)), gray);
                        toggle.graphic = OverlayUi.Fill(SettingsRect(layout, "Checked", Vector2.zero, new Vector2(20, 20)), gray);
                        toggle.SetIsOnWithoutNotify(draft[index][column] == "true");
                        toggle.graphic.canvasRenderer.SetAlpha(toggle.isOn ? 1f : 0f);
                        toggle.onValueChanged.AddListener(value => { draft[row][cell] = value ? "true" : "false"; Commit(); });
                        left += width + gap;
                        continue;
                    }
                    if (declaresArguments && column == 1)
                    {
                        var choices = Enum.GetNames(typeof(AdvancedLogicType)).ToList();
                        var storedType = draft[row][cell];
                        var selected = choices.FindIndex(choice => string.Equals(choice, storedType, StringComparison.OrdinalIgnoreCase));
                        if (selected < 0)
                        {
                            selected = choices.Count;
                            choices.Add(storedType);
                        }
                        var types = AddSettingsDropdown(content, "Parameter type", left, y, width, choices, selected);
                        types.onValueChanged.AddListener(value => { draft[row][cell] = choices[value]; Commit(); });
                        left += width + gap;
                        continue;
                    }
                    if (extended && definition.Kind == AdvancedLogicKind.Hud && extraFields[index].Label is "Position" or "Size")
                    {
                        AddHudVectorInputs(content, left, y, width, draft[row][cell],
                            value => { draft[row][cell] = value; error.text = ""; }, Commit);
                        left += width + gap;
                        continue;
                    }
                    var chooseMode = extended ? extraFields[index].IsValueInput : !sequence && !declaresArguments && !switchCases;
                    var chooseReference = extended && IsReferenceInput(extraFields[index]);
                    var showColor = extended && extraFields[index].DataBinding?.Name is
                        nameof(AdvancedLogicData.hudColor) or nameof(AdvancedLogicData.interactionColor)
                        or nameof(AdvancedLogicData.interactionCooldownColor);
                    var modeWidth = chooseMode ? 85f : showColor ? 36f : 0f;
                    var pickerWidth = chooseReference ? 53f : 0f;
                    var input = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources()).GetComponent<TMP_InputField>();
                    input.transform.SetParent(content, false);
                    var rect = (RectTransform)input.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                    rect.sizeDelta = new Vector2(width - modeWidth - pickerWidth, 34);
                    rect.anchoredPosition = new Vector2(left + (width + modeWidth - pickerWidth) / 2, y);
                    var modeLeft = left;
                    left += width + gap;
                    input.characterLimit = sequence || column == 2 || (switchCases && column == 1) ? 12
                        : declaresArguments ? 128 : 2 * AdvancedLogicValue.MaxString + 2;
                    if (extended && input.placeholder is TMP_Text placeholder)
                        placeholder.text = extraFields[index].Placeholder;
                    StyleInspectorInput(input);
                    var stored = draft[index][column];
                    void Changed(string value) { draft[row][cell] = value; error.text = ""; }
                    TMP_Dropdown? modePicker = null;
                    void PickValue(string value)
                    {
                        var mode = GetValueInputMode(value);
                        modePicker?.SetValueWithoutNotify((int)mode);
                        input.SetTextWithoutNotify(modePicker == null || mode == ValueInputMode.Literal ? value : value.Substring(1));
                        Changed(value);
                        Commit();
                    }
                    if (chooseMode)
                    {
                        modePicker = AddValueInputMode(content, input, modeLeft, y, modeWidth - 4, stored, Changed);
                        modePicker.onValueChanged.AddListener(_ => Commit());
                        if (chooseReference)
                        {
                            var field = extraFields[index];
                            void PickReference()
                            {
                                if (AdvancedSettingsOpen || !LevelEditorReplication.CanEdit || shownMarker != marker) return;
                                OpenReferencePicker(marker, field, PickValue, draft: true);
                            }
                            if (field == fields.FirstOrDefault(IsReferenceInput)) SetFieldPicker(input, PickReference);
                            var pick = EditorPanelButton(content, "Select", new Vector2(pickerWidth - gap, 34), PickReference);
                            FitInspectorLabel(pick.GetComponentInChildren<TMP_Text>(), 14f);
                            PlaceRow(pick, modeLeft + width - (pickerWidth - gap) / 2f, y);
                        }
                    }
                    else
                    {
                        input.SetTextWithoutNotify(stored);
                        input.onValueChanged.AddListener(Changed);
                    }
                    if (extended && extraFields[index] is { HasChoices: true } choiceField)
                    {
                        SetFieldPicker(input, () =>
                        {
                            if (AdvancedSettingsOpen || !LevelEditorReplication.CanEdit || shownMarker != marker) return;
                            OpenChoicePicker(marker, choiceField, PickValue, draft: true);
                        });
                    }
                    input.onEndEdit.AddListener(_ => Commit());
                    if (showColor)
                    {
                        var swatch = SettingsRect(content, "Color preview", Vector2.zero, new Vector2(30, 30));
                        PlaceRow(swatch, modeLeft + 15, y);
                        var preview = swatch.gameObject.AddComponent<Image>();
                        preview.raycastTarget = false;
                        void Preview(string value) => preview.color = ColorUtility.TryParseHtmlString(value, out var color) ? color : Color.clear;
                        Preview(stored);
                        input.onValueChanged.AddListener(Preview);
                    }
                }
                if (extended) continue;
                var remove = EditorPanelButton(content, "Remove", new Vector2(removeWidth, 34), () =>
                {
                    draft.RemoveAt(row);
                    Commit();
                    Rebuild();
                });
                FitInspectorLabel(remove.GetComponentInChildren<TMP_Text>(), 14f);
                PlaceRow(remove, rowWidth / 2f - removeWidth / 2f, y);
            }
        }

        if (!extended)
        {
            var add = EditorPanelButton(panel, sequence ? "Add step" : switchCases ? "Add case" : "Add argument", new Vector2(viewWidth, 36), () =>
            {
                if (draft.Count >= limit)
                {
                    error.text = $"This list supports up to {limit} entries.";
                    return;
                }
                draft.Add(declaresArguments ? new[] { "", "Integer", "-1" } : switchCases ? new[] { "", "-1" } : new[] { "" });
                Rebuild();
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 0;
            });
            add.anchoredPosition = new Vector2(0, -top + 24f);
        }
        void Commit()
        {
            if (panel != advancedSettingsPanel || !LevelEditorReplication.CanEdit || marker == null || marker != shownMarker
                || !ReferenceEquals(marker.Instance.Data, data)) return;
            string? linkWarning = null;
            try
            {
                if (draft.Count > limit) throw new InvalidOperationException($"Use at most {limit} entries.");
                if (extended)
                {
                    var previous = extraFields.Select(field => field.Read(data)).ToArray();
                    try
                    {
                        for (var index = 0; index < extraFields.Length; index++)
                        {
                            var field = extraFields[index];
                            var value = draft[index][1];
                            if (field.Type == CustomPropFieldType.Integer && !int.TryParse(value, out _))
                                throw new InvalidOperationException($"{field.Label} requires an integer.");
                            if (value != previous[index]) field.Write(data, value);
                        }
                        linkWarning = CheckAdvanced(marker, definition, data);
                    }
                    catch (InvalidOperationException)
                    {
                        for (var index = 0; index < extraFields.Length; index++) extraFields[index].Write(data, previous[index]);
                        throw;
                    }
                }
                else if (sequence)
                    data.a = string.Join(", ", draft.Select(step => AdvancedLogicInput.ParseId(step[0].Trim())));
                else
                {
                    var arguments = draft.Select(row =>
                    {
                        var result = declaresArguments ? row[2].Trim() : switchCases ? row[1].Trim() : "-1";
                        return new AdvancedLogicArgument
                        {
                            value = row[0],
                            type = declaresArguments ? row[1].Trim() : "",
                            result = result == "-1" ? -1 : AdvancedLogicInput.ParseId(result)
                        };
                    }).ToArray();
                    var previous = data.argumentData;
                    data.Arguments = arguments;
                    try { linkWarning = CheckAdvanced(marker, definition, data); }
                    catch (InvalidOperationException) { data.RestoreArguments(previous); throw; }
                }
            }
            catch (InvalidOperationException failure)
            {
                error.text = failure.Message;
                return;
            }
            error.text = linkWarning ?? "";
        }
        Rebuild();
    }

    private enum ValueInputMode { Literal, ValueId, Variable }

    private void AddHudVectorInputs(RectTransform parent, float left, float y, float width, string stored, Action<string> changed, Action commit)
    {
        var components = stored.Split(',');
        var inputs = new TMP_InputField[2];
        var componentWidth = (width - 4f) / 2f;
        for (var index = 0; index < inputs.Length; index++)
        {
            var input = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources()).GetComponent<TMP_InputField>();
            inputs[index] = input;
            input.name = index == 0 ? "X component" : "Y component";
            input.transform.SetParent(parent, false);
            var rect = (RectTransform)input.transform;
            rect.sizeDelta = new Vector2(componentWidth, 34);
            PlaceRow(rect, left + componentWidth / 2f + index * (componentWidth + 4f), y);
            input.characterLimit = 32;
            if (input.placeholder is TMP_Text placeholder)
                placeholder.text = index == 0 ? "X" : "Y";
            StyleInspectorInput(input);
            input.SetTextWithoutNotify(index < components.Length ? components[index].Trim() : "");
        }
        foreach (var input in inputs)
        {
            input.onValueChanged.AddListener(_ => changed(inputs[0].text.Trim() + "," + inputs[1].text.Trim()));
            input.onEndEdit.AddListener(_ => commit());
        }
    }

    private void StyleInspectorInput(TMP_InputField input)
    {
        var source = editor.teamField.textComponent;
        var rect = (RectTransform)input.transform;
        StyleInspectorSurface(rect, input.GetComponent<Image>());
        var viewport = input.textViewport;
        viewport.offsetMin = new Vector2(5f, 3f);
        viewport.offsetMax = new Vector2(-5f, -3f);
        if (viewport.TryGetComponent<RectMask2D>(out var mask)) mask.padding = Vector4.zero;

        var text = input.textComponent;
        ApplyInspectorFont(text);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = source.color;
        text.fontSize = rect.rect.width < 125f ? 15f : 16f;
        input.caretColor = source.color;
        input.customCaretColor = true;
        if (input.placeholder is TMP_Text placeholder)
        {
            ApplyInspectorFont(placeholder);
            placeholder.alignment = text.alignment;
            var hintColor = source.color;
            hintColor.a *= 0.6f;
            placeholder.color = hintColor;
            FitInspectorLabel(placeholder, 14f);
        }
    }

    private TMP_Dropdown AddValueInputMode(RectTransform parent, TMP_InputField input, float left, float y, float width, string stored,
        Action<string> changed)
    {
        var text = stored.Trim();
        var mode = GetValueInputMode(text);
        var dropdown = AddSettingsDropdown(parent, "Value input mode", left, y, width, ["Literal", "Value ID", "Variable"], (int)mode);
        input.SetTextWithoutNotify(mode == ValueInputMode.Literal ? stored : text.Substring(1));

        void WriteValue()
        {
            var value = input.text.Trim();
            changed((ValueInputMode)dropdown.value switch
            {
                ValueInputMode.ValueId => "@" + value.TrimStart('@'),
                ValueInputMode.Variable => "$" + value.TrimStart('$'),
                _ when value.StartsWith("@", StringComparison.Ordinal) || value.StartsWith("$", StringComparison.Ordinal) =>
                    "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"",
                _ => input.text
            });
        }

        input.onValueChanged.AddListener(_ => WriteValue());
        dropdown.onValueChanged.AddListener(_ => WriteValue());
        return dropdown;
    }

    private static ValueInputMode GetValueInputMode(string text) =>
        text.StartsWith("@", StringComparison.Ordinal) ? ValueInputMode.ValueId
        : text.StartsWith("$", StringComparison.Ordinal) ? ValueInputMode.Variable : ValueInputMode.Literal;

    private TMP_Dropdown AddSettingsDropdown(RectTransform parent, string name, float left, float y, float width,
        List<string> choices, int selected)
    {
        var dropdown = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources()).GetComponent<TMP_Dropdown>();
        dropdown.gameObject.name = name;
        dropdown.transform.SetParent(parent, false);
        var rect = (RectTransform)dropdown.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(width, 34);
        rect.anchoredPosition = new Vector2(left + width / 2, y);
        dropdown.ClearOptions();
        dropdown.AddOptions(choices);
        StyleInspectorSurface(rect, dropdown.GetComponent<Image>());
        var source = editor.teamField.textComponent;
        ApplyInspectorFont(dropdown.captionText);
        ApplyInspectorFont(dropdown.itemText);
        dropdown.captionText.color = dropdown.itemText.color = source.color;
        dropdown.captionText.alignment = dropdown.itemText.alignment = TextAlignmentOptions.MidlineLeft;
        FitInspectorLabel(dropdown.captionText, 14f);
        FitInspectorLabel(dropdown.itemText, 14f);
        var caption = dropdown.captionText.rectTransform;
        caption.offsetMin = new Vector2(6f, 3f);
        caption.offsetMax = new Vector2(-19f, -3f);
        dropdown.captionText.fontSizeMin = 11f;

        rect.Find("Arrow").gameObject.SetActive(false);
        var arrow = SettingsText(rect, "v", Vector2.zero, new Vector2(14f, 20f), 13f);
        arrow.color = source.color;
        arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        arrow.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
        if (dropdown.template.TryGetComponent<Image>(out var background)) background.color = new Color(0.20f, 0.20f, 0.20f, 0.98f);
        var option = dropdown.template.GetComponentInChildren<Toggle>(true);
        if (option != null && option.targetGraphic != null) option.targetGraphic.color = new Color(1f, 1f, 1f, 0.16f);
        dropdown.SetValueWithoutNotify(selected);
        return dropdown;
    }

    private void ValidateAdvanced(CustomPropMarker marker)
    {
        if (marker.Definition is not AdvancedLogicDefinition definition || marker.Instance.Data is not AdvancedLogicData data)
            return;
        try
        {
            if (CheckAdvanced(marker, definition, data) is { } warning) editor.SetInfoText(warning);
        }
        catch (InvalidOperationException error)
        {
            editor.SetInfoText(error.Message);
        }
    }

    private string? CheckAdvanced(CustomPropMarker marker, AdvancedLogicDefinition definition, AdvancedLogicData data)
    {
        var node = new AdvancedLogicNode(marker.Instance.Uid, definition.Kind, data);
        var produced = new HashSet<int>();
        var referenced = new HashSet<int>();
        foreach (var input in node.Arguments)
            if (input.Reference is int id) referenced.Add(id);
        if (node.Target?.Reference is int targetId) referenced.Add(targetId);
        var sources = new Dictionary<int, (AdvancedLogicType? Type, bool Conflict)>();
        foreach (var (id, slot) in node.ValueOutputs())
        {
            if (!produced.Add(id))
                throw new InvalidOperationException($"Conflicting Value ID {id}.");
            if (referenced.Contains(id)) sources[id] = (node.OutputType(slot), false);
        }
        var inspectPeers = produced.Count > 0 || referenced.Count > 0 || node.Variable != null
            || node.Kind is AdvancedLogicKind.Function or AdvancedLogicKind.EntityTemplate or AdvancedLogicKind.CustomInput;
        foreach (var other in inspectPeers ? markers : (IEnumerable<CustomPropMarker>)Array.Empty<CustomPropMarker>())
        {
            if (other == null || other == marker || other.Instance.Data is not AdvancedLogicData otherData
                || other.Definition is not AdvancedLogicDefinition otherDefinition) continue;
            AdvancedLogicNode candidate;
            try { candidate = new AdvancedLogicNode(other.Instance.Uid, otherDefinition.Kind, otherData); }
            catch (Exception error) when (error is InvalidOperationException or ArithmeticException) { continue; }

            foreach (var (id, slot) in candidate.ValueOutputs())
            {
                if (produced.Contains(id)) throw new InvalidOperationException($"Conflicting Value ID {id}.");
                if (referenced.Contains(id))
                    sources[id] = (candidate.OutputType(slot), sources.ContainsKey(id));
            }
            if (definition.Kind == AdvancedLogicKind.EntityTemplate && otherDefinition.Kind == AdvancedLogicKind.EntityTemplate
                && node.TemplateId >= 0 && node.TemplateId == candidate.TemplateId)
                throw new InvalidOperationException($"Conflicting entity template ID {node.TemplateId}.");
            if (definition.Kind == AdvancedLogicKind.CustomInput && otherDefinition.Kind == AdvancedLogicKind.CustomInput
                && node.ActionId == candidate.ActionId && node.Operation == candidate.Operation)
                throw new InvalidOperationException($"Conflicting Custom Input Action ID {node.ActionId} and mode.");
            if (definition.Kind == AdvancedLogicKind.Function && otherDefinition.Kind == AdvancedLogicKind.Function
                && node.FunctionId >= 0 && node.FunctionId == candidate.FunctionId)
                throw new InvalidOperationException($"Conflicting Function ID {node.FunctionId}.");
            if (node.Variable != null && node.Variable == candidate.Variable && node.Scope == candidate.Scope)
                throw new InvalidOperationException($"Duplicate variable {node.Variable}.");
        }

        string? warning = null;
        for (var index = 0; index < node.Arguments.Length; index++)
            warning ??= CheckValueInput(node.Arguments[index], node.ExpectedArgumentType(index), $"Input {index + 1}");
        if (node.Target is AdvancedLogicInput target)
            warning ??= CheckValueInput(target, node.Scope == AdvancedLogicScope.Player ? AdvancedLogicType.PlayerRef : AdvancedLogicType.EntityRef, "Scope target");
        return warning;

        string? CheckValueInput(AdvancedLogicInput input, AdvancedLogicType? expected, string label)
        {
            if (input.Variable != null) return null;
            AdvancedLogicType? actual;
            if (input.Reference is int id)
            {
                if (!sources.TryGetValue(id, out var source)) return $"{label} references missing Value ID {id}.";
                if (source.Conflict) return $"{label} references conflicting Value ID {id}.";
                actual = source.Type;
            }
            else actual = input.Literal.Type;
            return AdvancedLogicNode.MatchesInputType(expected, actual) ? null : $"{label} expects {expected}, got {actual}.";
        }
    }

    private void CloseAdvancedSettings()
    {
        var panel = advancedSettingsPanel;
        advancedSettingsPanel = null;
        if (panel != null)
        {
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
        }
        advancedSettingsMarker = null;
        advancedSettingsData = null;
    }

    private void CloseSettingsPanel(ref GameObject? dialog)
    {
        if (dialog == null) return;
        advancedSettingsClosedFrame = Time.frameCount;
        dialog.SetActive(false);
        Destroy(dialog);
        dialog = null;
    }

    private RectTransform CreateSettingsPanel(string name, Vector2 size, out GameObject root)
    {
        root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var backdrop = SettingsRect(root.transform, "Backdrop", Vector2.zero, Vector2.zero);
        Stretch(backdrop);
        backdrop.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.42f);
        var panel = SettingsRect(backdrop, "Settings", Vector2.zero, size);
        StyleInspectorSurface(panel, panel.gameObject.AddComponent<Image>());
        return panel;
    }

    private RectTransform EditorPanelButton(Transform parent, string label, Vector2 size, Action click)
    {
        var rect = SettingsRect(parent, label, Vector2.zero, size);
        var image = rect.gameObject.AddComponent<Image>();
        StyleInspectorSurface(rect, image);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => click());
        var text = SettingsText(rect, label, Vector2.zero, size, 17);
        Stretch(text.rectTransform);
        return rect;
    }

    private void StyleInspectorSurface(RectTransform rect, Image backdrop)
    {
        var inspector = editor.objMenu.transform;
        backdrop.color = inspector.GetComponent<Image>()?.color ?? new Color(1f, 1f, 1f, 0.09411765f);
        var frame = inspector.GetComponentsInChildren<Image>(true).FirstOrDefault(image =>
            image.transform.parent == inspector && image.type == Image.Type.Sliced && image.sprite != null
            && image.rectTransform.anchorMin == Vector2.zero && image.rectTransform.anchorMax == Vector2.one);
        if (frame != null)
        {
            var border = SettingsRect(rect, "Border", Vector2.zero, Vector2.zero);
            Stretch(border);
            border.SetAsFirstSibling();
            var image = border.gameObject.AddComponent<Image>();
            image.sprite = frame.sprite;
            image.type = frame.type;
            image.color = frame.color;
            image.raycastTarget = false;
        }
    }

    private TMP_Text SettingsText(Transform parent, string value, Vector2 position, Vector2 size, float fontSize)
    {
        var rect = SettingsRect(parent, "Text", position, size);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        ApplyInspectorFont(text);
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.richText = false;
        text.text = value;
        return text;
    }

    private void ApplyInspectorFont(TMP_Text text)
    {
        var source = editor.teamField.textComponent;
        text.font = source.font;
        text.fontSharedMaterial = source.fontSharedMaterial;
        text.fontStyle = source.fontStyle;
        text.characterSpacing = source.characterSpacing;
        text.lineSpacing = source.lineSpacing;
        text.extraPadding = source.extraPadding;
    }

    private static RectTransform SettingsRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void PlaceRow(RectTransform item, float x, float y)
    {
        item.anchorMin = item.anchorMax = new Vector2(0.5f, 1f);
        item.anchoredPosition = new Vector2(x, y);
    }
}
