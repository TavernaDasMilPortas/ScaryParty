using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    /// <summary>
    /// Catálogo central de props urbanos indexado por propId estável.
    /// A ordem da lista no Inspector nunca altera a assinatura determinística ou a seleção por ID.
    /// </summary>
    [CreateAssetMenu(fileName = "UrbanPropCatalog", menuName = "ScaryParty/City/Urban/Prop Catalog")]
    public class UrbanPropCatalog : ScriptableObject
    {
        public const string IdCourtGoal = "court_goal";
        public const string IdCourtFenceSolid = "court_fence_solid";
        public const string IdCourtFenceHole01 = "court_fence_hole_01";
        public const string IdCourtFenceHole02 = "court_fence_hole_02";
        public const string IdPlazaTree01 = "plaza_tree_01";
        public const string IdPlazaTree02 = "plaza_tree_02";
        public const string IdPlazaTree03 = "plaza_tree_03";
        public const string IdPlazaBench = "plaza_bench";
        public const string IdStreetBusStop = "street_bus_stop";
        public const string IdStreetBikeRack = "street_bike_rack";
        public const string IdStreetNameSign = "street_name_sign";
        public const string IdStreetTrafficSign = "street_traffic_sign";
        public const string IdStreetTrafficLight = "street_traffic_light";

        [Min(1)]
        public int catalogVersion = 1;
        public List<UrbanPropDefinition> definitions = new List<UrbanPropDefinition>();

        [NonSerialized]
        private Dictionary<string, UrbanPropDefinition> _byId;
        [NonSerialized]
        private int _cachedListCount = -1;

        private void OnEnable()
        {
            RebuildIndex();
        }

        public void RebuildIndex()
        {
            _byId = new Dictionary<string, UrbanPropDefinition>(StringComparer.Ordinal);
            if (definitions == null)
            {
                _cachedListCount = 0;
                return;
            }

            _cachedListCount = definitions.Count;
            for (int i = 0; i < definitions.Count; i++)
            {
                var def = definitions[i];
                if (def == null || string.IsNullOrWhiteSpace(def.propId)) continue;
                if (!_byId.ContainsKey(def.propId))
                {
                    _byId[def.propId] = def;
                }
            }
        }

        public UrbanPropDefinition GetById(string propId)
        {
            if (string.IsNullOrWhiteSpace(propId)) return null;
            int count = definitions != null ? definitions.Count : 0;
            if (_byId == null || _cachedListCount != count)
            {
                RebuildIndex();
            }

            if (_byId != null && _byId.TryGetValue(propId, out var def))
            {
                return def;
            }

            if (definitions != null)
            {
                for (int i = 0; i < definitions.Count; i++)
                {
                    if (definitions[i] != null && string.Equals(definitions[i].propId, propId, StringComparison.Ordinal))
                    {
                        return definitions[i];
                    }
                }
            }

            return null;
        }

        public bool TryGetEnabled(string propId, out UrbanPropDefinition def)
        {
            def = GetById(propId);
            return def != null && def.enabled && def.HasValidVisualSource();
        }

        public List<UrbanPropDefinition> GetEnabledByCategory(UrbanPropCategory category)
        {
            var result = new List<UrbanPropDefinition>();
            if (definitions == null) return result;

            for (int i = 0; i < definitions.Count; i++)
            {
                var def = definitions[i];
                if (def != null && def.enabled && def.category == category && def.HasValidVisualSource())
                {
                    result.Add(def);
                }
            }

            // Ordenação canônica por propId garante invariância mesmo se a lista for reordenada no Inspector.
            result.Sort((a, b) => string.Compare(a.propId, b.propId, StringComparison.Ordinal));
            return result;
        }

        /// <summary>
        /// Assinatura determinística independente da ordem da lista no Inspector.
        /// </summary>
        public uint ComputeDeterministicSignature()
        {
            var ordered = new List<UrbanPropDefinition>();
            if (definitions != null)
            {
                for (int i = 0; i < definitions.Count; i++)
                {
                    if (definitions[i] != null && !string.IsNullOrWhiteSpace(definitions[i].propId))
                    {
                        ordered.Add(definitions[i]);
                    }
                }
            }

            ordered.Sort((a, b) => string.Compare(a.propId, b.propId, StringComparison.Ordinal));

            uint hash = UrbanDeterminism.HashUInt32(2166136261u, UrbanDeterminism.SubsystemCatalog);
            hash = UrbanDeterminism.HashInt32(hash, catalogVersion);

            for (int i = 0; i < ordered.Count; i++)
            {
                var d = ordered[i];
                hash = UrbanDeterminism.HashString(hash, d.propId);
                hash = UrbanDeterminism.HashInt32(hash, (int)d.category);
                hash = UrbanDeterminism.HashInt32(hash, d.enabled ? 1 : 0);
                hash = UrbanDeterminism.HashFloatQuantized(hash, d.footprintSize.x);
                hash = UrbanDeterminism.HashFloatQuantized(hash, d.footprintSize.y);
                hash = UrbanDeterminism.HashFloatQuantized(hash, d.selectionWeight);
                hash = UrbanDeterminism.HashFloatQuantized(hash, d.minSpacing);
            }

            return hash;
        }

        public bool Validate(out List<string> errors, out List<string> warnings)
        {
            errors = new List<string>();
            warnings = new List<string>();

            if (definitions == null || definitions.Count == 0)
            {
                errors.Add("UrbanPropCatalog sem nenhuma definição cadastrada.");
                return false;
            }

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < definitions.Count; i++)
            {
                var def = definitions[i];
                if (def == null)
                {
                    errors.Add($"Definição nula no índice {i}.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(def.propId))
                {
                    errors.Add($"Definição '{def.name}' possui propId vazio.");
                    continue;
                }

                if (!seenIds.Add(def.propId))
                {
                    errors.Add($"propId duplicado no catálogo: '{def.propId}'.");
                }

                if (def.enabled && !def.HasValidVisualSource())
                {
                    errors.Add($"Prop habilitado '{def.propId}' não possui prefab nem sourceModelFallback.");
                }

                if (def.selectionWeight < 0f)
                {
                    errors.Add($"Prop '{def.propId}' possui selectionWeight negativo.");
                }

                if (def.footprintSize.x <= 0.01f || def.footprintSize.y <= 0.01f)
                {
                    errors.Add($"Prop '{def.propId}' possui footprintSize inválido ({def.footprintSize}).");
                }

                if (def.enabled && def.prefab == null && def.sourceModelFallback != null)
                {
                    warnings.Add($"Prop '{def.propId}' está usando sourceModelFallback (rode 'Importar e Sincronizar Conteúdo Urbano' para gravar o wrapper .prefab).");
                }
            }

            return errors.Count == 0;
        }
    }
}
