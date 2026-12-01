using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.Modular;

namespace ScaryParty.City.Structures
{
    public enum CityStructureKind { Building, Parking, Playground }
    public enum CityStructureAssembly { Kit12, Composition, CompleteModel, Hybrid }
    public enum CityStructureAwningMode { None = 0, OverShopfronts = 1, OverShopfrontsAndDoors = 2 }
    public enum CityStructurePartPlacementMode { Manual = 0, SnapToFrontSolidWall = 1, FrontStripRepeatable = 2 }
    [Serializable] public class CityStructurePart
    {
        public string id;
        public CityPiece piece;
        public bool required = true;
        public CityStructurePartPlacementMode placementMode = CityStructurePartPlacementMode.Manual;
        [Tooltip("Herda as cores do prédio modular (parede/trim) via MaterialPropertyBlock.")]
        public bool inheritBuildingPalette;
        [Min(1)] public int minCount = 1;
        [Min(1)] public int maxCount = 1;
        [Min(0.2f)] public float repeatSpacing = 1.6f;
        [Range(0f, 0.5f)] public float positionJitter = 0.15f;
        [Range(0f, 180f)] public float yawJitter = 12f;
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
        [Tooltip("Permite que este preset use seus próprios placeholders mesmo quando o catálogo estiver com allowPlaceholders desativado.")]
        public bool allowOwnPlaceholders;
        public CityStructureKind kind;
        public CityStructureAssembly assembly = CityStructureAssembly.Hybrid;
        [Tooltip("Quando ativo, adapta largura, profundidade e andares ao lote real da cidade (usando lotSize como mínimo).")]
        public bool adaptToLot;
        [Tooltip("Largura X, profundidade Z (mínimo quando adaptToLot=true). Origem no centro da frente, fundo em -Z.")]
        public Vector2 lotSize = new Vector2(8, 10);
        [Tooltip("Recuo dentro do próprio lote, preservando a calçada.")]
        [Min(0)] public float frontRecess = 2;
        [Range(1, 10)] public int floors = 1;
        [Range(1, 10)] public int minFloors = 1;
        [Range(1, 10)] public int maxFloors = 1;
        [Header("Fachada Térrea do Estabelecimento")]
        [Tooltip("Garante vitrines (módulo D) nos slots livres da fachada térrea.")]
        public bool requireShopfront;
        [Tooltip("Adiciona toldos (módulo K) sobre as vitrines (ou vitrines + portas) onde couber.")]
        public CityStructureAwningMode awningMode = CityStructureAwningMode.None;
        [Tooltip("Reserva 1 slot de parede lisa (módulo A, sem toldo) na fachada térrea para colar peças como a bilheteria.")]
        public bool reserveSolidWallForAttachment;
        [Tooltip("Prioriza garagem (módulo I) na fachada térrea quando houver largura >= 8 m.")]
        public bool preferGarage;
        [Tooltip("Prioriza porta dupla (módulo J) na entrada térrea.")]
        public bool preferDoubleDoor;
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
            return Validate(placeholders || allowOwnPlaceholders, out _);
        }
        public bool Validate(bool placeholders, out string reason, bool checkAvailability = true)
        {
            reason = null;
            bool effectivePlaceholders = placeholders || allowOwnPlaceholders;
            if (!CityPieceAssembler.Finite(lotSize.x) || !CityPieceAssembler.Finite(lotSize.y) || lotSize.x < 2 || lotSize.y < 2 || !CityPieceAssembler.Finite(frontRecess) || frontRecess < 0 || frontRecess >= lotSize.y)
                reason = "Dimensões/recuo inválidos.";
            if (!CityPieceAssembler.Finite(weight) || weight < 0 || floors < 1 || floors > 10 || !CityPieceAssembler.Finite(entrance) || !CityPieceAssembler.Finite(delivery) || !CityPieceAssembler.Finite(roofAnchor)) reason = "Peso, pavimentos ou anchors inválidos.";
            if (adaptToLot && (minFloors < 1 || maxFloors < minFloors || maxFloors > 10)) reason = "Faixa de pavimentos (minFloors..maxFloors) inválida.";
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (parts == null) { reason = "Lista de peças ausente."; return false; }
            foreach (var part in parts)
            {
                if (part == null || string.IsNullOrWhiteSpace(part.id) || part.id.Contains("/") || !ids.Add(part.id)) { reason = "IDs de peças vazios/duplicados."; break; }
                if (checkAvailability && part.required && (part.piece == null || !part.piece.CanUse(effectivePlaceholders))) { reason = "Peça obrigatória indisponível: " + part.id; break; }
                if (!CityPieceAssembler.Finite(part.scale) || part.scale <= 0 || !CityPieceAssembler.Finite(part.position) || !CityPieceAssembler.Finite(part.rotation)) { reason = "Transform inválido: " + part.id; break; }
                if (part.placementMode == CityStructurePartPlacementMode.FrontStripRepeatable && (part.minCount < 1 || part.maxCount < part.minCount || part.repeatSpacing <= 0.05f))
                { reason = "Configuração de repetição inválida: " + part.id; break; }
            }
            if ((assembly == CityStructureAssembly.Composition || assembly == CityStructureAssembly.CompleteModel) && parts.Count == 0) reason = "Composição sem peças.";
            return reason == null;
        }
    }
}
