using System;
using System.Collections.Generic;
using ScaryParty.City.SpecialLots;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    public struct PlacedUrbanPropPlan
    {
        public string instanceId;
        public string propId;
        public UrbanPropCategory category;
        public Vector3 worldPosition;
        public float yawDegrees;
        public float uniformScale;
        public int edgeId;
        public int nodeId;
        public int sideSign;
        public string displayText;
        public BlockFiller.OBB2D supportOBB;
    }

    public class UrbanPropPlacementReport
    {
        public int busStopsPlaced;
        public int bikeRacksPlaced;
        public int streetSignsPlaced;
        public int trafficSignsPlaced;
        public readonly Dictionary<string, int> RejectionsByReason = new Dictionary<string, int>(StringComparer.Ordinal);

        public void AddRejection(string reason)
        {
            if (string.IsNullOrEmpty(reason)) reason = "Unknown";
            RejectionsByReason[reason] = RejectionsByReason.TryGetValue(reason, out int c) ? c + 1 : 1;
        }
    }

    public class UrbanPropPlacementPlan
    {
        public readonly List<PlacedUrbanPropPlan> Props = new List<PlacedUrbanPropPlan>();
        public readonly UrbanPropPlacementReport Report = new UrbanPropPlacementReport();
    }

    /// <summary>
    /// Solver determinístico de posicionamento de mobiliário urbano sobre a geometria real de vias e calçadas.
    /// Nunca depende de Physics.Raycast aleatório nem de ordem não determinística de coleções.
    /// </summary>
    public static class UrbanPropPlacementSolver
    {
        public static UrbanPropPlacementPlan Solve(
            CityData cityData,
            CityConfig config,
            CityBuilding[] buildings,
            IReadOnlyList<DeliveryPoint> deliveryPoints,
            StreetNameRegistry streetNames,
            UrbanOccupancyMap occupancy,
            int citySeed)
        {
            var plan = new UrbanPropPlacementPlan();
            if (cityData == null || cityData.streetGraph == null || config == null || !config.enableUrbanExpansion)
            {
                return plan;
            }

            UrbanPropCatalog catalog = config.urbanCatalog;
            UrbanPropProfile profile = config.urbanPropProfile;
            if (catalog == null || profile == null || !profile.enabled || profile.densityMultiplier <= 0.01f)
            {
                return plan;
            }

            float groundY = 0.02f + (config.sidewalkHeight > 0f ? config.sidewalkHeight : 0.15f);
            float halfStreet = config.streetWidth * 0.5f;
            float sidewalkW = Mathf.Max(0.5f, config.sidewalkWidth);

            var sortedEdges = new List<StreetEdge>(cityData.streetGraph.edges);
            sortedEdges.Sort((a, b) => a.id.CompareTo(b.id));
            var sortedNodes = new List<StreetNode>(cityData.streetGraph.nodes);
            sortedNodes.Sort((a, b) => a.id.CompareTo(b.id));

            int propSeed = UrbanDeterminism.DeriveSeed(citySeed, UrbanDeterminism.SubsystemStreetProps);
            var rng = new System.Random(propSeed);

            // 1. Pontos de Ônibus (preferir avenidas e espaços públicos, verificar apoios vs cobertura)
            if (profile.enableBusStops && catalog.TryGetEnabled(UrbanPropCatalog.IdStreetBusStop, out var busDef))
            {
                PlaceBusStops(cityData, config, sortedEdges, sortedNodes, busDef, profile, occupancy, groundY, halfStreet, sidewalkW, plan);
            }

            // 2. Bicicletários (priorizar praças/quadras, depois comércio/pizzaria fora de spawn)
            if (profile.enableBikeRacks && catalog.TryGetEnabled(UrbanPropCatalog.IdStreetBikeRack, out var rackDef))
            {
                PlaceBikeRacks(cityData, config, sortedEdges, sortedNodes, rackDef, profile, occupancy, groundY, halfStreet, sidewalkW, plan);
            }

            // 3. Placas de Rua em esquinas (uma por canto lógico apropriado)
            if (profile.enableStreetSigns && catalog.TryGetEnabled(UrbanPropCatalog.IdStreetNameSign, out var streetSignDef))
            {
                PlaceStreetSigns(cityData.streetGraph, sortedNodes, streetSignDef, profile, streetNames, occupancy, groundY, halfStreet, sidewalkW, plan);
            }

            // 4. Placas de Trânsito nas aproximações de cruzamento
            if (profile.enableTrafficSigns && catalog.TryGetEnabled(UrbanPropCatalog.IdStreetTrafficSign, out var trafficSignDef))
            {
                PlaceTrafficSigns(cityData.streetGraph, sortedEdges, sortedNodes, trafficSignDef, profile, occupancy, rng, groundY, halfStreet, sidewalkW, plan);
            }

            return plan;
        }

        private static void PlaceBusStops(
            CityData cityData,
            CityConfig config,
            List<StreetEdge> sortedEdges,
            List<StreetNode> nodes,
            UrbanPropDefinition def,
            UrbanPropProfile profile,
            UrbanOccupancyMap occupancy,
            float groundY,
            float halfStreet,
            float sidewalkW,
            UrbanPropPlacementPlan plan)
        {
            float minSpacing = Mathf.Max(20f, profile.busStopMinSpacing / Mathf.Max(0.25f, profile.densityMultiplier));
            int maxStops = Mathf.Max(1, Mathf.RoundToInt(profile.maxBusStopsPerCity * profile.densityMultiplier));

            // Ordena arestas priorizando Avenidas e depois ruas próximas a praças/quadras
            var orderedEdges = new List<StreetEdge>(sortedEdges);
            orderedEdges.Sort((a, b) =>
            {
                int prioA = (profile.preferAvenuesForBusStops && a.streetType == StreetType.Avenue) ? 0 : 1;
                int prioB = (profile.preferAvenuesForBusStops && b.streetType == StreetType.Avenue) ? 0 : 1;
                int cmp = prioA.CompareTo(prioB);
                return cmp != 0 ? cmp : a.id.CompareTo(b.id);
            });

            Vector2 supportHalf = def.GetEffectiveSupportFootprint() * 0.5f;
            Vector2 canopyHalf = (def.canopyOverhangSize.x > 0.1f ? def.canopyOverhangSize : def.footprintSize) * 0.5f;

            var placedPositions = new List<(Vector3 pos, int sideSign, int edgeId)>();

            for (int ei = 0; ei < orderedEdges.Count && plan.Report.busStopsPlaced < maxStops; ei++)
            {
                StreetEdge edge = orderedEdges[ei];
                if (edge.nodeA < 0 || edge.nodeA >= nodes.Count || edge.nodeB < 0 || edge.nodeB >= nodes.Count) continue;

                Vector3 pA = nodes[edge.nodeA].worldPosition;
                Vector3 pB = nodes[edge.nodeB].worldPosition;
                Vector3 delta = new Vector3(pB.x - pA.x, 0f, pB.z - pA.z);
                float len = delta.magnitude;
                float cornerClear = Mathf.Max(profile.busStopMinIntersectionDistance, halfStreet + sidewalkW + 3.5f);
                if (len < cornerClear * 2f + def.footprintSize.x)
                {
                    plan.Report.AddRejection("BusStop_SegmentTooShort");
                    continue;
                }

                Vector3 dir = delta / len;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);

                for (int side = -1; side <= 1; side += 2)
                {
                    if (plan.Report.busStopsPlaced >= maxStops) break;

                    // Verifica se há corredor pedestre livre suficiente; se calçada estreita, tenta recuo em lote conectado
                    float neededWidth = supportHalf.y * 2f + profile.minWalkableSidewalkCorridor + 0.15f;
                    float recess = 0f;
                    if (sidewalkW < neededWidth)
                    {
                        float deficit = neededWidth - sidewalkW;
                        if (deficit > profile.maxLotRecessDepth)
                        {
                            plan.Report.AddRejection("BusStop_NarrowSidewalkNoRecess");
                            continue;
                        }
                        recess = deficit;
                    }

                    // Amostra candidatos ao longo do segmento com espaçamento configurado
                    float startD = cornerClear;
                    float endD = len - cornerClear;
                    float step = Mathf.Max(minSpacing * 0.5f, 18f);

                    for (float d = startD + (endD - startD) * 0.35f; d <= endD; d += step)
                    {
                        if (plan.Report.busStopsPlaced >= maxStops) break;

                        Vector3 sideOutward = right * side;
                        float offsetFromCenter = halfStreet + sidewalkW - supportHalf.y - 0.15f + recess;
                        Vector3 candPos = new Vector3(pA.x, groundY, pA.z) + dir * d + sideOutward * offsetFromCenter;

                        if (!CheckSpacing(candPos, placedPositions, minSpacing))
                        {
                            plan.Report.AddRejection("BusStop_Spacing");
                            continue;
                        }

                        // Frente (+Z do ponto de ônibus) voltada à via (-sideOutward)
                        Vector3 faceToStreet = -sideOutward;
                        float yaw = Mathf.Atan2(faceToStreet.x, faceToStreet.z) * Mathf.Rad2Deg;
                        Vector2 axX = new Vector2(dir.x * side, dir.z * side).normalized;
                        Vector2 axZ = new Vector2(faceToStreet.x, faceToStreet.z).normalized;

                        var supportOBB = new BlockFiller.OBB2D
                        {
                            center = new Vector2(candPos.x, candPos.z),
                            halfExtents = new Vector2(supportHalf.x + def.clearanceMargin, supportHalf.y + 0.10f),
                            axisX = axX,
                            axisZ = axZ
                        };

                        // Apoio não pode invadir via, prédio, entrada, entrega, lote especial ou outro prop
                        if (occupancy.Overlaps(supportOBB, 0u, out UrbanRegionTag blkTag))
                        {
                            plan.Report.AddRejection($"BusStop_SupportBlocked_{blkTag}");
                            continue;
                        }

                        // Cobertura não pode bater em prédio ou cruzar para o leito da pista; como está a ~2.25m de altura, ignora RoadAsphalt/Crosswalk na OBB alta se a projeção não invadir a faixa de rolamento
                        float canopyAdvance = Mathf.Max(0.15f, canopyHalf.y - supportHalf.y - 0.10f);
                        float canopyFrontReach = offsetFromCenter - canopyAdvance - canopyHalf.y;
                        if (canopyFrontReach < halfStreet - 0.35f)
                        {
                            plan.Report.AddRejection("BusStop_CanopyOverhangsRoad");
                            continue;
                        }

                        var canopyOBB = new BlockFiller.OBB2D
                        {
                            center = new Vector2(candPos.x + faceToStreet.x * canopyAdvance, candPos.z + faceToStreet.z * canopyAdvance),
                            halfExtents = canopyHalf,
                            axisX = axX,
                            axisZ = axZ
                        };
                        uint canopyIgnore = (1u << (int)UrbanRegionTag.Crosswalk) | (1u << (int)UrbanRegionTag.RoadAsphalt);
                        if (occupancy.Overlaps(canopyOBB, canopyIgnore, out UrbanRegionTag cTag))
                        {
                            plan.Report.AddRejection($"BusStop_CanopyBlocked_{cTag}");
                            continue;
                        }

                        var placed = new PlacedUrbanPropPlan
                        {
                            instanceId = $"BusStop_E{edge.id}_S{(side > 0 ? "R" : "L")}_{plan.Report.busStopsPlaced}",
                            propId = def.propId,
                            category = UrbanPropCategory.BusStop,
                            worldPosition = candPos,
                            yawDegrees = yaw,
                            uniformScale = 1f,
                            edgeId = edge.id,
                            nodeId = -1,
                            sideSign = side,
                            supportOBB = supportOBB
                        };

                        plan.Props.Add(placed);
                        plan.Report.busStopsPlaced++;
                        placedPositions.Add((candPos, side, edge.id));
                        occupancy.RegisterOBB(placed.instanceId, UrbanRegionTag.PlacedProp, supportOBB);
                        break; // 1 ponto por lado do segmento salvo segmentos muito longos
                    }
                }
            }
        }

        private static void PlaceBikeRacks(
            CityData cityData,
            CityConfig config,
            List<StreetEdge> sortedEdges,
            List<StreetNode> nodes,
            UrbanPropDefinition def,
            UrbanPropProfile profile,
            UrbanOccupancyMap occupancy,
            float groundY,
            float halfStreet,
            float sidewalkW,
            UrbanPropPlacementPlan plan)
        {
            float minSpacing = Mathf.Max(6f, profile.bikeRackMinSpacing / Mathf.Max(0.25f, profile.densityMultiplier));
            int maxRacks = Mathf.Max(1, Mathf.RoundToInt(profile.maxBikeRacksPerCity * profile.densityMultiplier));
            Vector2 rackHalf = def.GetEffectiveSupportFootprint() * 0.5f;

            // Precisa sobrar corredor pedestre livre
            if (sidewalkW < rackHalf.y * 2f + profile.minWalkableSidewalkCorridor - 0.1f)
            {
                // Permite apenas quando houver espaço suficiente
                plan.Report.AddRejection("BikeRack_NarrowSidewalk");
                return;
            }

            var placedPositions = new List<Vector3>();

            // Prioridade 1: calçadas próximas a praças e quadras
            // Prioridade 2: áreas comerciais / restante
            var orderedEdges = new List<StreetEdge>(sortedEdges);
            orderedEdges.Sort((a, b) =>
            {
                float dA = MinDistToSpecialLots(cityData, nodes, a);
                float dB = MinDistToSpecialLots(cityData, nodes, b);
                int nearA = dA < 35f ? 0 : 1;
                int nearB = dB < 35f ? 0 : 1;
                int cmp = nearA.CompareTo(nearB);
                return cmp != 0 ? cmp : a.id.CompareTo(b.id);
            });

            for (int ei = 0; ei < orderedEdges.Count && plan.Report.bikeRacksPlaced < maxRacks; ei++)
            {
                StreetEdge edge = orderedEdges[ei];
                if (edge.nodeA < 0 || edge.nodeA >= nodes.Count || edge.nodeB < 0 || edge.nodeB >= nodes.Count) continue;

                Vector3 pA = nodes[edge.nodeA].worldPosition;
                Vector3 pB = nodes[edge.nodeB].worldPosition;
                Vector3 delta = new Vector3(pB.x - pA.x, 0f, pB.z - pA.z);
                float len = delta.magnitude;
                float cornerClear = Mathf.Max(profile.bikeRackMinCornerDistance, halfStreet + sidewalkW + 2f);
                if (len < cornerClear * 2f + def.footprintSize.x) continue;

                Vector3 dir = delta / len;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);

                for (int side = -1; side <= 1; side += 2)
                {
                    if (plan.Report.bikeRacksPlaced >= maxRacks) break;

                    Vector3 sideOutward = right * side;
                    float distFromCenter = halfStreet + rackHalf.y + 0.32f;
                    float[] fracCandidates = { 0.28f, 0.72f, 0.50f };

                    for (int f = 0; f < fracCandidates.Length; f++)
                    {
                        float d = Mathf.Clamp(len * fracCandidates[f], cornerClear, len - cornerClear);
                        Vector3 candPos = new Vector3(pA.x, groundY, pA.z) + dir * d + sideOutward * distFromCenter;

                        bool tooClose = false;
                        for (int p = 0; p < placedPositions.Count; p++)
                        {
                            if ((candPos - placedPositions[p]).sqrMagnitude < minSpacing * minSpacing)
                            {
                                tooClose = true;
                                break;
                            }
                        }
                        if (tooClose)
                        {
                            plan.Report.AddRejection("BikeRack_Spacing");
                            continue;
                        }

                        // Evita proximidade excessiva da área de moto/spawn da pizzaria
                        if ((candPos - cityData.pizzariaPosition).sqrMagnitude < 7f * 7f)
                        {
                            plan.Report.AddRejection("BikeRack_NearPizzeriaSpawn");
                            continue;
                        }

                        float yaw = Mathf.Atan2(-sideOutward.x, -sideOutward.z) * Mathf.Rad2Deg;
                        var obb = new BlockFiller.OBB2D
                        {
                            center = new Vector2(candPos.x, candPos.z),
                            halfExtents = new Vector2(rackHalf.x + def.clearanceMargin * 0.5f, rackHalf.y + 0.08f),
                            axisX = new Vector2(dir.x, dir.z).normalized,
                            axisZ = new Vector2(sideOutward.x, sideOutward.z).normalized
                        };

                        if (occupancy.Overlaps(obb, 0u, out UrbanRegionTag blkTag))
                        {
                            plan.Report.AddRejection($"BikeRack_Blocked_{blkTag}");
                            continue;
                        }

                        var placed = new PlacedUrbanPropPlan
                        {
                            instanceId = $"BikeRack_E{edge.id}_S{(side > 0 ? "R" : "L")}_{plan.Report.bikeRacksPlaced}",
                            propId = def.propId,
                            category = UrbanPropCategory.BikeRack,
                            worldPosition = candPos,
                            yawDegrees = yaw,
                            uniformScale = 1f,
                            edgeId = edge.id,
                            nodeId = -1,
                            sideSign = side,
                            supportOBB = obb
                        };

                        plan.Props.Add(placed);
                        plan.Report.bikeRacksPlaced++;
                        placedPositions.Add(candPos);
                        occupancy.RegisterOBB(placed.instanceId, UrbanRegionTag.PlacedProp, obb);
                        break;
                    }
                }
            }
        }

        private static void PlaceStreetSigns(
            StreetGraph graph,
            List<StreetNode> sortedNodes,
            UrbanPropDefinition def,
            UrbanPropProfile profile,
            StreetNameRegistry streetNames,
            UrbanOccupancyMap occupancy,
            float groundY,
            float halfStreet,
            float sidewalkW,
            UrbanPropPlacementPlan plan)
        {
            int maxPerInter = Mathf.Clamp(profile.maxStreetSignsPerIntersection, 1, 4);
            float cornerDist = halfStreet + Mathf.Clamp(sidewalkW * 0.40f, 0.55f, Mathf.Max(0.65f, profile.streetSignCornerOffset));
            Vector2 poleHalf = def.GetEffectiveSupportFootprint() * 0.5f;
            uint cornerIgnoreMask = (1u << (int)UrbanRegionTag.Intersection) | (1u << (int)UrbanRegionTag.Crosswalk);

            Vector3[] diagonalDirs =
            {
                new Vector3( 1f, 0f,  1f).normalized,
                new Vector3(-1f, 0f, -1f).normalized,
                new Vector3(-1f, 0f,  1f).normalized,
                new Vector3( 1f, 0f, -1f).normalized
            };

            for (int ni = 0; ni < sortedNodes.Count; ni++)
            {
                StreetNode node = sortedNodes[ni];
                if (node.connectedEdges == null || node.connectedEdges.Count < 3) continue;

                // Nome da rua principal que passa neste cruzamento
                string labelText = "Rua Central";
                if (streetNames != null)
                {
                    var edgeIds = new List<int>(node.connectedEdges);
                    edgeIds.Sort();
                    labelText = streetNames.GetStreetNameForEdge(edgeIds[0]);
                }

                int placedAtNode = 0;
                for (int d = 0; d < diagonalDirs.Length && placedAtNode < maxPerInter; d++)
                {
                    // Coloca nos cantos alternados dos semáforos (índices 2 e 3 primeiro para evitar colisão direta com semáforos em +1,+1 e -1,-1)
                    int dirIdx = (d + 2) % 4;
                    Vector3 diag = diagonalDirs[dirIdx];
                    Vector3 candPos = new Vector3(node.worldPosition.x, groundY, node.worldPosition.z) +
                                      new Vector3(Mathf.Sign(diag.x) * cornerDist, 0f, Mathf.Sign(diag.z) * cornerDist);

                    var obb = new BlockFiller.OBB2D
                    {
                        center = new Vector2(candPos.x, candPos.z),
                        halfExtents = new Vector2(poleHalf.x + 0.15f, poleHalf.y + 0.15f),
                        axisX = Vector2.right,
                        axisZ = Vector2.up
                    };

                    if (occupancy.Overlaps(obb, cornerIgnoreMask, out UrbanRegionTag blkTag))
                    {
                        plan.Report.AddRejection($"StreetSign_Blocked_{blkTag}");
                        continue;
                    }

                    Vector3 toCenter = (node.worldPosition - candPos);
                    toCenter.y = 0f;
                    float yaw = toCenter.sqrMagnitude > 0.001f ? Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg : 0f;

                    var placed = new PlacedUrbanPropPlan
                    {
                        instanceId = $"StreetSign_N{node.id}_{placedAtNode}",
                        propId = def.propId,
                        category = UrbanPropCategory.StreetSign,
                        worldPosition = candPos,
                        yawDegrees = yaw,
                        uniformScale = 1f,
                        edgeId = node.connectedEdges[0],
                        nodeId = node.id,
                        sideSign = dirIdx,
                        displayText = labelText,
                        supportOBB = obb
                    };

                    plan.Props.Add(placed);
                    plan.Report.streetSignsPlaced++;
                    placedAtNode++;
                    occupancy.RegisterOBB(placed.instanceId, UrbanRegionTag.PlacedProp, obb);
                }
            }
        }

        private static void PlaceTrafficSigns(
            StreetGraph graph,
            List<StreetEdge> sortedEdges,
            List<StreetNode> nodes,
            UrbanPropDefinition def,
            UrbanPropProfile profile,
            UrbanOccupancyMap occupancy,
            System.Random rng,
            float groundY,
            float halfStreet,
            float sidewalkW,
            UrbanPropPlacementPlan plan)
        {
            Vector2 poleHalf = def.GetEffectiveSupportFootprint() * 0.5f;
            float approachDist = Mathf.Max(6f, profile.trafficSignApproachDistance);
            float prob = Mathf.Clamp01(profile.trafficSignPlacementProbability * profile.densityMultiplier);

            for (int ei = 0; ei < sortedEdges.Count; ei++)
            {
                StreetEdge edge = sortedEdges[ei];
                if (edge.nodeA < 0 || edge.nodeA >= nodes.Count || edge.nodeB < 0 || edge.nodeB >= nodes.Count) continue;

                Vector3 pA = nodes[edge.nodeA].worldPosition;
                Vector3 pB = nodes[edge.nodeB].worldPosition;
                Vector3 delta = new Vector3(pB.x - pA.x, 0f, pB.z - pA.z);
                float len = delta.magnitude;
                if (len < approachDist * 2.4f) continue;

                Vector3 dir = delta / len;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);

                // Avalia os dois sentidos (mão direita: +right ao chegar em B; -right ao chegar em A)
                for (int endIdx = 0; endIdx < 2; endIdx++)
                {
                    if (rng.NextDouble() > prob) continue;

                    StreetNode targetNode = endIdx == 0 ? nodes[edge.nodeB] : nodes[edge.nodeA];
                    if (targetNode.connectedEdges == null || targetNode.connectedEdges.Count < 3) continue;

                    Vector3 travelDir = endIdx == 0 ? dir : -dir;
                    Vector3 rightSide = endIdx == 0 ? right : -right;

                    float lateralOffset = halfStreet + Mathf.Min(Mathf.Max(0.55f, poleHalf.x + 0.35f), sidewalkW * 0.42f);
                    Vector3 candPos = new Vector3(targetNode.worldPosition.x, groundY, targetNode.worldPosition.z)
                                      - travelDir * (halfStreet + approachDist)
                                      + rightSide * lateralOffset;

                    var obb = new BlockFiller.OBB2D
                    {
                        center = new Vector2(candPos.x, candPos.z),
                        halfExtents = new Vector2(poleHalf.x + 0.15f, poleHalf.y + 0.15f),
                        axisX = Vector2.right,
                        axisZ = Vector2.up
                    };

                    if (occupancy.Overlaps(obb, 0u, out UrbanRegionTag blkTag))
                    {
                        plan.Report.AddRejection($"TrafficSign_Blocked_{blkTag}");
                        continue;
                    }

                    // Voltada contra o tráfego que se aproxima (-travelDir)
                    float yaw = Mathf.Atan2(-travelDir.x, -travelDir.z) * Mathf.Rad2Deg;

                    var placed = new PlacedUrbanPropPlan
                    {
                        instanceId = $"TrafficSign_E{edge.id}_D{endIdx}",
                        propId = def.propId,
                        category = UrbanPropCategory.TrafficSign,
                        worldPosition = candPos,
                        yawDegrees = yaw,
                        uniformScale = 1f,
                        edgeId = edge.id,
                        nodeId = targetNode.id,
                        sideSign = endIdx,
                        supportOBB = obb
                    };

                    plan.Props.Add(placed);
                    plan.Report.trafficSignsPlaced++;
                    occupancy.RegisterOBB(placed.instanceId, UrbanRegionTag.PlacedProp, obb);
                }
            }
        }

        private static bool CheckSpacing(Vector3 cand, List<(Vector3 pos, int sideSign, int edgeId)> placed, float minDist)
        {
            float minSqr = minDist * minDist;
            for (int i = 0; i < placed.Count; i++)
            {
                if ((cand - placed[i].pos).sqrMagnitude < minSqr) return false;
            }
            return true;
        }

        private static float MinDistToSpecialLots(CityData data, List<StreetNode> nodes, StreetEdge edge)
        {
            if (data.specialLots == null || data.specialLots.Count == 0) return 9999f;
            if (edge.nodeA < 0 || edge.nodeA >= nodes.Count || edge.nodeB < 0 || edge.nodeB >= nodes.Count) return 9999f;
            Vector3 mid = (nodes[edge.nodeA].worldPosition + nodes[edge.nodeB].worldPosition) * 0.5f;
            float min = float.MaxValue;
            for (int i = 0; i < data.specialLots.Count; i++)
            {
                float d = Vector3.Distance(mid, data.specialLots[i].worldCenter);
                if (d < min) min = d;
            }
            return min;
        }
    }
}
