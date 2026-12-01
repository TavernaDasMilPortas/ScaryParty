using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.UrbanProps;
using ScaryParty.VisualStyles;
namespace ScaryParty.City.Structures
{
    public static class CityPieceAssembler
    {
        public static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        public static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        public static string Path(Transform t, Transform root)
        {
            if (t == root) return "";
            string path = t.name;
            while (t.parent != null && t.parent != root) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }
        public static float Fit(Vector3 measured, Vector3 target, int axis = -1)
        {
            float result = float.PositiveInfinity;
            for (int i = 0; i < 3; i++)
                if ((axis < 0 || axis == i) && measured[i] > 0.00001f && target[i] > 0 && Finite(measured[i]) && Finite(target[i]))
                    result = Mathf.Min(result, target[i] / measured[i]);
            if (!Finite(result) || result <= 0) throw new ArgumentException("Modelo sem dimensão válida para encaixe.");
            return result;
        }
        public static GameObject Build(CityPiece piece, Transform parent, bool placeholders, List<CityMaterialBinding> overrides = null)
        {
            if (piece == null || !piece.CanUse(placeholders)) throw new ArgumentException("Peça indisponível.");
            if (!Finite(piece.scale) || piece.scale <= 0 || !Finite(piece.rotation) || !Finite(piece.offset) || !Finite(piece.referenceSize)) throw new ArgumentException("Transform da peça inválido.");
            if (!Finite(piece.mass) || piece.mass <= 0) throw new ArgumentException("Massa deve ser positiva e finita.");
            if (piece.referenceSize.x <= 0 || piece.referenceSize.y <= 0 || piece.referenceSize.z <= 0) throw new ArgumentException("Dimensões de referência devem ser positivas.");
            foreach (var c in piece.colliders)
                if (!Finite(c.localCenter) || !Finite(c.localSize) || !Finite(c.radius) || !Finite(c.height) ||
                    (c.kind == UrbanColliderKind.Box && (c.localSize.x <= 0 || c.localSize.y <= 0 || c.localSize.z <= 0)) ||
                    (c.kind == UrbanColliderKind.Capsule && (c.radius <= 0 || c.height < c.radius * 2))) throw new ArgumentException("Colisor inválido: " + c.name);
            foreach (var c in piece.colliders)
            {
                if (c.kind == UrbanColliderKind.None) continue;
                Vector3 size = c.kind == UrbanColliderKind.Box ? c.localSize : new Vector3(c.radius*2,c.height,c.radius*2);
                if (Mathf.Abs(c.localCenter.x)+size.x*.5f>piece.referenceSize.x*.5f+.05f || Mathf.Abs(c.localCenter.z)+size.z*.5f>piece.referenceSize.z*.5f+.05f)
                    throw new ArgumentException("Colisor fora do volume de referência: " + c.name);
            }
            foreach (var a in piece.anchors) if (string.IsNullOrWhiteSpace(a.anchorName) || !Finite(a.localPosition) || !Finite(a.localEulerAngles)) throw new ArgumentException("Anchor inválido.");
            var root = new GameObject(piece.id ?? piece.name);
            root.transform.SetParent(parent, false);
            try
            {
                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                if (piece.source == null)
                {
                    var cube = GameObject.CreatePrimitive(piece.placeholderShape);
                    cube.name = "Placeholder";
                    cube.transform.SetParent(visual.transform, false);
                    var primitiveSize = cube.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                    cube.transform.localScale = new Vector3(piece.referenceSize.x / Mathf.Max(.0001f, primitiveSize.x), piece.referenceSize.y / Mathf.Max(.0001f, primitiveSize.y), piece.referenceSize.z / Mathf.Max(.0001f, primitiveSize.z));
                    cube.transform.localPosition = Vector3.up * piece.referenceSize.y * 0.5f;
                    Remove(cube.GetComponent<Collider>());
                    if (piece.placeholderMaterial != null) cube.GetComponent<Renderer>().sharedMaterial = piece.placeholderMaterial;
                }
                else
                {
                    var selected = new HashSet<string>(piece.rendererPaths ?? new List<string>(), StringComparer.Ordinal);
                    var found = new HashSet<string>(StringComparer.Ordinal);
                    CopyMeshes(piece.source.transform, visual.transform, piece.source.transform, selected, found, piece, overrides);
                    foreach (var path in selected) if (!found.Contains(path)) throw new ArgumentException("Mesh removida/renomeada: " + path);
                    visual.transform.localRotation = Quaternion.Euler(piece.rotation);
                    visual.transform.localScale = Vector3.one * piece.scale;
                    if (!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(root.transform, visual, out var bounds)) throw new ArgumentException("Nenhuma mesh estática selecionada.");
                    visual.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z) + piece.offset;
                }
                var collision = new GameObject("Collision"); collision.transform.SetParent(root.transform, false);
                foreach (var c in piece.colliders)
                {
                    if (c.kind == UrbanColliderKind.None) continue;
                    var go = new GameObject(c.name); go.transform.SetParent(collision.transform, false);
                    if (c.kind == UrbanColliderKind.Box) { var b = go.AddComponent<BoxCollider>(); b.center = c.localCenter; b.size = c.localSize; b.isTrigger = c.isTrigger; }
                    else { var b = go.AddComponent<CapsuleCollider>(); b.center = c.localCenter; b.height = c.height; b.radius = c.radius; b.isTrigger = c.isTrigger; }
                }
                var anchors = new GameObject("Anchors"); anchors.transform.SetParent(root.transform, false);
                foreach (var a in piece.anchors)
                { var go = new GameObject(a.anchorName); go.transform.SetParent(anchors.transform, false); go.transform.localPosition = a.localPosition; go.transform.localEulerAngles = a.localEulerAngles; }
                if (piece.physics == CityPiecePhysics.Dynamic)
                { var dynamic = root.AddComponent<CityDynamicProp>(); dynamic.mass = piece.mass; }
                return root;
            }
            catch { Remove(root); throw; }
        }
        static void CopyMeshes(Transform src, Transform parent, Transform sourceRoot, HashSet<string> selected, HashSet<string> found, CityPiece piece, List<CityMaterialBinding> overrides)
        {
            var go = new GameObject(src.name); go.transform.SetParent(parent, false);
            go.transform.localPosition = src.localPosition; go.transform.localRotation = src.localRotation; go.transform.localScale = src.localScale;
            var mesh = src.GetComponent<MeshFilter>(); var renderer = src.GetComponent<MeshRenderer>(); string path = Path(src, sourceRoot);
            if (mesh != null && mesh.sharedMesh != null && renderer != null && (selected.Count == 0 || selected.Contains(path)))
            {
                if (!found.Add(path)) throw new ArgumentException("Caminho de mesh ambíguo: " + path);
                go.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                var target = go.AddComponent<MeshRenderer>(); var mats = renderer.sharedMaterials;
                var activeLib = VisualStyleManager.HasActiveStyle ? VisualStyleManager.Active.activeLibrary : null;
                Color?[] fallbackTints = null;
                for (int i = 0; i < mats.Length; i++)
                {
                    var binding = Find(overrides, path, i) ?? Find(piece.materials, path, i);
                    if (binding != null && binding.source != null && binding.source != mats[i]) throw new ArgumentException("Material fonte mudou em " + path + "/" + i + ". Remapeie os slots antes de salvar.");
                    var source = binding != null && binding.material != null ? binding.material : mats[i];
                    var resolved = VisualStyleManager.ResolveMaterialOrFallback(source, binding != null ? binding.role : VisualSemanticRole.GenericOpaque, VisualCategoryIds.City);
                    if (resolved != null && source != null && resolved != source &&
                        activeLib != null && !activeLib.ContainsTargetMaterial(source) &&
                        !activeLib.TryGetMappedMaterial(source, out _))
                    {
                        if (source.HasProperty("_MainColor") || source.HasProperty("_BaseColor") || source.HasProperty("_Color"))
                        {
                            if (fallbackTints == null) fallbackTints = new Color?[mats.Length];
                            fallbackTints[i] = source.HasProperty("_MainColor") ? source.GetColor("_MainColor") : source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.GetColor("_Color");
                        }
                    }
                    mats[i] = resolved;
                }
                target.sharedMaterials = mats;
                if (fallbackTints != null)
                {
                    var propBlock = new MaterialPropertyBlock();
                    for (int i = 0; i < fallbackTints.Length; i++)
                    {
                        if (fallbackTints[i].HasValue)
                            VisualStyleShaderUtility.ApplyColorBlockToSlot(target, i, fallbackTints[i].Value, propBlock);
                    }
                }
            }
            foreach (Transform child in src) CopyMeshes(child, go.transform, sourceRoot, selected, found, piece, overrides);
        }
        static CityMaterialBinding Find(List<CityMaterialBinding> list, string path, int slot) => list?.Find(x => x.rendererPath == path && x.slot == slot);
        public static void Remove(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (obj is GameObject go) go.SetActive(false);
            if (obj is Collider collider) collider.enabled = false;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj); else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
