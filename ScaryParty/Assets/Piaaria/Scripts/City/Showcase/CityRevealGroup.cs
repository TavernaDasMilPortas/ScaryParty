using UnityEngine;
namespace ScaryParty.City.Showcase
{
    public sealed class CityRevealGroup
    {
        public readonly GameObject root;
        public readonly int stage;
        public readonly string id;
        public CityRevealGroup(GameObject root, int stage, string id) { this.root = root; this.stage = stage; this.id = id; }
    }
}
