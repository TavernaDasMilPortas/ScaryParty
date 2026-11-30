using System;
using UnityEngine;
using ScaryParty.City.Modular;
namespace ScaryParty.City.Structures
{
    public static class CityStructureAssembler
    {
        public static GameObject Build(CityStructurePreset preset, CityModuleCatalog fallback, Transform parent, Vector3 position, Quaternion rotation, int seed, string id, int block, bool placeholders)
        {
            if (!preset.Validate(placeholders, out string reason)) throw new ArgumentException(reason);
            var root = new GameObject(preset.displayName); root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);
            var marker = root.AddComponent<CityStructureInstance>(); marker.preset = preset; marker.instanceId = id;
            try
            {
                CityBuilding building = null;
                if (preset.assembly == CityStructureAssembly.Kit12 || preset.assembly == CityStructureAssembly.Hybrid)
                {
                    var catalog = preset.modularCatalog != null ? preset.modularCatalog : fallback;
                    if (catalog == null) throw new ArgumentException("Catálogo das 12 peças ausente.");
                    var layout = ModularBuildingAssembler.CreateProceduralLayout(Mathf.FloorToInt(preset.lotSize.x / 2), Mathf.FloorToInt((preset.lotSize.y - preset.frontRecess) / 2), preset.floors, preset.modularProfile,
                        position - rotation * Vector3.forward * preset.frontRecess, rotation, seed, id, block);
                    if (layout.widthModules < 2 || layout.depthModules < 2) throw new ArgumentException("Base modular menor que 4m.");
                    ModularBuildingAssembler.AssembleBuilding(layout, catalog, root.transform, configureBuilding: false);

                }
                foreach (var part in preset.parts)
                {
                    if (part.piece == null || !part.piece.CanUse(placeholders)) continue;
                    var go = CityPieceAssembler.Build(part.piece, root.transform, placeholders, part.materialOverrides);
                    var dynamic = go.GetComponent<CityDynamicProp>(); if (dynamic != null) dynamic.stableId = id + "/" + part.id;
                    go.name = part.id; go.transform.localPosition = part.position; go.transform.localEulerAngles = part.rotation; go.transform.localScale = Vector3.one * part.scale;
                }
                foreach (var part in preset.parts)
                {
                    var child = root.transform.Find(part.id); if (child == null) continue;
                    if (ScaryParty.City.UrbanProps.UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(root.transform, child.gameObject, out var bounds) &&
                        (bounds.min.x < -preset.lotSize.x / 2 - .05f || bounds.max.x > preset.lotSize.x / 2 + .05f || bounds.min.z < -preset.lotSize.y - .05f || bounds.max.z > .05f))
                        throw new ArgumentException("Peça fora do lote reservado: " + part.id);
                    foreach (var collider in child.GetComponentsInChildren<Collider>())
                    {
                        Bounds local;
                        if (collider is BoxCollider box) local = new Bounds(box.center, box.size);
                        else if (collider is CapsuleCollider capsule) local = new Bounds(capsule.center,new Vector3(capsule.radius*2,capsule.height,capsule.radius*2));
                        else continue;
                        for(int i=0;i<8;i++)
                        {
                            var point = root.transform.InverseTransformPoint(collider.transform.TransformPoint(local.center + Vector3.Scale(local.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                            if (Mathf.Abs(point.x)>preset.lotSize.x*.5f+.05f || point.z>.05f || point.z< -preset.lotSize.y-.05f) throw new ArgumentException("Colisor fora do lote: " + part.id);
                        }
                    }
                }
                if (preset.kind == CityStructureKind.Building)
                {
                    if (building == null) building = root.AddComponent<CityBuilding>();
                    building.buildingId = id; building.blockId = block; building.footprint = preset.lotSize; building.floorCount = preset.floors;
                    building.canHaveDeliveryPoint = preset.deliveries; building.canAdmitPedestrians = false;
                    building.entrancePosition = root.transform.TransformPoint(preset.entrance); building.entranceDirection = root.transform.forward;
                    building.EnsurePortal(); building.deliveryAnchor.position = root.transform.TransformPoint(preset.delivery);
                }
                return root;
            }
            catch { CityPieceAssembler.Remove(root); throw; }
        }
        public static bool Fits(CityStructurePreset p, BuildingLayout layout) => p.lotSize.x <= layout.WidthMeters + 0.001f && p.lotSize.y <= layout.DepthMeters + 0.001f;
    }
}
