using UnityEngine;
public sealed class ClubWeapon : WeaponBase
{
    private void Awake() { fireRate = ScaryParty.Combat.WeaponRules.Cadence(3); damage = ScaryParty.Combat.WeaponRules.Damage(3); }
    public override void Shoot() { }
}
