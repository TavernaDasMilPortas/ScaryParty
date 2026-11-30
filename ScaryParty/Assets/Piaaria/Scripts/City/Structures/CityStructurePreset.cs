using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.Modular;

namespace ScaryParty.City.Structures
{
    public enum CityStructureKind { Building, Parking, Playground }
    public enum CityStructureAssembly { Kit12, Composition, CompleteModel, Hybrid }
    [Serializable] public class CityStructurePart
    {
        public string id;
        public CityPiece piece;
        public bool required = true;
        public Vector3 position;
        public Vector3 rotation;
        [Min(0.001f)] public float scale = 1;
        public List<CityMaterialBinding> materialOverrides = new List<CityMaterialBinding>();
    }
    [CreateAssetMenu(menuName = "ScaryParty/City/Structure Preset")]
    public sealed class CityStructurePreset : ScriptableObject
    {
        public string id;
        public string displayName;
        public bool generate;
        public CityStructureKind kind;
        public CityStructureAssembly assembly = CityStructureAssembly.Hybrid;
        [Tooltip("Largura X, profundidade Z. Origem no centro da frente, fundo em -Z.")]
        public Vector2 lotSize = new Vector2(8, 10);
        [Tooltip("Recuo dentro do próprio lote, preservando a calçada.")]
        [Min(0)] public float frontRecess = 2;
        [Range(1, 10)] public int floors = 1;
        public ModularBuildingProfile modularProfile;
        public CityModuleCatalog modularCatalog;
        public ZoneType[] zones = { ZoneType.Commercial, ZoneType.Residential };
        [Min(0)] public float weight = 1;
        [Min(0)] public int maxPerCity = 3;
        public bool deliveries = true;
        [Tooltip("Ponto lógico para acessórios no telhado; independe do tamanho da arte.")]
        public Vector3 roofAnchor = new Vector3(0, 3.25f, -4);
        public Vector3 entrance = Vector3.zero;
        public Vector3 delivery = new Vector3(0, 0, 0.4f);
        public List<CityStructurePart> parts = new List<CityStructurePart>();
        public bool Eligible(bool placeholders, ZoneType zone)
        {
            if (!generate || weight <= 0 || maxPerCity <= 0 || string.IsNullOrWhiteSpace(id)) return false;
            if (zones != null && zones.Length > 0 && Array.IndexOf(zones, zone) < 0) return false;
            return Validate(placeholders, out _);
        }
        public bool Validate(bool placeholders, out string reason, bool checkAvailability = true)
        {
            reason = null;
            if (!CityPieceAssembler.Finite(lotSize.x) || !CityPieceAssembler.Finite(lotSize.y) || lotSize.x < 2 || lotSize.y < 2 || !CityPieceAssembler.Finite(frontRecess) || frontRecess < 0 || frontRecess >= lotSize.y)
                reason = "Dimensões/recuo inválidos.";
            if (!CityPieceAssembler.Finite(weight) || weight < 0 || floors < 1 || floors > 10 || !CityPieceAssembler.Finite(entrance) || !CityPieceAssembler.Finite(delivery) || !CityPieceAssembler.Finite(roofAnchor)) reason = "Peso, pavimentos ou anchors inválidos.";
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (parts == null) { reason = "Lista de peças ausente."; return false; }
            foreach (var part in parts)
            {
                if (part == null || string.IsNullOrWhiteSpace(part.id) || part.id.Contains("/") || !ids.Add(part.id)) { reason = "IDs de peças vazios/duplicados."; break; }
                if (checkAvailability && part.required && (part.piece == null || !part.piece.CanUse(placeholders))) { reason = "Peça obrigatória indisponível: " + part.id; break; }
                if (!CityPieceAssembler.Finite(part.scale) || part.scale <= 0 || !CityPieceAssembler.Finite(part.position) || !CityPieceAssembler.Finite(part.rotation)) { reason = "Transform inválido: " + part.id; break; }
            }
            if ((assembly == CityStructureAssembly.Composition || assembly == CityStructureAssembly.CompleteModel) && parts.Count == 0) reason = "Composição sem peças.";
            return reason == null;
        }
    }
}
