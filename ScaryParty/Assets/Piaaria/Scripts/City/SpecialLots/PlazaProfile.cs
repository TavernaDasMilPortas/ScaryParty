using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.City.SpecialLots
{
    [Serializable]
    public struct PlazaPresetSpec
    {
        public string presetId;
        public PlazaLayoutArchetype archetype;
        [Min(8f)] public float usableLength;
        [Min(6f)] public float usableWidth;
        [Min(0.5f)] public float externalMargin;
        [Min(0f)] public float selectionWeight;
    }

    /// <summary>
    /// Perfil configurável para planejamento e montagem de praças públicas procedurais.
    /// </summary>
    [CreateAssetMenu(fileName = "DefaultPlazaProfile", menuName = "ScaryParty/City/Urban/Plaza Profile")]
    public class PlazaProfile : ScriptableObject
    {
        [Header("Ativação e Distribuição")]
        public bool enabled = true;
        [Range(0f, 0.5f)]
        [Tooltip("Parcela alvo dos quarteirões elegíveis para praças (sugestão 0.12 = 12%).")]
        public float targetBlockShare = 0.12f;
        [Range(0, 5)]
        [Tooltip("Mínimo alvo quando houver quarteirões e capacidade de entregas viáveis.")]
        public int minTargetCount = 1;
        [Min(0f)]
        [Tooltip("Distância mínima centro a centro entre duas praças (m).")]
        public float minSameTypeDistance = 40f;
        public bool allowMixedBlocks = true;

        public List<ZoneType> allowedZones = new List<ZoneType>
        {
            ZoneType.Commercial,
            ZoneType.Residential,
            ZoneType.Industrial,
            ZoneType.MonsterZone
        };

        [Header("Presets e Arquétipos")]
        public List<PlazaPresetSpec> presets = new List<PlazaPresetSpec>
        {
            new PlazaPresetSpec
            {
                presetId = "Plaza_Linear",
                archetype = PlazaLayoutArchetype.Linear,
                usableLength = 20f,
                usableWidth = 10f,
                externalMargin = 1.0f,
                selectionWeight = 0.25f
            },
            new PlazaPresetSpec
            {
                presetId = "Plaza_Central",
                archetype = PlazaLayoutArchetype.Central,
                usableLength = 22f,
                usableWidth = 16f,
                externalMargin = 1.0f,
                selectionWeight = 0.30f
            },
            new PlazaPresetSpec
            {
                presetId = "Plaza_Cross",
                archetype = PlazaLayoutArchetype.Cross,
                usableLength = 24f,
                usableWidth = 18f,
                externalMargin = 1.0f,
                selectionWeight = 0.25f
            },
            new PlazaPresetSpec
            {
                presetId = "Plaza_Corner",
                archetype = PlazaLayoutArchetype.Corner,
                usableLength = 16f,
                usableWidth = 14f,
                externalMargin = 1.0f,
                selectionWeight = 0.20f
            }
        };

        [Header("Passeios, Bancos e Árvores")]
        [Range(1.4f, 4.0f)]
        [Tooltip("Largura livre mínima dos passeios internos para pedestres e NPCs (m).")]
        public float walkwayWidth = 2.0f;
        [Range(0, 8)] public int minBenches = 2;
        [Range(1, 12)] public int maxBenches = 6;
        [Min(2.0f)] public float minTreeSpacing = 3.5f;
        [Min(1.5f)] public float minTreeEntranceClearance = 2.5f;
        [Range(0.75f, 1.25f)] public float treeScaleMin = 0.92f;
        [Range(0.75f, 1.25f)] public float treeScaleMax = 1.08f;

        [Header("Pesos das 3 Variantes de Árvore")]
        [Min(0f)] public float tree01Weight = 0.34f;
        [Min(0f)] public float tree02Weight = 0.33f;
        [Min(0f)] public float tree03Weight = 0.33f;

        [Header("Materiais da Praça")]
        public Material walkwayMaterial;
        public Material grassBedMaterial;
        public Material curbMaterial;

        public bool AllowsZone(ZoneType zone)
        {
            return allowedZones == null || allowedZones.Count == 0 || allowedZones.Contains(zone);
        }
    }
}
