using System;
using System.Collections.Generic;
using ScaryParty.City.UrbanProps;
using ScaryParty.VisualStyles;
using UnityEngine;

namespace ScaryParty.City.SpecialLots
{
    public enum CourtFenceSide
    {
        NorthFront = 0, // +Z
        SouthBack  = 1, // -Z
        WestLeft   = 2, // -X
        EastRight  = 3  // +X
    }

    public struct CourtFenceSegmentPlan
    {
        public CourtFenceSide side;
        public int indexOnSide;
        public Vector3 localPosition;
        public float localYawDegrees;
        public bool isEntranceOpening;
        public string propId;
    }

    public struct CourtGoalPlan
    {
        public string anchorId;
        public Vector3 localPosition;
        public float localYawDegrees;
    }

    public class CourtBuildPlan
    {
        public string lotId;
        public float usableLength;
        public float usableWidth;
        public float segmentLength;
        public int segmentsX;
        public int segmentsZ;
        public float externalMargin;
        public List<CourtGoalPlan> goals = new List<CourtGoalPlan>(2);
        public List<CourtFenceSegmentPlan> fenceSegments = new List<CourtFenceSegmentPlan>();
        public List<Vector3> entranceLocalPositions = new List<Vector3>();
        public List<Vector3> entranceLocalForwards = new List<Vector3>();
    }

    /// <summary>
    /// Montador procedural de quadras esportivas:
    /// separa cálculo lógico determinístico (CourtBuildPlan) da instanciação de cena.
    /// </summary>
    public static class CourtAssembler
    {
        public static CourtBuildPlan ComputeCourtPlan(
            SpecialLotLayout lot,
            CourtProfile profile,
            UrbanPropCatalog catalog)
        {
            var plan = new CourtBuildPlan();
            if (lot == null) return plan;

            float segLen = profile != null ? Mathf.Max(1.0f, profile.fenceSegmentLength) : 2.0f;
            int segX = Mathf.Max(5, Mathf.RoundToInt(lot.usableSize.x / segLen));
            int segZ = Mathf.Max(4, Mathf.RoundToInt(lot.usableSize.y / segLen));

            plan.lotId = lot.lotId;
            plan.segmentLength = segLen;
            plan.segmentsX = segX;
            plan.segmentsZ = segZ;
            plan.usableLength = segX * segLen;
            plan.usableWidth = segZ * segLen;
            plan.externalMargin = Mathf.Max(0.8f, lot.externalMargin);

            float halfL = plan.usableLength * 0.5f;
            float halfW = plan.usableWidth * 0.5f;

            // Gols centralizados nas duas extremidades curtas (X = -halfL e +halfL), voltados para dentro.
            // gol.fbx tem ~1.54m de profundidade (metade 0.77m); recuar 0.86m da grade garante 0 clipping.
            float goalDepthInset = Mathf.Min(halfL * 0.25f, profile != null ? Mathf.Max(0.86f, profile.goalDepthReserve * 0.54f) : 0.88f);
            plan.goals.Add(new CourtGoalPlan
            {
                anchorId = "GoalA",
                localPosition = new Vector3(-halfL + goalDepthInset, 0f, 0f),
                localYawDegrees = 90f
            });
            plan.goals.Add(new CourtGoalPlan
            {
                anchorId = "GoalB",
                localPosition = new Vector3(halfL - goalDepthInset, 0f, 0f),
                localYawDegrees = -90f
            });

            // Determina quais segmentos nos lados longos (+Z / -Z) serão aberturas de entrada (nunca nas esquinas)
            int targetEntrances = Mathf.Clamp(lot.targetEntrances, 1, 2);
            var frontOpenIndices = new HashSet<int>();
            var backOpenIndices = new HashSet<int>();

            int midX = segX / 2;
            if (targetEntrances == 1)
            {
                frontOpenIndices.Add(Mathf.Clamp(midX, 1, segX - 2));
            }
            else
            {
                if (segX >= 12)
                {
                    frontOpenIndices.Add(Mathf.Clamp(segX / 4, 1, segX - 2));
                    frontOpenIndices.Add(Mathf.Clamp(segX - 1 - (segX / 4), 1, segX - 2));
                }
                else
                {
                    frontOpenIndices.Add(Mathf.Clamp(midX, 1, segX - 2));
                    backOpenIndices.Add(Mathf.Clamp(midX, 1, segX - 2));
                }
            }

            // Stream visual independente para variar grades furadas sem alterar layout nem RNG principal
            var visualRng = new System.Random(lot.visualSeed != 0 ? lot.visualSeed : 7919);

            // Lado Norte / Frente (+Z)
            for (int i = 0; i < segX; i++)
            {
                float x = -halfL + (i + 0.5f) * segLen;
                bool isOpen = frontOpenIndices.Contains(i);
                Vector3 pos = new Vector3(x, 0f, halfW);
                plan.fenceSegments.Add(new CourtFenceSegmentPlan
                {
                    side = CourtFenceSide.NorthFront,
                    indexOnSide = i,
                    localPosition = pos,
                    localYawDegrees = 0f,
                    isEntranceOpening = isOpen,
                    propId = isOpen ? string.Empty : PickFencePropId(profile, catalog, visualRng)
                });

                if (isOpen)
                {
                    plan.entranceLocalPositions.Add(pos);
                    plan.entranceLocalForwards.Add(Vector3.forward);
                }
            }

            // Lado Sul / Fundos (-Z)
            for (int i = 0; i < segX; i++)
            {
                float x = -halfL + (i + 0.5f) * segLen;
                bool isOpen = backOpenIndices.Contains(i);
                Vector3 pos = new Vector3(x, 0f, -halfW);
                plan.fenceSegments.Add(new CourtFenceSegmentPlan
                {
                    side = CourtFenceSide.SouthBack,
                    indexOnSide = i,
                    localPosition = pos,
                    localYawDegrees = 180f,
                    isEntranceOpening = isOpen,
                    propId = isOpen ? string.Empty : PickFencePropId(profile, catalog, visualRng)
                });

                if (isOpen)
                {
                    plan.entranceLocalPositions.Add(pos);
                    plan.entranceLocalForwards.Add(Vector3.back);
                }
            }

            // Lado Oeste (-X, atrás do GoalA) — sempre contínuo, sem abertura coincidindo com gol
            for (int j = 0; j < segZ; j++)
            {
                float z = -halfW + (j + 0.5f) * segLen;
                plan.fenceSegments.Add(new CourtFenceSegmentPlan
                {
                    side = CourtFenceSide.WestLeft,
                    indexOnSide = j,
                    localPosition = new Vector3(-halfL, 0f, z),
                    localYawDegrees = 90f,
                    isEntranceOpening = false,
                    propId = PickFencePropId(profile, catalog, visualRng)
                });
            }

            // Lado Leste (+X, atrás do GoalB) — sempre contínuo, sem abertura coincidindo com gol
            for (int j = 0; j < segZ; j++)
            {
                float z = -halfW + (j + 0.5f) * segLen;
                plan.fenceSegments.Add(new CourtFenceSegmentPlan
                {
                    side = CourtFenceSide.EastRight,
                    indexOnSide = j,
                    localPosition = new Vector3(halfL, 0f, z),
                    localYawDegrees = -90f,
                    isEntranceOpening = false,
                    propId = PickFencePropId(profile, catalog, visualRng)
                });
            }

            return plan;
        }

        public static GameObject AssembleCourt(
            SpecialLotLayout lot,
            CityConfig config,
            float groundY,
            Transform parent)
        {
            if (lot == null) return null;

            CourtProfile profile = config != null ? config.courtProfile : null;
            UrbanPropCatalog catalog = config != null ? config.urbanCatalog : null;
            CourtBuildPlan plan = ComputeCourtPlan(lot, profile, catalog);

            GameObject root = new GameObject(string.IsNullOrWhiteSpace(lot.lotId) ? $"Court_{lot.blockIndex}" : lot.lotId);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(lot.worldCenter.x, groundY, lot.worldCenter.z);
            root.transform.rotation = Quaternion.Euler(0f, lot.yawDegrees, 0f);
            root.transform.localScale = Vector3.one;

            RuntimeMeshTracker meshTracker = root.AddComponent<RuntimeMeshTracker>();

            // 1. Piso esportivo + demarcações (sem colisor duplicado quando UnifiedRoadMesher já cobre o quarteirão)
            bool needFloorCollider = config == null || !config.fillBlockGroundInRoadMesh;
            BuildCourtFloorAndLines(root.transform, plan, profile, needFloorCollider, meshTracker);

            // 2. Gols opostos
            GameObject goalsGroup = new GameObject("Goals");
            goalsGroup.transform.SetParent(root.transform, false);
            UrbanPropDefinition goalDef = catalog != null ? catalog.GetById(UrbanPropCatalog.IdCourtGoal) : null;
            if (goalDef != null && goalDef.enabled && goalDef.HasValidVisualSource())
            {
                for (int i = 0; i < plan.goals.Count; i++)
                {
                    CourtGoalPlan g = plan.goals[i];
                    GameObject goalObj = UrbanPrefabRuntimeFactory.InstantiateProp(
                        goalDef, Vector3.zero, Quaternion.identity, goalsGroup.transform);
                    if (goalObj != null)
                    {
                        goalObj.name = g.anchorId;
                        goalObj.transform.localPosition = g.localPosition;
                        goalObj.transform.localRotation = Quaternion.Euler(0f, g.localYawDegrees, 0f);
                    }
                }
            }

            // 3. Perímetro de grades (2m por módulo) + faixas de aproximação nas entradas
            GameObject fencesGroup = new GameObject("PerimeterFences");
            fencesGroup.transform.SetParent(root.transform, false);
            GameObject approachesGroup = new GameObject("ApproachPads");
            approachesGroup.transform.SetParent(root.transform, false);

            for (int i = 0; i < plan.fenceSegments.Count; i++)
            {
                CourtFenceSegmentPlan seg = plan.fenceSegments[i];
                if (seg.isEntranceOpening)
                {
                    BuildApproachPad(approachesGroup.transform, seg, plan.segmentLength, plan.externalMargin, profile, needFloorCollider, meshTracker);
                    continue;
                }

                UrbanPropDefinition fenceDef = catalog != null ? catalog.GetById(seg.propId) : null;
                if (fenceDef == null || !fenceDef.enabled || !fenceDef.HasValidVisualSource())
                {
                    fenceDef = catalog != null ? catalog.GetById(UrbanPropCatalog.IdCourtFenceSolid) : null;
                }

                if (fenceDef != null && fenceDef.enabled && fenceDef.HasValidVisualSource())
                {
                    GameObject segObj = UrbanPrefabRuntimeFactory.InstantiateProp(
                        fenceDef, Vector3.zero, Quaternion.identity, fencesGroup.transform);
                    if (segObj != null)
                    {
                        segObj.name = $"Fence_{seg.side}_{seg.indexOnSide}";
                        segObj.transform.localPosition = seg.localPosition;
                        segObj.transform.localRotation = Quaternion.Euler(0f, seg.localYawDegrees, 0f);
                    }
                }
            }

            // 4. Anchors semânticos e atualização de CityData/SpecialLotLayout
            PopulateCourtAnchors(root, lot, plan);
            return root;
        }

        private static string PickFencePropId(CourtProfile profile, UrbanPropCatalog catalog, System.Random rng)
        {
            if (catalog == null) return UrbanPropCatalog.IdCourtFenceSolid;

            float wSolid = profile != null ? Mathf.Max(0f, profile.solidFenceWeight) : 0.78f;
            float wH1 = (profile != null ? Mathf.Max(0f, profile.hole1FenceWeight) : 0.11f);
            float wH2 = (profile != null ? Mathf.Max(0f, profile.hole2FenceWeight) : 0.11f);

            if (!catalog.TryGetEnabled(UrbanPropCatalog.IdCourtFenceHole01, out _)) wH1 = 0f;
            if (!catalog.TryGetEnabled(UrbanPropCatalog.IdCourtFenceHole02, out _)) wH2 = 0f;
            if (!catalog.TryGetEnabled(UrbanPropCatalog.IdCourtFenceSolid, out _)) wSolid = 0f;

            float total = wSolid + wH1 + wH2;
            if (total <= 0.0001f) return UrbanPropCatalog.IdCourtFenceSolid;

            double r = rng.NextDouble() * total;
            if (r < wSolid) return UrbanPropCatalog.IdCourtFenceSolid;
            if (r < wSolid + wH1) return UrbanPropCatalog.IdCourtFenceHole01;
            return UrbanPropCatalog.IdCourtFenceHole02;
        }

        private static void BuildCourtFloorAndLines(
            Transform root,
            CourtBuildPlan plan,
            CourtProfile profile,
            bool addCollider,
            RuntimeMeshTracker tracker)
        {
            float halfL = plan.usableLength * 0.5f;
            float halfW = plan.usableWidth * 0.5f;

            // Piso esportivo em localY = 0.008f
            GameObject floorObj = new GameObject("CourtSurface");
            floorObj.transform.SetParent(root, false);
            floorObj.transform.localPosition = new Vector3(0f, 0.008f, 0f);

            Mesh floorMesh = CreateQuadMesh("CourtSurfaceMesh", plan.usableLength, plan.usableWidth);
            tracker?.TrackMesh(floorMesh);
            floorObj.AddComponent<MeshFilter>().sharedMesh = floorMesh;
            MeshRenderer floorRend = floorObj.AddComponent<MeshRenderer>();
            floorRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            floorRend.sharedMaterial = VisualStyleManager.ResolveMaterialOrFallback(
                profile != null ? profile.courtSurfaceMaterial : null,
                VisualSemanticRole.Sidewalk,
                VisualCategoryIds.Streets);

            if (addCollider)
            {
                BoxCollider col = floorObj.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, -0.05f, 0f);
                col.size = new Vector3(plan.usableLength, 0.10f, plan.usableWidth);
            }

            // Linhas esportivas em localY = 0.015f (sem z-fighting)
            GameObject linesObj = new GameObject("CourtLines");
            linesObj.transform.SetParent(root, false);
            linesObj.transform.localPosition = new Vector3(0f, 0.015f, 0f);

            Mesh lineMesh = CreateCourtLinesMesh(halfL - 0.45f, halfW - 0.45f, 0.12f);
            tracker?.TrackMesh(lineMesh);
            linesObj.AddComponent<MeshFilter>().sharedMesh = lineMesh;
            MeshRenderer lineRend = linesObj.AddComponent<MeshRenderer>();
            lineRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRend.sharedMaterial = VisualStyleManager.ResolveMaterialOrFallback(
                profile != null ? profile.courtLineMaterial : null,
                VisualSemanticRole.RoadWhite,
                VisualCategoryIds.Streets);
        }

        private static void BuildApproachPad(
            Transform parent,
            CourtFenceSegmentPlan seg,
            float width,
            float margin,
            CourtProfile profile,
            bool addCollider,
            RuntimeMeshTracker tracker)
        {
            float padDepth = Mathf.Max(0.8f, margin);
            GameObject pad = new GameObject($"ApproachPad_{seg.side}_{seg.indexOnSide}");
            pad.transform.SetParent(parent, false);
            Vector3 outward = Quaternion.Euler(0f, seg.localYawDegrees, 0f) * Vector3.forward;
            pad.transform.localPosition = seg.localPosition + outward * (padDepth * 0.5f) + new Vector3(0f, 0.006f, 0f);
            pad.transform.localRotation = Quaternion.Euler(0f, seg.localYawDegrees, 0f);

            Mesh mesh = CreateQuadMesh("ApproachPadMesh", width, padDepth);
            tracker?.TrackMesh(mesh);
            pad.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer rend = pad.AddComponent<MeshRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.sharedMaterial = VisualStyleManager.ResolveMaterialOrFallback(
                profile != null ? profile.approachPadMaterial : null,
                VisualSemanticRole.Sidewalk,
                VisualCategoryIds.Streets);

            if (addCollider)
            {
                BoxCollider col = pad.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, -0.05f, 0f);
                col.size = new Vector3(width, 0.10f, padDepth);
            }
        }

        private static void PopulateCourtAnchors(GameObject root, SpecialLotLayout lot, CourtBuildPlan plan)
        {
            GameObject anchorsGroup = new GameObject("Anchors");
            anchorsGroup.transform.SetParent(root.transform, false);

            lot.anchors.Clear();

            AddAnchor(root.transform, anchorsGroup.transform, lot, "Center", "Center", Vector3.zero, Vector3.forward);
            for (int i = 0; i < plan.goals.Count; i++)
            {
                Vector3 fwd = Quaternion.Euler(0f, plan.goals[i].localYawDegrees, 0f) * Vector3.forward;
                AddAnchor(root.transform, anchorsGroup.transform, lot, plan.goals[i].anchorId, "Goal", plan.goals[i].localPosition, fwd);
            }

            for (int i = 0; i < plan.entranceLocalPositions.Count; i++)
            {
                Vector3 pos = plan.entranceLocalPositions[i];
                Vector3 fwd = plan.entranceLocalForwards[i];
                AddAnchor(root.transform, anchorsGroup.transform, lot, $"Entrance_{i}", "Entrance", pos, fwd);
                AddAnchor(root.transform, anchorsGroup.transform, lot, $"Approach_{i}", "Approach", pos + fwd * (plan.externalMargin * 0.75f + 0.6f), fwd);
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

        private static Mesh CreateQuadMesh(string name, float sizeX, float sizeZ)
        {
            float hx = sizeX * 0.5f;
            float hz = sizeZ * 0.5f;
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3( hx, 0f,  hz),
                new Vector3( hx, 0f, -hz)
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateCourtLinesMesh(float halfL, float halfW, float lineW)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            void AddRect(float cx, float cz, float w, float d)
            {
                int b = verts.Count;
                float hx = w * 0.5f;
                float hz = d * 0.5f;
                verts.Add(new Vector3(cx - hx, 0f, cz - hz));
                verts.Add(new Vector3(cx - hx, 0f, cz + hz));
                verts.Add(new Vector3(cx + hx, 0f, cz + hz));
                verts.Add(new Vector3(cx + hx, 0f, cz - hz));
                for (int k = 0; k < 4; k++) norms.Add(Vector3.up);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            // Contorno externo + linha central
            AddRect(0f,  halfW, halfL * 2f + lineW, lineW);
            AddRect(0f, -halfW, halfL * 2f + lineW, lineW);
            AddRect(-halfL, 0f, lineW, halfW * 2f);
            AddRect( halfL, 0f, lineW, halfW * 2f);
            AddRect(0f,     0f, lineW, halfW * 2f);

            // Áreas dos dois gols
            float boxDepth = Mathf.Min(3.2f, halfL * 0.35f);
            float boxHalfW = Mathf.Min(3.0f, halfW * 0.62f);
            AddRect(-halfL + boxDepth * 0.5f,  boxHalfW, boxDepth, lineW);
            AddRect(-halfL + boxDepth * 0.5f, -boxHalfW, boxDepth, lineW);
            AddRect(-halfL + boxDepth,         0f,       lineW,    boxHalfW * 2f);
            AddRect( halfL - boxDepth * 0.5f,  boxHalfW, boxDepth, lineW);
            AddRect( halfL - boxDepth * 0.5f, -boxHalfW, boxDepth, lineW);
            AddRect( halfL - boxDepth,         0f,       lineW,    boxHalfW * 2f);

            // Círculo central octogonal/16 lados
            const int segs = 16;
            float rOuter = Mathf.Min(2.4f, halfW * 0.38f);
            float rInner = Mathf.Max(0.2f, rOuter - lineW);
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                int b = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * rInner, 0f, Mathf.Sin(a0) * rInner));
                verts.Add(new Vector3(Mathf.Cos(a0) * rOuter, 0f, Mathf.Sin(a0) * rOuter));
                verts.Add(new Vector3(Mathf.Cos(a1) * rOuter, 0f, Mathf.Sin(a1) * rOuter));
                verts.Add(new Vector3(Mathf.Cos(a1) * rInner, 0f, Mathf.Sin(a1) * rInner));
                for (int k = 0; k < 4; k++) norms.Add(Vector3.up);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            var mesh = new Mesh { name = "CourtLinesMesh" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
