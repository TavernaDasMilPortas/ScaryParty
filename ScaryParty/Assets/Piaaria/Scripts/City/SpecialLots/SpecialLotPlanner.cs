using System;
using System.Collections.Generic;
using ScaryParty.City.UrbanProps;
using UnityEngine;

namespace ScaryParty.City.SpecialLots
{
    /// <summary>
    /// Planejador geométrico puro e determinístico de lotes especiais (quadras e praças).
    /// Opera sobre os polígonos já limpos de CityData.blocks antes do preenchimento de prédios.
    /// </summary>
    public static class SpecialLotPlanner
    {
        private readonly struct LotCandidate
        {
            public readonly int BlockIndex;
            public readonly ZoneType BlockZone;
            public readonly int EdgeIndex;
            public readonly Vector3 CenterWorld;
            public readonly Vector3 Tangent;
            public readonly Vector3 InwardNormal;
            public readonly Vector3 OutwardNormal;
            public readonly float YawDegrees;
            public readonly SpecialLotType LotType;
            public readonly string PresetId;
            public readonly Vector2 UsableSize;
            public readonly Vector2 ReservedSize;
            public readonly float ExternalMargin;
            public readonly int TargetEntrances;
            public readonly PlazaLayoutArchetype Archetype;
            public readonly BlockFiller.OBB2D LotOBB;
            public readonly BlockFiller.OBB2D CorridorOBB;
            public readonly List<Vector3> Corners;
            public readonly float Score;

            public LotCandidate(
                int blockIndex, ZoneType blockZone, int edgeIndex,
                Vector3 centerWorld, Vector3 tangent, Vector3 inwardNormal, Vector3 outwardNormal, float yawDegrees,
                SpecialLotType lotType, string presetId, Vector2 usableSize, Vector2 reservedSize,
                float externalMargin, int targetEntrances, PlazaLayoutArchetype archetype,
                BlockFiller.OBB2D lotOBB, BlockFiller.OBB2D corridorOBB, List<Vector3> corners, float score)
            {
                BlockIndex = blockIndex;
                BlockZone = blockZone;
                EdgeIndex = edgeIndex;
                CenterWorld = centerWorld;
                Tangent = tangent;
                InwardNormal = inwardNormal;
                OutwardNormal = outwardNormal;
                YawDegrees = yawDegrees;
                LotType = lotType;
                PresetId = presetId;
                UsableSize = usableSize;
                ReservedSize = reservedSize;
                ExternalMargin = externalMargin;
                TargetEntrances = targetEntrances;
                Archetype = archetype;
                LotOBB = lotOBB;
                CorridorOBB = corridorOBB;
                Corners = corners;
                Score = score;
            }
        }

        public static List<SpecialLotLayout> PlanLots(
            IReadOnlyList<BlockInfo> blocks,
            CityConfig config,
            PlacementResult pizzeriaPlacement,
            int pizzeriaFallbackBlockIndex,
            int citySeed,
            out SpecialLotPlanReport report)
        {
            var results = new List<SpecialLotLayout>();
            report = new SpecialLotPlanReport();

            if (blocks == null || blocks.Count == 0 || config == null || !config.enableUrbanExpansion)
            {
                return results;
            }

            bool courtsEnabled = config.courtProfile != null && config.courtProfile.enabled &&
                                 config.courtProfile.presets != null && config.courtProfile.presets.Count > 0;
            bool plazasEnabled = config.plazaProfile != null && config.plazaProfile.enabled &&
                                 config.plazaProfile.presets != null && config.plazaProfile.presets.Count > 0;
            if (!courtsEnabled && !plazasEnabled)
            {
                return results;
            }

            float globalCapShare = Mathf.Clamp(config.maxSpecialLotBlockShare, 0f, 0.5f);
            if (globalCapShare <= 0.001f)
            {
                return results;
            }

            // Mapa de reservas iniciais por quadra (pizzaria sem mutar placementResult)
            var existingReservations = new Dictionary<int, List<BlockFiller.OBB2D>>();
            if (pizzeriaPlacement != null && pizzeriaPlacement.success && pizzeriaPlacement.blockIndex >= 0 && pizzeriaPlacement.reservedOBBs != null)
            {
                existingReservations[pizzeriaPlacement.blockIndex] = new List<BlockFiller.OBB2D>(pizzeriaPlacement.reservedOBBs);
            }

            // Se o fallback marcou hasPizzaria sem OBB confiável, exclui a quadra inteira dos lotes especiais.
            int excludedPizzeriaBlock = (pizzeriaPlacement == null || !pizzeriaPlacement.success) ? pizzeriaFallbackBlockIndex : -1;

            var eligibleBlockIndices = new List<int>();
            for (int i = 0; i < blocks.Count; i++)
            {
                if (i == excludedPizzeriaBlock) continue;
                BlockInfo b = blocks[i];
                if (b.polygon == null || b.polygon.Length < 3) continue;
                if (b.area < 140f) continue;
                if (Mathf.Min(b.size.x, b.size.z) < 10f) continue;
                eligibleBlockIndices.Add(i);
            }

            report.eligibleBlocks = eligibleBlockIndices.Count;
            if (eligibleBlockIndices.Count == 0)
            {
                return results;
            }

            int maxTotalLots = blocks.Count <= 3
                ? Mathf.FloorToInt(blocks.Count * globalCapShare)
                : Mathf.Max(1, Mathf.RoundToInt(eligibleBlockIndices.Count * globalCapShare));
            maxTotalLots = Mathf.Clamp(maxTotalLots, 0, eligibleBlockIndices.Count);
            if (maxTotalLots == 0)
            {
                return results;
            }

            int targetPlazas = plazasEnabled
                ? Mathf.RoundToInt(eligibleBlockIndices.Count * Mathf.Clamp01(config.plazaProfile.targetBlockShare))
                : 0;
            int targetCourts = courtsEnabled
                ? Mathf.RoundToInt(eligibleBlockIndices.Count * Mathf.Clamp01(config.courtProfile.targetBlockShare))
                : 0;

            if (plazasEnabled && targetPlazas < config.plazaProfile.minTargetCount && maxTotalLots >= 1)
                targetPlazas = config.plazaProfile.minTargetCount;
            if (courtsEnabled && targetCourts < config.courtProfile.minTargetCount && maxTotalLots >= (plazasEnabled ? 2 : 1))
                targetCourts = config.courtProfile.minTargetCount;

            // Respeita o cap global mantendo equilíbrio quando ambos estão habilitados
            while (targetPlazas + targetCourts > maxTotalLots)
            {
                if (targetPlazas >= targetCourts && targetPlazas > 0) targetPlazas--;
                else if (targetCourts > 0) targetCourts--;
                else break;
            }

            report.targetPlazaCount = targetPlazas;
            report.targetCourtCount = targetCourts;
            report.estimatedPreSpecialDeliveryEligible = EstimateTotalDeliveryEligibleBuildings(blocks, config, existingReservations);

            int planSeed = UrbanDeterminism.DeriveSeed(citySeed, UrbanDeterminism.SubsystemSpecialLots);
            var rng = new System.Random(planSeed);

            // Ordem determinística: primeiro 1 mínimo viável de cada tipo (praça -> quadra), depois cotas restantes
            var requestQueue = new List<SpecialLotType>();
            int pRem = targetPlazas;
            int cRem = targetCourts;
            while (pRem > 0 || cRem > 0)
            {
                if (pRem > 0) { requestQueue.Add(SpecialLotType.Plaza); pRem--; }
                if (cRem > 0) { requestQueue.Add(SpecialLotType.Court); cRem--; }
            }

            var blockLotCount = new Dictionary<int, int>();
            int lotCounter = 0;

            for (int q = 0; q < requestQueue.Count; q++)
            {
                if (results.Count >= maxTotalLots) break;
                SpecialLotType lotType = requestQueue[q];

                if (TrySelectAndReserveLot(
                    lotType, blocks, eligibleBlockIndices, config, existingReservations,
                    results, blockLotCount, citySeed, rng, lotCounter, report, out SpecialLotLayout planned))
                {
                    results.Add(planned);
                    lotCounter++;

                    if (!existingReservations.TryGetValue(planned.blockIndex, out var list))
                    {
                        list = new List<BlockFiller.OBB2D>();
                        existingReservations[planned.blockIndex] = list;
                    }
                    list.Add(planned.reservedLotOBB);
                    for (int c = 0; c < planned.accessCorridorOBBs.Count; c++)
                    {
                        list.Add(planned.accessCorridorOBBs[c]);
                    }

                    blockLotCount[planned.blockIndex] = blockLotCount.TryGetValue(planned.blockIndex, out int cur) ? cur + 1 : 1;
                }
            }

            report.acceptedPlazaCount = 0;
            report.acceptedCourtCount = 0;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].lotType == SpecialLotType.Plaza) report.acceptedPlazaCount++;
                else report.acceptedCourtCount++;
            }
            report.estimatedPostSpecialDeliveryEligible = EstimateTotalDeliveryEligibleBuildings(blocks, config, existingReservations);

            return results;
        }

        private static bool TrySelectAndReserveLot(
            SpecialLotType lotType,
            IReadOnlyList<BlockInfo> blocks,
            List<int> eligibleBlocks,
            CityConfig config,
            Dictionary<int, List<BlockFiller.OBB2D>> existingReservations,
            List<SpecialLotLayout> acceptedLots,
            Dictionary<int, int> blockLotCount,
            int citySeed,
            System.Random rng,
            int lotCounter,
            SpecialLotPlanReport report,
            out SpecialLotLayout planned)
        {
            planned = null;

            // Ordena quadras elegíveis da maior área para a menor (tie-break determinístico por índice)
            var sortedBlocks = new List<int>(eligibleBlocks);
            sortedBlocks.Sort((a, b) =>
            {
                int cmp = blocks[b].area.CompareTo(blocks[a].area);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });

            var validCandidates = new List<LotCandidate>();
            float minSameDist = lotType == SpecialLotType.Court
                ? config.courtProfile.minSameTypeDistance
                : config.plazaProfile.minSameTypeDistance;

            for (int bi = 0; bi < sortedBlocks.Count; bi++)
            {
                int blockIdx = sortedBlocks[bi];
                BlockInfo block = blocks[blockIdx];

                bool allowMixed = lotType == SpecialLotType.Court
                    ? config.courtProfile.allowMixedBlocks
                    : config.plazaProfile.allowMixedBlocks;

                if (blockLotCount.TryGetValue(blockIdx, out int existingInBlock) && existingInBlock > 0 && !allowMixed)
                {
                    report.rejections.Add(new SpecialLotCandidateRejection
                    {
                        blockIndex = blockIdx,
                        lotType = lotType,
                        presetId = "Any",
                        reason = "BlockAlreadyHasSpecialLot"
                    });
                    continue;
                }

                bool zoneAllowed = lotType == SpecialLotType.Court
                    ? config.courtProfile.AllowsZone(block.zoneType)
                    : config.plazaProfile.AllowsZone(block.zoneType);
                if (!zoneAllowed)
                {
                    report.rejections.Add(new SpecialLotCandidateRejection
                    {
                        blockIndex = blockIdx,
                        lotType = lotType,
                        presetId = "Any",
                        reason = "ZoneDisallowed"
                    });
                    continue;
                }

                // Tenta presets em ordem ponderada/preferida (com fallback para presets menores)
                List<(string id, Vector2 usable, float margin, int entrances, PlazaLayoutArchetype arch, float weight)> presetQueue =
                    BuildOrderedPresetQueue(lotType, config, rng);

                bool foundInBlock = false;
                for (int pi = 0; pi < presetQueue.Count && !foundInBlock; pi++)
                {
                    var spec = presetQueue[pi];
                    if (EvaluateBlockCandidatesForPreset(
                        blockIdx, block, lotType, spec.id, spec.usable, spec.margin, spec.entrances, spec.arch, spec.weight,
                        config, existingReservations, acceptedLots, minSameDist, report, out LotCandidate bestInBlock))
                    {
                        validCandidates.Add(bestInBlock);
                        foundInBlock = true;
                    }
                }

                if (validCandidates.Count >= 6) break;
            }

            if (validCandidates.Count == 0)
            {
                return false;
            }

            // Ordena candidatos válidos pelo melhor score (desempate determinístico por blockIndex, edgeIndex)
            validCandidates.Sort((a, b) =>
            {
                int cmp = b.Score.CompareTo(a.Score);
                if (cmp != 0) return cmp;
                cmp = a.BlockIndex.CompareTo(b.BlockIndex);
                return cmp != 0 ? cmp : a.EdgeIndex.CompareTo(b.EdgeIndex);
            });

            // Escolhe entre os top 2 candidatos usando o RNG de lotes para variar sem perder qualidade
            int pickCount = Mathf.Min(2, validCandidates.Count);
            LotCandidate chosen = validCandidates[0];

            // Verifica guarda de capacidade residual de entregas antes de efetivar
            for (int c = 0; c < validCandidates.Count; c++)
            {
                int tryIdx = (c == 0 && pickCount > 1 && rng.NextDouble() < 0.35d) ? 1 : (c == 1 && pickCount > 1 && chosen.BlockIndex == validCandidates[1].BlockIndex ? 0 : c);
                LotCandidate cand = validCandidates[tryIdx];

                if (PassesDeliveryCapacityGuard(blocks, config, existingReservations, cand))
                {
                    chosen = cand;
                    float groundY = 0.02f + (config.sidewalkHeight > 0f ? config.sidewalkHeight : 0.15f);
                    Vector3 center3 = new Vector3(chosen.CenterWorld.x, groundY, chosen.CenterWorld.z);

                    int localSeed = UrbanDeterminism.DeriveSeed(citySeed, UrbanDeterminism.SubsystemSpecialLots, chosen.BlockIndex, lotCounter, chosen.EdgeIndex);
                    int visualSeed = UrbanDeterminism.DeriveSeed(citySeed, UrbanDeterminism.SubsystemVisualOnly, chosen.BlockIndex, lotCounter, (int)chosen.LotType);

                    planned = new SpecialLotLayout
                    {
                        lotId = $"{(chosen.LotType == SpecialLotType.Court ? "Court" : "Plaza")}_B{chosen.BlockIndex}_{lotCounter}",
                        lotType = chosen.LotType,
                        presetId = chosen.PresetId,
                        blockIndex = chosen.BlockIndex,
                        blockZone = chosen.BlockZone,
                        worldCenter = center3,
                        yawDegrees = chosen.YawDegrees,
                        usableSize = chosen.UsableSize,
                        reservedSize = chosen.ReservedSize,
                        externalMargin = chosen.ExternalMargin,
                        targetEntrances = chosen.TargetEntrances,
                        plazaArchetype = chosen.Archetype,
                        localSeed = localSeed,
                        visualSeed = visualSeed,
                        sourceEdgeIndex = chosen.EdgeIndex,
                        edgeOutwardNormal = chosen.OutwardNormal,
                        reservedLotOBB = chosen.LotOBB,
                        boundaryCorners = chosen.Corners
                    };
                    planned.accessCorridorOBBs.Add(chosen.CorridorOBB);
                    return true;
                }

                report.rejections.Add(new SpecialLotCandidateRejection
                {
                    blockIndex = cand.BlockIndex,
                    lotType = cand.LotType,
                    presetId = cand.PresetId,
                    reason = "DeliveryCapacityGuard"
                });
            }

            return false;
        }

        private static List<(string id, Vector2 usable, float margin, int entrances, PlazaLayoutArchetype arch, float weight)>
            BuildOrderedPresetQueue(SpecialLotType lotType, CityConfig config, System.Random rng)
        {
            var list = new List<(string id, Vector2 usable, float margin, int entrances, PlazaLayoutArchetype arch, float weight)>();
            if (lotType == SpecialLotType.Court)
            {
                var presets = config.courtProfile.presets;
                for (int i = 0; i < presets.Count; i++)
                {
                    var p = presets[i];
                    float len = QuantizeToModuleStep(p.usableLength, config.courtProfile.fenceSegmentLength, 10f);
                    float wid = QuantizeToModuleStep(p.usableWidth, config.courtProfile.fenceSegmentLength, 8f);
                    list.Add((string.IsNullOrWhiteSpace(p.presetId) ? $"Court_{i}" : p.presetId,
                        new Vector2(len, wid), Mathf.Max(0.5f, p.externalMargin), Mathf.Max(1, p.targetEntrances),
                        PlazaLayoutArchetype.Linear, Mathf.Max(0.01f, p.selectionWeight)));
                }
            }
            else
            {
                var presets = config.plazaProfile.presets;
                for (int i = 0; i < presets.Count; i++)
                {
                    var p = presets[i];
                    list.Add((string.IsNullOrWhiteSpace(p.presetId) ? $"Plaza_{i}" : p.presetId,
                        new Vector2(Mathf.Max(8f, p.usableLength), Mathf.Max(6f, p.usableWidth)),
                        Mathf.Max(0.5f, p.externalMargin), 2, p.archetype, Mathf.Max(0.01f, p.selectionWeight)));
                }
            }

            // Pick primary weighted preset, then sort fallbacks from largest->smallest or smaller area so fallback works naturally
            int primaryIdx = UrbanDeterminism.PickWeightedIndex(list, x => x.weight, rng);
            if (primaryIdx > 0 && primaryIdx < list.Count)
            {
                var chosen = list[primaryIdx];
                list.RemoveAt(primaryIdx);
                list.Sort((a, b) => (a.usable.x * a.usable.y).CompareTo(b.usable.x * b.usable.y));
                list.Reverse();
                list.Insert(0, chosen);
            }

            return list;
        }

        private static bool EvaluateBlockCandidatesForPreset(
            int blockIdx,
            BlockInfo block,
            SpecialLotType lotType,
            string presetId,
            Vector2 usableSize,
            float externalMargin,
            int targetEntrances,
            PlazaLayoutArchetype archetype,
            float presetWeight,
            CityConfig config,
            Dictionary<int, List<BlockFiller.OBB2D>> existingReservations,
            List<SpecialLotLayout> acceptedLots,
            float minSameTypeDist,
            SpecialLotPlanReport report,
            out LotCandidate bestCandidate)
        {
            bestCandidate = default;
            Vector3[] poly = block.polygon;
            int n = poly.Length;
            float signedArea = PolygonUtils.ComputeSignedArea(poly);
            float windingSign = Mathf.Sign(signedArea);
            if (Mathf.Abs(windingSign) < 0.5f) windingSign = 1f;

            float resLength = usableSize.x + externalMargin * 2f;
            float resWidth = usableSize.y + externalMargin * 2f;
            float bestScore = float.MinValue;
            bool found = false;

            // Tenta alinhar o comprimento longo à aresta de calçada (e também rotacionado 90° caso lote seja mais fundo)
            for (int orientation = 0; orientation < 2; orientation++)
            {
                float alongEdgeUsable = orientation == 0 ? usableSize.x : usableSize.y;
                float inwardUsable = orientation == 0 ? usableSize.y : usableSize.x;
                float alongEdgeRes = alongEdgeUsable + externalMargin * 2f;
                float inwardRes = inwardUsable + externalMargin * 2f;

                for (int edgeIdx = 0; edgeIdx < n; edgeIdx++)
                {
                    Vector3 pA = poly[edgeIdx];
                    Vector3 pB = poly[(edgeIdx + 1) % n];
                    Vector3 edgeVec = new Vector3(pB.x - pA.x, 0f, pB.z - pA.z);
                    float edgeLen = edgeVec.magnitude;
                    if (edgeLen < alongEdgeRes + 0.5f)
                    {
                        continue;
                    }

                    Vector3 tangent = edgeVec / edgeLen;
                    // Para polígono CCW (windingSign > 0), normal interna é (-tz, 0, tx).
                    Vector3 inwardNormal = windingSign > 0f
                        ? new Vector3(-tangent.z, 0f, tangent.x)
                        : new Vector3(tangent.z, 0f, -tangent.x);
                    Vector3 outwardNormal = -inwardNormal;

                    // Rejeita cantos muito agudos nas pontas da aresta
                    Vector3 prevPt = poly[(edgeIdx - 1 + n) % n];
                    Vector3 nextPt = poly[(edgeIdx + 2) % n];
                    Vector3 prevDir = new Vector3(pA.x - prevPt.x, 0f, pA.z - prevPt.z).normalized;
                    Vector3 nextDir = new Vector3(nextPt.x - pB.x, 0f, nextPt.z - pB.z).normalized;
                    float cornerAngleStart = Vector3.Angle(-prevDir, tangent);
                    float cornerAngleEnd = Vector3.Angle(-tangent, nextDir);

                    float edgeInset = 0.20f;
                    float[] tSamples = { 0.5f, 0.30f, 0.70f, 0.15f, 0.85f };
                    float minT = (alongEdgeRes * 0.5f + 0.5f) / edgeLen;
                    float maxT = 1f - minT;
                    if (minT > maxT) continue;

                    for (int s = 0; s < tSamples.Length; s++)
                    {
                        float t = Mathf.Clamp(tSamples[s], minT, maxT);
                        float distAlong = t * edgeLen;
                        if (distAlong < alongEdgeRes * 0.5f + 1.5f && cornerAngleStart < 50f)
                        {
                            report.rejections.Add(new SpecialLotCandidateRejection { blockIndex = blockIdx, lotType = lotType, presetId = presetId, reason = "AcuteCorner" });
                            continue;
                        }
                        if ((edgeLen - distAlong) < alongEdgeRes * 0.5f + 1.5f && cornerAngleEnd < 50f)
                        {
                            report.rejections.Add(new SpecialLotCandidateRejection { blockIndex = blockIdx, lotType = lotType, presetId = presetId, reason = "AcuteCorner" });
                            continue;
                        }

                        Vector3 edgePt = pA + tangent * distAlong;
                        Vector3 lotCenter = edgePt + inwardNormal * (edgeInset + inwardRes * 0.5f);

                        // A frente local (+Z) aponta para outwardNormal (calçada) se orientation==0 (X longo = largura),
                        // ou se orientation==1 (comprimento ao longo de Z), mantemos usableSize = (X=length, Y=width) no plano e rotacionamos +90°.
                        Vector3 localAxisX = orientation == 0 ? tangent : inwardNormal;
                        Vector3 localAxisZ = orientation == 0 ? outwardNormal : -tangent;
                        float yawDeg = Mathf.Atan2(localAxisZ.x, localAxisZ.z) * Mathf.Rad2Deg;

                        Vector2 halfExtents = new Vector2(resLength * 0.5f, resWidth * 0.5f);
                        BlockFiller.OBB2D lotOBB = new BlockFiller.OBB2D
                        {
                            center = new Vector2(lotCenter.x, lotCenter.z),
                            halfExtents = halfExtents,
                            axisX = new Vector2(localAxisX.x, localAxisX.z).normalized,
                            axisZ = new Vector2(localAxisZ.x, localAxisZ.z).normalized
                        };

                        List<Vector3> corners = GetOBBCorners3D(lotOBB, 0f);
                        if (!IsOBBStrictlyInsidePolygon(lotOBB, poly, 0.08f))
                        {
                            report.rejections.Add(new SpecialLotCandidateRejection { blockIndex = blockIdx, lotType = lotType, presetId = presetId, reason = "PolygonOutOfBounds" });
                            continue;
                        }

                        // Corredor de acesso ligando a entrada do lote diretamente à borda da calçada
                        Vector3 corridorCenter = edgePt + inwardNormal * (edgeInset * 0.5f + 0.35f);
                        BlockFiller.OBB2D corridorOBB = new BlockFiller.OBB2D
                        {
                            center = new Vector2(corridorCenter.x, corridorCenter.z),
                            halfExtents = new Vector2(Mathf.Max(1.6f, alongEdgeUsable * 0.25f), edgeInset + 0.65f),
                            axisX = new Vector2(tangent.x, tangent.z).normalized,
                            axisZ = new Vector2(outwardNormal.x, outwardNormal.z).normalized
                        };

                        if (OverlapsAnyReservation(lotOBB, corridorOBB, existingReservations.TryGetValue(blockIdx, out var blockRes) ? blockRes : null))
                        {
                            report.rejections.Add(new SpecialLotCandidateRejection { blockIndex = blockIdx, lotType = lotType, presetId = presetId, reason = "PizzeriaOrReservationConflict" });
                            continue;
                        }

                        if (!PassesSameTypeSpacing(lotType, lotCenter, acceptedLots, minSameTypeDist))
                        {
                            report.rejections.Add(new SpecialLotCandidateRejection { blockIndex = blockIdx, lotType = lotType, presetId = presetId, reason = "SpacingConflict" });
                            continue;
                        }

                        float centerBonus = 100f / (1f + new Vector2(lotCenter.x, lotCenter.z).magnitude * 0.02f);
                        float zoneBonus = (lotType == SpecialLotType.Plaza && block.zoneType == ZoneType.Commercial) ? 25f
                            : (lotType == SpecialLotType.Court && block.zoneType == ZoneType.Residential) ? 25f : 10f;
                        float sizeScore = (usableSize.x * usableSize.y) * 0.1f + presetWeight * 10f;
                        float score = centerBonus + zoneBonus + sizeScore + (orientation == 0 ? 15f : 0f);

                        if (!found || score > bestScore)
                        {
                            bestScore = score;
                            found = true;
                            bestCandidate = new LotCandidate(
                                blockIdx, block.zoneType, edgeIdx, lotCenter, tangent, inwardNormal, outwardNormal, yawDeg,
                                lotType, presetId, usableSize, new Vector2(resLength, resWidth), externalMargin, targetEntrances,
                                archetype, lotOBB, corridorOBB, corners, score);
                        }
                    }
                }
            }

            return found;
        }

        private static bool IsOBBStrictlyInsidePolygon(BlockFiller.OBB2D obb, Vector3[] poly, float edgeSafetyInset)
        {
            Vector2 c = obb.center;
            Vector2 ax = obb.axisX;
            Vector2 az = obb.axisZ;
            float hx = Mathf.Max(0.1f, obb.halfExtents.x - edgeSafetyInset);
            float hz = Mathf.Max(0.1f, obb.halfExtents.y - edgeSafetyInset);

            Vector2[] corners =
            {
                c - ax * hx - az * hz,
                c + ax * hx - az * hz,
                c + ax * hx + az * hz,
                c - ax * hx + az * hz
            };

            // Verifica os 4 cantos, os 4 pontos médios das arestas e o centro (importante em quarteirões côncavos!)
            if (!PolygonUtils.IsPointInPolygon(c, poly, 0.02f)) return false;
            for (int i = 0; i < 4; i++)
            {
                if (!PolygonUtils.IsPointInPolygon(corners[i], poly, 0.02f)) return false;
                Vector2 mid = (corners[i] + corners[(i + 1) % 4]) * 0.5f;
                if (!PolygonUtils.IsPointInPolygon(mid, poly, 0.02f)) return false;
            }

            // Verifica interseção de todas as 4 arestas da OBB com todas as arestas do polígono
            for (int i = 0; i < 4; i++)
            {
                Vector2 e1 = corners[i];
                Vector2 e2 = corners[(i + 1) % 4];
                for (int p = 0; p < poly.Length; p++)
                {
                    Vector2 p1 = new Vector2(poly[p].x, poly[p].z);
                    Vector2 p2 = new Vector2(poly[(p + 1) % poly.Length].x, poly[(p + 1) % poly.Length].z);
                    if (SegmentsIntersect2D(e1, e2, p1, p2))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool SegmentsIntersect2D(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float d1 = Cross2D(d - c, a - c);
            float d2 = Cross2D(d - c, b - c);
            float d3 = Cross2D(b - a, c - a);
            float d4 = Cross2D(b - a, d - a);
            return ((d1 > 0.0001f && d2 < -0.0001f) || (d1 < -0.0001f && d2 > 0.0001f)) &&
                   ((d3 > 0.0001f && d4 < -0.0001f) || (d3 < -0.0001f && d4 > 0.0001f));
        }

        private static float Cross2D(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static bool OverlapsAnyReservation(
            BlockFiller.OBB2D lotOBB,
            BlockFiller.OBB2D corridorOBB,
            List<BlockFiller.OBB2D> reservations)
        {
            if (reservations == null || reservations.Count == 0) return false;
            for (int i = 0; i < reservations.Count; i++)
            {
                if (BlockFiller.OBBOverlap(lotOBB, reservations[i], out _, out _)) return true;
                if (BlockFiller.OBBOverlap(corridorOBB, reservations[i], out _, out _)) return true;
            }
            return false;
        }

        private static bool PassesSameTypeSpacing(
            SpecialLotType lotType,
            Vector3 centerWorld,
            List<SpecialLotLayout> acceptedLots,
            float minSameTypeDist)
        {
            if (minSameTypeDist <= 0.1f || acceptedLots == null) return true;
            float minSqr = minSameTypeDist * minSameTypeDist;
            Vector2 c2 = new Vector2(centerWorld.x, centerWorld.z);
            for (int i = 0; i < acceptedLots.Count; i++)
            {
                if (acceptedLots[i].lotType != lotType) continue;
                Vector2 o2 = new Vector2(acceptedLots[i].worldCenter.x, acceptedLots[i].worldCenter.z);
                if ((c2 - o2).sqrMagnitude < minSqr) return false;
            }
            return true;
        }

        private static bool PassesDeliveryCapacityGuard(
            IReadOnlyList<BlockInfo> blocks,
            CityConfig config,
            Dictionary<int, List<BlockFiller.OBB2D>> existingReservations,
            LotCandidate candidate)
        {
            var simulated = new Dictionary<int, List<BlockFiller.OBB2D>>(existingReservations.Count + 1);
            foreach (var kvp in existingReservations)
            {
                simulated[kvp.Key] = new List<BlockFiller.OBB2D>(kvp.Value);
            }
            if (!simulated.TryGetValue(candidate.BlockIndex, out var list))
            {
                list = new List<BlockFiller.OBB2D>();
                simulated[candidate.BlockIndex] = list;
            }
            list.Add(candidate.LotOBB);
            list.Add(candidate.CorridorOBB);

            int eligibleBuildings = EstimateTotalDeliveryEligibleBuildings(blocks, config, simulated);
            return eligibleBuildings >= config.minimumDeliveryPoints + 1;
        }

        private static int EstimateTotalDeliveryEligibleBuildings(
            IReadOnlyList<BlockInfo> blocks,
            CityConfig config,
            Dictionary<int, List<BlockFiller.OBB2D>> reservationsByBlock)
        {
            int total = 0;
            float avgSlotLen = Mathf.Max(4f, config.minBuildingModulesWidth * 2f + config.buildingGap);
            float minDepth = Mathf.Max(4f, config.minBuildingModulesDepth * 2f);

            for (int i = 0; i < blocks.Count; i++)
            {
                BlockInfo b = blocks[i];
                if (b.zoneType == ZoneType.Industrial || b.polygon == null || b.polygon.Length < 3) continue;

                float perimeter = 0f;
                for (int e = 0; e < b.polygon.Length; e++)
                {
                    perimeter += Vector3.Distance(b.polygon[e], b.polygon[(e + 1) % b.polygon.Length]);
                }

                float reservedFractionArea = 0f;
                if (reservationsByBlock != null && reservationsByBlock.TryGetValue(i, out var resList))
                {
                    for (int r = 0; r < resList.Count; r++)
                    {
                        reservedFractionArea += resList[r].halfExtents.x * 2f * resList[r].halfExtents.y * 2f;
                    }
                }

                float freeRatio = Mathf.Clamp01(1f - (reservedFractionArea / Mathf.Max(1f, b.area)));
                float usablePerim = Mathf.Max(0f, perimeter - b.polygon.Length * (config.blockCornerMargin * 2f)) * freeRatio;
                int estInBlock = Mathf.FloorToInt(usablePerim / (avgSlotLen + 1.5f));
                if (Mathf.Min(b.size.x, b.size.z) < minDepth * 1.5f)
                {
                    estInBlock = Mathf.Min(estInBlock, 1);
                }
                total += Mathf.Max(0, estInBlock);
            }

            return total;
        }

        private static float QuantizeToModuleStep(float raw, float step, float minVal)
        {
            float s = Mathf.Max(1f, step);
            float q = Mathf.Round(raw / s) * s;
            return Mathf.Max(minVal, q);
        }

        private static List<Vector3> GetOBBCorners3D(BlockFiller.OBB2D obb, float y)
        {
            Vector2 c = obb.center;
            Vector2 ax = obb.axisX * obb.halfExtents.x;
            Vector2 az = obb.axisZ * obb.halfExtents.y;
            return new List<Vector3>(4)
            {
                new Vector3(c.x - ax.x - az.x, y, c.y - ax.y - az.y),
                new Vector3(c.x + ax.x - az.x, y, c.y + ax.y - az.y),
                new Vector3(c.x + ax.x + az.x, y, c.y + ax.y + az.y),
                new Vector3(c.x - ax.x + az.x, y, c.y - ax.y + az.y)
            };
        }
    }
}
