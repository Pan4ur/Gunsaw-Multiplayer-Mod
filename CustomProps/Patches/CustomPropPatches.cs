using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using TMPro;
using UnityEngine;

[HarmonyPatch(typeof(CameraFollow), "Update")]
internal static class AdvancedLogicCameraRestorePatch
{
    private static void Prefix() => LogicTickService.Presentation?.RestoreCamera();
}

[HarmonyPatch(typeof(CameraFollow), "LateUpdate")]
internal static class AdvancedLogicCameraRenderPatch
{
    private static void Postfix(CameraFollow __instance) => LogicTickService.Presentation?.RenderCamera(__instance);
}

[HarmonyPatch(typeof(LevelEditor), "Start")]
internal static class CustomPropEditorStartPatch
{
    private static void Postfix(LevelEditor __instance)
    {
        LogicTickService.ResetLocalPlayTest();
        CustomPropEditorController.Ensure(__instance);
    }
}

[HarmonyPatch(typeof(LevelEditor), nameof(LevelEditor.PlayTest))]
internal static class AdvancedLogicEditorPlayTestPatch
{
    private static void Prefix() =>
        LogicTickService.BeginLocalPlayTest(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
}

[HarmonyPatch(typeof(LevelEditor), "LoadLevel")]
internal static class CustomPropEditorLoadPatch
{
    [HarmonyAfter(CustomPropEditorController.GPECCGuid)]
    private static void Prefix(LevelEditor __instance, bool __runOriginal)
    {
        if (!__runOriginal || !LevelEditorReplication.CanEdit) return;
        CustomPropEditorController.ReadLevel(__instance);
    }

    private static void Postfix(LevelEditor __instance, bool __runOriginal)
    {
        if (!__runOriginal || !LevelEditorReplication.CanEdit) return;
        CustomPropEditorController.FinishLevelLoad(__instance);
    }
}

[HarmonyPatch(typeof(LevelEditor), "Update")]
internal static class AdvancedLogicEditorModalPatch
{
    private static bool Prefix(LevelEditor __instance)
    {
        var controller = __instance.GetComponent<CustomPropEditorController>();
        return controller == null || !controller.AdvancedSettingsOpen && !controller.PaletteSearchFocused;
    }
}

[HarmonyPatch(typeof(LevelEditor), "GetLevelCode")]
internal static class CustomPropEditorSavePatch
{
    private static readonly MethodInfo? roundPart = typeof(LevelEditor).GetMethod("LevelEditorPlusRoundLevelPart", AccessTools.all);
    private static readonly Action<LevelPart>? round = roundPart?.CreateDelegate(typeof(Action<LevelPart>)) as Action<LevelPart>;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var getSize = AccessTools.PropertyGetter(typeof(SpriteRenderer), nameof(SpriteRenderer.size));
        var sizeForSave = AccessTools.Method(typeof(CustomPropEditorSavePatch), nameof(SizeForSave));
        var roundForSave = AccessTools.Method(typeof(CustomPropEditorSavePatch), nameof(RoundForSave));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(getSize))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = sizeForSave;
            }
            else if (roundPart != null && instruction.Calls(roundPart))
                instruction.operand = roundForSave;
            yield return instruction;
        }
    }

    private static Vector2 SizeForSave(SpriteRenderer renderer)
    {
        var part = renderer.GetComponent<LevelPartGame>().part;
        return renderer.drawMode == SpriteDrawMode.Tiled && !CustomPropEditorController.IsLampPath(part.path)
            ? renderer.size
            : part.size;
    }

    private static void RoundForSave(LevelPart part)
    {
        var size = part.size;
        var force = part.force;
        round!(part);
        part.size = size;
        part.force = force;
    }

    private static void Prefix(LevelEditor __instance)
    {
        var controller = CustomPropEditorController.Ensure(__instance);
        if (controller != null) controller.CommitColoredLampId();
        MapPartUid.ClearCopiedUids(__instance);
    }

    [HarmonyBefore(CustomPropEditorController.GPECCGuid)]
    private static void Postfix(LevelEditor __instance, bool __0, ref string __result)
    {
        __result = CustomPropEditorController.WriteLevel(__instance, __result);
    }
}

[HarmonyPatch(typeof(LevelEditor), "DuplicateObject")]
internal static class CustomPropEditorDuplicatePatch
{
    private static void Prefix(LevelEditor __instance)
    {
        if (!LevelEditorReplication.CanEdit) return;
        var controller = CustomPropEditorController.Ensure(__instance);
        if (controller != null)
            controller.PrepareDuplicate();
    }

    private static void Postfix(LevelEditor __instance)
    {
        if (!LevelEditorReplication.CanEdit) return;
        MapPartUid.ClearCopiedUids(__instance);
        var controller = CustomPropEditorController.Ensure(__instance);
        if (controller != null)
            controller.DuplicateSelected();
    }
}

[HarmonyPatch]
internal static class CustomPropEditorPastePatch
{
    private static readonly FieldInfo? clipboard = typeof(LevelEditor).GetField("objectClipboard", AccessTools.all);
    private static readonly MethodInfo? saveState = typeof(LevelEditor).GetMethod("SaveState", AccessTools.all);

    private sealed class PasteState
    {
        internal List<LevelPart> Clipboard = null!;
        internal GameObject[] Created = [];
        internal bool OnlyCustom;
    }

    private static bool Prepare() => clipboard != null;

    private static IEnumerable<MethodBase> TargetMethods() =>
        typeof(LevelEditor).GetMethods(AccessTools.all).Where(method => method.Name == "PasteFromClipboard");

    private static bool Prefix(LevelEditor __instance, object[] __args, out PasteState? __state)
    {
        __state = null;
        if (!LevelEditorReplication.CanEdit) return false;
        if (clipboard!.GetValue(__instance) is not List<LevelPart> parts) return true;
        var custom = parts.Where(part => part.path == "MP/CustomProp").ToArray();
        if (custom.Length == 0) return true;
        var center = __args.Length > 0 && __args[0] is Vector3 position
            ? position
            : (Vector3)__instance.alignToGrid(Camera.main.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, Camera.main.nearClipPlane + 10f)));
        __state = new PasteState { Clipboard = parts, OnlyCustom = custom.Length == parts.Count };
        __state.Created = CustomPropEditorController.Ensure(__instance).PasteCustomParts(custom, center);
        clipboard.SetValue(__instance, parts.Where(part => part.path != "MP/CustomProp").ToList());
        return true;
    }

    private static void Postfix(LevelEditor __instance, PasteState? __state, bool __runOriginal)
    {
        if (!__runOriginal) return;
        MapPartUid.ClearCopiedUids(__instance);
        if (__state == null) return;
        LevelEditorPlusCompatibility.SelectPasted(__instance, __state.Created, __state.OnlyCustom);
        __instance.SetInfoText(__state.Clipboard.Count + " object(s) pasted.");
        if (__state.OnlyCustom) saveState?.Invoke(__instance, null);
    }

    private static Exception? Finalizer(LevelEditor __instance, PasteState? __state, Exception? __exception)
    {
        if (__state != null) clipboard!.SetValue(__instance, __state.Clipboard);
        return __exception;
    }
}

[HarmonyPatch(typeof(LevelLoader), "Start")]
internal static class CustomPropRuntimeLoadPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var codes = instructions.ToList();
        var path = AccessTools.Field(typeof(LevelPart), nameof(LevelPart.path));
        var pathIndex = codes.FindIndex(code => code.LoadsField(path));
        if (pathIndex < 1) throw new InvalidOperationException("Map part path load not found.");
        var instantiateIndex = codes.FindIndex(pathIndex + 1, code =>
            code.operand is MethodInfo method && method.DeclaringType == typeof(UnityEngine.Object)
            && method.Name == nameof(UnityEngine.Object.Instantiate) && method.ReturnType == typeof(GameObject)
            && method.GetParameters().Length == 3);
        if (instantiateIndex < 0) throw new InvalidOperationException("Map part instantiation not found.");
        var loadPart = new CodeInstruction(codes[pathIndex - 1].opcode, codes[pathIndex - 1].operand);
        loadPart.MoveLabelsFrom(codes[instantiateIndex]);
        codes[instantiateIndex].operand = AccessTools.Method(typeof(CustomPropRuntimeLoadPatch), nameof(Instantiate));
        codes.Insert(instantiateIndex, loadPart);
        return codes;
    }

    private static GameObject Instantiate(GameObject prefab, Vector3 position, Quaternion rotation, LevelPart part)
    {
        var spawned = UnityEngine.Object.Instantiate(prefab, position, rotation);
        if (part.path == MapInfoScreens.Path) MapInfoScreens.Register(spawned, part);
        else MapNpcUid.Register(spawned, part);
        return spawned;
    }

    private static void Prefix(LevelLoader __instance)
    {
        CustomPropEditorController.PrepareRuntime(__instance);
    }

    private static void Postfix(LevelLoader __instance)
    {
        MapGameRules.ApplyGravity(__instance.gameObject.scene.handle);
        PaperNoteRuntime.Attach(__instance);
        WeaponPropRespawnSystem.AttachRuntime();
        ToggleableLampSystem.AttachRuntime();
        
        CustomPropEditorController.CreateRuntime();
        LogicTickService.AttachLocalPlayTest();
        LogicTickService.CompleteLevelLoad(__instance.gameObject.scene.handle);
    }
}

[HarmonyPatch(typeof(LevelEditor), "SelectPart")]
internal static class CustomPropEditorSelectPartPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var setText = AccessTools.PropertySetter(typeof(TMP_InputField), nameof(TMP_InputField.text));
        var setTextWithoutNotify = AccessTools.Method(typeof(TMP_InputField), nameof(TMP_InputField.SetTextWithoutNotify));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(setText)) instruction.operand = setTextWithoutNotify;
            yield return instruction;
        }
    }

    private static void Prefix(LevelEditor __instance, Collider2D __0)
    {
        var controller = CustomPropEditorController.Ensure(__instance);
        if (controller != null)
        {
            controller.RestoreNativeInspector();
            controller.EnableTeamFieldForPlayerSpawn(__0.GetComponent<LevelPartGame>());
        }
    }

    private static void Postfix(LevelEditor __instance)
    {
        var controller = CustomPropEditorController.Ensure(__instance);
        if (controller != null)
        {
            controller.RefreshInspectorImmediate();
            controller.EnableIdFieldForColoredLamp();
            controller.EnableSizeFieldForLampAngle();
            controller.EnableRespawnTimeForWeapon();
        }
    }
}

[HarmonyPatch]
internal static class CustomPropEditorTransformPatch
{
    private static readonly MethodInfo? handleSingleSelect = typeof(LevelEditor).GetMethod("HandleSingleSelectInput", AccessTools.all);

    private static bool Prepare() => handleSingleSelect != null;

    private static MethodBase? TargetMethod() => handleSingleSelect;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var setText = AccessTools.PropertySetter(typeof(TMP_InputField), nameof(TMP_InputField.text));
        var setTransformText = AccessTools.Method(typeof(CustomPropEditorTransformPatch), nameof(SetTransformText));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(setText))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                instruction.opcode = OpCodes.Call;
                instruction.operand = setTransformText;
            }
            yield return instruction;
        }
    }

    private static void SetTransformText(TMP_InputField field, string text, LevelEditor editor)
    {
        if ((field == editor.sizeXField || field == editor.sizeYField) && UsesSizeFieldsForSettings(editor.currentlySelected))
            return;
        field.text = text;
    }

    internal static bool UsesSizeFieldsForSettings(GameObject selected) =>
        selected != null && selected.TryGetComponent<CustomPropMarker>(out var marker) &&
        marker.Definition != null && marker.Definition is not ICustomPropAreaDefinition;
}

[HarmonyPatch(typeof(LevelEditor), nameof(LevelEditor.UpdatePart))]
internal static class CustomPropEditorNativeFieldsPatch
{
    private static bool Prefix(LevelEditor __instance, int __0)
    {
        if (__0 is 3 or 4)
            return !CustomPropEditorTransformPatch.UsesSizeFieldsForSettings(__instance.currentlySelected);
        if (__0 is not (7 or 8 or 9) || __instance.currentlySelected == null) return true;
        return __instance.currentlySelected.GetComponent<LevelPartGame>()?.part?.path != PaperNoteData.Path;
    }
}
