using System;
using System.Collections.Generic;
using System.Text;
using ScaryParty.City.SpecialLots;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    [Serializable]
    public class CityGenerationManifest
    {
        public int seed;
        public bool urbanExpansionEnabled;
        public uint configAndCatalogSignature;
        public int streetNodeCount;
        public int streetEdgeCount;
        public int blockCount;
        public int pizzeriaBlockIndex;
        public Vector3Int quantizedPizzeriaPosCm;
        public int quantizedPizzeriaYawDecideg;
        public int specialLotCount;
        public int buildingCount;
        public int deliveryPointCount;
        public int urbanPropCount;
        public ulong manifestHash64;
        public string manifestHashHex;

        public readonly List<string> SpecialLotRecords = new List<string>();
        public readonly List<string> BuildingRecords = new List<string>();
        public readonly List<string> DeliveryRecords = new List<string>();
        public readonly List<string> UrbanPropRecords = new List<string>();

        public static uint ComputeConfigAndCatalogSignature(CityConfig config)
        {
            uint h = UrbanDeterminism.HashUInt32(2166136261u, UrbanDeterminism.SubsystemManifest);
            if (config == null) return h;

            h = UrbanDeterminism.HashInt32(h, config.gridWidth);
            h = UrbanDeterminism.HashInt32(h, config.gridHeight);
            h = UrbanDeterminism.HashFloatQuantized(h, config.minStreetBranchLength);
            h = UrbanDeterminism.HashFloatQuantized(h, config.maxStreetBranchLength);
            h = UrbanDeterminism.HashFloatQuantized(h, config.streetWidth);
            h = UrbanDeterminism.HashFloatQuantized(h, config.sidewalkWidth);
            h = UrbanDeterminism.HashFloatQuantized(h, config.sidewalkHeight);
            h = UrbanDeterminism.HashInt32(h, (int)config.buildingGenerationMode);
            h = UrbanDeterminism.HashInt32(h, config.enableUrbanExpansion ? 1 : 0);
            h = UrbanDeterminism.HashFloatQuantized(h, config.maxSpecialLotBlockShare);

            if (config.enableUrbanExpansion)
            {
                h = UrbanDeterminism.HashUInt32(h, config.urbanCatalog != null ? config.urbanCatalog.ComputeDeterministicSignature() : 0u);

                if (config.courtProfile != null)
                {
                    h = UrbanDeterminism.HashInt32(h, config.courtProfile.enabled ? 1 : 0);
                    h = UrbanDeterminism.HashFloatQuantized(h, config.courtProfile.targetBlockShare);
                    h = UrbanDeterminism.HashFloatQuantized(h, config.courtProfile.minSameTypeDistance);
                    h = UrbanDeterminism.HashInt32(h, config.courtProfile.presets != null ? config.courtProfile.presets.Count : 0);
                }

                if (config.plazaProfile != null)
                {
                    h = UrbanDeterminism.HashInt32(h, config.plazaProfile.enabled ? 1 : 0);
                    h = UrbanDeterminism.HashFloatQuantized(h, config.plazaProfile.targetBlockShare);
                    h = UrbanDeterminism.HashFloatQuantized(h, config.plazaProfile.minSameTypeDistance);
                    h = UrbanDeterminism.HashInt32(h, config.plazaProfile.presets != null ? config.plazaProfile.presets.Count : 0);
                }

                if (config.urbanPropProfile != null)
                {
                    h = UrbanDeterminism.HashInt32(h, config.urbanPropProfile.enabled ? 1 : 0);
                    h = UrbanDeterminism.HashFloatQuantized(h, config.urbanPropProfile.densityMultiplier);
                    h = UrbanDeterminism.HashFloatQuantized(h, config.urbanPropProfile.minWalkableSidewalkCorridor);
                    h = UrbanDeterminism.HashFloatQuantized(h, config.urbanPropProfile.busStopMinSpacing);
                    h = UrbanDeterminism.HashFloatQuantized(h, config.urbanPropProfile.bikeRackMinSpacing);
                    h = UrbanDeterminism.HashInt32(h, config.urbanPropProfile.streetNames != null ? config.urbanPropProfile.streetNames.Count : 0);
                }
            }

            if (config.structureCatalog != null) h = UrbanDeterminism.HashUInt32(h, ScaryParty.City.Structures.CityStructureSignature.Compute(config.structureCatalog));
            return h;
        }

        public static CityGenerationManifest Build(CityGenerator generator)
        {
            if (generator == null || generator.CityData == null)
            {
                return new CityGenerationManifest();
            }

            CityBuilding[] buildings = generator.transform.GetComponentsInChildren<CityBuilding>(true);
            if ((buildings == null || buildings.Length == 0) && generator.CityData != null)
            {
                buildings = UnityEngine.Object.FindObjectsByType<CityBuilding>(FindObjectsSortMode.None);
            }
            DeliveryPoint[] points = UnityEngine.Object.FindObjectsByType<DeliveryPoint>(FindObjectsSortMode.None);

            return Build(
                generator.CurrentSeed,
                generator.config,
                generator.CityData,
                buildings,
                points,
                generator.LastUrbanPropPlan);
        }

        public static CityGenerationManifest Build(
            int seed,
            CityConfig config,
            CityData cityData,
            CityBuilding[] buildings,
            IReadOnlyList<DeliveryPoint> deliveryPoints,
            UrbanPropPlacementPlan propPlan)
        {
            var m = new CityGenerationManifest
            {
                seed = seed,
                urbanExpansionEnabled = CityGenerator.IsUrbanExpansionEnabled(config),
                configAndCatalogSignature = ComputeConfigAndCatalogSignature(config)
            };

            if (cityData != null)
            {
                m.streetNodeCount = cityData.streetGraph?.nodes?.Count ?? 0;
                m.streetEdgeCount = cityData.streetGraph?.edges?.Count ?? 0;
                m.blockCount = cityData.blocks?.Count ?? 0;
                m.pizzeriaBlockIndex = cityData.pizzariaBlockIndex;
                m.quantizedPizzeriaPosCm = QuantizeVec3(cityData.pizzariaPosition);
                m.quantizedPizzeriaYawDecideg = QuantizeAngle(cityData.pizzariaRotation.eulerAngles.y);

                if (cityData.specialLots != null)
                {
                    var sortedLots = new List<SpecialLotLayout>(cityData.specialLots);
                    sortedLots.Sort((a, b) => string.Compare(a?.lotId, b?.lotId, StringComparison.Ordinal));
                    for (int i = 0; i < sortedLots.Count; i++)
                    {
                        var l = sortedLots[i];
                        if (l == null) continue;
                        var q = QuantizeVec3(l.worldCenter);
                        int yaw = QuantizeAngle(l.yawDegrees);
                        m.SpecialLotRecords.Add($"{l.lotId}|{(int)l.lotType}|{l.presetId}|{l.blockIndex}|{q.x},{q.y},{q.z}|{yaw}");
                    }
                    m.specialLotCount = m.SpecialLotRecords.Count;
                }
            }

            if (buildings != null)
            {
                for (int i = 0; i < buildings.Length; i++)
                {
                    var b = buildings[i];
                    if (b == null) continue;
                    var q = QuantizeVec3(b.transform.position);
                    int yaw = QuantizeAngle(b.transform.eulerAngles.y);
                    string bid = string.IsNullOrEmpty(b.buildingId) ? $"blk{b.blockId}_{q.x}_{q.z}" : b.buildingId;
                    m.BuildingRecords.Add($"{bid}|{b.blockId}|{q.x},{q.y},{q.z}|{yaw}|{Mathf.RoundToInt(b.footprint.x * 100f)}x{Mathf.RoundToInt(b.footprint.y * 100f)}|{b.floorCount}");
                }
                m.BuildingRecords.Sort(StringComparer.Ordinal);
                m.buildingCount = m.BuildingRecords.Count;
            }

            if (deliveryPoints != null)
            {
                for (int i = 0; i < deliveryPoints.Count; i++)
                {
                    var dp = deliveryPoints[i];
                    if (dp == null) continue;
                    var q = QuantizeVec3(dp.transform.position);
                    m.DeliveryRecords.Add($"{dp.AddressId:D4}|{q.x},{q.y},{q.z}");
                }
                m.DeliveryRecords.Sort(StringComparer.Ordinal);
                m.deliveryPointCount = m.DeliveryRecords.Count;
            }

            if (propPlan != null && propPlan.Props != null)
            {
                for (int i = 0; i < propPlan.Props.Count; i++)
                {
                    var p = propPlan.Props[i];
                    var q = QuantizeVec3(p.worldPosition);
                    int yaw = QuantizeAngle(p.yawDegrees);
                    m.UrbanPropRecords.Add($"{p.instanceId}|{p.propId}|{q.x},{q.y},{q.z}|{yaw}|{p.displayText}");
                }
                m.UrbanPropRecords.Sort(StringComparer.Ordinal);
                m.urbanPropCount = m.UrbanPropRecords.Count;
            }

            m.RecomputeHash();
            return m;
        }

        public void RecomputeHash()
        {
            ulong h = UrbanDeterminism.StartHash64(UrbanDeterminism.SubsystemManifest);
            h = UrbanDeterminism.HashInt64(h, seed);
            h = UrbanDeterminism.HashInt64(h, urbanExpansionEnabled ? 1 : 0);
            h = UrbanDeterminism.HashUInt64(h, configAndCatalogSignature);
            h = UrbanDeterminism.HashInt64(h, streetNodeCount);
            h = UrbanDeterminism.HashInt64(h, streetEdgeCount);
            h = UrbanDeterminism.HashInt64(h, blockCount);
            h = UrbanDeterminism.HashInt64(h, pizzeriaBlockIndex);
            h = UrbanDeterminism.HashInt64(h, quantizedPizzeriaPosCm.x);
            h = UrbanDeterminism.HashInt64(h, quantizedPizzeriaPosCm.y);
            h = UrbanDeterminism.HashInt64(h, quantizedPizzeriaPosCm.z);
            h = UrbanDeterminism.HashInt64(h, quantizedPizzeriaYawDecideg);

            HashList(ref h, SpecialLotRecords);
            HashList(ref h, BuildingRecords);
            HashList(ref h, DeliveryRecords);
            HashList(ref h, UrbanPropRecords);

            manifestHash64 = h;
            manifestHashHex = h.ToString("X16");
        }

        public bool CompareWith(CityGenerationManifest other, out string firstDiff)
        {
            firstDiff = string.Empty;
            if (other == null) { firstDiff = "Manifesto de comparação nulo."; return false; }
            if (manifestHash64 == other.manifestHash64) return true;

            if (seed != other.seed) { firstDiff = $"Seed divergente: {seed} vs {other.seed}"; return false; }
            if (configAndCatalogSignature != other.configAndCatalogSignature) { firstDiff = $"Config/Catalog signature divergente: {configAndCatalogSignature:X8} vs {other.configAndCatalogSignature:X8}"; return false; }
            if (pizzeriaBlockIndex != other.pizzeriaBlockIndex || quantizedPizzeriaPosCm != other.quantizedPizzeriaPosCm)
            {
                firstDiff = $"Pizzaria divergente: blk {pizzeriaBlockIndex} {quantizedPizzeriaPosCm} vs blk {other.pizzeriaBlockIndex} {other.quantizedPizzeriaPosCm}";
                return false;
            }
            if (!ListsEqual(SpecialLotRecords, other.SpecialLotRecords, "SpecialLots", out firstDiff)) return false;
            if (!ListsEqual(BuildingRecords, other.BuildingRecords, "Buildings", out firstDiff)) return false;
            if (!ListsEqual(DeliveryRecords, other.DeliveryRecords, "Deliveries", out firstDiff)) return false;
            if (!ListsEqual(UrbanPropRecords, other.UrbanPropRecords, "UrbanProps", out firstDiff)) return false;

            firstDiff = $"Hash divergente: {manifestHashHex} vs {other.manifestHashHex}";
            return false;
        }

        private static bool ListsEqual(List<string> a, List<string> b, string section, out string diff)
        {
            diff = string.Empty;
            if (a.Count != b.Count)
            {
                diff = $"{section} count divergente: {a.Count} vs {b.Count}";
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                {
                    diff = $"{section}[{i}] divergente: '{a[i]}' vs '{b[i]}'";
                    return false;
                }
            }
            return true;
        }

        private static void HashList(ref ulong h, List<string> items)
        {
            h = UrbanDeterminism.HashInt64(h, items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                h = UrbanDeterminism.HashString64(h, items[i]);
            }
        }

        private static Vector3Int QuantizeVec3(Vector3 v)
        {
            return new Vector3Int(
                Mathf.RoundToInt(v.x * 100f),
                Mathf.RoundToInt(v.y * 100f),
                Mathf.RoundToInt(v.z * 100f));
        }

        private static int QuantizeAngle(float deg)
        {
            float wrapped = Mathf.Repeat(deg, 360f);
            return Mathf.RoundToInt(wrapped * 10f);
        }
    }
}
