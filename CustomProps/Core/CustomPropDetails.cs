using TMPro;
using UnityEngine;

internal sealed partial class CustomPropEditorController
{
    private GameObject? propDetailsDialog;
    private CustomPropMarker? detailsMarker;

    private void UpdatePropDetails()
    {
        if (propDetailsDialog != null && (!LevelEditorReplication.CanEdit || detailsMarker == null || Input.GetKeyDown(KeyCode.Escape)))
            ClosePropDetails();
    }

    private void OpenPropDetails()
    {
        if (AdvancedSettingsOpen || !LevelEditorReplication.CanEdit || editor == null) return;
        var selection = LevelEditorPlusCompatibility.Selected(editor);
        var marker = selection.Length == 1 ? selection[0].GetComponent<CustomPropMarker>() : null;
        if (marker == null)
        {
            editor.SetInfoText("Select one custom prop to edit its name and comment.");
            return;
        }
        EndPlacement();
        detailsMarker = marker;
        var panel = CreateSettingsPanel("Logic Details", new Vector2(480, 360), out propDetailsDialog);
        const float width = 456f;
        var heading = SettingsText(panel, PropTypeCaption(marker), new Vector2(0, 160), new Vector2(width, 34), 23);
        FitInspectorLabel(heading, 23f);
        SettingsText(panel, "Name", new Vector2(0, 122), new Vector2(width, 24), 17).alignment = TextAlignmentOptions.MidlineLeft;
        var name = DetailsTextBox(panel, marker.Instance.Name, new Vector2(0, 93), new Vector2(width, 34), 64, false);
        SettingsText(panel, "Comment", new Vector2(0, 56), new Vector2(width, 24), 17).alignment = TextAlignmentOptions.MidlineLeft;
        var note = DetailsTextBox(panel, marker.Instance.Note, new Vector2(0, -44), new Vector2(width, 166), 512, true);
        var cancel = EditorPanelButton(panel, "Cancel", new Vector2(132, 34), ClosePropDetails);
        cancel.anchoredPosition = new Vector2(-72, -155);
        var save = EditorPanelButton(panel, "Save", new Vector2(132, 34), () =>
        {
            if (!LevelEditorReplication.CanEdit || marker == null) return;
            marker.Instance.Name = LimitPropText(name.text, 64);
            marker.Instance.Note = LimitPropText(note.text, 512);
            UpdatePropCaption(marker);
            marker.GetComponent<LevelPartGame>().part = ToPart(marker.Instance);
            ClosePropDetails();
            editor.SetInfoText("Prop details saved.");
        });
        save.anchoredPosition = new Vector2(72, -155);
    }

    private TMP_InputField DetailsTextBox(Transform panel, string text, Vector2 position, Vector2 size, int limit, bool multiLine)
    {
        var input = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources()).GetComponent<TMP_InputField>();
        var rect = (RectTransform)input.transform;
        rect.SetParent(panel, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        StyleInspectorInput(input);
        input.textComponent.richText = false;
        input.richText = false;
        input.characterLimit = limit;
        if (input.placeholder is TMP_Text placeholder) placeholder.text = "";
        if (multiLine)
        {
            input.lineType = TMP_InputField.LineType.MultiLineNewline;
            input.textComponent.alignment = TextAlignmentOptions.TopLeft;
        }
        input.SetTextWithoutNotify(text);
        return input;
    }

    private static void UpdatePropCaption(CustomPropMarker marker)
    {
        var instance = marker.Instance;
        var defaultCaption = PropTypeCaption(marker);
        var description = marker.Definition?.Description ?? (instance.UnsupportedConfiguration
            ? "Unsupported or invalid configuration for " + PlainCaption(instance.TypeId) + ". The map preserves the original data."
            : "This custom prop type is not installed: " + PlainCaption(instance.TypeId));
        var part = marker.GetComponent<LevelPartGame>();
        part.fullName = string.IsNullOrEmpty(instance.Name) ? defaultCaption : PlainCaption(instance.Name) + " (" + defaultCaption + ")";
        part.description = string.IsNullOrEmpty(instance.Note) ? description : description + "\n\n" + PlainCaption(instance.Note);
        marker.name = part.fullName;
    }

    private static string PropTypeCaption(CustomPropMarker marker) => marker.Definition?.DisplayName
        ?? (marker.Instance.UnsupportedConfiguration ? "Unsupported Custom Prop" : "Unknown Custom Prop");

    private static string PlainCaption(string value) => value.Replace("<", "‹").Replace(">", "›");

    private static string LimitPropText(string? value, int limit)
    {
        var text = (value ?? "").Trim();
        if (text.Length <= limit) return text;
        return text.Substring(0, char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit);
    }

    private void ClosePropDetails()
    {
        CloseSettingsPanel(ref propDetailsDialog);
        detailsMarker = null;
    }
}
