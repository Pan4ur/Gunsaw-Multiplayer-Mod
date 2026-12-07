using UnityEngine;

internal static class AdvancedLogicOwnerModifiers
{
    private static readonly Dictionary<AdvancedPlayerModifier, float> values = new();
    private static BodyScript? appliedBody;
    private static Rigidbody2D? appliedRigidbody;
    private static float runForce;
    private static float maxSpeed;
    private static float jumpForce;
    private static float gravity;

    internal static float Get(AdvancedPlayerModifier modifier) =>
        values.TryGetValue(modifier, out var value) ? value : AdvancedPlayerModifiers.Initial(modifier);

    internal static bool InputAllowed => Get(AdvancedPlayerModifier.InputEnabled) != 0;

    internal static void Set(BodyScript body, AdvancedPlayerModifier modifier, float value)
    {
        if (value == AdvancedPlayerModifiers.Initial(modifier)) values.Remove(modifier);
        else values[modifier] = value;
        if (modifier is AdvancedPlayerModifier.SpeedMultiplier or AdvancedPlayerModifier.JumpMultiplier or AdvancedPlayerModifier.GravityMultiplier)
        {
            RestoreMovement();
            ApplyToNewBody(body);
        }
        if (modifier == AdvancedPlayerModifier.InputEnabled && value == 0)
        {
            StopInput(body);
            if (!body.isAlive && PlayerScript.player?.bodyScript == body)
                MultiplayerTimeControl.ClearSlowdown(ScreenFXManager.main);
        }
    }

    internal static void StopInput(BodyScript body)
    {
        body.CurrentState = BodyScript.EntityState.Idle;
        PlayerScript.player?.levit?.UnGrab();
    }

    internal static void ApplyToNewBody(BodyScript body)
    {
        if (appliedBody == body || values.Count == 0 && ReferenceEquals(appliedBody, null)) return;
        RestoreMovement();
        if (!values.ContainsKey(AdvancedPlayerModifier.SpeedMultiplier) && !values.ContainsKey(AdvancedPlayerModifier.JumpMultiplier)
            && !values.ContainsKey(AdvancedPlayerModifier.GravityMultiplier)) return;
        appliedBody = body;
        appliedRigidbody = body.rb;
        runForce = body.runForce;
        maxSpeed = body.maxSpeed;
        jumpForce = body.jumpForce;
        body.runForce *= Get(AdvancedPlayerModifier.SpeedMultiplier);
        body.maxSpeed *= Get(AdvancedPlayerModifier.SpeedMultiplier);
        body.jumpForce *= Get(AdvancedPlayerModifier.JumpMultiplier);
        if (appliedRigidbody != null)
        {
            gravity = appliedRigidbody.gravityScale;
            appliedRigidbody.gravityScale *= Get(AdvancedPlayerModifier.GravityMultiplier);
        }
    }

    internal static float IncomingDamage(BodyScript body, float amount)
    {
        if (values.Count == 0 || body != PlayerScript.player?.bodyScript) return amount;
        return Get(AdvancedPlayerModifier.Invulnerable) != 0 ? 0f : amount * Get(AdvancedPlayerModifier.DamageReceivedMultiplier);
    }

    internal static float OutgoingDamage(BodyScript? source, float amount) =>
        values.Count != 0 && source != null && source == PlayerScript.player?.bodyScript
            ? amount * Get(AdvancedPlayerModifier.DamageMultiplier) : amount;

    internal static void Clear()
    {
        RestoreMovement();
        values.Clear();
    }

    private static void RestoreMovement()
    {
        if (appliedBody != null)
        {
            appliedBody.runForce = runForce;
            appliedBody.maxSpeed = maxSpeed;
            appliedBody.jumpForce = jumpForce;
        }
        if (appliedRigidbody != null) appliedRigidbody.gravityScale = gravity;
        appliedBody = null;
        appliedRigidbody = null;
    }
}
