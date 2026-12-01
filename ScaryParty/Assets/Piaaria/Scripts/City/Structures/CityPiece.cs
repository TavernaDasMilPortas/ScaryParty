using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.UrbanProps;
using ScaryParty.VisualStyles;

namespace ScaryParty.City.Structures
{
    public enum CityArtState { Placeholder, Adjusting, Ready }
    public enum CityPiecePhysics { Static, Dynamic }
    [Serializable] public class CityMaterialBinding
    {
        public string rendererPath;
        public int slot;
        public Material source;
        public Material material;
        public VisualSemanticRole role = VisualSemanticRole.GenericOpaque;
    }
    [CreateAssetMenu(menuName = "ScaryParty/City/Structure Piece")]
    public sealed class CityPiece : ScriptableObject
    {
        public string id;
        public bool available = true;
        public CityArtState artState;
        public GameObject source;
        [Tooltip("Vazio seleciona todos os renderers. Caminhos relativos ao modelo, preservados ao salvar.")]
        public List<string> rendererPaths = new List<string>();
        public Vector3 referenceSize = Vector3.one;
        public Vector3 rotation;
        [Min(0.0001f)] public float scale = 1;
        public Vector3 offset;
        public PrimitiveType placeholderShape = PrimitiveType.Cube;
        public Material placeholderMaterial;
        public List<CityMaterialBinding> materials = new List<CityMaterialBinding>();
        public List<UrbanColliderSpec> colliders = new List<UrbanColliderSpec>();
        public List<UrbanAnchorSpec> anchors = new List<UrbanAnchorSpec>();
        public CityPiecePhysics physics;
        [Min(0.1f)] public float mass = 10;
        [HideInInspector] public GameObject bakedPrefab;
        public bool CanUse(bool placeholders) => available && (source != null
            ? placeholders || artState == CityArtState.Ready
            : placeholders && artState == CityArtState.Placeholder);
    }
}
