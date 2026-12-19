using UnityEngine;

internal static class PlayerWeaponPose
{
    internal static void ApplyIdle(BodyScript body)
    {
        if (!body || !body.isAlive || body.controlState != BodyScript.RagdollState.FullControl ||
            !body.ArmsAnimator || !body.ArmsAnimator.isActiveAndEnabled ||
            !body.weapon || body.weapon.dismembered || body.weapon.isReloading ||
            !body.weapon.stats || !body.weapon.stats.IdleAnim) return;

        var animator = body.ArmsAnimator;
        if (body.unarmed && body.BodyAnimator)
        {
            animator.SetFloat("speed", body.BodyAnimator.GetFloat("speed"));
            animator.SetFloat("air", body.BodyAnimator.GetFloat("air"));
            animator.SetBool("grounded", body.grounded);
            animator.SetBool("climbing", body.isClimbing);
            animator.SetBool("inVehicle", body.inVehicle);
            animator.SetBool("crouching", body.crouchAmount > 0.5f);
            animator.SetBool("ragdoll", false);
        }
        animator.Play(body.weapon.stats.IdleAnim.name, 0, 0f);
        animator.Update(0f);
        body.weapon.animFollowMult = 1f;

        foreach (var limb in body.limbs)
        {
            if (!limb || limb.limbType != 1 || limb.dismembered || !limb.animated || !limb.transformToFollow) continue;
            Vector2 position = limb.transformToFollow.localPosition;
            if (limb.transform.parent == body.Arms) position -= (Vector2)body.armsOffset;
            if (limb.reverseXPosWhenFlipped && !body.isRight) position = -position;
            limb.transform.localPosition = position;
            limb.transform.localEulerAngles = new Vector3(0f, 0f, limb.transformToFollow.localEulerAngles.z);
        }

        if (!body.unarmed && body.gunTransform && body.gunAnimTransform)
        {
            body.gunTransform.localPosition = body.gunAnimTransform.localPosition - body.armsOffset;
            body.gunTransform.localEulerAngles = new Vector3(0f, 0f, body.gunAnimTransform.localEulerAngles.z);
        }
    }
}

internal readonly struct HolsteredWeapon
{
    private readonly WeaponPreset preset;
    private readonly int slot;

    internal bool IsEmpty => !preset;

    private HolsteredWeapon(WeaponPreset preset, int slot)
    {
        this.preset = preset;
        this.slot = slot;
    }

    internal static HolsteredWeapon Hide(BodyScript body)
    {
        if (body.unarmed || !body.weapon || body.weapon.dismembered || !body.weapon.stats)
            return default;
        
        var weapon = new HolsteredWeapon(body.weapon.stats, body.currentWeapon);
        if (weapon.slot >= 0 && weapon.slot < body.weaponAmmos.Count)
            body.weaponAmmos[weapon.slot] = body.weapon.ammo;
      
        body.ChangeToUnarmed();
        return weapon;
    }

    internal void Restore(BodyScript body)
    {
        if (preset && body && body.isAlive && body.unarmed && body.weapon && slot >= 0 && body.currentWeapon == slot && slot < body.weapons.Count && body.weapons[slot] == preset)
            body.ChangeWeapon(slot);
    }
}