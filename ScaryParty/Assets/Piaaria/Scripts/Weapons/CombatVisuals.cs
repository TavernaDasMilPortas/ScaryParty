using UnityEngine;
using ScaryParty.Pizzeria.Presentation;

namespace ScaryParty.Combat
{
    public static class CombatVisuals
    {
        public static string Key(byte type) => type == 1 ? "Pistol" : type == 2 ? "Shotgun" : "Club";
        public static ItemPresentationProfile LoadProfile(byte type) => Resources.Load<ItemPresentationProfile>("CombatAssets/Profile_" + Key(type));
    }
}
