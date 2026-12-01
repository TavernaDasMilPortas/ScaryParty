using UnityEngine;

namespace ScaryParty.Combat
{
    public static class WeaponRules
    {
        public static bool IsMelee(byte type) => type == (byte)WeaponType.Club;
        public static bool IsValid(byte type) => type >= 1 && type <= 3;
        public static float Cadence(byte type) => type == 2 ? .8f : type == 3 ? .65f : .3f;
        public static float ReloadSeconds(byte type) => type == 2 ? 2f : 1.4f;
        public static int Magazine(byte type) => type == 2 ? 6 : type == 3 ? 0 : 12;
        public static int Reserve(byte type) => type == 2 ? 24 : type == 3 ? 0 : 48;
        public static int Damage(byte type) => type == 2 ? 10 : type == 3 ? 35 : 25;
        public static float Range(byte type) => type == 2 ? 38f : type == 3 ? 2.2f : 65f;
        public static bool CanUseOnBike(byte type) => type == 1;
    }
}
