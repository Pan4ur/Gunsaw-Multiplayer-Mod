using HarmonyLib;
using TMPro;
using UnityEngine;

[HarmonyPatch(typeof(ControlBinder), "Start")]
internal static class GraffitiControlBinderPatch
{
    // TODO proper bind system
    private static void Postfix(ControlBinder __instance)
    {
        if (__instance.texts.ContainsKey(Controls.newControls[Controls.GRAFFITI]) ||
            !__instance.texts.TryGetValue("Unarmed", out var unarmedField)) return;
        var bindings = new[] { Controls.GRAFFITI, Controls.EMOTES, Controls.TOGGLE_HEADLAMP, Controls.SHARE_AMMO };
        var fieldTemplate = unarmedField.gameObject;
        for (var row = 0; row < bindings.Length; row++)
        {
            var key = Controls.newControls[bindings[row]];
            var field = UnityEngine.Object.Instantiate(fieldTemplate).transform;
            field.SetParent(unarmedField.transform);
            field.localScale = Vector3.one;
            field.localPosition = Vector3.down * 43f * (row + 1);
            field.name = key;
            __instance.texts.Add(key, field.GetComponent<TextMeshProUGUI>());
            fieldTemplate = field.gameObject;
        }
        foreach (var label in Resources.FindObjectsOfTypeAll<TextMeshProUGUI>())
        {
            if (label == null || label.text != "Unarmed" || label.gameObject.name == "Unarmed") continue;
            for (var row = 0; row < bindings.Length; row++)
            {
                var copy = UnityEngine.Object.Instantiate(label.gameObject).transform;
                copy.SetParent(label.transform.parent);
                copy.localScale = Vector3.one;
                copy.localPosition = label.transform.localPosition + Vector3.down * 43f * (row + 1);
                copy.GetComponent<TextMeshProUGUI>().text = Controls.newControls[bindings[row]];
            }
            break;
        }
        foreach (var gameObject in Resources.FindObjectsOfTypeAll<GameObject>())
            if (gameObject != null && gameObject.name == "ResetBind" && gameObject.GetComponent<ResetButtonOffset>() == null)
                gameObject.AddComponent<ResetButtonOffset>();
        __instance.UpdateBindings();
    }
}

internal sealed class ResetButtonOffset : MonoBehaviour
{
    private RectTransform rect;
    private Vector2 basePosition;
    private bool positioned;

    private void OnEnable()
    {
        rect = transform as RectTransform;
        positioned = false;
        Canvas.willRenderCanvases += Apply;
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= Apply;
        positioned = false;
    }

    private void LateUpdate() => Apply();

    private void Apply()
    {
        if (rect == null) return;
        if (!positioned)
        {
            basePosition = rect.anchoredPosition;
            positioned = true;
        }
        rect.anchoredPosition = basePosition + Vector2.down * 186f;
    }
}
