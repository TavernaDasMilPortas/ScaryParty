using System;
using System.Collections.Generic;
using ScaryParty.VisualStyles;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    [Serializable]
    public struct UrbanColliderSpec
    {
        public string name;
        public UrbanColliderKind kind;
        public Vector3 localCenter;
        public Vector3 localSize;
        public float radius;
        public float height;
        public bool isTrigger;
    }

    [Serializable]
    public struct UrbanAnchorSpec
    {
        public string anchorName;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
    }

    /// <summary>
    /// Definição persistente e configurável de um prop urbano ou peça modular de quadra/praça.
    /// Identificada por propId estável (independente da ordem no catálogo).
    /// </summary>
    [CreateAssetMenu(fileName = "UrbanPropDefinition", menuName = "ScaryParty/City/Urban/Prop Definition")]
    public class UrbanPropDefinition : ScriptableObject
    {
        [Header("Identificação")]
        [Tooltip("ID estável e único usado no manifesto determinístico e na seleção por código.")]
        public string propId = "urban_prop";
        public string displayName = "Urban Prop";
        public UrbanPropCategory category = UrbanPropCategory.Bench;
        public bool enabled = true;

        [Header("Assets Visuais")]
        [Tooltip("Prefab normalizado (Root -> Visual + Collision + Anchors). Se nulo, usa sourceModelFallback com wrapper automático.")]
        public GameObject prefab;
        [Tooltip("FBX original importado usado como fallback e fonte do importador idempotente.")]
        public GameObject sourceModelFallback;

        [Header("Normalização do Visual")]
        [Tooltip("Escala aplicada ao wrapper visual para coerência com escala humana (jogador ~1.8m).")]
        public Vector3 visualScale = Vector3.one;
        [Tooltip("Offset local fino após centralizar X/Z e alinhar Y mínimo em 0.")]
        public Vector3 visualPositionOffset = Vector3.zero;
        [Tooltip("Rotação local (Euler) para alinhar a frente canônica ao eixo +Z local.")]
        public Vector3 visualRotationOffset = Vector3.zero;
        [Tooltip("Nome opcional de submesh âncora (ex.: tronco ou poste) para centralizar em XZ.")]
        public string autoCenterChildName = string.Empty;

        [Header("Ocupação, Clearance e Alturas (metros)")]
        [Tooltip("Envelope de ocupação total no plano XZ (Largura X, Profundidade Z).")]
        public Vector2 footprintSize = new Vector2(1f, 1f);
        [Tooltip("Pegada real dos apoios no chão (ex.: base do abrigo diferente da cobertura).")]
        public Vector2 supportFootprintSize = new Vector2(1f, 1f);
        [Tooltip("Margem livre de aproximação ao redor do prop (m).")]
        public float clearanceMargin = 0.4f;
        [Tooltip("Altura total ou mínima livre exigida acima do piso (m).")]
        public float minFreeHeadHeight = 2.2f;
        [Tooltip("Envelope da cobertura/copa no plano XZ (quando maior que os apoios).")]
        public Vector2 canopyOverhangSize = Vector2.zero;
        [Tooltip("Altura livre sob a copa/toldo (m).")]
        public float canopyClearanceHeight = 2.2f;

        [Header("Regras de Distribuição")]
        public UrbanPlacementSide placementSide = UrbanPlacementSide.SidewalkOrRecess;
        public UrbanCollisionMode collisionMode = UrbanCollisionMode.SolidBlocking;
        public List<ZoneType> allowedZones = new List<ZoneType>
        {
            ZoneType.Commercial,
            ZoneType.Residential,
            ZoneType.Industrial,
            ZoneType.MonsterZone
        };
        [Min(0f)]
        public float selectionWeight = 1f;
        [Min(0f)]
        public float minSpacing = 4f;
        public bool castShadows = true;

        [Header("Materiais e VisualStyle")]
        public VisualSemanticRole materialRole = VisualSemanticRole.GenericOpaque;
        public string visualCategoryId = VisualCategoryIds.Props;
        public Material primaryMaterial;
        public Material secondaryMaterial;
        public Material tertiaryMaterial;

        [Header("Colisores e Anchors Canônicos")]
        public List<UrbanColliderSpec> colliders = new List<UrbanColliderSpec>();
        public List<UrbanAnchorSpec> anchors = new List<UrbanAnchorSpec>();

        [Header("Diagnóstico de Última Importação")]
        public Vector3 measuredLocalBoundsCenter;
        public Vector3 measuredLocalBoundsSize;
        public string importStatusNotes = string.Empty;

        public Vector2 GetEffectiveSupportFootprint()
        {
            float sx = supportFootprintSize.x > 0.05f ? supportFootprintSize.x : footprintSize.x;
            float sz = supportFootprintSize.y > 0.05f ? supportFootprintSize.y : footprintSize.y;
            return new Vector2(Mathf.Max(0.1f, sx), Mathf.Max(0.1f, sz));
        }

        public bool AllowsZone(ZoneType zone)
        {
            if (allowedZones == null || allowedZones.Count == 0) return true;
            return allowedZones.Contains(zone);
        }

        public bool HasValidVisualSource()
        {
            return prefab != null || sourceModelFallback != null;
        }
    }
}
