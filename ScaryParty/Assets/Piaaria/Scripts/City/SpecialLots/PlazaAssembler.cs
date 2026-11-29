using System;
using System.Collections.Generic;
using ScaryParty.City.UrbanProps;
using ScaryParty.VisualStyles;
using UnityEngine;

namespace ScaryParty.City.SpecialLots
{
    public struct PlazaRectPlan
    {
        public Vector2 localCenter;
        public Vector2 size;
    }

    public struct PlazaBenchPlan
    {
        public string anchorId;
        public Vector3 localPosition;
        public float localYawDegrees;
        public Vector3 approachLocalPosition;
    }

    public struct PlazaTreePlan
    {
        public string propId;
        public Vector3 localPosition;
        public float localYawDegrees;
        public float uniformScale;
    }

    public struct PlazaEntrancePlan
    {
        public string anchorId;
        public Vector3 localPosition;
        public Vector3 localForward;
    }

    public class PlazaBuildPlan
    {
        public string lotId;
        public PlazaLayoutArchetype archetype;
        public float usableLength;
        public float usableWidth;
        public float externalMargin;
        public float walkwayWidth;
        public List<PlazaRectPlan> walkwayRects = new List<PlazaRectPlan>();
        public List<PlazaRectPlan> planterRects = new List<PlazaRectPlan>();
        public List<PlazaEntrancePlan> entrances = new List<PlazaEntrancePlan>();
        public List<PlazaBenchPlan> benches = new List<PlazaBenchPlan>();
        public List<PlazaTreePlan> trees = new List<PlazaTreePlan>();
        public List<Vector3> strollPointsLocal = new List<Vector3>();
        public List<string> warnings = new List<string>();
    }

    /// <summary>
    /// Montador procedural de praças públicas (Linear, Central, Em Cruz e De Esquina).
    /// Separa cálculo determinístico de layout (PlazaBuildPlan) da instanciação em cena.
    /// </summary>
    public static class PlazaAssembler
    {
        public static PlazaBuildPlan ComputePlazaPlan(
            SpecialLotLayout lot,
            PlazaProfile profile,
            UrbanPropCatalog catalog)
        {
            var plan = new PlazaBuildPlan();
            if (lot == null) return plan;

            plan.lotId = lot.lotId;
            plan.archetype = lot.plazaArchetype;
            plan.usableLength = Mathf.Max(8f, lot.usableSize.x);
            plan.usableWidth = Mathf.Max(6f, lot.usableSize.y);
            plan.externalMargin = Mathf.Max(0.6f, lot.externalMargin);
            float walkW = profile != null ? Mathf.Clamp(profile.walkwayWidth, 1.5f, 3.8f) : 2.0f;
            plan.walkwayWidth = Mathf.Min(walkW, Mathf.Min(plan.usableLength, plan.usableWidth) * 0.35f);

            float halfL = plan.usableLength * 0.5f;
            float halfW = plan.usableWidth * 0.5f;
            float w = plan.walkwayWidth;

            BuildGeometryByArchetype(plan, halfL, halfW, w);
            PlaceBenches(plan, profile, catalog);
            PlaceTrees(plan, lot, profile, catalog);

            return plan;
        }

        public static GameObject AssemblePlaza(
            SpecialLotLayout lot,
            CityConfig config,
            float groundY,
            Transform parent)
        {
            if (lot == null) return null;

            PlazaProfile profile = config != null ? config.plazaProfile : null;
            UrbanPropCatalog catalog = config != null ? config.urbanCatalog : null;
            PlazaBuildPlan plan = ComputePlazaPlan(lot, profile, catalog);

            for (int i = 0; i < plan.warnings.Count; i++)
            {
                Debug.LogWarning($"[PlazaAssembler] ({lot.lotId}) {plan.warnings[i]}");
            }

            GameObject root = new GameObject(string.IsNullOrWhiteSpace(lot.lotId) ? $"Plaza_{lot.blockIndex}" : lot.lotId);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(lot.worldCenter.x, groundY, lot.worldCenter.z);
            root.transform.rotation = Quaternion.Euler(0f, lot.yawDegrees, 0f);
            root.transform.localScale = Vector3.one;

            RuntimeMeshTracker tracker = root.AddComponent<RuntimeMeshTracker>();
            bool needCollider = config == null || !config.fillBlockGroundInRoadMesh;

            BuildPlazaGroundAndPlanters(root.transform, plan, profile, needCollider, tracker);

            // Bancos
            GameObject benchesGroup = new GameObject("Benches");
            benchesGroup.transform.SetParent(root.transform, false);
            UrbanPropDefinition benchDef = catalog != null ? catalog.GetById(UrbanPropCatalog.IdPlazaBench) : null;
            if (benchDef != null && benchDef.enabled && benchDef.HasValidVisualSource())
            {
                for (int i = 0; i < plan.benches.Count; i++)
                {
                    PlazaBenchPlan bp = plan.benches[i];
                    GameObject bObj = UrbanPrefabRuntimeFactory.InstantiateProp(
                        benchDef, Vector3.zero, Quaternion.identity, benchesGroup.transform);
                    if (bObj != null)
                    {
                        bObj.name = bp.anchorId;
                        bObj.transform.localPosition = bp.localPosition;
                        bObj.transform.localRotation = Quaternion.Euler(0f, bp.localYawDegrees, 0f);
                    }
                }
            }

            // Árvores
            GameObject treesGroup = new GameObject("Trees");
            treesGroup.transform.SetParent(root.transform, false);
            for (int i = 0; i < plan.trees.Count; i++)
            {
                PlazaTreePlan tp = plan.trees[i];
                UrbanPropDefinition treeDef = catalog != null ? catalog.GetById(tp.propId) : null;
                if (treeDef == null || !treeDef.enabled || !treeDef.HasValidVisualSource()) continue;

                GameObject tObj = UrbanPrefabRuntimeFactory.InstantiateProp(
                    treeDef, Vector3.zero, Quaternion.identity, treesGroup.transform, tp.uniformScale);
                if (tObj != null)
                {
                    tObj.name = $"Tree_{i}_{tp.propId}";
                    tObj.transform.localPosition = tp.localPosition;
                    tObj.transform.localRotation = Quaternion.Euler(0f, tp.localYawDegrees, 0f);
                }
            }

            PopulatePlazaAnchorsAndPaths(root, lot, plan);
            return root;
        }

        private static void BuildGeometryByArchetype(PlazaBuildPlan plan, float halfL, float halfW, float w)
        {
            float marginExt = plan.externalMargin;
            float hw = w * 0.5f;

            // Entradas principais conectadas à calçada (+Z) e a uma segunda face distinta quando cabível
            plan.entrances.Add(new PlazaEntrancePlan
            {
                anchorId = "Entrance_0",
                localPosition = new Vector3(0f, 0f, halfW),
                localForward = Vector3.forward
            });

            switch (plan.archetype)
            {
                case PlazaLayoutArchetype.Linear:
                    plan.entrances.Add(new PlazaEntrancePlan
                    {
                        anchorId = "Entrance_1",
                        localPosition = new Vector3(0f, 0f, -halfW),
                        localForward = Vector3.back
                    });

                    // Passeio principal E-W + ligações N-S às duas entradas
                    plan.walkwayRects.Add(new PlazaRectPlan { localCenter = Vector2.zero, size = new Vector2(plan.usableLength - 1.0f, w) });
                    plan.walkwayRects.Add(new PlazaRectPlan { localCenter = new Vector2(0f, 0f), size = new Vector2(w, plan.usableWidth + marginExt * 2f) });

                    // 4 canteiros nas laterais
                    float bedW = Mathf.Max(2.2f, (plan.usableLength - w - 2.2f) * 0.5f);
                    float bedD = Mathf.Max(2.0f, halfW - hw - 0.5f);
                    if (bedW >= 2.0f && bedD >= 1.8f)
                    {
                        float cx = hw + 0.5f + bedW * 0.5f;
                        float cz = hw + 0.35f + bedD * 0.5f;
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2(-cx,  cz), size = new Vector2(bedW, bedD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2( cx,  cz), size = new Vector2(bedW, bedD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2(-cx, -cz), size = new Vector2(bedW, bedD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2( cx, -cz), size = new Vector2(bedW, bedD) });
                    }
                    plan.strollPointsLocal.Add(new Vector3(-halfL * 0.45f, 0f, 0f));
                    plan.strollPointsLocal.Add(new Vector3( halfL * 0.45f, 0f, 0f));
                    break;

                case PlazaLayoutArchetype.Central:
                    plan.entrances.Add(new PlazaEntrancePlan
                    {
                        anchorId = "Entrance_1",
                        localPosition = new Vector3(halfL, 0f, 0f),
                        localForward = Vector3.right
                    });

                    float coreL = Mathf.Max(w * 2.2f, plan.usableLength * 0.44f);
                    float coreW = Mathf.Max(w * 2.2f, plan.usableWidth * 0.44f);
                    plan.walkwayRects.Add(new PlazaRectPlan { localCenter = Vector2.zero, size = new Vector2(coreL, coreW) });
                    // Corredor para Entrance_0 (+Z) e Entrance_1 (+X)
                    plan.walkwayRects.Add(new PlazaRectPlan
                    {
                        localCenter = new Vector2(0f, (halfW + marginExt * 0.5f) * 0.5f),
                        size = new Vector2(w, halfW + marginExt + 0.4f)
                    });
                    plan.walkwayRects.Add(new PlazaRectPlan
                    {
                        localCenter = new Vector2((halfL + marginExt * 0.5f) * 0.5f, 0f),
                        size = new Vector2(halfL + marginExt + 0.4f, w)
                    });

                    // 4 ilhas canteiro nos cantos fora do core e dos corredores
                    float cBedW = Mathf.Max(2.0f, halfL - coreL * 0.5f - 0.8f);
                    float cBedD = Mathf.Max(2.0f, halfW - coreW * 0.5f - 0.8f);
                    if (cBedW >= 2.0f && cBedD >= 2.0f)
                    {
                        float qx = coreL * 0.5f + 0.4f + cBedW * 0.5f;
                        float qz = coreW * 0.5f + 0.4f + cBedD * 0.5f;
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2(-qx,  qz), size = new Vector2(cBedW, cBedD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2( qx,  qz), size = new Vector2(cBedW, cBedD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2(-qx, -qz), size = new Vector2(cBedW, cBedD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2( qx, -qz), size = new Vector2(cBedW, cBedD) });
                    }
                    else
                    {
                        float sideW = Mathf.Max(2.2f, halfL - coreL * 0.5f - 0.6f);
                        float sideD = Mathf.Max(2.2f, plan.usableWidth - 2.0f);
                        if (sideW >= 2.0f)
                        {
                            plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2(-(coreL * 0.5f + sideW * 0.5f + 0.35f), 0f), size = new Vector2(sideW, sideD) });
                        }
                    }
                    plan.strollPointsLocal.Add(new Vector3(-coreL * 0.25f, 0f, coreW * 0.25f));
                    plan.strollPointsLocal.Add(new Vector3( coreL * 0.25f, 0f, -coreW * 0.25f));
                    break;

                case PlazaLayoutArchetype.Cross:
                    plan.entrances.Add(new PlazaEntrancePlan
                    {
                        anchorId = "Entrance_1",
                        localPosition = new Vector3(-halfL, 0f, 0f),
                        localForward = Vector3.left
                    });
                    plan.entrances.Add(new PlazaEntrancePlan
                    {
                        anchorId = "Entrance_2",
                        localPosition = new Vector3(halfL, 0f, 0f),
                        localForward = Vector3.right
                    });

                    plan.walkwayRects.Add(new PlazaRectPlan { localCenter = Vector2.zero, size = new Vector2(plan.usableLength + marginExt * 2f, w) });
                    plan.walkwayRects.Add(new PlazaRectPlan { localCenter = Vector2.zero, size = new Vector2(w, plan.usableWidth + marginExt * 2f) });
                    plan.walkwayRects.Add(new PlazaRectPlan { localCenter = Vector2.zero, size = new Vector2(w * 2.1f, w * 2.1f) });

                    float xQuadW = Mathf.Max(2.2f, halfL - hw - 0.6f);
                    float xQuadD = Mathf.Max(2.2f, halfW - hw - 0.6f);
                    if (xQuadW >= 2.0f && xQuadD >= 2.0f)
                    {
                        float qx = hw + 0.45f + xQuadW * 0.5f;
                        float qz = hw + 0.45f + xQuadD * 0.5f;
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2(-qx,  qz), size = new Vector2(xQuadW, xQuadD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2( qx,  qz), size = new Vector2(xQuadW, xQuadD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2(-qx, -qz), size = new Vector2(xQuadW, xQuadD) });
                        plan.planterRects.Add(new PlazaRectPlan { localCenter = new Vector2( qx, -qz), size = new Vector2(xQuadW, xQuadD) });
                    }
                    plan.strollPointsLocal.Add(new Vector3(0f, 0f, halfW * 0.5f));
                    plan.strollPointsLocal.Add(new Vector3(halfL * 0.5f, 0f, 0f));
                    break;

                case PlazaLayoutArchetype.Corner:
                default:
                    plan.entrances.Add(new PlazaEntrancePlan
                    {
                        anchorId = "Entrance_1",
                        localPosition = new Vector3(halfL, 0f, 0f),
                        localForward = Vector3.right
                    });

                    // Passeio em L ligando +Z e +X por uma esplanada central deslocada
                    float hubX = halfL * 0.15f;
                    float hubZ = halfW * 0.15f;
                    plan.walkwayRects.Add(new PlazaRectPlan { localCenter = new Vector2(hubX, hubZ), size = new Vector2(w * 2.2f, w * 2.2f) });
                    plan.walkwayRects.Add(new PlazaRectPlan
                    {
                        localCenter = new Vector2(hubX, (halfW + marginExt * 0.5f + hubZ) * 0.5f),
                        size = new Vector2(w, halfW + marginExt - hubZ + 0.4f)
                    });
                    plan.walkwayRects.Add(new PlazaRectPlan
                    {
                        localCenter = new Vector2((halfL + marginExt * 0.5f + hubX) * 0.5f, hubZ),
                        size = new Vector2(halfL + marginExt - hubX + 0.4f, w)
                    });

                    // Canteiro focal grande no quadrante (-X, -Z)
                    float focalW = Mathf.Max(2.8f, halfL + hubX - w * 1.15f - 0.5f);
                    float focalD = Mathf.Max(2.8f, halfW + hubZ - w * 1.15f - 0.5f);
                    if (focalW >= 2.2f && focalD >= 2.2f)
                    {
                        plan.planterRects.Add(new PlazaRectPlan
                        {
                            localCenter = new Vector2(-halfL + focalW * 0.5f + 0.35f, -halfW + focalD * 0.5f + 0.35f),
                            size = new Vector2(focalW, focalD)
                        });
                    }
                    // Canteiro menor no canto oposto (-X, +Z)
                    float secW = Mathf.Max(2.2f, halfL + hubX - hw - 0.8f);
                    float secD = Mathf.Max(2.2f, halfW - hubZ - hw - 0.6f);
                    if (secW >= 2.0f && secD >= 2.0f)
                    {
                        plan.planterRects.Add(new PlazaRectPlan
                        {
                            localCenter = new Vector2(-halfL + secW * 0.5f + 0.35f, halfW - secD * 0.5f - 0.35f),
                            size = new Vector2(secW, secD)
                        });
                    }
                    plan.strollPointsLocal.Add(new Vector3(hubX, 0f, hubZ));
                    break;
            }
        }

        private static void PlaceBenches(PlazaBuildPlan plan, PlazaProfile profile, UrbanPropCatalog catalog)
        {
            if (catalog != null && !catalog.TryGetEnabled(UrbanPropCatalog.IdPlazaBench, out _))
            {
                return;
            }

            int minB = profile != null ? Mathf.Clamp(profile.minBenches, 0, 8) : 2;
            int maxB = profile != null ? Mathf.Clamp(profile.maxBenches, minB, 10) : 6;
            float area = plan.usableLength * plan.usableWidth;
            int targetCount = Mathf.Clamp(Mathf.RoundToInt(area / 65f), minB, maxB);
            if (targetCount == 0 || plan.planterRects.Count == 0) return;

            var candidates = new List<(Vector3 pos, float yaw, Vector3 approach)>();

            // Gera candidatos na borda dos canteiros voltados para o centro do passeio / centro da praça
            for (int p = 0; p < plan.planterRects.Count; p++)
            {
                PlazaRectPlan bed = plan.planterRects[p];
                Vector2 c = bed.localCenter;

                // Borda mais próxima do centro (0,0) sobre o eixo Z ou X
                if (bed.size.x >= 2.6f)
                {
                    float signToCenterZ = c.y >= 0f ? -1f : 1f;
                    float zEdge = c.y + signToCenterZ * (bed.size.y * 0.5f + 0.52f);
                    float yaw = signToCenterZ > 0f ? 0f : 180f;
                    Vector3 fwd = new Vector3(0f, 0f, signToCenterZ);
                    candidates.Add((new Vector3(c.x, 0f, zEdge), yaw, new Vector3(c.x, 0f, zEdge) + fwd * 0.9f));
                }

                if (bed.size.y >= 2.6f)
                {
                    float signToCenterX = c.x >= 0f ? -1f : 1f;
                    float xEdge = c.x + signToCenterX * (bed.size.x * 0.5f + 0.52f);
                    float yaw = signToCenterX > 0f ? 90f : -90f;
                    Vector3 fwd = new Vector3(signToCenterX, 0f, 0f);
                    candidates.Add((new Vector3(xEdge, 0f, c.y), yaw, new Vector3(xEdge, 0f, c.y) + fwd * 0.9f));
                }
            }

            for (int i = 0; i < candidates.Count && plan.benches.Count < targetCount; i++)
            {
                var cand = candidates[i];
                if (!IsInsideBounds(cand.pos, plan.usableLength * 0.5f - 0.8f, plan.usableWidth * 0.5f - 0.8f))
                    continue;

                // Não bloquear entradas nem sobrepor outros bancos
                bool nearEntrance = false;
                for (int e = 0; e < plan.entrances.Count; e++)
                {
                    if ((cand.pos - plan.entrances[e].localPosition).sqrMagnitude < 2.4f * 2.4f)
                    {
                        nearEntrance = true;
                        break;
                    }
                }
                if (nearEntrance) continue;

                bool overlapsBench = false;
                for (int b = 0; b < plan.benches.Count; b++)
                {
                    if ((cand.pos - plan.benches[b].localPosition).sqrMagnitude < 2.6f * 2.6f)
                    {
                        overlapsBench = true;
                        break;
                    }
                }
                if (overlapsBench) continue;

                // Garante que o ponto de aproximação (na frente do banco) está sobre uma faixa pavimentada
                if (!IsPointOnAnyWalkway(new Vector2(cand.approach.x, cand.approach.z), plan.walkwayRects, 0.35f))
                    continue;

                plan.benches.Add(new PlazaBenchPlan
                {
                    anchorId = $"Bench_{plan.benches.Count}",
                    localPosition = cand.pos,
                    localYawDegrees = cand.yaw,
                    approachLocalPosition = cand.approach
                });
            }
        }

        private static void PlaceTrees(
            PlazaBuildPlan plan,
            SpecialLotLayout lot,
            PlazaProfile profile,
            UrbanPropCatalog catalog)
        {
            var availableTrees = new List<(string id, float weight, float trunkRadius, float canopySetback)>();
            float w1 = profile != null ? profile.tree01Weight : 0.34f;
            float w2 = profile != null ? profile.tree02Weight : 0.33f;
            float w3 = profile != null ? profile.tree03Weight : 0.33f;

            void TryAdd(string id, float weight)
            {
                if (weight <= 0f) return;
                if (catalog == null)
                {
                    availableTrees.Add((id, weight, 0.5f, 1.4f));
                    return;
                }
                if (catalog.TryGetEnabled(id, out var def))
                {
                    float canopyHalf = Mathf.Max(def.canopyOverhangSize.x, def.canopyOverhangSize.y) * 0.42f;
                    availableTrees.Add((id, weight, 0.5f, Mathf.Clamp(canopyHalf, 1.0f, 2.2f)));
                }
                else if (id == UrbanPropCatalog.IdPlazaTree01)
                {
                    plan.warnings.Add("plaza_tree_01 indisponível/desabilitada; distribuindo variantes válidas.");
                }
            }

            TryAdd(UrbanPropCatalog.IdPlazaTree01, w1);
            TryAdd(UrbanPropCatalog.IdPlazaTree02, w2);
            TryAdd(UrbanPropCatalog.IdPlazaTree03, w3);
            if (availableTrees.Count == 0) return;

            var posRng = new System.Random(lot.localSeed != 0 ? lot.localSeed : 31337);
            var visRng = new System.Random(lot.visualSeed != 0 ? lot.visualSeed : 9001);

            float minSpacing = profile != null ? Mathf.Max(2.2f, profile.minTreeSpacing) : 3.5f;
            float minEntrDist = profile != null ? Mathf.Max(1.5f, profile.minTreeEntranceClearance) : 2.5f;
            float sMin = profile != null ? Mathf.Clamp(profile.treeScaleMin, 0.7f, 1.25f) : 0.92f;
            float sMax = profile != null ? Mathf.Clamp(profile.treeScaleMax, sMin, 1.35f) : 1.08f;

            float lotHalfL = plan.usableLength * 0.5f;
            float lotHalfW = plan.usableWidth * 0.5f;

            for (int p = 0; p < plan.planterRects.Count; p++)
            {
                PlazaRectPlan bed = plan.planterRects[p];
                float padX = Mathf.Min(bed.size.x * 0.35f, 1.25f);
                float padZ = Mathf.Min(bed.size.y * 0.35f, 1.25f);
                float usableBedW = bed.size.x - padX * 2f;
                float usableBedD = bed.size.y - padZ * 2f;
                if (usableBedW < 0.2f || usableBedD < 0.2f) continue;

                int maxAttempts = Mathf.Clamp(Mathf.RoundToInt((bed.size.x * bed.size.y) / 10f) + 2, 2, 8);
                for (int attempt = 0; attempt < maxAttempts; attempt++)
                {
                    float rx = (float)(posRng.NextDouble() - 0.5d) * usableBedW;
                    float rz = (float)(posRng.NextDouble() - 0.5d) * usableBedD;
                    Vector3 candPos = new Vector3(bed.localCenter.x + rx, 0f, bed.localCenter.y + rz);

                    int chosenIdx = UrbanDeterminism.PickWeightedIndex(availableTrees, t => t.weight, visRng);
                    var chosen = availableTrees[Mathf.Clamp(chosenIdx, 0, availableTrees.Count - 1)];

                    // Mantém copa longe da borda externa do lote (sem invadir ruas/prédios vizinhos)
                    if (!IsInsideBounds(candPos, lotHalfL - chosen.canopySetback * 0.65f, lotHalfW - chosen.canopySetback * 0.65f))
                        continue;

                    bool blocked = false;
                    for (int e = 0; e < plan.entrances.Count; e++)
                    {
                        if ((candPos - plan.entrances[e].localPosition).sqrMagnitude < minEntrDist * minEntrDist)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) continue;

                    for (int b = 0; b < plan.benches.Count; b++)
                    {
                        if ((candPos - plan.benches[b].localPosition).sqrMagnitude < 2.2f * 2.2f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) continue;

                    for (int t = 0; t < plan.trees.Count; t++)
                    {
                        if ((candPos - plan.trees[t].localPosition).sqrMagnitude < minSpacing * minSpacing)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) continue;

                    float scale = sMin + (float)visRng.NextDouble() * (sMax - sMin);
                    float yaw = (float)(visRng.NextDouble() * 360.0d);

                    plan.trees.Add(new PlazaTreePlan
                    {
                        propId = chosen.id,
                        localPosition = candPos,
                        localYawDegrees = yaw,
                        uniformScale = scale
                    });
                }
            }
        }

        private static bool IsInsideBounds(Vector3 pos, float halfL, float halfW)
        {
            return Mathf.Abs(pos.x) <= halfL && Mathf.Abs(pos.z) <= halfW;
        }

        private static bool IsPointOnAnyWalkway(Vector2 pt, List<PlazaRectPlan> walkways, float marginAllowance)
        {
            for (int i = 0; i < walkways.Count; i++)
            {
                var r = walkways[i];
                if (Mathf.Abs(pt.x - r.localCenter.x) <= r.size.x * 0.5f + marginAllowance &&
                    Mathf.Abs(pt.y - r.localCenter.y) <= r.size.y * 0.5f + marginAllowance)
                {
                    return true;
                }
            }
            return false;
        }

        private static void BuildPlazaGroundAndPlanters(
            Transform root,
            PlazaBuildPlan plan,
            PlazaProfile profile,
            bool addCollider,
            RuntimeMeshTracker tracker)
        {
            Material walkMat = VisualStyleManager.ResolveMaterialOrFallback(
                profile != null ? profile.walkwayMaterial : null,
                VisualSemanticRole.Sidewalk,
                VisualCategoryIds.Streets);
            Material grassMat = VisualStyleManager.ResolveMaterialOrFallback(
                profile != null ? profile.grassBedMaterial : null,
                VisualSemanticRole.CityTerrain,
                VisualCategoryIds.Streets);
            Material curbMat = VisualStyleManager.ResolveMaterialOrFallback(
                profile != null ? profile.curbMaterial : null,
                VisualSemanticRole.Sidewalk,
                VisualCategoryIds.Streets);

            // Base pavimentada rasa da praça (flush em 0.005m)
            GameObject walkRoot = new GameObject("Walkways");
            walkRoot.transform.SetParent(root, false);
            for (int i = 0; i < plan.walkwayRects.Count; i++)
            {
                var w = plan.walkwayRects[i];
                GameObject seg = new GameObject($"Walkway_{i}");
                seg.transform.SetParent(walkRoot.transform, false);
                seg.transform.localPosition = new Vector3(w.localCenter.x, 0.006f, w.localCenter.y);

                Mesh mesh = CreateBoxTopMesh($"WalkwayMesh_{i}", w.size.x, 0.01f, w.size.y);
                tracker?.TrackMesh(mesh);
                seg.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = seg.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.sharedMaterial = walkMat;

                if (addCollider)
                {
                    BoxCollider bc = seg.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, -0.05f, 0f);
                    bc.size = new Vector3(w.size.x, 0.10f, w.size.y);
                }
            }

            // Canteiros baixos (0.06m, abaixo de agentClimb sem degrau impeditivo)
            GameObject plantersRoot = new GameObject("Planters");
            plantersRoot.transform.SetParent(root, false);
            for (int i = 0; i < plan.planterRects.Count; i++)
            {
                var p = plan.planterRects[i];
                GameObject bed = new GameObject($"Planter_{i}");
                bed.transform.SetParent(plantersRoot.transform, false);
                bed.transform.localPosition = new Vector3(p.localCenter.x, 0.03f, p.localCenter.y);

                Mesh grassMesh = CreateBoxTopMesh($"PlanterGrass_{i}", Mathf.Max(0.5f, p.size.x - 0.24f), 0.06f, Mathf.Max(0.5f, p.size.y - 0.24f));
                tracker?.TrackMesh(grassMesh);
                bed.AddComponent<MeshFilter>().sharedMesh = grassMesh;
                MeshRenderer mr = bed.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.sharedMaterial = grassMat;

                GameObject curb = new GameObject("Curb");
                curb.transform.SetParent(bed.transform, false);
                curb.transform.localPosition = new Vector3(0f, -0.01f, 0f);
                Mesh curbMesh = CreateBoxTopMesh($"PlanterCurb_{i}", p.size.x, 0.04f, p.size.y);
                tracker?.TrackMesh(curbMesh);
                curb.AddComponent<MeshFilter>().sharedMesh = curbMesh;
                MeshRenderer cmr = curb.AddComponent<MeshRenderer>();
                cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cmr.sharedMaterial = curbMat;
            }
        }

        private static void PopulatePlazaAnchorsAndPaths(GameObject root, SpecialLotLayout lot, PlazaBuildPlan plan)
        {
            GameObject anchorsGroup = new GameObject("Anchors");
            anchorsGroup.transform.SetParent(root.transform, false);

            lot.anchors.Clear();
            lot.walkways.Clear();

            AddAnchor(root.transform, anchorsGroup.transform, lot, "Center", "Center", Vector3.zero, Vector3.forward);

            for (int i = 0; i < plan.entrances.Count; i++)
            {
                var e = plan.entrances[i];
                AddAnchor(root.transform, anchorsGroup.transform, lot, e.anchorId, "Entrance", e.localPosition, e.localForward);
                lot.walkways.Add(new PlazaPathSegmentData
                {
                    startWorld = root.transform.TransformPoint(e.localPosition),
                    endWorld = root.transform.TransformPoint(Vector3.zero),
                    width = plan.walkwayWidth
                });
            }

            for (int i = 0; i < plan.strollPointsLocal.Count; i++)
            {
                AddAnchor(root.transform, anchorsGroup.transform, lot, $"Stroll_{i}", "Stroll", plan.strollPointsLocal[i], Vector3.forward);
            }

            for (int i = 0; i < plan.benches.Count; i++)
            {
                var b = plan.benches[i];
                Vector3 fwd = Quaternion.Euler(0f, b.localYawDegrees, 0f) * Vector3.forward;
                AddAnchor(root.transform, anchorsGroup.transform, lot, b.anchorId, "Seat", b.localPosition, fwd);
            }
        }

        private static void AddAnchor(
            Transform lotRoot,
            Transform anchorsGroup,
            SpecialLotLayout lot,
            string anchorName,
            string kind,
            Vector3 localPos,
            Vector3 localForward)
        {
            GameObject go = new GameObject(anchorName);
            go.transform.SetParent(anchorsGroup, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localForward.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(localForward.normalized, Vector3.up)
                : Quaternion.identity;

            lot.anchors.Add(new SpecialLotAnchorData
            {
                anchorId = anchorName,
                kind = kind,
                worldPosition = lotRoot.TransformPoint(localPos),
                worldForward = lotRoot.TransformDirection(localForward).normalized
            });
        }

        private static Mesh CreateBoxTopMesh(string name, float sx, float sy, float sz)
        {
            float hx = sx * 0.5f;
            float hy = sy * 0.5f;
            float hz = sz * 0.5f;
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                // Top
                new Vector3(-hx,  hy, -hz), new Vector3(-hx,  hy,  hz), new Vector3( hx,  hy,  hz), new Vector3( hx,  hy, -hz),
                // North +Z
                new Vector3(-hx, -hy,  hz), new Vector3(-hx,  hy,  hz), new Vector3( hx,  hy,  hz), new Vector3( hx, -hy,  hz),
                // South -Z
                new Vector3( hx, -hy, -hz), new Vector3( hx,  hy, -hz), new Vector3(-hx,  hy, -hz), new Vector3(-hx, -hy, -hz),
                // East +X
                new Vector3( hx, -hy,  hz), new Vector3( hx,  hy,  hz), new Vector3( hx,  hy, -hz), new Vector3( hx, -hy, -hz),
                // West -X
                new Vector3(-hx, -hy, -hz), new Vector3(-hx,  hy, -hz), new Vector3(-hx,  hy,  hz), new Vector3(-hx, -hy,  hz),
            };
            mesh.normals = new[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                Vector3.right, Vector3.right, Vector3.right, Vector3.right,
                Vector3.left, Vector3.left, Vector3.left, Vector3.left
            };
            mesh.triangles = new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 6, 5, 4, 7, 6,
                8, 10, 9, 8, 11, 10,
                12, 14, 13, 12, 15, 14,
                16, 18, 17, 16, 19, 18
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
