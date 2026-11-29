using System;
using System.Collections.Generic;
using ScaryParty.City.SpecialLots;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    public enum UrbanRegionTag
    {
        RoadAsphalt = 0,
        Intersection = 1,
        Crosswalk = 2,
        Pizzeria = 3,
        Building = 4,
        BuildingEntrance = 5,
        DeliveryApproach = 6,
        SpecialLot = 7,
        SpecialLotEntrance = 8,
        BorderWall = 9,
        PlacedProp = 10
    }

    public struct UrbanOccupiedEntry
    {
        public string id;
        public UrbanRegionTag tag;
        public BlockFiller.OBB2D obb;
    }

    /// <summary>
    /// Mapa determinístico de ocupação urbana (hash espacial broadphase + OBB SAT narrowphase).
    /// Impede colisões com vias, cruzamentos, faixas, entradas, entregas, lotes especiais, muralhas e outros props.
    /// </summary>
    public class UrbanOccupancyMap
    {
        private readonly float _cellSize;
        private readonly List<UrbanOccupiedEntry> _entries = new List<UrbanOccupiedEntry>();
        private readonly Dictionary<long, List<int>> _grid = new Dictionary<long, List<int>>();

        public IReadOnlyList<UrbanOccupiedEntry> Entries => _entries;

        public UrbanOccupancyMap(float cellSize = 4.0f)
        {
            _cellSize = Mathf.Max(1.0f, cellSize);
        }

        public void RegisterOBB(string id, UrbanRegionTag tag, BlockFiller.OBB2D obb)
        {
            if (obb.halfExtents.x <= 0.001f || obb.halfExtents.y <= 0.001f) return;

            int entryIdx = _entries.Count;
            _entries.Add(new UrbanOccupiedEntry { id = id, tag = tag, obb = obb });

            GetOBBAABB(obb, out float minX, out float maxX, out float minZ, out float maxZ);
            int cMinX = Mathf.FloorToInt(minX / _cellSize);
            int cMaxX = Mathf.FloorToInt(maxX / _cellSize);
            int cMinZ = Mathf.FloorToInt(minZ / _cellSize);
            int cMaxZ = Mathf.FloorToInt(maxZ / _cellSize);

            for (int cx = cMinX; cx <= cMaxX; cx++)
            {
                for (int cz = cMinZ; cz <= cMaxZ; cz++)
                {
                    long key = PackCell(cx, cz);
                    if (!_grid.TryGetValue(key, out var list))
                    {
                        list = new List<int>(4);
                        _grid[key] = list;
                    }
                    list.Add(entryIdx);
                }
            }
        }

        public void RegisterBox(string id, UrbanRegionTag tag, Vector3 worldCenter, Vector2 halfExtents, Vector3 axisX, Vector3 axisZ)
        {
            Vector2 ax = new Vector2(axisX.x, axisX.z);
            Vector2 az = new Vector2(axisZ.x, axisZ.z);
            if (ax.sqrMagnitude < 0.0001f) ax = Vector2.right;
            if (az.sqrMagnitude < 0.0001f) az = Vector2.up;

            RegisterOBB(id, tag, new BlockFiller.OBB2D
            {
                center = new Vector2(worldCenter.x, worldCenter.z),
                halfExtents = halfExtents,
                axisX = ax.normalized,
                axisZ = az.normalized
            });
        }

        public bool Overlaps(BlockFiller.OBB2D candidate, uint ignoredTagMask = 0u)
        {
            return Overlaps(candidate, ignoredTagMask, out _);
        }

        public bool Overlaps(BlockFiller.OBB2D candidate, uint ignoredTagMask, out UrbanRegionTag blockingTag)
        {
            blockingTag = UrbanRegionTag.PlacedProp;
            GetOBBAABB(candidate, out float minX, out float maxX, out float minZ, out float maxZ);
            int cMinX = Mathf.FloorToInt(minX / _cellSize);
            int cMaxX = Mathf.FloorToInt(maxX / _cellSize);
            int cMinZ = Mathf.FloorToInt(minZ / _cellSize);
            int cMaxZ = Mathf.FloorToInt(maxZ / _cellSize);

            var checkedIndices = new HashSet<int>();
            for (int cx = cMinX; cx <= cMaxX; cx++)
            {
                for (int cz = cMinZ; cz <= cMaxZ; cz++)
                {
                    if (!_grid.TryGetValue(PackCell(cx, cz), out var bucket)) continue;
                    for (int i = 0; i < bucket.Count; i++)
                    {
                        int idx = bucket[i];
                        if (!checkedIndices.Add(idx)) continue;

                        UrbanOccupiedEntry entry = _entries[idx];
                        if ((ignoredTagMask & (1u << (int)entry.tag)) != 0u) continue;

                        if (BlockFiller.OBBOverlap(candidate, entry.obb, out _, out _))
                        {
                            blockingTag = entry.tag;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public void PopulateFromCity(
            CityData cityData,
            CityConfig config,
            PlacementResult pizzeriaPlacement,
            CityBuilding[] buildings,
            IReadOnlyList<DeliveryPoint> deliveryPoints)
        {
            if (cityData == null || config == null) return;

            float halfStreet = config.streetWidth * 0.5f;
            float sidewalkW = Mathf.Max(0.5f, config.sidewalkWidth);

            // 1. Leito carroçável (asfalto) e cruzamentos + faixas de pedestres
            if (cityData.streetGraph != null)
            {
                var nodes = cityData.streetGraph.nodes;
                var edges = cityData.streetGraph.edges;
                for (int i = 0; i < edges.Count; i++)
                {
                    StreetEdge e = edges[i];
                    if (e.nodeA < 0 || e.nodeA >= nodes.Count || e.nodeB < 0 || e.nodeB >= nodes.Count) continue;
                    Vector3 pA = nodes[e.nodeA].worldPosition;
                    Vector3 pB = nodes[e.nodeB].worldPosition;
                    Vector3 delta = pB - pA;
                    delta.y = 0f;
                    float len = delta.magnitude;
                    if (len < 0.2f) continue;

                    Vector3 dir = delta / len;
                    Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                    RegisterBox($"Road_{e.id}", UrbanRegionTag.RoadAsphalt, (pA + pB) * 0.5f,
                        new Vector2(halfStreet + 0.15f, len * 0.5f), right, dir);

                    // Zonas de faixa de pedestre junto às extremidades de nós com >= 3 conexões
                    float cwSetback = halfStreet + 1.4f;
                    if (nodes[e.nodeA].connectedEdges != null && nodes[e.nodeA].connectedEdges.Count >= 3 && len > cwSetback * 2f)
                    {
                        RegisterBox($"Crosswalk_A_{e.id}", UrbanRegionTag.Crosswalk, pA + dir * cwSetback,
                            new Vector2(halfStreet + sidewalkW + 0.4f, 1.85f), right, dir);
                    }
                    if (nodes[e.nodeB].connectedEdges != null && nodes[e.nodeB].connectedEdges.Count >= 3 && len > cwSetback * 2f)
                    {
                        RegisterBox($"Crosswalk_B_{e.id}", UrbanRegionTag.Crosswalk, pB - dir * cwSetback,
                            new Vector2(halfStreet + sidewalkW + 0.4f, 1.85f), right, dir);
                    }
                }

                for (int i = 0; i < nodes.Count; i++)
                {
                    StreetNode n = nodes[i];
                    float interHalf = halfStreet + (n.connectedEdges != null && n.connectedEdges.Count >= 3 ? 1.5f : 0.4f);
                    RegisterBox($"Intersection_{n.id}", UrbanRegionTag.Intersection, n.worldPosition,
                        new Vector2(interHalf, interHalf), Vector3.right, Vector3.forward);
                }
            }

            // 2. Pizzaria (reservas exatas ou fallback)
            if (pizzeriaPlacement != null && pizzeriaPlacement.success && pizzeriaPlacement.reservedOBBs != null)
            {
                for (int i = 0; i < pizzeriaPlacement.reservedOBBs.Count; i++)
                {
                    RegisterOBB($"Pizzeria_Res_{i}", UrbanRegionTag.Pizzeria, pizzeriaPlacement.reservedOBBs[i]);
                }
            }
            else if (cityData.hasPizzariaReserved || cityData.pizzariaBlockIndex >= 0)
            {
                Vector3 fwd = cityData.pizzariaRotation * Vector3.forward;
                Vector3 right = cityData.pizzariaRotation * Vector3.right;
                RegisterBox("Pizzeria_Fallback", UrbanRegionTag.Pizzeria, cityData.pizzariaPosition, new Vector2(9f, 9f), right, fwd);
                RegisterBox("Pizzeria_Counter", UrbanRegionTag.Pizzeria, cityData.bancadaPosition, new Vector2(2.5f, 2.5f), right, fwd);
            }

            // 3. Prédios e suas entradas
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Length; i++)
                {
                    CityBuilding b = buildings[i];
                    if (b == null) continue;

                    Vector3 fwd = b.entranceDirection.sqrMagnitude > 0.01f
                        ? new Vector3(b.entranceDirection.x, 0f, b.entranceDirection.z).normalized
                        : b.transform.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                    fwd.Normalize();
                    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

                    float bw = b.footprint.x > 0.5f ? b.footprint.x : Mathf.Max(2f, b.transform.localScale.x);
                    float bd = b.footprint.y > 0.5f ? b.footprint.y : Mathf.Max(2f, b.transform.localScale.z);
                    Vector3 bCenter = b.transform.position - fwd * (bd * 0.5f);
                    RegisterBox($"Bldg_{b.buildingId}", UrbanRegionTag.Building, bCenter, new Vector2(bw * 0.5f + 0.1f, bd * 0.5f + 0.1f), right, fwd);

                    Vector3 entPos = b.entrancePosition != Vector3.zero ? b.entrancePosition : b.transform.position;
                    RegisterBox($"Entr_{b.buildingId}", UrbanRegionTag.BuildingEntrance, entPos + fwd * 0.85f, new Vector2(1.4f, 1.4f), right, fwd);
                }
            }

            // 4. Pontos de Entrega
            if (deliveryPoints != null)
            {
                for (int i = 0; i < deliveryPoints.Count; i++)
                {
                    DeliveryPoint dp = deliveryPoints[i];
                    if (dp == null) continue;
                    RegisterBox($"Delivery_{dp.AddressId}", UrbanRegionTag.DeliveryApproach, dp.transform.position,
                        new Vector2(2.0f, 2.0f), Vector3.right, Vector3.forward);
                }
            }

            // 5. Lotes Especiais (Quadras e Praças) + Entradas/Corredores
            if (cityData.specialLots != null)
            {
                for (int i = 0; i < cityData.specialLots.Count; i++)
                {
                    SpecialLotLayout lot = cityData.specialLots[i];
                    if (lot == null) continue;
                    RegisterOBB($"Lot_{lot.lotId}", UrbanRegionTag.SpecialLot, lot.reservedLotOBB);
                    if (lot.accessCorridorOBBs != null)
                    {
                        for (int c = 0; c < lot.accessCorridorOBBs.Count; c++)
                        {
                            RegisterOBB($"LotCorr_{lot.lotId}_{c}", UrbanRegionTag.SpecialLotEntrance, lot.accessCorridorOBBs[c]);
                        }
                    }
                    if (lot.anchors != null)
                    {
                        for (int a = 0; a < lot.anchors.Count; a++)
                        {
                            if (lot.anchors[a].kind == "Entrance" || lot.anchors[a].kind == "Approach")
                            {
                                RegisterBox($"LotAnc_{lot.lotId}_{a}", UrbanRegionTag.SpecialLotEntrance, lot.anchors[a].worldPosition,
                                    new Vector2(1.6f, 1.6f), Vector3.right, Vector3.forward);
                            }
                        }
                    }
                }
            }
        }

        private static void GetOBBAABB(BlockFiller.OBB2D obb, out float minX, out float maxX, out float minZ, out float maxZ)
        {
            float extX = Mathf.Abs(obb.axisX.x) * obb.halfExtents.x + Mathf.Abs(obb.axisZ.x) * obb.halfExtents.y;
            float extZ = Mathf.Abs(obb.axisX.y) * obb.halfExtents.x + Mathf.Abs(obb.axisZ.y) * obb.halfExtents.y;
            minX = obb.center.x - extX;
            maxX = obb.center.x + extX;
            minZ = obb.center.y - extZ;
            maxZ = obb.center.y + extZ;
        }

        private static long PackCell(int x, int z)
        {
            return ((long)x << 32) | (uint)z;
        }
    }
}
