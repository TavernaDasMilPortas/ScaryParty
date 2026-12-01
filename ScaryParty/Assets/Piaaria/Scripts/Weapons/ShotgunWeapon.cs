using UnityEngine;

public class ShotgunWeapon : WeaponBase
{
    public int pellets = 8;

    private void Awake()
    {
        fireRate = ScaryParty.Combat.WeaponRules.Cadence(2);
        damage = ScaryParty.Combat.WeaponRules.Damage(2); // 8 pellets x 10 = 80 dano máximo
    }

    public override void Shoot()
    {
        base.Shoot();
        // Implementar cone spread raycast de escopeta depois
        Debug.Log($"Shotgun Fired with {pellets} pellets!");
    }
}
