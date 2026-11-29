using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.City.SpecialLots
{
    [Serializable]
    public struct CourtPresetSpec
    {
        public string presetId;
        public CourtSizePresetKind sizeKind;
        [Min(8f)] public float usableLength;
        [Min(6f)] public float usableWidth;
        [Min(0.5f)] public float externalMargin;
        [Range(1, 4)] public int targetEntrances;
        [Min(0f)] public float selectionWeight;
    }

    /// <summary>
    /// Perfil configurável para planejamento e montagem de quadras esportivas procedurais.
    /// </summary>
    [CreateAssetMenu(fileName = "DefaultCourtProfile", menuName = "ScaryParty/City/Urban/Court Profile")]
    public class CourtProfile : ScriptableObject
    {
        [Header("Ativação e Distribuição")]
        public bool enabled = true;
        [Range(0f, 0.5f)]
        [Tooltip("Parcela alvo dos quarteirões elegíveis para quadras (sugestão 0.08 = 8%).")]
        public float targetBlockShare = 0.08f;
        [Range(0, 5)]
        [Tooltip("Mínimo alvo quando houver quarteirões e capacidade de entregas viáveis.")]
        public int minTargetCount = 1;
        [Min(0f)]
        [Tooltip("Distância mínima centro a centro entre duas quadras (m).")]
        public float minSameTypeDistance = 40f;
        public bool allowMixedBlocks = true;

        public List<ZoneType> allowedZones = new List<ZoneType>
        {
            ZoneType.Residential,
            ZoneType.Commercial,
            ZoneType.Industrial
        };

        [Header("Presets de Dimensão")]
        public List<CourtPresetSpec> presets = new List<CourtPresetSpec>
        {
            new CourtPresetSpec
            {
                presetId = "Court_Small",
                sizeKind = CourtSizePresetKind.Small,
                usableLength = 18f,
                usableWidth = 10f,
                externalMargin = 1.0f,
                targetEntrances = 1,
                selectionWeight = 0.45f
            },
            new CourtPresetSpec
            {
                presetId = "Court_Medium",
                sizeKind = CourtSizePresetKind.Medium,
                usableLength = 24f,
                usableWidth = 14f,
                externalMargin = 1.5f,
                targetEntrances = 1,
                selectionWeight = 0.35f
            },
            new CourtPresetSpec
            {
                presetId = "Court_Large",
                sizeKind = CourtSizePresetKind.Large,
                usableLength = 32f,
                usableWidth = 18f,
                externalMargin = 2.0f,
                targetEntrances = 2,
                selectionWeight = 0.20f
            }
        };

        [Header("Módulos e Aberturas")]
        [Min(1f)] public float fenceSegmentLength = 2.0f;
        [Min(1.2f)] public float minEntranceOpeningWidth = 2.0f;
        [Range(0f, 1f)] public float solidFenceWeight = 0.78f;
        [Range(0f, 1f)] public float hole1FenceWeight = 0.11f;
        [Range(0f, 1f)] public float hole2FenceWeight = 0.11f;
        [Min(0.5f)] public float goalDepthReserve = 1.65f;

        [Header("Materiais do Piso Esportivo")]
        public Material courtSurfaceMaterial;
        public Material courtLineMaterial;
        public Material approachPadMaterial;

        public bool AllowsZone(ZoneType zone)
        {
            return allowedZones == null || allowedZones.Count == 0 || allowedZones.Contains(zone);
        }
    }
}
