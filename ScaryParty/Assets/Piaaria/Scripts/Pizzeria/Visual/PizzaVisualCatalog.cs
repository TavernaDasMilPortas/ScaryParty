using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.Pizzeria.Authoring;
using ScaryParty.Pizzeria.Composition;
using ScaryParty.Pizzeria.Domain.Types;

namespace ScaryParty.Pizzeria.Visual
{
    /// <summary>
    /// Catálogo central de perfis visuais de ingredientes de pizza.
    /// Resolve o perfil visual pelo ID do ingrediente e estágio, integrando-se com IngredientDef.pizzaVisualPrefab
    /// e fornecendo perfis procedurais elegantes como fallback.
    /// </summary>
    [CreateAssetMenu(fileName = "PizzaVisualCatalog", menuName = "Scary Party/Pizzeria/Pizza Visual Catalog")]
    public class PizzaVisualCatalog : ScriptableObject
    {
        public const string ResourcesCatalogAssetPath = "Assets/Piaaria/Resources/PizzaVisualCatalog.asset";
        public const string ProfilesFolderAssetPath = "Assets/Piaaria/ScriptableObjects/Pizzeria/Profiles";

        private static PizzaVisualCatalog _instance;
        public static PizzaVisualCatalog Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = Resources.Load<PizzaVisualCatalog>("PizzaVisualCatalog");
#if UNITY_EDITOR
                    if (_instance == null)
                    {
                        var guids = UnityEditor.AssetDatabase.FindAssets("t:PizzaVisualCatalog");
                        if (guids.Length > 0)
                        {
                            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                            _instance = UnityEditor.AssetDatabase.LoadAssetAtPath<PizzaVisualCatalog>(path);
                        }
                    }
#endif
                    if (_instance == null)
                    {
                        _instance = CreateInstance<PizzaVisualCatalog>();
                        _instance.name = "PizzaVisualCatalog_RuntimeFallback";
                    }
                }
                return _instance;
            }
        }

        [Header("Perfis de Ingredientes Configurados")]
        public List<PizzaIngredientVisualProfile> profiles = new List<PizzaIngredientVisualProfile>();

        private readonly Dictionary<int, PizzaIngredientVisualProfile> _runtimeCache = new Dictionary<int, PizzaIngredientVisualProfile>();

        public void InvalidateCache()
        {
            _runtimeCache.Clear();
        }

        public PizzaIngredientVisualProfile FindConfiguredProfile(int ingredientDefId, ProcessingStage stage)
        {
            if (profiles != null)
            {
                for (int i = 0; i < profiles.Count; i++)
                {
                    if (profiles[i] != null && profiles[i].ingredientId == ingredientDefId && profiles[i].stage == stage)
                    {
                        return profiles[i];
                    }
                }

                for (int i = 0; i < profiles.Count; i++)
                {
                    if (profiles[i] != null && profiles[i].ingredientId == ingredientDefId)
                    {
                        return profiles[i];
                    }
                }
            }

#if UNITY_EDITOR
            if (ReferenceEquals(this, _instance))
            {
                var profGuids = UnityEditor.AssetDatabase.FindAssets("t:PizzaIngredientVisualProfile");
                PizzaIngredientVisualProfile idOnlyMatch = null;
                for (int i = 0; i < profGuids.Length; i++)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(profGuids[i]);
                    var p = UnityEditor.AssetDatabase.LoadAssetAtPath<PizzaIngredientVisualProfile>(path);
                    if (p == null || p.ingredientId != ingredientDefId) continue;
                    if (p.stage == stage) return p;
                    if (idOnlyMatch == null) idOnlyMatch = p;
                }
                if (idOnlyMatch != null) return idOnlyMatch;
            }
#endif
            return null;
        }

        public PizzaIngredientVisualProfile GetProfile(int ingredientDefId, ProcessingStage stage)
        {
            var configured = FindConfiguredProfile(ingredientDefId, stage);
            if (configured != null)
            {
                _runtimeCache[ingredientDefId] = configured;
                return configured;
            }

            bool isGlobalCatalog = ReferenceEquals(this, _instance);
            IngredientDef ingDef = ResolveIngredientDef(ingredientDefId, isGlobalCatalog);

            if (_runtimeCache.TryGetValue(ingredientDefId, out var cached) && cached != null)
            {
                SyncFallbackWithIngredientDef(cached, ingDef);
                return cached;
            }

            // Fallback procedural configurado com as cores, modelos e modos gastronômicos padronizados
            var fallback = CreateProceduralProfile(ingredientDefId, stage, ingDef);
            _runtimeCache[ingredientDefId] = fallback;
            return fallback;
        }

        /// <summary>
        /// Resolve o prefab 3D efetivo para posicionar na pizza: prioriza profile.unitPrefab e, se vazio,
        /// utiliza automaticamente o pizzaVisualPrefab definido no IngredientDef correspondente.
        /// </summary>
        public GameObject ResolveEffectiveUnitPrefab(PizzaIngredientVisualProfile profile)
        {
            if (profile == null) return null;
            if (profile.unitPrefab != null) return profile.unitPrefab;

            bool isGlobalCatalog = ReferenceEquals(this, _instance);
            var ingDef = ResolveIngredientDef(profile.ingredientId, isGlobalCatalog);
            return ingDef != null ? ingDef.EffectivePizzaVisualPrefab : null;
        }

        public static IngredientDef ResolveIngredientDef(int ingredientDefId, bool allowEditorAssetLookup = true)
        {
            if (ingredientDefId <= 0) return null;

            var root = PizzeriaRoot.Instance;
            if (root != null && root.Config != null && root.Config.ingredients != null)
            {
                var list = root.Config.ingredients;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && list[i].id == ingredientDefId)
                    {
                        return list[i];
                    }
                }
            }

#if UNITY_EDITOR
            if (allowEditorAssetLookup)
            {
                var guids = UnityEditor.AssetDatabase.FindAssets("t:IngredientDef");
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                    var def = UnityEditor.AssetDatabase.LoadAssetAtPath<IngredientDef>(path);
                    if (def != null && def.id == ingredientDefId)
                    {
                        return def;
                    }
                }
            }
#endif
            return null;
        }

        private static void SyncFallbackWithIngredientDef(PizzaIngredientVisualProfile fallback, IngredientDef ingDef)
        {
            if (fallback == null || ingDef == null) return;
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(fallback)) return;
#endif
            if (!string.IsNullOrWhiteSpace(ingDef.ingredientName))
            {
                fallback.displayName = ingDef.ingredientName;
            }
            if (fallback.unitPrefab == null && ingDef.EffectivePizzaVisualPrefab != null)
            {
                fallback.unitPrefab = ingDef.EffectivePizzaVisualPrefab;
            }
        }

#if UNITY_EDITOR
        public static PizzaVisualCatalog EnsurePersistentCatalogAsset()
        {
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<PizzaVisualCatalog>(ResourcesCatalogAssetPath);
            if (existing == null)
            {
                var guids = UnityEditor.AssetDatabase.FindAssets("t:PizzaVisualCatalog");
                if (guids.Length > 0)
                {
                    existing = UnityEditor.AssetDatabase.LoadAssetAtPath<PizzaVisualCatalog>(
                        UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]));
                }
            }

            if (existing == null)
            {
                if (!System.IO.Directory.Exists("Assets/Piaaria/Resources"))
                {
                    System.IO.Directory.CreateDirectory("Assets/Piaaria/Resources");
                }
                existing = CreateInstance<PizzaVisualCatalog>();
                UnityEditor.AssetDatabase.CreateAsset(existing, ResourcesCatalogAssetPath);
            }

            if (existing.profiles == null)
            {
                existing.profiles = new List<PizzaIngredientVisualProfile>();
            }
            existing.profiles.RemoveAll(p => p == null);

            var profGuids = UnityEditor.AssetDatabase.FindAssets("t:PizzaIngredientVisualProfile");
            bool changed = false;
            for (int i = 0; i < profGuids.Length; i++)
            {
                var p = UnityEditor.AssetDatabase.LoadAssetAtPath<PizzaIngredientVisualProfile>(
                    UnityEditor.AssetDatabase.GUIDToAssetPath(profGuids[i]));
                if (p != null && !existing.profiles.Contains(p))
                {
                    existing.profiles.Add(p);
                    changed = true;
                }
            }

            if (changed)
            {
                UnityEditor.EditorUtility.SetDirty(existing);
            }

            existing.InvalidateCache();
            _instance = existing;
            return existing;
        }

        public static PizzaIngredientVisualProfile EnsurePersistentProfileAsset(
            PizzaIngredientVisualProfile currentOrTemplate,
            int ingredientDefId,
            ProcessingStage stage,
            IngredientDef defOverride = null)
        {
            var catalog = EnsurePersistentCatalogAsset();
            var def = defOverride != null ? defOverride : ResolveIngredientDef(ingredientDefId, true);

            if (currentOrTemplate != null && UnityEditor.EditorUtility.IsPersistent(currentOrTemplate))
            {
                if (!catalog.profiles.Contains(currentOrTemplate))
                {
                    catalog.profiles.Add(currentOrTemplate);
                    UnityEditor.EditorUtility.SetDirty(catalog);
                }
                catalog.InvalidateCache();
                return currentOrTemplate;
            }

            var alreadyOnDisk = catalog.FindConfiguredProfile(ingredientDefId, stage);
            if (alreadyOnDisk != null && UnityEditor.EditorUtility.IsPersistent(alreadyOnDisk))
            {
                if (!catalog.profiles.Contains(alreadyOnDisk))
                {
                    catalog.profiles.Add(alreadyOnDisk);
                    UnityEditor.EditorUtility.SetDirty(catalog);
                }
                catalog.InvalidateCache();
                return alreadyOnDisk;
            }

            if (!System.IO.Directory.Exists(ProfilesFolderAssetPath))
            {
                System.IO.Directory.CreateDirectory(ProfilesFolderAssetPath);
            }

            PizzaIngredientVisualProfile assetProfile;
            if (currentOrTemplate != null)
            {
                assetProfile = Instantiate(currentOrTemplate);
            }
            else
            {
                assetProfile = CreateProceduralProfile(ingredientDefId, stage, def);
            }

            assetProfile.ingredientId = ingredientDefId;
            assetProfile.stage = stage;
            if (def != null)
            {
                if (!string.IsNullOrWhiteSpace(def.ingredientName))
                {
                    assetProfile.displayName = def.ingredientName;
                }
                if (assetProfile.unitPrefab == null && def.EffectivePizzaVisualPrefab != null)
                {
                    assetProfile.unitPrefab = def.EffectivePizzaVisualPrefab;
                }
            }

            string rawName = def != null && !string.IsNullOrWhiteSpace(def.name)
                ? def.name
                : (!string.IsNullOrWhiteSpace(assetProfile.displayName) ? assetProfile.displayName : $"Ing_{ingredientDefId}");
            var safeChars = new List<char>(rawName.Length);
            for (int i = 0; i < rawName.Length; i++)
            {
                char c = rawName[i];
                safeChars.Add((char.IsLetterOrDigit(c) || c == '_' || c == '-') ? c : '_');
            }
            string safeName = new string(safeChars.ToArray());
            string targetPath = UnityEditor.AssetDatabase.GenerateUniqueAssetPath(
                $"{ProfilesFolderAssetPath}/Profile_Pizza_{ingredientDefId}_{safeName}.asset");

            UnityEditor.AssetDatabase.CreateAsset(assetProfile, targetPath);
            catalog.profiles.Add(assetProfile);
            UnityEditor.EditorUtility.SetDirty(catalog);
            UnityEditor.AssetDatabase.SaveAssets();
            catalog.InvalidateCache();
            return assetProfile;
        }

        public static void SyncPizzaPrefabWithIngredientDef(int ingredientDefId, GameObject pizzaPrefab)
        {
            var def = ResolveIngredientDef(ingredientDefId, true);
            if (def != null && def.pizzaVisualPrefab != pizzaPrefab)
            {
                UnityEditor.Undo.RecordObject(def, "Sync Pizza Visual Prefab");
                def.pizzaVisualPrefab = pizzaPrefab;
                UnityEditor.EditorUtility.SetDirty(def);
            }
        }
#endif

        private static PizzaIngredientVisualProfile CreateProceduralProfile(int ingredientDefId, ProcessingStage stage, IngredientDef ingDef = null)
        {
            var p = CreateInstance<PizzaIngredientVisualProfile>();
            p.ingredientId = ingredientDefId;
            p.stage = stage;

            switch (ingredientDefId)
            {
                case 3: // Molho de Tomate
                    p.displayName = "Molho de Tomate";
                    p.placementMode = PizzaPlacementMode.Total;
                    p.tintColor = new Color(0.82f, 0.16f, 0.10f);
                    p.bakedTintColor = new Color(0.58f, 0.10f, 0.06f);
                    p.burnedTintColor = new Color(0.18f, 0.08f, 0.06f);
                    p.layerHeight = 0.002f;
                    p.coatingScale = 1.0f;
                    p.thickness = 1.0f;
                    break;

                case 4: // Queijo em Bloco
                case 5: // Queijo Ralado
                    p.displayName = "Queijo Ralado";
                    p.placementMode = PizzaPlacementMode.Total;
                    p.tintColor = new Color(0.98f, 0.92f, 0.65f);
                    p.bakedTintColor = new Color(0.94f, 0.72f, 0.22f);
                    p.burnedTintColor = new Color(0.24f, 0.16f, 0.10f);
                    p.layerHeight = 0.003f;
                    p.coatingScale = 0.96f; // 96% para deixar borda sutil de molho visível
                    p.thickness = 1.0f;
                    break;

                case 6: // Calabresa Inteira
                case 7: // Calabresa Fatiada
                    p.displayName = "Calabresa Fatiada";
                    p.placementMode = PizzaPlacementMode.Sliced;
                    p.tintColor = new Color(0.72f, 0.18f, 0.14f);
                    p.bakedTintColor = new Color(0.54f, 0.12f, 0.10f);
                    p.burnedTintColor = new Color(0.16f, 0.10f, 0.08f);
                    p.piecesPerPortion = 5;
                    p.minRadius = 0.035f;
                    p.maxRadius = 0.115f;
                    p.occupancyRadius = 0.028f;
                    p.minDistanceBetweenPieces = 0.055f;
                    p.yOffset = 0.015f;
                    p.scaleRange = new Vector2(0.95f, 1.05f);
                    break;

                case 8: // Cogumelo Inteiro
                case 9: // Cogumelo Fatiado
                    p.displayName = "Cogumelo Fatiado";
                    p.placementMode = PizzaPlacementMode.Sliced;
                    p.tintColor = new Color(0.85f, 0.78f, 0.68f);
                    p.bakedTintColor = new Color(0.62f, 0.48f, 0.35f);
                    p.burnedTintColor = new Color(0.18f, 0.14f, 0.12f);
                    p.piecesPerPortion = 4;
                    p.minRadius = 0.030f;
                    p.maxRadius = 0.110f;
                    p.occupancyRadius = 0.025f;
                    p.minDistanceBetweenPieces = 0.050f;
                    p.yOffset = 0.016f;
                    p.scaleRange = new Vector2(0.95f, 1.05f);
                    break;

                case 11: // Manjericão (apenas se não houver IngredientDef real usando #11)
                    if (ingDef == null)
                    {
                        p.displayName = "Manjericão Fresco";
                        p.placementMode = PizzaPlacementMode.Central;
                        p.tintColor = new Color(0.22f, 0.68f, 0.24f);
                        p.bakedTintColor = new Color(0.18f, 0.42f, 0.16f);
                        p.burnedTintColor = new Color(0.10f, 0.12f, 0.08f);
                        p.centralYOffset = 0.016f;
                        p.reservedCenterRadius = 0.035f;
                        break;
                    }
                    goto default;

                default:
                    p.displayName = $"Ingrediente #{ingredientDefId}";
                    p.placementMode = PizzaPlacementMode.Sliced;
                    p.tintColor = Color.white;
                    p.bakedTintColor = new Color(0.88f, 0.76f, 0.64f);
                    p.burnedTintColor = new Color(0.16f, 0.12f, 0.10f);
                    p.piecesPerPortion = 4;
                    p.minRadius = 0.030f;
                    p.maxRadius = 0.115f;
                    p.occupancyRadius = 0.028f;
                    p.minDistanceBetweenPieces = 0.055f;
                    p.yOffset = 0.015f;
                    break;
            }

            if (ingDef != null)
            {
                if (!string.IsNullOrWhiteSpace(ingDef.ingredientName))
                {
                    p.displayName = ingDef.ingredientName;
                }
                if (ingDef.EffectivePizzaVisualPrefab != null)
                {
                    p.unitPrefab = ingDef.EffectivePizzaVisualPrefab;
                    p.tintColor = Color.white;
                }
            }

            return p;
        }
    }
}
