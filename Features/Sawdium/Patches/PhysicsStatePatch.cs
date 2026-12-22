using BepInEx.Logging;
using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace GunsawMultiplayer.Sawdium;

internal static class PhysicsStatePatch
{

    private static readonly MethodInfo BoxSizeSetter =
        AccessTools.PropertySetter(typeof(BoxCollider2D), nameof(BoxCollider2D.size));

    private static readonly MethodInfo ColliderOffsetSetter =
        AccessTools.PropertySetter(typeof(Collider2D), nameof(Collider2D.offset));

    private static readonly MethodInfo SimulatedSetter =
        AccessTools.PropertySetter(typeof(Rigidbody2D), nameof(Rigidbody2D.simulated));

    private static readonly MethodInfo ConstraintsSetter =
        AccessTools.PropertySetter(typeof(Rigidbody2D), nameof(Rigidbody2D.constraints));

    private static readonly MethodInfo RendererEnabledSetter =
        AccessTools.PropertySetter(typeof(Renderer), nameof(Renderer.enabled));

    private static readonly MethodInfo BehaviourEnabledSetter =
        AccessTools.PropertySetter(typeof(Behaviour), nameof(Behaviour.enabled));

    private static readonly MethodInfo GuardedBoxSize =
        AccessTools.Method(typeof(PhysicsStatePatch), nameof(SetBoxSizeIfChanged));

    private static readonly MethodInfo GuardedColliderOffset =
        AccessTools.Method(typeof(PhysicsStatePatch), nameof(SetColliderOffsetIfChanged));

    private static readonly MethodInfo GuardedSimulated =
        AccessTools.Method(typeof(PhysicsStatePatch), nameof(SetSimulatedIfChanged));

    private static readonly MethodInfo GuardedConstraints =
        AccessTools.Method(typeof(PhysicsStatePatch), nameof(SetConstraintsIfChanged));

    private static readonly MethodInfo GuardedRendererEnabled =
        AccessTools.Method(typeof(PhysicsStatePatch), nameof(SetRendererEnabledIfChanged));

    private static readonly MethodInfo GuardedBehaviourEnabled =
        AccessTools.Method(typeof(PhysicsStatePatch), nameof(SetBehaviourEnabledIfChanged));

    private static int bodySizeReplacements;
    private static int bodyOffsetReplacements;
    private static int unloaderSimulatedReplacements;
    private static int unloaderConstraintsReplacements;
    private static int unloaderRendererReplacements;
    private static int unloaderBehaviourReplacements;
    private static ManualLogSource? log;
    private static ContactFilter2D vehicleContactFilter;
    private static int vehicleTouchingValidations;
    private static bool directVehicleTouchingDisabled;

    public static bool Install(ManualLogSource logger)
    {
        try
        {
            MethodInfo bodyUpdate = AccessTools.Method(typeof(BodyScript), nameof(BodyScript.Update));
            MethodInfo checkDistance = AccessTools.Method(
                typeof(ObjectUnloader), nameof(ObjectUnloader.CheckDistance));
            MethodInfo vehiclePartFixedUpdate = AccessTools.Method(
                typeof(VehiclePart), nameof(VehiclePart.FixedUpdate));

            log = logger;
            ResetCounts();
            Harmony harmony = SawdiumHarmony.Instance;
            harmony.Patch(
                bodyUpdate,
                transpiler: new HarmonyMethod(typeof(PhysicsStatePatch), nameof(GuardBodyColliderWrites)));
            harmony.Patch(
                checkDistance,
                transpiler: new HarmonyMethod(typeof(PhysicsStatePatch), nameof(GuardObjectUnloaderWrites)));
            harmony.Patch(
                vehiclePartFixedUpdate,
                prefix: new HarmonyMethod(typeof(PhysicsStatePatch), nameof(VehiclePartFixedUpdatePrefix)));

            if (bodySizeReplacements != 2 || bodyOffsetReplacements != 1)
                throw new InvalidOperationException(
                    $"BodyScript.Update expected size=2/offset=1, replaced size={bodySizeReplacements}/offset={bodyOffsetReplacements}.");
            if (unloaderSimulatedReplacements != 1 ||
                unloaderConstraintsReplacements != 2 ||
                unloaderRendererReplacements != 1 ||
                unloaderBehaviourReplacements != 1)
            {
                throw new InvalidOperationException(
                    "ObjectUnloader.CheckDistance replacement mismatch: " +
                    $"simulated={unloaderSimulatedReplacements}, constraints={unloaderConstraintsReplacements}, " +
                    $"renderer={unloaderRendererReplacements}, behaviour={unloaderBehaviourReplacements}.");
            }

            logger.LogInfo("[Physics2D state] guards redundant state writes and uses a boolean VehiclePart contact test.");
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning($"[Physics2D state] optimization unavailable; game implementation retained: {exception}");
            Uninstall();
            return false;
        }
    }

    public static void Uninstall()
    {
        try
        {
            SawdiumHarmony.Unpatch(typeof(PhysicsStatePatch));
        }
        catch
        {
        }

        ResetCounts();
        log = null;
    }

    private static IEnumerable<CodeInstruction> GuardBodyColliderWrites(IEnumerable<CodeInstruction> instructions)
    {
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(BoxSizeSetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = GuardedBoxSize;
                bodySizeReplacements++;
            }
            else if (instruction.Calls(ColliderOffsetSetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = GuardedColliderOffset;
                bodyOffsetReplacements++;
            }

            yield return instruction;
        }
    }

    private static IEnumerable<CodeInstruction> GuardObjectUnloaderWrites(IEnumerable<CodeInstruction> instructions)
    {
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(SimulatedSetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = GuardedSimulated;
                unloaderSimulatedReplacements++;
            }
            else if (instruction.Calls(ConstraintsSetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = GuardedConstraints;
                unloaderConstraintsReplacements++;
            }
            else if (instruction.Calls(RendererEnabledSetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = GuardedRendererEnabled;
                unloaderRendererReplacements++;
            }
            else if (instruction.Calls(BehaviourEnabledSetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = GuardedBehaviourEnabled;
                unloaderBehaviourReplacements++;
            }

            yield return instruction;
        }
    }

    private static void SetBoxSizeIfChanged(BoxCollider2D collider, Vector2 value)
    {
        Vector2 current = collider.size;
        if (current.x != value.x || current.y != value.y)
            collider.size = value;
    }

    private static void SetColliderOffsetIfChanged(Collider2D collider, Vector2 value)
    {
        Vector2 current = collider.offset;
        if (current.x != value.x || current.y != value.y)
            collider.offset = value;
    }

    private static void SetSimulatedIfChanged(Rigidbody2D body, bool value)
    {
        if (body.simulated != value)
            body.simulated = value;
    }

    private static void SetConstraintsIfChanged(Rigidbody2D body, RigidbodyConstraints2D value)
    {
        if (body.constraints != value)
            body.constraints = value;
    }

    private static void SetRendererEnabledIfChanged(Renderer renderer, bool value)
    {
        if (renderer.enabled != value)
            renderer.enabled = value;
    }

    private static void SetBehaviourEnabledIfChanged(Behaviour behaviour, bool value)
    {
        if (behaviour.enabled != value)
            behaviour.enabled = value;
    }

    private static bool VehiclePartFixedUpdatePrefix(Collider2D ___col, ref bool ___touchingGround)
    {
        if (___col == null)
            return true;

        if (!directVehicleTouchingDisabled)
        {
            bool direct = ___col.IsTouchingLayers(Physics2D.AllLayers);
            if (vehicleTouchingValidations > 0)
            {
                bool exact = ___col.IsTouching(vehicleContactFilter);
                if (direct != exact)
                {
                    directVehicleTouchingDisabled = true;
                    ___touchingGround = exact;
                    log?.LogWarning("[Physics2D state] direct VehiclePart touching test differed; exact filtered test retained.");
                    return false;
                }

                vehicleTouchingValidations--;
                if (vehicleTouchingValidations == 0)
                    log?.LogInfo("[Physics2D state] direct VehiclePart touching test validated.");
                ___touchingGround = exact;
                return false;
            }

            ___touchingGround = direct;
            return false;
        }

        ___touchingGround = ___col.IsTouching(vehicleContactFilter);
        return false;
    }

    private static void ResetCounts()
    {
        bodySizeReplacements = 0;
        bodyOffsetReplacements = 0;
        unloaderSimulatedReplacements = 0;
        unloaderConstraintsReplacements = 0;
        unloaderRendererReplacements = 0;
        unloaderBehaviourReplacements = 0;
        vehicleContactFilter = default(ContactFilter2D).NoFilter();
        vehicleTouchingValidations = 32;
        directVehicleTouchingDisabled = false;
    }
}