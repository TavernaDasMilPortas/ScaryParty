using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.UrbanProps;
namespace ScaryParty.City.Structures
{
    public static class CityPropPlacement
    {
        public static void RegisterStructures(Transform root, UrbanOccupancyMap occupancy)
        {
            if (root == null) return;
            foreach (var item in root.GetComponentsInChildren<CityStructureInstance>())
            {
                if (item.preset == null) continue;
                var size = item.preset.lotSize;
                occupancy.RegisterBox(item.instanceId, UrbanRegionTag.Building, item.transform.TransformPoint(new Vector3(0,0,-size.y*.5f)),size*.5f,item.transform.right,item.transform.forward);
            }
        }
        public static void Generate(CityGenerator gen, UrbanOccupancyMap occupancy, Transform parent)
        {
            var catalog = gen.config.structureCatalog; if (catalog == null) return;
            var rules = new List<CityPropRule>(catalog.props); rules.RemoveAll(r => r == null); rules.Sort((a,b) => string.CompareOrdinal(a.id,b.id));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rule in rules)
            {
                if (!rule.generate || rule.piece == null || !rule.piece.CanUse(catalog.allowPlaceholders) || rule.maxCount <= 0) continue;
                if (string.IsNullOrWhiteSpace(rule.id) || !ids.Add(rule.id) || !CityPieceAssembler.Finite(rule.spacing) || rule.spacing <= 0 || !CityPieceAssembler.Finite(rule.footprint.x) || !CityPieceAssembler.Finite(rule.footprint.y) || rule.footprint.x <= 0 || rule.footprint.y <= 0) { Debug.LogWarning("[City Props] Regra inválida: " + rule.id); continue; }
                int count = 0; var previous = new Dictionary<string, Transform>();
                foreach (var candidate in Candidates(gen, rule))
                {
                    if (count >= Mathf.Min(64, rule.maxCount)) break;
                    Vector3 pos = candidate.pos; Quaternion rot = candidate.rot;
                    Vector3 right = rot * Vector3.right, forward = rot * Vector3.forward;
                    var box = new BlockFiller.OBB2D(new Vector2(pos.x,pos.z), rule.footprint * .5f + Vector2.one * .15f, new Vector2(right.x,right.z),new Vector2(forward.x,forward.z));
                    if (rule.location != CityPropLocation.Roof && occupancy.Overlaps(box, rule.location == CityPropLocation.Plaza ? 1u << (int)UrbanRegionTag.SpecialLot : 0u)) continue;

                    // Physical overlap is evaluated against deterministic generated geometry, not actors.
                    bool overlap = false;
                    foreach (var c in parent.root.GetComponentsInChildren<Collider>())
                    {
                        if (!c.enabled || c.isTrigger || c.bounds.max.y < pos.y + .15f) continue;
                        var bounds = new Bounds(pos + Vector3.up * rule.piece.referenceSize.y * .5f, new Vector3(Mathf.Abs(right.x)*rule.footprint.x + Mathf.Abs(forward.x)*rule.footprint.y, rule.piece.referenceSize.y, Mathf.Abs(right.z)*rule.footprint.x + Mathf.Abs(forward.z)*rule.footprint.y));
                        if (bounds.Intersects(c.bounds)) { overlap = true; break; }
                    }
                    if (overlap) continue;
                    string id = rule.id + "_" + count;
                    GameObject go;
                    try { go = CityPieceAssembler.Build(rule.piece, parent, catalog.allowPlaceholders); }
                    catch (Exception e) { Debug.LogWarning("[City Props] " + rule.id + ": " + e.Message); break; }
                    if (UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(go.transform, go, out var visualBounds) &&
                        (visualBounds.min.x < -rule.footprint.x*.5f-.05f || visualBounds.max.x > rule.footprint.x*.5f+.05f || visualBounds.min.z < -rule.footprint.y*.5f-.05f || visualBounds.max.z > rule.footprint.y*.5f+.05f))
                    { CityPieceAssembler.Remove(go); Debug.LogWarning("[City Props] Ajuste a arte ao footprint: " + rule.id); break; }
                    go.name = id; go.transform.SetPositionAndRotation(pos,rot);
                    occupancy.RegisterOBB(id,UrbanRegionTag.PlacedProp,box);
                    if (rule.piece.physics == CityPiecePhysics.Dynamic) { var dynamic = go.GetComponent<CityDynamicProp>(); dynamic.stableId = id; dynamic.mass = rule.piece.mass; }
                    var anchor = go.transform.Find("Anchors/" + rule.wireAnchor);
                    if (rule.connectWires && anchor != null)
                    {
                        if (previous.TryGetValue(candidate.chain, out var prev) && Vector3.Distance(prev.position,anchor.position) <= rule.maxWireSpan)
                            Wire(prev.position,anchor.position,parent,rule.piece.placeholderMaterial);
                        previous[candidate.chain] = anchor;
                    }
                    count++;
                }
            }
        }
        static IEnumerable<(Vector3 pos, Quaternion rot, string chain)> Candidates(CityGenerator gen, CityPropRule rule)
        {
            float y = gen.config.sidewalkHeight + .04f;
            if (rule.location == CityPropLocation.Roof)
            {
                var buildings = new List<CityBuilding>(gen.GeneratedRoot.GetComponentsInChildren<CityBuilding>()); buildings.Sort((a,b)=>string.CompareOrdinal(a.buildingId,b.buildingId));
                foreach (var b in buildings)
                {
                    if (b.footprint.x < rule.footprint.x + 1 || b.footprint.y < rule.footprint.y + 1) continue;
                    var structure = b.GetComponent<CityStructureInstance>();
                    var point = structure != null && structure.preset != null
                        ? b.transform.TransformPoint(structure.preset.roofAnchor)
                        : b.transform.position - b.transform.forward * b.footprint.y * .5f + Vector3.up * (b.floorCount * 3f + .25f);
                    yield return (point, b.transform.rotation, b.buildingId);
                }
                yield break;
            }
            if (rule.location == CityPropLocation.Plaza)
            {
                // Only the containing plaza reservation may be ignored; its entrance and physical furniture stay blocking.
                if (gen.CityData.specialLots != null) foreach (var lot in gen.CityData.specialLots)
                {
                    if (lot.lotType != ScaryParty.City.SpecialLots.SpecialLotType.Plaza) continue;
                    var rot = Quaternion.Euler(0,lot.yawDegrees,0);
                    if (lot.usableSize.x < rule.footprint.x + 2 || lot.usableSize.y < rule.footprint.y + 2) continue;
                    for (int x=-1;x<=1;x++) for (int z=-1;z<=1;z++)
                        yield return (lot.worldCenter + rot * new Vector3(x*lot.usableSize.x*.25f,0,z*lot.usableSize.y*.25f) + Vector3.up*y,rot,lot.lotId);
                }
                yield break;
            }
            if (gen.config.sidewalkWidth < rule.footprint.y + 1.2f) yield break;
            var graph = gen.CityData.streetGraph; var edges = new List<StreetEdge>(graph.edges); edges.Sort((a,b)=>a.id.CompareTo(b.id));
            foreach (var edge in edges)
            {
                var a = graph.nodes[edge.nodeA].worldPosition; var b = graph.nodes[edge.nodeB].worldPosition;
                var dir = b-a; dir.y=0; float length=dir.magnitude; if(length<1)continue; dir/=length;
                var side = Vector3.Cross(Vector3.up,dir);
                float corner = gen.config.streetWidth*.5f+gen.config.sidewalkWidth+2;
                for (int sign=-1;sign<=1;sign+=2)
                    for(float d=corner;d<length-corner;d+=Mathf.Max(2,rule.spacing))
                    { var p=a+dir*d+side*sign*(gen.config.streetWidth*.5f+gen.config.sidewalkWidth-rule.footprint.y*.5f-.15f);p.y=y;yield return(p,Quaternion.LookRotation(-side*sign),edge.id+"_"+sign); }
            }
        }
        static void Wire(Vector3 a,Vector3 b,Transform parent,Material material)
        {
            var ray = new Ray(a, (b-a).normalized); float distance = Vector3.Distance(a,b);
            foreach (var collider in parent.root.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger || collider.bounds.Contains(a) || collider.bounds.Contains(b)) continue;
                if (collider.bounds.IntersectRay(ray, out float hit) && hit > .2f && hit < distance - .2f) return;
            }
            var go=new GameObject("Wire");go.transform.SetParent(parent,false);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=material;line.widthMultiplier=.04f;line.positionCount=17;
            for(int i=0;i<17;i++){float t=i/16f;line.SetPosition(i,Vector3.Lerp(a,b,t)-Vector3.up*(Mathf.Sin(t*Mathf.PI)*.4f));}
        }
    }
}
