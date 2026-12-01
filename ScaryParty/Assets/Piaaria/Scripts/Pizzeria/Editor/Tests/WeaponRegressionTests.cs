using NUnit.Framework;
using ScaryParty.Combat;
using ScaryParty.Pizzeria.Network;

namespace ScaryParty.Pizzeria.Editor.Tests
{
    public sealed class WeaponRegressionTests
    {
        [TestCase(1,12,48,.3f)]
        [TestCase(2,6,24,.8f)]
        [TestCase(3,0,0,.65f)]
        public void WeaponRulesKeepMagazineReserveAndCadenceConsistent(int type,int mag,int reserve,float cadence)
        {
            Assert.AreEqual(mag,WeaponRules.Magazine((byte)type));
            Assert.AreEqual(reserve,WeaponRules.Reserve((byte)type));
            Assert.AreEqual(cadence,WeaponRules.Cadence((byte)type),.001f);
        }
        [Test]
        public void ReloadTimeAndMagazineCapacityParticipateInReplicationEquality()
        {
            var a = new NetWeaponStateDto { WeaponId=1, WeaponType=1, MaxMagAmmo=12 };
            var b=a; b.ReloadEndsAt=3.5; Assert.IsFalse(a.Equals(b));
            b=a; b.MaxMagAmmo=6; Assert.IsFalse(a.Equals(b));
        }
        [Test]
        public void OnlyPistolCanBeUsedOnMotorcycle()
        {
            Assert.IsTrue(WeaponRules.CanUseOnBike(1));
            Assert.IsFalse(WeaponRules.CanUseOnBike(2));
            Assert.IsFalse(WeaponRules.CanUseOnBike(3));
        }
    }
}
