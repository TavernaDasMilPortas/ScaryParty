using System;
using System.Collections.Generic;
using UnityEngine;
namespace ScaryParty.City.Structures
{
    public enum CityPropLocation { Sidewalk, Plaza, Roof }
    [Serializable] public class CityPropRule
    {
        public string id;
        public bool generate;
        public CityPiece piece;
        public CityPropLocation location;
        public Vector2 footprint = Vector2.one;
        [Min(1)] public float spacing = 12;
        [Min(0)] public int maxCount = 8;
        public bool connectWires;
        public string wireAnchor = "Wire";
        [Min(1)] public float maxWireSpan = 30;
    }
    [CreateAssetMenu(menuName = "ScaryParty/City/Structure Catalog")]
    public sealed class CityStructureCatalog : ScriptableObject
    {
        [Tooltip("Prefab de rede criado e registrado pelo utilitário de catálogo.")]
        public GameObject dynamicNetworkPrefab;
        public bool allowPlaceholders;
        [Range(0, 1)] public float parcelProbability = 0.3f;
        public List<CityStructurePreset> presets = new List<CityStructurePreset>();
        public List<CityPropRule> props = new List<CityPropRule>();
    }
}
