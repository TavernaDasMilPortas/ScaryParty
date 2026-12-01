using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.Modular;
using ScaryParty.VisualStyles;

namespace ScaryParty.City.Structures
{
    public static class CityStructureAssembler
    {
        public static GameObject Build(CityStructurePreset preset, CityModuleCatalog fallback, Transform parent, Vector3 position, Quaternion rotation, int seed, string id, int block, bool placeholders)
        {
            return Build(preset, fallback, parent, position, rotation, seed, id, block, placeholders, null);
        }

        public static GameObject Build(CityStructurePreset preset, CityModuleCatalog fallback, Transform parent, Vector3 position, Quaternion rotation, int seed, string id, int block, bool placeholders, BuildingLayout targetLayout)
        {
            bool effectivePlaceholders = placeholders || preset.allowOwnPlaceholders;
            if (!preset.Validate(effectivePlaceholders, out string reason)) throw new ArgumentException(reason);

            Vector2 effectiveLotSize = ResolveEffectiveLotSize(preset, targetLayout);
            int effectiveFloors = ResolveEffectiveFloors(preset, targetLayout, seed, id);

            var root = new GameObject(preset.displayName);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);
            var marker = root.AddComponent<CityStructureInstance>();
            marker.preset = preset;
            marker.instanceId = id;

            try
            {
                CityBuilding building = null;
                Color? buildingBaseColor = null;
                bool hasSolidWallSlot = false;
                float solidWallLocalX = 0f;
                float doorLocalX = preset.entrance.x;
                bool hasDoorLocalX = false;

                if (preset.assembly == CityStructureAssembly.Kit12 || preset.assembly == CityStructureAssembly.Hybrid)
                {
                    var catalog = preset.modularCatalog != null ? preset.modularCatalog : fallback;
                    if (catalog == null) throw new ArgumentException("Catálogo das 12 peças ausente.");

                    int widthModules = Mathf.FloorToInt(effectiveLotSize.x / 2f);
                    int depthModules = Mathf.FloorToInt((effectiveLotSize.y - preset.frontRecess) / 2f);
                    if (widthModules < 2 || depthModules < 2) throw new ArgumentException("Base modular menor que 4m.");

                    var layout = ModularBuildingAssembler.CreateProceduralLayout(
                        widthModules,
                        depthModules,
                        effectiveFloors,
                        preset.modularProfile,
                        position - rotation * Vector3.forward * preset.frontRecess,
                        rotation,
                        seed,
                        id,
                        block);

                    ApplyGroundFacadePolicy(layout, preset, seed, out hasSolidWallSlot, out solidWallLocalX, out doorLocalX);
                    hasDoorLocalX = true;
                    buildingBaseColor = layout.buildingColor;

                    ModularBuildingAssembler.AssembleBuilding(layout, catalog, root.transform, configureBuilding: false);
                }

                var rng = new System.Random(CityStructurePlacement.StableSeed(id + "_parts", seed));
                var placedFrontSpots = new List<(Vector2 pos, float radius)>();
                var spawnedPartObjects = new List<(CityStructurePart part, GameObject go, bool enforceBounds)>();

                // 1. Primeiro posiciona peças manuais e ancoradas na parede lisa (ex.: bilheteria)
                foreach (var part in preset.parts)
                {
                    if (part == null || part.piece == null || !part.piece.CanUse(effectivePlaceholders)) continue;
                    if (part.placementMode == CityStructurePartPlacementMode.FrontStripRepeatable) continue;

                    var go = CityPieceAssembler.Build(part.piece, root.transform, effectivePlaceholders, part.materialOverrides);
                    var dynamic = go.GetComponent<CityDynamicProp>();
                    if (dynamic != null) dynamic.stableId = id + "/" + part.id;
                    go.name = part.id;
                    go.transform.localEulerAngles = part.rotation;
                    go.transform.localScale = Vector3.one * part.scale;

                    if (part.placementMode == CityStructurePartPlacementMode.SnapToFrontSolidWall && hasSolidWallSlot)
                    {
                        go.transform.localPosition = new Vector3(solidWallLocalX, part.position.y, -preset.frontRecess);
                        if (ScaryParty.City.UrbanProps.UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(root.transform, go, out var b))
                        {
                            // Encosta o fundo da peça (bounds.min.z) diretamente na face frontal da parede lisa (-frontRecess)
                            float targetZ = -preset.frontRecess + 0.02f;
                            float dz = targetZ - b.min.z;
                            float dx = solidWallLocalX - b.center.x;
                            go.transform.localPosition += new Vector3(dx, 0f, dz);
                            placedFrontSpots.Add((new Vector2(solidWallLocalX, b.center.z + dz), Mathf.Max(0.75f, Mathf.Max(b.extents.x, b.extents.z) + 0.25f)));
                        }
                        else
                        {
                            float halfZ = Mathf.Max(0.25f, part.piece.referenceSize.z * 0.5f * part.scale);
                            go.transform.localPosition = new Vector3(solidWallLocalX, part.position.y, -preset.frontRecess + halfZ + 0.02f);
                            placedFrontSpots.Add((new Vector2(solidWallLocalX, go.transform.localPosition.z), 1.0f));
                        }
                    }
                    else
                    {
                        go.transform.localPosition = part.position;
                        if (part.position.z > -preset.frontRecess - 0.1f)
                        {
                            float r = Mathf.Max(0.45f, Mathf.Max(part.piece.referenceSize.x, part.piece.referenceSize.z) * 0.5f * part.scale + 0.15f);
                            placedFrontSpots.Add((new Vector2(part.position.x, part.position.z), r));
                        }
                    }

                    if (part.inheritBuildingPalette && buildingBaseColor.HasValue)
                    {
                        ApplyBuildingPaletteToPart(go, buildingBaseColor.Value);
                    }

                    spawnedPartObjects.Add((part, go, part.placementMode == CityStructurePartPlacementMode.Manual && !preset.adaptToLot));
                }

                // 2. Distribui peças repetíveis na faixa frontal (vasos, pneus, caixotes, caixas, cones, mesas)
                foreach (var part in preset.parts)
                {
                    if (part == null || part.piece == null || !part.piece.CanUse(effectivePlaceholders)) continue;
                    if (part.placementMode != CityStructurePartPlacementMode.FrontStripRepeatable) continue;

                    PlaceRepeatableFrontParts(
                        preset,
                        part,
                        root.transform,
                        effectiveLotSize,
                        effectivePlaceholders,
                        id,
                        hasDoorLocalX,
                        doorLocalX,
                        hasSolidWallSlot,
                        solidWallLocalX,
                        buildingBaseColor,
                        rng,
                        placedFrontSpots,
                        spawnedPartObjects);
                }

                // 3. Valida bounds apenas para peças manuais em lotes fixos (mantendo compatibilidade com testes de envelope)
                foreach (var entry in spawnedPartObjects)
                {
                    if (!entry.enforceBounds || entry.go == null) continue;
                    var child = entry.go.transform;
                    if (ScaryParty.City.UrbanProps.UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(root.transform, child.gameObject, out var bounds) &&
                        (bounds.min.x < -effectiveLotSize.x / 2 - .05f || bounds.max.x > effectiveLotSize.x / 2 + .05f || bounds.min.z < -effectiveLotSize.y - .05f || bounds.max.z > .05f))
                        throw new ArgumentException("Peça fora do lote reservado: " + entry.part.id);

                    foreach (var collider in child.GetComponentsInChildren<Collider>())
                    {
                        Bounds local;
                        if (collider is BoxCollider box) local = new Bounds(box.center, box.size);
                        else if (collider is CapsuleCollider capsule) local = new Bounds(capsule.center, new Vector3(capsule.radius * 2, capsule.height, capsule.radius * 2));
                        else continue;
                        for (int i = 0; i < 8; i++)
                        {
                            var point = root.transform.InverseTransformPoint(collider.transform.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                            if (Mathf.Abs(point.x) > effectiveLotSize.x * .5f + .05f || point.z > .05f || point.z < -effectiveLotSize.y - .05f)
                                throw new ArgumentException("Colisor fora do lote: " + entry.part.id);
                        }
                    }
                }

                if (preset.kind == CityStructureKind.Building)
                {
                    if (building == null) building = root.AddComponent<CityBuilding>();
                    building.buildingId = id;
                    building.blockId = block;
                    building.footprint = effectiveLotSize;
                    building.floorCount = effectiveFloors;
                    building.canHaveDeliveryPoint = preset.deliveries;
                    building.canAdmitPedestrians = false;
                    Vector3 effectiveEntrance = hasDoorLocalX
                        ? new Vector3(doorLocalX, 0f, -preset.frontRecess)
                        : preset.entrance;
                    Vector3 effectiveDelivery = hasDoorLocalX
                        ? new Vector3(doorLocalX, 0f, Mathf.Min(0.4f, -preset.frontRecess + 0.8f))
                        : preset.delivery;
                    building.entrancePosition = root.transform.TransformPoint(effectiveEntrance);
                    building.entranceDirection = root.transform.forward;
                    building.EnsurePortal();
                    building.deliveryAnchor.position = root.transform.TransformPoint(effectiveDelivery);
                }
                return root;
            }
            catch { CityPieceAssembler.Remove(root); throw; }
        }

        public static bool Fits(CityStructurePreset p, BuildingLayout layout)
        {
            if (p == null || layout == null) return false;
            return p.lotSize.x <= layout.WidthMeters + 0.001f && p.lotSize.y <= layout.DepthMeters + 0.001f;
        }

        private static Vector2 ResolveEffectiveLotSize(CityStructurePreset preset, BuildingLayout targetLayout)
        {
            if (!preset.adaptToLot || targetLayout == null)
                return preset.lotSize;

            float w = Mathf.Max(preset.lotSize.x, targetLayout.WidthMeters);
            float d = Mathf.Max(preset.lotSize.y, targetLayout.DepthMeters);
            // Garante múltiplos de 2m para alinhar com os módulos do kit
            w = Mathf.Floor(w * 0.5f) * 2f;
            d = Mathf.Floor(d * 0.5f) * 2f;
            return new Vector2(Mathf.Max(preset.lotSize.x, w), Mathf.Max(preset.lotSize.y, d));
        }

        private static int ResolveEffectiveFloors(CityStructurePreset preset, BuildingLayout targetLayout, int seed, string id)
        {
            if (!preset.adaptToLot)
                return Mathf.Clamp(preset.floors, 1, 10);

            int minF = Mathf.Clamp(preset.minFloors, 1, 10);
            int maxF = Mathf.Clamp(Mathf.Max(minF, preset.maxFloors), minF, 10);

            if (targetLayout != null && targetLayout.floorCount > 0)
                return Mathf.Clamp(targetLayout.floorCount, minF, maxF);

            var rng = new System.Random(CityStructurePlacement.StableSeed(id + "_floors", seed));
            return rng.Next(minF, maxF + 1);
        }

        private static void ApplyGroundFacadePolicy(
            BuildingLayout layout,
            CityStructurePreset preset,
            int seed,
            out bool hasSolidWallSlot,
            out float solidWallLocalX,
            out float doorLocalX)
        {
            hasSolidWallSlot = false;
            solidWallLocalX = 0f;
            doorLocalX = preset.entrance.x;

            if (layout == null || layout.floors == null || layout.floors.Count == 0)
                return;

            bool hasCustomPolicy = preset.requireShopfront ||
                                   preset.awningMode != CityStructureAwningMode.None ||
                                   preset.reserveSolidWallForAttachment ||
                                   preset.preferGarage ||
                                   preset.preferDoubleDoor;
            if (!hasCustomPolicy)
                return;

            var f0 = layout.floors[0];
            int widthModules = layout.widthModules;
            float halfW = layout.WidthMeters * 0.5f;
            var rng = new System.Random(CityStructurePlacement.StableSeed(layout.buildingId + "_facade", seed));

            bool[] occupied = new bool[widthModules];
            CityModuleId[] slotModules = new CityModuleId[widthModules];
            int[] slotSpans = new int[widthModules];
            bool[] slotAwnings = new bool[widthModules];

            // 1. Porta de entrada (J se preferDoubleDoor e sobrarem slots para vitrine/parede lisa; senão C)
            int minExtraSlots = (preset.reserveSolidWallForAttachment ? 1 : 0) + (preset.requireShopfront ? 1 : 0);
            bool useDoubleDoor = preset.preferDoubleDoor && widthModules >= 2 + minExtraSlots;
            CityModuleId doorModule = useDoubleDoor ? CityModuleId.J : CityModuleId.C;
            int doorSpan = useDoubleDoor ? 2 : 1;

            // Posiciona a porta de forma determinística
            int doorSlot = rng.Next(0, Mathf.Max(1, widthModules - doorSpan + 1));
            for (int k = 0; k < doorSpan; k++) occupied[doorSlot + k] = true;
            slotModules[doorSlot] = doorModule;
            slotSpans[doorSlot] = doorSpan;
            slotAwnings[doorSlot] = !useDoubleDoor && preset.awningMode == CityStructureAwningMode.OverShopfrontsAndDoors;
            doorLocalX = -halfW + (doorSlot * 2f) + (doorSpan * 1f);

            // 2. Slot reservado de parede lisa (A) — ex.: Bilheteria do Cinema (preferencialmente ao lado da porta)
            int solidSlot = -1;
            if (preset.reserveSolidWallForAttachment)
            {
                var adjacent = new List<int>();
                if (doorSlot - 1 >= 0 && !occupied[doorSlot - 1]) adjacent.Add(doorSlot - 1);
                if (doorSlot + doorSpan < widthModules && !occupied[doorSlot + doorSpan]) adjacent.Add(doorSlot + doorSpan);

                if (adjacent.Count > 0)
                {
                    solidSlot = adjacent[rng.Next(adjacent.Count)];
                }
                else
                {
                    for (int s = 0; s < widthModules; s++)
                    {
                        if (!occupied[s]) { solidSlot = s; break; }
                    }
                }

                if (solidSlot >= 0)
                {
                    occupied[solidSlot] = true;
                    slotModules[solidSlot] = CityModuleId.A;
                    slotSpans[solidSlot] = 1;
                    slotAwnings[solidSlot] = false; // Sem toldo acima da bilheteria para não colidir
                    hasSolidWallSlot = true;
                    solidWallLocalX = -halfW + (solidSlot * 2f) + 1f;
                }
            }

            // 3. Garagem (I = 2 slots) para Oficina quando houver largura suficiente e sobrar slot de vitrine
            if (preset.preferGarage && widthModules >= 4)
            {
                int freeCount = 0;
                for (int s = 0; s < widthModules; s++) if (!occupied[s]) freeCount++;
                int requiredRemainingForShopfront = preset.requireShopfront ? 1 : 0;

                if (freeCount >= 2 + requiredRemainingForShopfront)
                {
                    var validGarage = new List<int>();
                    for (int s = 0; s <= widthModules - 2; s++)
                    {
                        if (!occupied[s] && !occupied[s + 1]) validGarage.Add(s);
                    }
                    if (validGarage.Count > 0)
                    {
                        int gSlot = validGarage[rng.Next(validGarage.Count)];
                        occupied[gSlot] = true;
                        occupied[gSlot + 1] = true;
                        slotModules[gSlot] = CityModuleId.I;
                        slotSpans[gSlot] = 2;
                        slotAwnings[gSlot] = false;
                    }
                }
            }

            // 4. Demais slots livres: vitrine (D) + toldo (K) quando aplicável
            for (int s = 0; s < widthModules; s++)
            {
                if (occupied[s]) continue;
                occupied[s] = true;
                slotSpans[s] = 1;

                if (preset.requireShopfront)
                {
                    slotModules[s] = CityModuleId.D;
                    slotAwnings[s] = preset.awningMode == CityStructureAwningMode.OverShopfronts ||
                                     preset.awningMode == CityStructureAwningMode.OverShopfrontsAndDoors;
                }
                else
                {
                    slotModules[s] = rng.NextDouble() < 0.5 ? CityModuleId.B : CityModuleId.A;
                    slotAwnings[s] = false;
                }
            }

            // Reconstrói as listas de f0.frontModules e f0.frontAwnings respeitando spans
            f0.frontModules.Clear();
            f0.frontAwnings.Clear();
            int cursor = 0;
            while (cursor < widthModules)
            {
                int span = Mathf.Max(1, slotSpans[cursor]);
                f0.frontModules.Add(slotModules[cursor]);
                f0.frontAwnings.Add(slotAwnings[cursor]);
                cursor += span;
            }
        }

        private static void PlaceRepeatableFrontParts(
            CityStructurePreset preset,
            CityStructurePart part,
            Transform root,
            Vector2 effectiveLotSize,
            bool effectivePlaceholders,
            string buildingId,
            bool hasDoorLocalX,
            float doorLocalX,
            bool hasSolidWallSlot,
            float solidWallLocalX,
            Color? buildingBaseColor,
            System.Random rng,
            List<(Vector2 pos, float radius)> placedFrontSpots,
            List<(CityStructurePart part, GameObject go, bool enforceBounds)> spawnedPartObjects)
        {
            float halfW = effectiveLotSize.x * 0.5f;
            float pieceRadius = Mathf.Max(0.35f, Mathf.Max(part.piece.referenceSize.x, part.piece.referenceSize.z) * 0.5f * part.scale);
            float marginX = Mathf.Min(halfW - 0.25f, pieceRadius + 0.35f);
            float minX = -halfW + marginX;
            float maxX = halfW - marginX;
            if (maxX < minX) return;

            float baseZ = preset.frontRecess > 0.3f
                ? -Mathf.Clamp(preset.frontRecess * 0.5f, pieceRadius + 0.15f, Mathf.Max(pieceRadius + 0.15f, preset.frontRecess - 0.2f))
                : part.position.z;
            if (Mathf.Abs(part.position.z) > 0.05f && part.position.z <= 0f && part.position.z >= -preset.frontRecess)
                baseZ = part.position.z;

            int minC = Mathf.Max(1, part.minCount);
            int maxC = Mathf.Max(minC, part.maxCount);
            int targetCount = rng.Next(minC, maxC + 1);

            float step = Mathf.Max(0.45f, part.repeatSpacing);
            var candidateXs = new List<float>();
            for (float x = minX; x <= maxX + 0.01f; x += step)
            {
                if (hasDoorLocalX && Mathf.Abs(x - doorLocalX) < Mathf.Max(1.15f, pieceRadius + 0.85f)) continue;
                if (hasSolidWallSlot && Mathf.Abs(x - solidWallLocalX) < Mathf.Max(1.25f, pieceRadius + 0.9f)) continue;
                candidateXs.Add(x);
            }

            // Embaralha deterministicamente para variar a distribuição entre lotes
            for (int i = candidateXs.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                float tmp = candidateXs[i];
                candidateXs[i] = candidateXs[j];
                candidateXs[j] = tmp;
            }

            int placed = 0;
            foreach (float baseX in candidateXs)
            {
                if (placed >= targetCount) break;

                float jx = part.positionJitter > 0f ? ((float)rng.NextDouble() * 2f - 1f) * part.positionJitter : 0f;
                float jz = part.positionJitter > 0f ? ((float)rng.NextDouble() * 2f - 1f) * (part.positionJitter * 0.5f) : 0f;
                float x = Mathf.Clamp(baseX + jx, minX, maxX);
                float z = Mathf.Clamp(baseZ + jz, -Mathf.Max(0.2f, preset.frontRecess - 0.15f), -0.15f);

                if (hasDoorLocalX && Mathf.Abs(x - doorLocalX) < Mathf.Max(1.05f, pieceRadius + 0.75f)) continue;
                if (hasSolidWallSlot && Mathf.Abs(x - solidWallLocalX) < Mathf.Max(1.15f, pieceRadius + 0.85f)) continue;

                var candidatePos = new Vector2(x, z);
                bool overlaps = false;
                foreach (var spot in placedFrontSpots)
                {
                    if (Vector2.Distance(candidatePos, spot.pos) < pieceRadius + spot.radius + 0.12f)
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (overlaps) continue;

                var go = CityPieceAssembler.Build(part.piece, root, effectivePlaceholders, part.materialOverrides);
                string instName = targetCount == 1 ? part.id : $"{part.id}_{placed}";
                go.name = instName;
                var dynamic = go.GetComponent<CityDynamicProp>();
                if (dynamic != null) dynamic.stableId = buildingId + "/" + instName;

                float yawOffset = part.yawJitter > 0f ? ((float)rng.NextDouble() * 2f - 1f) * part.yawJitter : 0f;
                go.transform.localPosition = new Vector3(x, part.position.y, z);
                go.transform.localEulerAngles = part.rotation + new Vector3(0f, yawOffset, 0f);
                go.transform.localScale = Vector3.one * part.scale;

                if (part.inheritBuildingPalette && buildingBaseColor.HasValue)
                {
                    ApplyBuildingPaletteToPart(go, buildingBaseColor.Value);
                }

                placedFrontSpots.Add((candidatePos, pieceRadius));
                spawnedPartObjects.Add((part, go, false));
                placed++;
            }
        }

        private static void ApplyBuildingPaletteToPart(GameObject partRoot, Color baseColor)
        {
            if (partRoot == null) return;
            Color trimColor = ModularBuildingAssembler.GenerateTrimColor(baseColor, 0.30f);
            var propBlock = new MaterialPropertyBlock();

            foreach (var rend in partRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (rend == null) continue;
                var mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                int paintedSlotIndex = 0;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mat = mats[i];
                    if (mat == null) continue;

                    string matName = mat.name ?? string.Empty;
                    bool isTransparent = mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f;
                    bool preserve = isTransparent ||
                                    matName.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    matName.IndexOf("vidro", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    matName.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    matName.IndexOf("emiss", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    matName.IndexOf("neon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    matName.IndexOf("light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    matName.IndexOf("metal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    matName.IndexOf("chrome", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (preserve) continue;

                    Color targetColor = paintedSlotIndex == 0 ? baseColor : trimColor;
                    VisualStyleShaderUtility.ApplyColorBlockToSlot(rend, i, targetColor, propBlock);
                    paintedSlotIndex++;
                }
            }
        }
    }
}
