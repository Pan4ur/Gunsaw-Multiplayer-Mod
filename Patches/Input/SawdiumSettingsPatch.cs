using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[HarmonyPatch(typeof(ControlBinder), "Start")]
internal static class SawdiumSettingsPatch
{
    private static void Postfix()
    {
        var plugin = GunsawMultiplayerPlugin.Instance;
        if (plugin == null || !plugin.SawdiumAvailable) return;
        var panel = GameObject.Find("Canvas/Settings/VideoSettings")?.transform;
        if (panel == null || panel.Find("SawdiumToggle") != null) return;
        var label = panel.Find("MainName (16)");
        var toggle = panel.Find("InterpToggle");
        var description = panel.Find("description (18)");
        if (label == null || toggle == null) return;

        var master = AddToggle(panel, label, toggle, "Sawdium", "Sawdium", 43f, plugin.SawdiumEnabled);
        var sky = AddToggle(panel, label, toggle, "SawdiumSky", "Optimize sky", 86f, plugin.SawdiumSkyEnabled);
        if (description != null)
        {
            CloneRowObject(description, panel, "SawdiumDescription", 43f).GetComponent<TMP_Text>().text =
                "Enables performance optimizations to improve FPS.";
            CloneRowObject(description, panel, "SawdiumSkyDescription", 86f).GetComponent<TMP_Text>().text =
                "Reduces GPU load from the sky and clouds. Requires Sawdium.";
        }

        sky.interactable = master.isOn;
        master.onValueChanged.AddListener(value =>
        {
            plugin.SetSawdiumEnabled(value);
            sky.interactable = value;
        });
        sky.onValueChanged.AddListener(plugin.SetSawdiumSkyEnabled);
    }

    private static Toggle AddToggle(Transform panel, Transform label, Transform toggle, string name, string text, float offset, bool value)
    {
        CloneRowObject(label, panel, name + "Label", offset).GetComponent<TMP_Text>().text = text;
        var choice = CloneRowObject(toggle, panel, name + "Toggle", offset).GetComponent<Toggle>();
        choice.onValueChanged = new Toggle.ToggleEvent();
        choice.SetIsOnWithoutNotify(value);
        return choice;
    }

    private static RectTransform CloneRowObject(Transform source, Transform parent, string name, float offset)
    {
        var copy = (RectTransform)UnityEngine.Object.Instantiate(source, parent, false);
        copy.name = name;
        copy.anchoredPosition -= new Vector2(0f, offset);
        return copy;
    }
}
