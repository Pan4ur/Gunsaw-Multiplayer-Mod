using BepInEx.Logging;
using HarmonyLib;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.Rendering;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch(typeof(BodyScript))]
internal static class NpcPosePatch
{
    private sealed class Rig
    {
        internal readonly BodyScript Owner;
        internal readonly Transform Root;
        internal readonly Animator Body, Arms;
        internal bool Hidden;

        internal Rig(BodyScript owner)
        {
            Owner = owner;
            Root = owner.transform;
            Body = owner.BodyAnimator;
            Arms = owner.ArmsAnimator;
        }

        internal void Show()
        {
            if (!Hidden) return;
            Hidden = false;
            hidden.Remove(Owner);
            Resume(Body);
            Resume(Arms);
        }

        internal void Hide()
        {
            if (Hidden || !Available(Body) || !Available(Arms)) return;
            hidden.Add(Owner, this);
            Hidden = true;
            Body.cullingMode = Arms.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        private static bool Available(Animator a) => a && a.isActiveAndEnabled && a.isInitialized &&
            a.cullingMode == AnimatorCullingMode.AlwaysAnimate && !a.applyRootMotion && a.updateMode == AnimatorUpdateMode.Normal;
    }

    private static readonly List<Rig> rigs = new();
    private static readonly Dictionary<BodyScript,Rig> hidden = new();
    private static readonly Plane[] planes = new Plane[6];

    public static void Install(ManualLogSource log)
    {
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(NpcPosePatch));
        }
        catch (Exception error)
        {
            SawdiumHarmony.Unpatch(typeof(NpcPosePatch));
            log.LogWarning($"[NPC poses] using original animations: {error.Message}");
        }
    }

    [HarmonyPatch("Start"), HarmonyPostfix]
    private static void Register(BodyScript __instance)
    {
        if (__instance.isPlayer || !__instance.BodyAnimator || !__instance.ArmsAnimator ||
            __instance.BodyAnimator.runtimeAnimatorController?.name != "AnimLimbsPlayer" ||
            __instance.ArmsAnimator.runtimeAnimatorController?.name != "ArmsTest") return;
        rigs.Add(new Rig(__instance));
    }

    [HarmonyPatch("Update"), HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> WakeBeforeAim(IEnumerable<CodeInstruction> instructions)
    {
        var gun = AccessTools.Field(typeof(BodyScript), nameof(BodyScript.gunAnimTransform));
        bool found = false;
        foreach (var instruction in instructions)
        {
            if (!found && instruction.LoadsField(gun))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(NpcPosePatch), nameof(GunPose));
                found = true;
            }
            yield return instruction;
        }
        if (!found) throw new InvalidOperationException("No weapon pose read in BodyScript.Update");
    }

    private static Transform GunPose(BodyScript body)
    {
        if (hidden.TryGetValue(body, out var rig)) rig.Show();
        return body.gunAnimTransform;
    }

    internal static void Resume(Animator animator)
    {
        if (!animator || animator.cullingMode != AnimatorCullingMode.CullUpdateTransforms) return;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (animator.isActiveAndEnabled && animator.isInitialized) animator.Update(0f);
    }

    public static void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if (rigs.Count == 0) return;
        if (!camera.orthographic || camera != Camera.main || Camera.allCamerasCount != 1 ||
            !GameManager.main || LevelEditor.main || MultiplayerSession.IsActive)
        {
            Restore();
            return;
        }
        GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix, planes);
        for (int i = rigs.Count - 1; i >= 0; --i)
        {
            var rig = rigs[i];
            var b = rig.Owner;
            if (!b || !ReferenceEquals(rig.Body, b.BodyAnimator) || !ReferenceEquals(rig.Arms, b.ArmsAnimator))
            {
                rig.Show();
                rigs.RemoveAt(i);
                continue;
            }
            if (!b.onScreen && b.isAlive && !b.isPlayer && b.controlState == BodyScript.RagdollState.FullControl &&
                !GeometryUtility.TestPlanesAABB(planes, new Bounds(rig.Root.position, Vector3.one * (18 * Mathf.Max(1f, b.characterScale)))))
                rig.Hide();
            else rig.Show();
        }
    }

    public static void Restore()
    {
        if (hidden.Count != 0)
            foreach (var rig in rigs) rig.Show();
    }

    public static void Clear()
    {
        Restore();
        rigs.Clear();
    }
}
