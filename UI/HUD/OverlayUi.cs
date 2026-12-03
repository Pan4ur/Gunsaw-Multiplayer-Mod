using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal static class OverlayUi
{
    internal static RectTransform Canvas(Transform? owner, string name, int order, bool interactive = false)
    {
        var root = Rect(owner, name);
        var canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        if (interactive) root.gameObject.AddComponent<GraphicRaycaster>();
        return root;
    }

    internal static void EnsureInput(Transform owner)
    {
        if (EventSystem.current != null) return;
        var input = new GameObject("Overlay input", typeof(EventSystem), typeof(StandaloneInputModule));
        input.transform.SetParent(owner, false);
    }

    internal static RectTransform Rect(Transform? parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        return rect;
    }

    internal static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    internal static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static Image Fill(RectTransform rect, Color color, bool interactive = false)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = interactive;
        return image;
    }

    internal static TextMeshProUGUI Text(RectTransform rect, string value, float size, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = alignment;
        text.richText = false;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }

    internal static void UseGameFont(TMP_Text text)
    {
        var player = PlayerScript.player;
        var source = player != null ? player.ammoText : null;
        if (source == null)
            source = Resources.Load<GameObject>("Base/Player")?.GetComponent<PlayerScript>()?.ammoText;
        if (source == null || source.font == null) return;
        text.font = source.font;
        text.fontSharedMaterial = source.fontSharedMaterial;
    }

    internal static Button Button(RectTransform rect, string value, Action click, float size = 15)
    {
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = Fill(rect, new Color(0.25f, 0.26f, 0.30f, 0.96f), true);
        var navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        button.onClick.AddListener(() => click());
        var text = Rect(rect, "Label");
        Stretch(text);
        Text(text, value, size);
        return button;
    }

    internal static ScrollRect Scroll(RectTransform view)
    {
        Fill(view, new Color(0.06f, 0.06f, 0.08f, 0.95f), true);
        view.gameObject.AddComponent<RectMask2D>();
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = Rect(view, "Content");
        scroll.content.anchorMax = Vector2.one;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28;
        return scroll;
    }
}