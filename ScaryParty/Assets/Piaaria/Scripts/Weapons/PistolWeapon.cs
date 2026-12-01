using UnityEngine;

public class PistolWeapon : WeaponBase
{
    private void Awake()
    {
        fireRate = ScaryParty.Combat.WeaponRules.Cadence(1);
        damage = ScaryParty.Combat.WeaponRules.Damage(1);
    }

    public override void Shoot()
    {
        base.Shoot();
        // Implementar raycast de pistola depois
        Debug.Log("Pistol Fired!");
    }
}
