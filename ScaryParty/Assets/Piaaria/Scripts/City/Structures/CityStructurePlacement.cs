using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.Modular;
namespace ScaryParty.City.Structures
{
    public static class CityStructurePlacement
    {
        public static int StableSeed(string id, int seed)
        { unchecked { uint h = (uint)seed ^ 2166136261u; foreach (char c in id ?? "") h = (h ^ c) * 16777619u; return (int)(h & 0x7fffffffu); } }
        public static bool TryBuild(BuildingLayout layout, CityConfig config, Transform parent, Dictionary<string, int> counts)
        {
            var catalog = config.structureCatalog;
            if (catalog == null) return false;
            counts.Clear();
            foreach (var existing in parent.root.GetComponentsInChildren<CityStructureInstance>())
                if (existing.preset != null && existing.gameObject.activeInHierarchy)
                    counts[existing.preset.id] = counts.TryGetValue(existing.preset.id, out int n) ? n + 1 : 1;
            var rng = new System.Random(StableSeed(layout.buildingId, layout.localSeed));
            if (rng.NextDouble() >= catalog.parcelProbability) return false;
            var candidates = new List<CityStructurePreset>();
            var ids = new HashSet<string>(StringComparer.Ordinal); float total = 0;
            foreach (var p in catalog.presets)
            {
                if (p == null || !p.Eligible(catalog.allowPlaceholders, layout.zone) || !CityStructureAssembler.Fits(p, layout)) continue;
                if (!ids.Add(p.id)) { Debug.LogWarning("[City Presets] ID duplicado: " + p.id + ". Mantendo prédio padrão."); return false; }
                if (counts.TryGetValue(p.id, out int count) && count >= p.maxPerCity) continue;
                candidates.Add(p);
            }
            candidates.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            foreach (var p in candidates) total += p.weight;
            float pick = (float)rng.NextDouble() * total;
            foreach (var p in candidates)
            {
                pick -= p.weight; if (pick > 0) continue;
                try
                {
                    var go = CityStructureAssembler.Build(p, config.modularCatalog, parent, layout.worldPosition, layout.worldRotation, layout.localSeed, layout.buildingId, layout.blockId, catalog.allowPlaceholders, layout);
                    var cb = go.GetComponentInChildren<CityBuilding>(); if (cb != null) cb.zone = layout.zone;
                    counts[p.id] = counts.TryGetValue(p.id, out int n) ? n + 1 : 1;
                    return true;
                }
                catch (Exception ex) { Debug.LogWarning("[City Presets] " + p.id + ": " + ex.Message); return false; }
            }
            return false;
        }
    }
}
