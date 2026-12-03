using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed partial class CustomPropEditorController
{
    private Button[] paletteTabs = [];
    private TMP_Text? paletteHeading;
    private TMP_InputField? paletteSearchInput;

    internal bool PaletteSearchFocused => paletteSearchInput != null && paletteSearchInput.isFocused;

    private ScrollRect CreateEmptyPalette(ScrollRect template, string name)
    {
        var palette = Instantiate(template, template.transform.parent);
        palette.name = name;
        palette.gameObject.SetActive(false);
        var content = palette.content;
        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        content.anchorMax = new Vector2(content.anchorMin.x, content.anchorMax.y);
        content.anchoredPosition = new Vector2(0f, content.anchoredPosition.y);
        return palette;
    }

    private void CreatePaletteSearch()
    {
        var heading = paletteHeading!;
        var root = heading.transform.parent.parent;
        var toolbarButtons = root.GetComponentsInChildren<Button>(true);
        Button? clipboardSave = null;
        var fileButtons = new HashSet<RectTransform>();
        foreach (var button in toolbarButtons)
        {
            var caption = button.GetComponentInChildren<TMP_Text>(true)?.text.Replace('\n', ' ').Replace('\r', ' ')
                .Trim();
            if (string.Equals(caption, "Save to clipboard", StringComparison.OrdinalIgnoreCase))
            {
                clipboardSave ??= button;
                fileButtons.Add((RectTransform)button.transform);
            }
            else if (string.Equals(caption, "Load from clipboard", StringComparison.OrdinalIgnoreCase))
            {
                fileButtons.Add((RectTransform)button.transform);
                for (var index = 0; index < button.onClick.GetPersistentEventCount(); index++)
                {
                    if (button.onClick.GetPersistentMethodName(index) == nameof(GameObject.SetActive)
                        && button.onClick.GetPersistentTarget(index) is GameObject target
                        && target.transform is RectTransform rect && rect.parent == button.transform.parent)
                        fileButtons.Add(rect);
                }
            }
            else if (button.name == "Save Local Level Changes")
                fileButtons.Add((RectTransform)button.transform);
        }

        if (clipboardSave == null)
            return;

        var categories = new[]
        {
            editor.basicMenu, editor.obstacleMenu, editor.enemyMenu, editor.decorMenu,
            editor.miscMenu, editor.triggerMenu, advancedLogicPalette.content.gameObject
        }.Where(menu => menu != null).Distinct().ToArray();
        var views = categories.Select(menu => menu.GetComponentInParent<ScrollRect>(true)).Where(view => view != null)
            .Distinct().ToArray();
        var entries = categories.SelectMany(menu => menu.GetComponentsInChildren<SpawnIcon>(true))
            .Where(icon => icon.gameObject.activeSelf)
            .Select(icon => (Button: icon.GetComponent<Button>(), Label: icon.GetComponent<TMP_Text>()))
            .Where(entry => entry.Button != null && entry.Label != null)
            .Select(entry => (entry.Button, Name: entry.Label.text.Replace('\n', ' ').Replace('\r', ' ')))
            .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var results = CreateEmptyPalette(advancedLogicPalette, "Prop search results");
        var resultButtons = new Dictionary<Button, RectTransform>();

        var source = (RectTransform)clipboardSave.transform;
        var searchPosition = source.anchoredPosition - Vector2.right * source.rect.width * source.pivot.x;
        if (editor.infoText != null && editor.infoText.transform.parent == source.parent)
        {
            var info = editor.infoText.rectTransform;
            var toolbarRight = fileButtons.Where(rect => rect.parent == source.parent)
                .Max(rect => rect.localPosition.x + rect.rect.xMax);
            info.anchoredPosition += Vector2.right * (toolbarRight + 8f - info.localPosition.x - info.rect.xMin);
        }

        var search = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources())
            .GetComponent<TMP_InputField>();
        search.name = "Search props";
        search.transform.SetParent(source.parent, false);
        var searchRect = (RectTransform)search.transform;
        searchRect.anchorMin = source.anchorMin;
        searchRect.anchorMax = source.anchorMax;
        searchRect.pivot = new Vector2(0f, source.pivot.y);
        searchRect.anchoredPosition = searchPosition;
        searchRect.sizeDelta = new Vector2(218f, 36f);
        var tabsTop = paletteTabs.Max(tab =>
        {
            var tabRect = (RectTransform)tab.transform;
            return source.parent.InverseTransformPoint(tabRect.TransformPoint(new Vector3(0, tabRect.rect.yMax))).y;
        });
        var searchBottom = searchRect.localPosition.y + searchRect.rect.yMin;
        var verticalOffset = tabsTop - searchBottom;
        searchPosition.y += verticalOffset;
        searchRect.anchoredPosition = searchPosition;
        foreach (var fileButton in fileButtons)
            fileButton.anchoredPosition += Vector2.up * (44f + verticalOffset);
        search.characterLimit = 96;
        if (search.placeholder is TMP_Text placeholder)
            placeholder.text = "Search props";
        StyleInspectorInput(search);
        paletteSearchInput = search;

        var clear = EditorPanelButton(source.parent, "×", new Vector2(34f, 36f), () => search.text = "");
        clear.name = "Clear prop search";
        clear.anchorMin = source.anchorMin;
        clear.anchorMax = source.anchorMax;
        clear.pivot = searchRect.pivot;
        clear.anchoredPosition = searchPosition + Vector2.right * 222f;
        clear.gameObject.SetActive(false);

        ScrollRect[] selectedViews = [];
        var selectedHeading = "";
        string[] words = [];

        void RememberTab()
        {
            selectedViews = views.Where(view => view.gameObject.activeSelf).ToArray();
            selectedHeading = heading.text;
        }

        void ShowResults()
        {
            foreach (var view in views)
                view.gameObject.SetActive(false);
            results.gameObject.SetActive(true);
            foreach (var button in resultButtons.Values)
                button.gameObject.SetActive(false);
            var matches = 0;
            foreach (var entry in entries)
            {
                if (!words.All(word => entry.Name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;
                if (!resultButtons.TryGetValue(entry.Button, out var rect))
                {
                    var original = entry.Button;
                    var copy = Instantiate(original, results.content);
                    copy.onClick = new Button.ButtonClickedEvent();
                    copy.onClick.AddListener(() =>
                    {
                        if (!LevelEditorReplication.CanEdit || original == null)
                            return;
                        EndPlacement();
                        original.onClick.Invoke();
                    });
                    rect = (RectTransform)copy.transform;
                    resultButtons.Add(original, rect);
                }

                rect.gameObject.SetActive(true);
                rect.anchoredPosition = new Vector2(matches / 2 * 121f, matches % 2 * -102f);
                matches++;
            }

            results.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Max(121f, (matches + 1) / 2 * 121f));
            results.StopMovement();
            results.horizontalNormalizedPosition = 0f;
            heading.text = matches == 0 ? "No props found" : $"Search results";
        }

        search.onValueChanged.AddListener(query =>
        {
            words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            clear.gameObject.SetActive(query.Length != 0);
            if (words.Length != 0)
            {
                if (!results.gameObject.activeSelf)
                    RememberTab();
                ShowResults();
            }
            else if (results.gameObject.activeSelf)
            {
                results.gameObject.SetActive(false);
                foreach (var view in selectedViews)
                    view.gameObject.SetActive(true);
                heading.text = selectedHeading;
            }
        });
        foreach (var tab in paletteTabs)
            tab.onClick.AddListener(() =>
            {
                if (words.Length == 0)
                    return;
                RememberTab();
                ShowResults();
            });
    }
}