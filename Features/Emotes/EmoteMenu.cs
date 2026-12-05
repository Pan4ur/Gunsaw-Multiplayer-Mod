using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class EmoteMenu : MonoBehaviour
{
    internal const int PageSize = 8;
    private static readonly Color accent = new Color32(242, 154, 100, 255);
    private static readonly Color foreground = new Color32(224, 227, 232, 255);
    private static readonly Color muted = new Color32(166, 175, 188, 255);
    private static readonly Color border = new (0.25f, 0.235f, 0.28f);
    private readonly Image[] cards = new Image[PageSize];
    private readonly Outline[] outlines = new Outline[PageSize];
    private readonly TMP_Text[] labels = new TMP_Text[PageSize];
    private GameObject root = null!;
    private Canvas canvas;
    private TMP_Text title;
    private TMP_Text pageText;
    private RectTransform helpButton;
    private TMP_FontAsset font;
    private TMP_FontAsset fontWithFallback;
    private Material material;

    internal bool IsHelpHovered => helpButton != null && helpButton.gameObject.activeInHierarchy &&
                                   RectTransformUtility.RectangleContainsScreenPoint(helpButton, Input.mousePosition);

    internal void Show(IReadOnlyList<Emote> emotes, int page, int selected, int filesFound, int filesRejected)
    {
        if (!root && !Create()) return;
        title.fontSize = GraffitiSystem.PickerTitleFontSize * (Screen.width / GraffitiSystem.InterfaceReferenceWidth) / canvas.scaleFactor;
        pageText.text = emotes.Count == 0
            ? filesFound == 0 ? "No emote files" : $"{filesRejected} files failed to load"
            : $"{page + 1} / {(emotes.Count + PageSize - 1) / PageSize}";
        for (var slot = 0; slot < PageSize; slot++)
        {
            var index = page * PageSize + slot;
            var card = cards[slot];
            card.gameObject.SetActive(index < emotes.Count);
            if (index >= emotes.Count) continue;
            var highlighted = index == selected;
            card.color = highlighted ? new Color32(87, 48, 34, 255) : new Color(0.125f, 0.116f, 0.145f);
            outlines[slot].effectColor = highlighted ? accent : border;
            labels[slot].color = highlighted ? accent : foreground;
            labels[slot].text = emotes[index].name;
        }
        root.SetActive(true);
    }

    internal void Hide()
    {
        if (root) root.SetActive(false);
    }

    private bool Create()
    {
        var template = PlayerScript.player ? PlayerScript.player.ammoText : null;
        font = template && template.font ? template.font : TMP_Settings.defaultFontAsset;
        if (!font) return false;
        material = template && template.font == font ? template.fontSharedMaterial : font.material;
        var fallbackFont = MultiplayerHudUi.WithLiberationSansFallback(font);
        if (fallbackFont != font)
        {
            fontWithFallback = fallbackFont;
            font = fallbackFont;
        }

        root = new GameObject("Gunsaw Emotes Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        OverlayUi.EnsureInput(transform);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue - 1;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(900, 650);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var panel = Add<Image>(root.transform, Vector2.zero, new Vector2(680, 534));
        panel.color = GraffitiSystem.PickerBackgroundColor;
        var parent = panel.transform;
        title = Label(parent, "EMOTE", new Vector2(0, 234), new Vector2(144, 36), GraffitiSystem.PickerTitleFontSize);
        title.color = template != null ? template.color : Color.white;
        helpButton = OverlayUi.Rect(parent, "Emote editor");
        helpButton.anchorMin = helpButton.anchorMax = Vector2.one;
        helpButton.pivot = Vector2.one;
        OverlayUi.Place(helpButton, -16f, 15f, 36f, 36f);
        var button = OverlayUi.Button(helpButton, "?", () => Application.OpenURL("https://emotes.expie.fun/"), 20f);
        AddOutline((Image)button.targetGraphic);
        var helpLabel = button.GetComponentInChildren<TMP_Text>();
        helpLabel.font = font;
        helpLabel.fontSharedMaterial = material;
        helpLabel.color = foreground;
        pageText = Label(parent, "", Vector2.zero, new Vector2(176, 90), 19);
        pageText.color = muted;
        Label(parent, "Scroll or use left / right to change page", new Vector2(0, -234), new Vector2(420, 28), 16).color = muted;
        for (var slot = 0; slot < PageSize; slot++)
        {
            var angle = Mathf.PI / 2 - slot * Mathf.PI / 4;
            var position = new Vector2(Mathf.Cos(angle) * 224, Mathf.Sin(angle) * 158);
            var card = cards[slot] = Add<Image>(parent, position, new Vector2(150, 58));
            outlines[slot] = AddOutline(card);
            var label = labels[slot] = Label(card.transform, "", Vector2.zero, new Vector2(134, 50), 19);
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = 19;
        }
        return true;
    }

    private TMP_Text Label(Transform parent, string value, Vector2 position, Vector2 size, int fontSize)
    {
        var label = Add<TextMeshProUGUI>(parent, position, size);
        label.font = font;
        label.fontSharedMaterial = material;
        label.text = value;
        label.richText = false;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.color = foreground;
        return label;
    }

    private static T Add<T>(Transform parent, Vector2 position, Vector2 size) where T : Graphic
    {
        var child = new GameObject(typeof(T).Name, typeof(RectTransform), typeof(T));
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var graphic = child.GetComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    private static Outline AddOutline(Image image)
    {
        var outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = border;
        outline.effectDistance = new Vector2(1, -1);
        return outline;
    }

    private void OnDestroy()
    {
        root.Let(Destroy);
        fontWithFallback.Let(Destroy);
    }
}