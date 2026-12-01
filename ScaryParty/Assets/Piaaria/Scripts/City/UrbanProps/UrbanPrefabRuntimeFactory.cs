using System;
using System.Collections.Generic;
using ScaryParty.VisualStyles;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    /// <summary>
    /// Rastreia malhas criadas em runtime para destruição segura durante ClearLocalCity()
    /// sem afetar assets compartilhados do projeto.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RuntimeMeshTracker : MonoBehaviour
    {
        [SerializeField] private List<Mesh> _ownedMeshes = new List<Mesh>();

        public void TrackMesh(Mesh mesh)
        {
            if (mesh != null && !_ownedMeshes.Contains(mesh))
            {
                _ownedMeshes.Add(mesh);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMeshes.Count; i++)
            {
                Mesh m = _ownedMeshes[i];
                if (m == null) continue;
                if (Application.isPlaying)
                {
                    Destroy(m);
                }
                else
                {
                    DestroyImmediate(m);
                }
            }
            _ownedMeshes.Clear();
        }
    }

    /// <summary>
    /// Constrói e normaliza instâncias de props urbanos (usando prefab gravado ou wrapper automático em runtime).
    /// Garante base em Y=0, frente canônica, materiais compartilhados, colisores em hierarquia própria e zero Rigidbody/NetworkObject.
    /// </summary>
    public static class UrbanPrefabRuntimeFactory
    {
        public static GameObject InstantiateProp(
            UrbanPropDefinition def,
            Vector3 worldPosition,
            Quaternion worldRotation,
            Transform parent,
            float uniformScaleMultiplier = 1f,
            bool applyVisualStyle = true)
        {
            if (def == null) return null;

            GameObject instance;
            if (def.prefab != null)
            {
                instance = UnityEngine.Object.Instantiate(def.prefab, worldPosition, worldRotation, parent);
                instance.name = def.prefab.name;
            }
            else if (def.sourceModelFallback != null)
            {
                instance = BuildWrappedInstanceFromSource(def, def.sourceModelFallback, worldPosition, worldRotation, parent);
            }
            else
            {
                return null;
            }

            if (Mathf.Abs(uniformScaleMultiplier - 1f) > 0.0001f)
            {
                instance.transform.localScale = Vector3.one * Mathf.Clamp(uniformScaleMultiplier, 0.25f, 3f);
            }
            else
            {
                instance.transform.localScale = Vector3.one;
            }

            ConfigureShadows(instance, def.castShadows);

            if (applyVisualStyle)
            {
                ApplyMaterialsAndVisualStyle(instance, def);
            }

            return instance;
        }

        public static GameObject BuildWrappedInstanceFromSource(
            UrbanPropDefinition def,
            GameObject sourceModel,
            Vector3 worldPosition,
            Quaternion worldRotation,
            Transform parent)
        {
            if (def == null || sourceModel == null) return null;

            GameObject root = new GameObject(string.IsNullOrWhiteSpace(def.propId) ? sourceModel.name : def.propId);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.SetPositionAndRotation(worldPosition, worldRotation);
            root.transform.localScale = Vector3.one;

            BuildNormalizedChildrenIntoRoot(root, def, sourceModel);
            return root;
        }

        public static void BuildNormalizedChildrenIntoRoot(GameObject root, UrbanPropDefinition def, GameObject sourceModel)
        {
            if (root == null || def == null || sourceModel == null) return;

            GameObject visualGroup = new GameObject("Visual");
            visualGroup.transform.SetParent(root.transform, false);
            visualGroup.transform.localPosition = Vector3.zero;
            visualGroup.transform.localRotation = Quaternion.identity;
            visualGroup.transform.localScale = Vector3.one;

            GameObject visualModel = UnityEngine.Object.Instantiate(sourceModel, visualGroup.transform, false);
            visualModel.name = "Model";
            StripUnexpectedPhysicsAndNetwork(visualModel);

            // Aplica escala e rotação antes de medir bounds em coordenadas locais do root.
            visualGroup.transform.localRotation = Quaternion.Euler(def.visualRotationOffset);
            visualGroup.transform.localScale = new Vector3(
                Mathf.Max(0.01f, def.visualScale.x),
                Mathf.Max(0.01f, def.visualScale.y),
                Mathf.Max(0.01f, def.visualScale.z));

            NormalizeVisualGroupToOrigin(root.transform, visualGroup.transform, def.autoCenterChildName, def.visualPositionOffset);

            // Aplica materiais compartilhados antes do collider para consistência visual imediata
            ApplyMaterialsToRenderers(visualGroup, def, resolveWithVisualStyle: false);

            // Cria hierarquia separada de Collision
            GameObject collisionGroup = new GameObject("Collision");
            collisionGroup.transform.SetParent(root.transform, false);
            BuildColliders(collisionGroup, def);

            // Cria hierarquia separada de Anchors
            GameObject anchorsGroup = new GameObject("Anchors");
            anchorsGroup.transform.SetParent(root.transform, false);
            BuildAnchors(anchorsGroup, def);
        }

        public static void NormalizeVisualGroupToOrigin(
            Transform root,
            Transform visualGroup,
            string autoCenterChildName,
            Vector3 extraOffset)
        {
            if (root == null || visualGroup == null) return;

            Bounds totalBounds;
            if (!TryComputeBoundsInRootSpace(root, visualGroup.gameObject, out totalBounds))
            {
                visualGroup.localPosition = extraOffset;
                return;
            }

            Vector2 centerXZ = new Vector2(totalBounds.center.x, totalBounds.center.z);
            if (!string.IsNullOrWhiteSpace(autoCenterChildName))
            {
                Renderer anchorRenderer = FindRendererByPartialName(visualGroup, autoCenterChildName);
                if (anchorRenderer != null && TryComputeRendererBoundsInRootSpace(root, anchorRenderer, out Bounds anchorBounds))
                {
                    centerXZ = new Vector2(anchorBounds.center.x, anchorBounds.center.z);
                }
            }

            Vector3 shift = new Vector3(-centerXZ.x, -totalBounds.min.y, -centerXZ.y) + extraOffset;
            visualGroup.localPosition += shift;
        }

        public static bool TryComputeBoundsInRootSpace(Transform root, GameObject target, out Bounds localBounds)
        {
            localBounds = default;
            if (root == null || target == null) return false;

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            bool hasAny = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (TryComputeRendererBoundsInRootSpace(root, renderers[i], out Bounds rBounds))
                {
                    if (!hasAny)
                    {
                        localBounds = rBounds;
                        hasAny = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(rBounds);
                    }
                }
            }
            return hasAny;
        }

        public static bool TryComputeRendererBoundsInRootSpace(Transform root, Renderer renderer, out Bounds localBounds)
        {
            localBounds = default;
            if (root == null || renderer == null) return false;

            Bounds sourceBounds;
            Transform sourceTransform = renderer.transform;
            if (renderer is MeshRenderer)
            {
                MeshFilter mf = renderer.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) return false;
                sourceBounds = mf.sharedMesh.bounds;
            }
            else if (renderer is SkinnedMeshRenderer smr && smr.sharedMesh != null)
            {
                sourceBounds = smr.sharedMesh.bounds;
            }
            else
            {
                sourceBounds = renderer.bounds;
                sourceTransform = null;
            }

            Vector3 min = sourceBounds.min;
            Vector3 max = sourceBounds.max;
            bool initialized = false;
            Matrix4x4 toRoot = sourceTransform != null
                ? root.worldToLocalMatrix * sourceTransform.localToWorldMatrix
                : root.worldToLocalMatrix;

            for (int ix = 0; ix < 2; ix++)
            {
                for (int iy = 0; iy < 2; iy++)
                {
                    for (int iz = 0; iz < 2; iz++)
                    {
                        Vector3 corner = new Vector3(
                            ix == 0 ? min.x : max.x,
                            iy == 0 ? min.y : max.y,
                            iz == 0 ? min.z : max.z);
                        Vector3 inRoot = toRoot.MultiplyPoint3x4(corner);
                        if (!initialized)
                        {
                            localBounds = new Bounds(inRoot, Vector3.zero);
                            initialized = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(inRoot);
                        }
                    }
                }
            }

            return initialized;
        }

        public static void ApplyMaterialsAndVisualStyle(GameObject root, UrbanPropDefinition def)
        {
            if (root == null || def == null) return;
            ApplyMaterialsToRenderers(root, def, resolveWithVisualStyle: true);
        }

        private static void ApplyMaterialsToRenderers(GameObject target, UrbanPropDefinition def, bool resolveWithVisualStyle)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            var propBlock = new MaterialPropertyBlock();
            var activeLib = resolveWithVisualStyle && VisualStyleManager.HasActiveStyle
                ? VisualStyleManager.Active.activeLibrary
                : null;

            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null) continue;

                Material[] currentMats = rend.sharedMaterials;
                int slotCount = Mathf.Max(1, currentMats != null ? currentMats.Length : 1);
                Material[] nextMats = new Material[slotCount];
                Color?[] fallbackTints = null;

                for (int s = 0; s < slotCount; s++)
                {
                    Material existing = (currentMats != null && s < currentMats.Length) ? currentMats[s] : null;
                    Material chosen = SelectSlotMaterial(def, rend.name, existing, s);
                    if (chosen == null) chosen = existing;
                    Material sourceBeforeStyle = chosen;

                    if (resolveWithVisualStyle && VisualStyleManager.HasActiveStyle)
                    {
                        VisualSemanticRole slotRole = ResolveSlotSemanticRole(def, rend.name, existing);
                        chosen = VisualStyleManager.ResolveMaterialOrFallback(chosen, slotRole, def.visualCategoryId);

                        // Se caiu no material genérico/role do preset (sem mapeamento específico na biblioteca),
                        // preserva a cor original do material fonte (tronco, folhagem, placa, madeira, lente, etc.)
                        // via MaterialPropertyBlock para não perder as cores no PlayMode.
                        if (chosen != null && sourceBeforeStyle != null && chosen != sourceBeforeStyle &&
                            activeLib != null && !activeLib.ContainsTargetMaterial(sourceBeforeStyle) &&
                            !activeLib.TryGetMappedMaterial(sourceBeforeStyle, out _))
                        {
                            if (TryExtractMaterialColor(sourceBeforeStyle, out Color sourceColor))
                            {
                                if (fallbackTints == null) fallbackTints = new Color?[slotCount];
                                fallbackTints[s] = sourceColor;
                            }
                        }
                    }

                    nextMats[s] = chosen;
                }

                rend.sharedMaterials = nextMats;
                if (fallbackTints != null)
                {
                    for (int s = 0; s < fallbackTints.Length; s++)
                    {
                        if (fallbackTints[s].HasValue)
                        {
                            VisualStyleShaderUtility.ApplyColorBlockToSlot(rend, s, fallbackTints[s].Value, propBlock);
                        }
                    }
                }
            }
        }

        private static bool TryExtractMaterialColor(Material mat, out Color color)
        {
            color = Color.white;
            if (mat == null) return false;
            if (mat.HasProperty("_MainColor")) { color = mat.GetColor("_MainColor"); return true; }
            if (mat.HasProperty("_BaseColor")) { color = mat.GetColor("_BaseColor"); return true; }
            if (mat.HasProperty("_Color")) { color = mat.GetColor("_Color"); return true; }
            return false;
        }

        private static Material SelectSlotMaterial(UrbanPropDefinition def, string rendererName, Material existingMat, int slotIndex)
        {
            string rName = (rendererName ?? string.Empty).ToLowerInvariant();
            string mName = existingMat != null ? existingMat.name.ToLowerInvariant() : string.Empty;

            switch (def.category)
            {
                case UrbanPropCategory.Tree:
                    if (rName.Contains("sphere") || mName.Contains("material.001") || mName.Contains("foliage") || mName.Contains("leaf"))
                        return def.secondaryMaterial != null ? def.secondaryMaterial : def.primaryMaterial;
                    return def.primaryMaterial != null ? def.primaryMaterial : def.secondaryMaterial;

                case UrbanPropCategory.Bench:
                    if (rName.Contains("cube"))
                        return def.secondaryMaterial != null ? def.secondaryMaterial : def.primaryMaterial;
                    return def.primaryMaterial != null ? def.primaryMaterial : def.secondaryMaterial;

                case UrbanPropCategory.BusStop:
                    if (mName.Contains("003") || mName.Contains("accent"))
                        return def.secondaryMaterial != null ? def.secondaryMaterial : def.primaryMaterial;
                    if (mName.Contains("008") || mName.Contains("005") || mName.Contains("dark"))
                        return def.tertiaryMaterial != null ? def.tertiaryMaterial : def.secondaryMaterial;
                    return def.primaryMaterial != null ? def.primaryMaterial : def.secondaryMaterial;

                case UrbanPropCategory.BikeRack:
                    if (rName.Contains(".001"))
                        return def.secondaryMaterial != null ? def.secondaryMaterial : def.primaryMaterial;
                    return def.primaryMaterial;

                case UrbanPropCategory.StreetSign:
                case UrbanPropCategory.TrafficSign:
                    if (rName.Contains("plane") || mName.Contains("009") || mName.Contains("plate"))
                        return def.primaryMaterial;
                    return def.secondaryMaterial != null ? def.secondaryMaterial : def.primaryMaterial;

                case UrbanPropCategory.TrafficLight:
                    if (rName.Contains("cube.001") || rName.Contains("cube.002") || rName.Contains("cube.003"))
                        return def.tertiaryMaterial != null ? def.tertiaryMaterial : def.secondaryMaterial;
                    return def.primaryMaterial;

                case UrbanPropCategory.CourtGoal:
                    if (rName.Contains("rede"))
                        return def.secondaryMaterial != null ? def.secondaryMaterial : def.primaryMaterial;
                    return def.primaryMaterial;

                default:
                    if (slotIndex == 1 && def.secondaryMaterial != null) return def.secondaryMaterial;
                    if (slotIndex >= 2 && def.tertiaryMaterial != null) return def.tertiaryMaterial;
                    return def.primaryMaterial;
            }
        }

        private static VisualSemanticRole ResolveSlotSemanticRole(UrbanPropDefinition def, string rendererName, Material existingMat)
        {
            string rName = (rendererName ?? string.Empty).ToLowerInvariant();
            switch (def.category)
            {
                case UrbanPropCategory.TrafficLight:
                    if (rName.Contains("cube.001") || rName.Contains("cube.002") || rName.Contains("cube.003"))
                        return VisualSemanticRole.TrafficLightLens;
                    return VisualSemanticRole.TrafficLightBody;
                case UrbanPropCategory.StreetSign:
                case UrbanPropCategory.TrafficSign:
                    return rName.Contains("plane") ? VisualSemanticRole.RoadSign : VisualSemanticRole.Metal;
                case UrbanPropCategory.Bench:
                    return rName.Contains("cube") ? VisualSemanticRole.Metal : VisualSemanticRole.Wood;
                case UrbanPropCategory.BikeRack:
                case UrbanPropCategory.CourtFence:
                case UrbanPropCategory.CourtGoal:
                    return VisualSemanticRole.Metal;
                case UrbanPropCategory.Tree:
                    string mName = existingMat != null ? existingMat.name.ToLowerInvariant() : string.Empty;
                    if (rName.Contains("sphere") || mName.Contains("material.001") || mName.Contains("foliage") || mName.Contains("leaf"))
                        return VisualSemanticRole.GenericOpaque;
                    return VisualSemanticRole.Wood;
                default:
                    return def.materialRole;
            }
        }

        private static void BuildColliders(GameObject collisionGroup, UrbanPropDefinition def)
        {
            if (def.colliders == null || def.colliders.Count == 0)
            {
                Vector2 support = def.GetEffectiveSupportFootprint();
                float h = Mathf.Max(0.4f, def.minFreeHeadHeight);
                BoxCollider bc = collisionGroup.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, h * 0.5f, 0f);
                bc.size = new Vector3(support.x, h, support.y);
                return;
            }

            for (int i = 0; i < def.colliders.Count; i++)
            {
                UrbanColliderSpec spec = def.colliders[i];
                if (spec.kind == UrbanColliderKind.None) continue;

                GameObject colObj = new GameObject(string.IsNullOrWhiteSpace(spec.name) ? $"Collider_{i}" : spec.name);
                colObj.transform.SetParent(collisionGroup.transform, false);

                if (spec.kind == UrbanColliderKind.Box)
                {
                    BoxCollider box = colObj.AddComponent<BoxCollider>();
                    box.center = spec.localCenter;
                    box.size = new Vector3(
                        Mathf.Max(0.05f, spec.localSize.x),
                        Mathf.Max(0.05f, spec.localSize.y),
                        Mathf.Max(0.05f, spec.localSize.z));
                    box.isTrigger = spec.isTrigger;
                }
                else if (spec.kind == UrbanColliderKind.Capsule)
                {
                    CapsuleCollider cap = colObj.AddComponent<CapsuleCollider>();
                    cap.center = spec.localCenter;
                    cap.radius = Mathf.Max(0.05f, spec.radius);
                    cap.height = Mathf.Max(cap.radius * 2f, spec.height);
                    cap.direction = 1; // Y-up
                    cap.isTrigger = spec.isTrigger;
                }
            }
        }

        private static void BuildAnchors(GameObject anchorsGroup, UrbanPropDefinition def)
        {
            if (def.anchors == null) return;
            for (int i = 0; i < def.anchors.Count; i++)
            {
                UrbanAnchorSpec spec = def.anchors[i];
                if (string.IsNullOrWhiteSpace(spec.anchorName)) continue;
                GameObject anchor = new GameObject(spec.anchorName);
                anchor.transform.SetParent(anchorsGroup.transform, false);
                anchor.transform.localPosition = spec.localPosition;
                anchor.transform.localEulerAngles = spec.localEulerAngles;
            }
        }

        private static void ConfigureShadows(GameObject root, bool castShadows)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            var mode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].shadowCastingMode = mode;
                }
            }
        }

        private static void StripUnexpectedPhysicsAndNetwork(GameObject root)
        {
            Collider[] cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(cols[i]);
                else UnityEngine.Object.DestroyImmediate(cols[i]);
            }

            Rigidbody[] rbs = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rbs.Length; i++)
            {
                if (rbs[i] == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(rbs[i]);
                else UnityEngine.Object.DestroyImmediate(rbs[i]);
            }
        }

        private static Renderer FindRendererByPartialName(Transform parent, string partialName)
        {
            Renderer[] all = parent.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name.IndexOf(partialName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return all[i];
                }
            }
            return null;
        }
    }
}
