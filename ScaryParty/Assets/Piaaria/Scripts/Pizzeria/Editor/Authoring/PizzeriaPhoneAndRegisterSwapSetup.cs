using System;
using System.Collections.Generic;
using ScaryParty.Pizzeria.Stations;
using ScaryParty.VisualStyles;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    /// <summary>
    /// Ferramenta segura (via PrefabUtility) para atualizar PizzeriaModular_Manual.prefab:
    /// 1. Clona a mesh da caixa registradora (caixaregistradora.001 + gavetacaixa.001) para todos os CustomerCounterStation.
    /// 2. Substitui a visual da estação de telefone (CaixaRegistradora_01) pelo modelo telefone.fbx.
    /// 3. Vincula o PhoneRinger exclusivamente ao gancho superior ("telefone") para ficar amarelo e vibrar em arco.
    /// 4. Aplica os materiais do preset visual ativo (VisualStyleRuntimeConfig) aos novos modelos.
    ///
    /// Menu: Tools/Scary Party/Setup e Uso Único/Pizzaria/Aplicar Telefone e Caixas Registradoras (Prefab Manual)
    /// </summary>
    public static class PizzeriaPhoneAndRegisterSwapSetup
    {
        private const string ManualPrefabPath = "Assets/Piaaria/Prefabs/Pizzeria/PizzeriaModular_Manual.prefab";
        private const string PhoneFbxPath = "Assets/Piaaria/Art/Pizzeria/Source/telefone.fbx";
        private const string ModularFbxPath = "Assets/Piaaria/Art/Pizzeria/Source/pizzariamodular (2)2 (1) (1) (2).fbx";
        private const string DefaultRegisterMaterialPath = "Assets/Piaaria/Art/Pizzeria/Materials/Generated/Mat_Gen_CaixaRegistradora.mat";
        private const string VisualStyleConfigPath = "Assets/Piaaria/Resources/VisualStyleRuntimeConfig.asset";

        private const string RegisterVisualRootName = "CaixaRegistradoraVisual";
        private const string PhoneVisualRootName = "TelefoneVisual";

        private struct RegisterMeshSpec
        {
            public string Name;
            public Mesh Mesh;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public Vector3 LocalScale;
            public Material[] Materials;
        }

        [MenuItem("Tools/Scary Party/Setup e Uso Único/Pizzaria/Aplicar Telefone e Caixas Registradoras (Prefab Manual)", false, 253)]
        public static void ApplyToManualPrefab()
        {
            var phoneFbx = AssetDatabase.LoadAssetAtPath<GameObject>(PhoneFbxPath);
            if (phoneFbx == null)
            {
                EditorUtility.DisplayDialog(
                    "Telefone FBX não encontrado",
                    $"Não foi possível carregar '{PhoneFbxPath}'.\nVerifique se o Unity já importou o arquivo e tente novamente.",
                    "OK");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(ManualPrefabPath) == null)
            {
                EditorUtility.DisplayDialog(
                    "Prefab não encontrado",
                    $"Não foi possível localizar '{ManualPrefabPath}'.",
                    "OK");
                return;
            }

            var styleConfig = AssetDatabase.LoadAssetAtPath<VisualStyleRuntimeConfig>(VisualStyleConfigPath);
            VisualMaterialResolver resolver = null;
            string activeStyleLabel = "Padrão (sem VisualMaterialLibrary ativa)";
            if (styleConfig != null && styleConfig.activeProfile != null && styleConfig.activeLibrary != null)
            {
                resolver = new VisualMaterialResolver(styleConfig.activeProfile, styleConfig.activeLibrary);
                activeStyleLabel = string.IsNullOrEmpty(styleConfig.activeStyleId)
                    ? styleConfig.activeProfile.name
                    : styleConfig.activeStyleId;
            }

            GameObject prefabRoot = null;
            try
            {
                prefabRoot = PrefabUtility.LoadPrefabContents(ManualPrefabPath);
                if (prefabRoot == null)
                {
                    Debug.LogError($"[PizzeriaPhoneAndRegisterSwapSetup] Falha ao abrir '{ManualPrefabPath}'.");
                    return;
                }

                var phoneStation = prefabRoot.GetComponentInChildren<PhoneStation>(true);
                if (phoneStation == null)
                {
                    EditorUtility.DisplayDialog(
                        "PhoneStation não encontrada",
                        "Nenhuma PhoneStation foi encontrada em PizzeriaModular_Manual.prefab.",
                        "OK");
                    return;
                }

                // 1. Capturar specs e altura de referência da caixa registradora antes de removê-la do telefone
                var registerSpecs = CaptureRegisterMeshSpecs(phoneStation.transform, prefabRoot);
                float registerReferenceWorldY = phoneStation.transform.position.y;
                float phoneBottomLocalY = ComputeOldRegisterBottomLocalY(phoneStation.transform);

                // 2. Aplicar a mesh da caixa registradora em cada ponto de recebimento de clientes
                var counters = prefabRoot.GetComponentsInChildren<CustomerCounterStation>(true);
                int updatedCounters = 0;
                for (int i = 0; i < counters.Length; i++)
                {
                    var counter = counters[i];
                    if (counter == null) continue;
                    BuildRegisterVisualOnCounter(counter.transform, registerSpecs, registerReferenceWorldY, resolver);
                    updatedCounters++;
                }

                // 3. Substituir a caixa registradora na estação do telefone pelo telefone.fbx
                GameObject phoneVisual = ReplacePhoneVisual(phoneStation.transform, phoneFbx, phoneBottomLocalY, resolver);

                // 4. Vincular PhoneRinger exclusivamente ao gancho ("telefone")
                string handsetName = ConfigurePhoneRinger(phoneStation, phoneVisual);

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, ManualPrefabPath);
                AssetDatabase.SaveAssets();

                string summary =
                    $"PizzeriaModular_Manual.prefab atualizado com sucesso!\n\n" +
                    $"- Pontos de atendimento atualizados com caixa registradora: {updatedCounters}\n" +
                    $"- Estação de telefone atualizada: {phoneStation.name} -> {PhoneVisualRootName}\n" +
                    $"- Gancho animado no PhoneRinger: {handsetName}\n" +
                    $"- Preset visual aplicado: {activeStyleLabel}\n\n" +
                    $"Dica: abra o prefab no Prefab Mode para conferir o alinhamento fino da escala/rotação do telefone e das caixas registradoras.";

                Debug.Log($"[PizzeriaPhoneAndRegisterSwapSetup] {summary}");
                EditorUtility.DisplayDialog("Telefone e Caixas Registradoras Aplicados", summary, "OK");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PizzeriaPhoneAndRegisterSwapSetup] Erro ao atualizar prefab: {ex}");
                EditorUtility.DisplayDialog("Erro na atualização", ex.Message, "OK");
            }
            finally
            {
                if (prefabRoot != null)
                {
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
                }
            }
        }

        private static List<RegisterMeshSpec> CaptureRegisterMeshSpecs(Transform phoneRoot, GameObject prefabRoot)
        {
            var specs = new List<RegisterMeshSpec>();
            Material defaultMat = AssetDatabase.LoadAssetAtPath<Material>(DefaultRegisterMaterialPath);

            // Prioridade 1: filhos atuais da estação de telefone (primeira execução)
            CollectRegisterChildren(phoneRoot, specs, defaultMat);

            // Prioridade 2: se já tiver sido executado antes, reutilizar de um CaixaRegistradoraVisual existente
            if (specs.Count == 0)
            {
                var existingVisual = FindDeepChildByName(prefabRoot.transform, RegisterVisualRootName);
                if (existingVisual != null)
                {
                    CollectRegisterChildren(existingVisual, specs, defaultMat);
                }
            }

            // Prioridade 3: fallback direto do FBX modular da pizzaria
            if (specs.Count == 0)
            {
                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(ModularFbxPath);
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (!(subAssets[i] is Mesh mesh)) continue;
                    string lower = mesh.name.ToLowerInvariant();
                    if (lower.Contains("caixaregistradora"))
                    {
                        specs.Add(new RegisterMeshSpec
                        {
                            Name = "caixaregistradora.001",
                            Mesh = mesh,
                            LocalPosition = new Vector3(-0.038939476f, -0.046857774f, -0.00007176399f),
                            LocalRotation = Quaternion.identity,
                            LocalScale = Vector3.one,
                            Materials = defaultMat != null ? new[] { defaultMat } : Array.Empty<Material>()
                        });
                    }
                    else if (lower.Contains("gavetacaixa"))
                    {
                        specs.Add(new RegisterMeshSpec
                        {
                            Name = "gavetacaixa.001",
                            Mesh = mesh,
                            LocalPosition = new Vector3(0.042105675f, -0.1234802f, 0f),
                            LocalRotation = Quaternion.identity,
                            LocalScale = Vector3.one,
                            Materials = defaultMat != null ? new[] { defaultMat } : Array.Empty<Material>()
                        });
                    }
                }
            }

            return specs;
        }

        private static void CollectRegisterChildren(Transform parent, List<RegisterMeshSpec> specs, Material defaultMat)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                string lower = child.name.ToLowerInvariant();
                if (!lower.Contains("caixaregistradora") && !lower.Contains("gavetacaixa")) continue;

                var mf = child.GetComponent<MeshFilter>();
                var mr = child.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null) continue;

                Material[] mats = (mr != null && mr.sharedMaterials != null && mr.sharedMaterials.Length > 0)
                    ? (Material[])mr.sharedMaterials.Clone()
                    : (defaultMat != null ? new[] { defaultMat } : Array.Empty<Material>());

                specs.Add(new RegisterMeshSpec
                {
                    Name = child.name,
                    Mesh = mf.sharedMesh,
                    LocalPosition = child.localPosition,
                    LocalRotation = child.localRotation,
                    LocalScale = child.localScale,
                    Materials = mats
                });
            }
        }

        private static float ComputeOldRegisterBottomLocalY(Transform phoneRoot)
        {
            float minY = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < phoneRoot.childCount; i++)
            {
                var child = phoneRoot.GetChild(i);
                string lower = child.name.ToLowerInvariant();
                if (!lower.Contains("caixaregistradora") && !lower.Contains("gavetacaixa")) continue;

                var mr = child.GetComponent<MeshRenderer>();
                if (mr == null) continue;

                Vector3 localMin = phoneRoot.InverseTransformPoint(mr.bounds.min);
                if (localMin.y < minY)
                {
                    minY = localMin.y;
                    found = true;
                }
            }

            return found ? minY : -0.20f;
        }

        private static void BuildRegisterVisualOnCounter(
            Transform counterTransform,
            List<RegisterMeshSpec> specs,
            float referenceWorldY,
            VisualMaterialResolver resolver)
        {
            Transform existing = counterTransform.Find(RegisterVisualRootName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            if (specs == null || specs.Count == 0)
            {
                Debug.LogWarning($"[PizzeriaPhoneAndRegisterSwapSetup] Nenhuma mesh de caixa registradora encontrada para '{counterTransform.name}'.");
                return;
            }

            var visualRoot = new GameObject(RegisterVisualRootName);
            visualRoot.transform.SetParent(counterTransform, false);

            // Alinha a altura Y da caixa registradora com a altura original do tampo do balcão
            float localY = referenceWorldY - counterTransform.position.y;
            if (localY < 0.2f || localY > 1.8f)
            {
                localY = 0.93f;
            }

            visualRoot.transform.localPosition = new Vector3(0f, localY, 0f);
            visualRoot.transform.localRotation = Quaternion.identity;
            visualRoot.transform.localScale = Vector3.one;

            Material baseMat = AssetDatabase.LoadAssetAtPath<Material>(DefaultRegisterMaterialPath);
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var part = new GameObject(spec.Name);
                part.transform.SetParent(visualRoot.transform, false);
                part.transform.localPosition = spec.LocalPosition;
                part.transform.localRotation = spec.LocalRotation;
                part.transform.localScale = spec.LocalScale;

                var mf = part.AddComponent<MeshFilter>();
                mf.sharedMesh = spec.Mesh;

                var mr = part.AddComponent<MeshRenderer>();
                if (spec.Materials != null && spec.Materials.Length > 0)
                {
                    mr.sharedMaterials = spec.Materials;
                }
                else if (baseMat != null)
                {
                    mr.sharedMaterial = baseMat;
                }
            }

            ApplyActivePresetMaterials(visualRoot, "pizzeria_register", VisualSemanticRole.PizzeriaProp, resolver, baseMat);
        }

        private static GameObject ReplacePhoneVisual(
            Transform phoneRoot,
            GameObject phoneFbx,
            float bottomLocalY,
            VisualMaterialResolver resolver)
        {
            // Remove meshes antigas da caixa registradora e qualquer visual anterior do telefone
            var toDestroy = new List<GameObject>();
            for (int i = 0; i < phoneRoot.childCount; i++)
            {
                var child = phoneRoot.GetChild(i);
                string lower = child.name.ToLowerInvariant();
                if (lower.Contains("caixaregistradora") ||
                    lower.Contains("gavetacaixa") ||
                    string.Equals(child.name, PhoneVisualRootName, StringComparison.OrdinalIgnoreCase))
                {
                    toDestroy.Add(child.gameObject);
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(toDestroy[i]);
            }

            GameObject phoneVisual = UnityEngine.Object.Instantiate(phoneFbx, phoneRoot, false);
            phoneVisual.name = PhoneVisualRootName;
            phoneVisual.transform.localPosition = Vector3.zero;
            phoneVisual.transform.localRotation = Quaternion.identity;
            phoneVisual.transform.localScale = Vector3.one;

            // Normaliza escala apenas se o FBX vier muito grande ou muito pequeno
            if (TryComputeLocalBounds(phoneRoot, phoneVisual, out Bounds localBounds))
            {
                float maxDim = Mathf.Max(localBounds.size.x, Mathf.Max(localBounds.size.y, localBounds.size.z));
                if (maxDim > 0.0001f && (maxDim > 0.9f || maxDim < 0.12f))
                {
                    float targetSize = 0.36f;
                    float scaleFactor = targetSize / maxDim;
                    phoneVisual.transform.localScale = Vector3.one * scaleFactor;
                    TryComputeLocalBounds(phoneRoot, phoneVisual, out localBounds);
                }

                // Centraliza X/Z na estação e apoia a base exatamente no tampo do balcão
                Vector3 centerOffset = new Vector3(-localBounds.center.x, bottomLocalY - localBounds.min.y, -localBounds.center.z);
                phoneVisual.transform.localPosition += centerOffset;
            }

            // Garante colisor na estação para raycast de interação [E]
            EnsurePhoneInteractCollider(phoneRoot, phoneVisual);

            // Aplica materiais do preset visual ativo no telefone
            Material fallbackMat = AssetDatabase.LoadAssetAtPath<Material>(DefaultRegisterMaterialPath);
            ApplyActivePresetMaterials(phoneVisual, "pizzeria_phone", VisualSemanticRole.PizzeriaProp, resolver, fallbackMat);

            return phoneVisual;
        }

        private static void EnsurePhoneInteractCollider(Transform phoneRoot, GameObject phoneVisual)
        {
            var box = phoneRoot.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = phoneRoot.gameObject.AddComponent<BoxCollider>();
            }

            if (TryComputeLocalBounds(phoneRoot, phoneVisual, out Bounds localBounds))
            {
                box.center = localBounds.center;
                box.size = new Vector3(
                    Mathf.Max(localBounds.size.x, 0.35f),
                    Mathf.Max(localBounds.size.y, 0.25f),
                    Mathf.Max(localBounds.size.z, 0.35f));
            }
            else
            {
                box.center = new Vector3(0f, 0.05f, 0f);
                box.size = new Vector3(0.45f, 0.30f, 0.45f);
            }
            box.isTrigger = false;
        }

        private static string ConfigurePhoneRinger(PhoneStation phoneStation, GameObject phoneVisual)
        {
            var ringer = phoneStation.ringer != null ? phoneStation.ringer : phoneStation.GetComponent<PhoneRinger>();
            if (ringer == null)
            {
                ringer = phoneStation.gameObject.AddComponent<PhoneRinger>();
            }
            phoneStation.ringer = ringer;

            Transform handsetTransform = FindHandsetTransform(phoneVisual.transform);
            if (handsetTransform == null)
            {
                Debug.LogWarning("[PizzeriaPhoneAndRegisterSwapSetup] Sub-objeto 'telefone' não encontrado no FBX; usando primeiro MeshRenderer.");
                var fallbackMr = phoneVisual.GetComponentInChildren<MeshRenderer>(true);
                handsetTransform = fallbackMr != null ? fallbackMr.transform : phoneVisual.transform;
            }

            var handsetRenderer = handsetTransform.GetComponent<MeshRenderer>();
            if (handsetRenderer == null)
            {
                handsetRenderer = handsetTransform.GetComponentInChildren<MeshRenderer>(true);
            }

            // Determina o eixo horizontal mais longo do gancho no espaço do pai (TelefoneVisual)
            // para que a vibração em arco balance para os lados ao longo do comprimento do gancho.
            Vector3 upAxis = Vector3.up;
            Vector3 sideAxis = Vector3.right;
            Vector3 rollAxis = Vector3.forward;

            if (handsetRenderer != null && handsetTransform.parent != null)
            {
                if (TryComputeLocalBounds(handsetTransform.parent, handsetTransform.gameObject, out Bounds parentBounds))
                {
                    if (parentBounds.size.z > parentBounds.size.x)
                    {
                        sideAxis = Vector3.forward;
                        rollAxis = Vector3.right;
                    }
                    else
                    {
                        sideAxis = Vector3.right;
                        rollAxis = Vector3.forward;
                    }
                }
            }

            var so = new SerializedObject(ringer);
            so.FindProperty("beaconRenderer").objectReferenceValue = handsetRenderer;
            so.FindProperty("phoneVisualPivot").objectReferenceValue = handsetTransform;
            so.FindProperty("ringingColor").colorValue = Color.yellow;
            so.FindProperty("restoreMaterialColorWhenIdle").boolValue = true;
            so.FindProperty("ringLiftHeight").floatValue = 0.065f;
            so.FindProperty("ringArcHeight").floatValue = 0.025f;
            so.FindProperty("ringArcSideAmplitude").floatValue = 0.025f;
            so.FindProperty("ringRattleAngle").floatValue = 14f;
            so.FindProperty("ringRattleFrequency").floatValue = 42f;
            so.FindProperty("rattleUpAxis").vector3Value = upAxis;
            so.FindProperty("rattleSideAxis").vector3Value = sideAxis;
            so.FindProperty("rattleRollAxis").vector3Value = rollAxis;
            so.ApplyModifiedPropertiesWithoutUndo();

            return handsetTransform.name;
        }

        private static Transform FindHandsetTransform(Transform phoneVisualRoot)
        {
            // Busca exata por "telefone" (ignorando o container TelefoneVisual)
            var all = phoneVisualRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == phoneVisualRoot) continue;
                if (string.Equals(all[i].name, "telefone", StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }

            // Fallback por substring
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == phoneVisualRoot) continue;
                string lower = all[i].name.ToLowerInvariant();
                if (lower.Contains("telefone") || lower.Contains("handset") || lower.Contains("gancho"))
                {
                    return all[i];
                }
            }

            return null;
        }

        private static void ApplyActivePresetMaterials(
            GameObject visualRoot,
            string contextKey,
            VisualSemanticRole role,
            VisualMaterialResolver resolver,
            Material fallbackSourceMaterial)
        {
            if (visualRoot == null) return;

            // Garante que todos os renderers tenham um material base válido antes de resolver o preset
            var renderers = visualRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    if (fallbackSourceMaterial != null) r.sharedMaterial = fallbackSourceMaterial;
                    continue;
                }

                bool replacedDefault = false;
                for (int s = 0; s < mats.Length; s++)
                {
                    if (mats[s] == null || string.Equals(mats[s].name, "Material", StringComparison.OrdinalIgnoreCase))
                    {
                        if (fallbackSourceMaterial != null)
                        {
                            mats[s] = fallbackSourceMaterial;
                            replacedDefault = true;
                        }
                    }
                }
                if (replacedDefault)
                {
                    r.sharedMaterials = mats;
                }
            }

            // Aplica o material estilizado da VisualMaterialLibrary do preset ativo
            if (resolver != null && resolver.IsActive)
            {
                resolver.ApplyToHierarchy(
                    visualRoot,
                    contextKey: contextKey,
                    defaultRole: role,
                    categoryHint: VisualCategoryIds.Props,
                    includeInactive: true,
                    recordOriginal: false);
            }

            // Adiciona VisualStyleBinder para manter sincronia caso o preset visual seja trocado no futuro
            var binder = visualRoot.GetComponent<VisualStyleBinder>();
            if (binder == null)
            {
                binder = visualRoot.AddComponent<VisualStyleBinder>();
            }
            binder.defaultRole = role;
            binder.defaultCategoryId = VisualCategoryIds.Props;
            binder.contextKey = contextKey;
            binder.applyOnAwake = true;
        }

        private static bool TryComputeLocalBounds(Transform referenceSpace, GameObject target, out Bounds localBounds)
        {
            localBounds = new Bounds();
            var renderers = target.GetComponentsInChildren<MeshRenderer>(true);
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                var mf = renderers[i].GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds meshBounds = mf.sharedMesh.bounds;
                Vector3 ext = meshBounds.extents;
                Vector3 ctr = meshBounds.center;

                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 cornerLocal = ctr + new Vector3(ext.x * sx, ext.y * sy, ext.z * sz);
                    Vector3 cornerWorld = renderers[i].transform.TransformPoint(cornerLocal);
                    Vector3 cornerRef = referenceSpace.InverseTransformPoint(cornerWorld);

                    if (!hasBounds)
                    {
                        localBounds = new Bounds(cornerRef, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(cornerRef);
                    }
                }
            }

            return hasBounds;
        }

        private static Transform FindDeepChildByName(Transform root, string name)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }
            return null;
        }
    }
}
