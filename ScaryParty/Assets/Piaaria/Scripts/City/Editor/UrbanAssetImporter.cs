using System;
using System.Collections.Generic;
using System.IO;
using ScaryParty.City.SpecialLots;
using ScaryParty.City.UrbanProps;
using ScaryParty.VisualStyles;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.City.Editor.Urban
{
    /// <summary>
    /// Importador e sincronizador idempotente do conteúdo urbano (13 modelos, materiais compartilhados,
    /// prefabs normalizados Root -> Visual + Collision + Anchors e ScriptableObjects de catálogo/perfil).
    /// </summary>
    [InitializeOnLoad]
    public static class UrbanAssetImporter
    {
        public const string UrbanArtRoot = "Assets/Piaaria/Art/City/Urban";
        public const string SourceModelsRoot = UrbanArtRoot + "/SourceModels";
        public const string PrefabsRoot = UrbanArtRoot + "/Prefabs";
        public const string MaterialsRoot = UrbanArtRoot + "/Materials";
        public const string DataRoot = "Assets/Piaaria/ScriptableObjects/City/Urban";

        public const string CatalogPath = DataRoot + "/UrbanPropCatalog.asset";
        public const string PropProfilePath = DataRoot + "/DefaultUrbanPropProfile.asset";
        public const string LowDensityPropProfilePath = DataRoot + "/UrbanPropProfile_LowDensity.asset";
        public const string CourtProfilePath = DataRoot + "/DefaultCourtProfile.asset";
        public const string PlazaProfilePath = DataRoot + "/DefaultPlazaProfile.asset";
        public const string InventoryPath = DataRoot + "/UrbanAssetInventory.asset";

        private static bool _sessionChecked;

        private readonly struct SpecDescriptor
        {
            public readonly string PropId;
            public readonly string DisplayName;
            public readonly string PrefabName;
            public readonly string CategorySubfolder;
            public readonly string SourceRelPath;
            public readonly UrbanPropCategory Category;
            public readonly Vector3 VisualScale;
            public readonly Vector3 VisualRot;
            public readonly string AutoCenterChild;
            public readonly Vector2 Footprint;
            public readonly Vector2 SupportFootprint;
            public readonly float ClearanceMargin;
            public readonly float MinFreeHeight;
            public readonly Vector2 CanopyOverhang;
            public readonly float CanopyClearance;
            public readonly UrbanPlacementSide PlacementSide;
            public readonly UrbanCollisionMode CollisionMode;
            public readonly float SelectionWeight;
            public readonly float MinSpacing;
            public readonly bool CastShadows;
            public readonly VisualSemanticRole MaterialRole;
            public readonly string VisualCategoryId;
            public readonly string PrimaryMat;
            public readonly string SecondaryMat;
            public readonly string TertiaryMat;
            public readonly UrbanColliderSpec[] Colliders;
            public readonly UrbanAnchorSpec[] Anchors;

            public SpecDescriptor(
                string propId, string displayName, string prefabName, string categorySubfolder, string sourceRelPath,
                UrbanPropCategory category, Vector3 visualScale, Vector3 visualRot, string autoCenterChild,
                Vector2 footprint, Vector2 supportFootprint, float clearanceMargin, float minFreeHeight,
                Vector2 canopyOverhang, float canopyClearance, UrbanPlacementSide placementSide,
                UrbanCollisionMode collisionMode, float selectionWeight, float minSpacing, bool castShadows,
                VisualSemanticRole materialRole, string visualCategoryId,
                string primaryMat, string secondaryMat, string tertiaryMat,
                UrbanColliderSpec[] colliders, UrbanAnchorSpec[] anchors)
            {
                PropId = propId;
                DisplayName = displayName;
                PrefabName = prefabName;
                CategorySubfolder = categorySubfolder;
                SourceRelPath = sourceRelPath;
                Category = category;
                VisualScale = visualScale;
                VisualRot = visualRot;
                AutoCenterChild = autoCenterChild;
                Footprint = footprint;
                SupportFootprint = supportFootprint;
                ClearanceMargin = clearanceMargin;
                MinFreeHeight = minFreeHeight;
                CanopyOverhang = canopyOverhang;
                CanopyClearance = canopyClearance;
                PlacementSide = placementSide;
                CollisionMode = collisionMode;
                SelectionWeight = selectionWeight;
                MinSpacing = minSpacing;
                CastShadows = castShadows;
                MaterialRole = materialRole;
                VisualCategoryId = visualCategoryId;
                PrimaryMat = primaryMat;
                SecondaryMat = secondaryMat;
                TertiaryMat = tertiaryMat;
                Colliders = colliders;
                Anchors = anchors;
            }
        }

        static UrbanAssetImporter()
        {
            EditorApplication.delayCall += RunSessionAutoSyncIfNeeded;
        }

        private static void RunSessionAutoSyncIfNeeded()
        {
            if (_sessionChecked || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _sessionChecked = true;

            UrbanPropCatalog catalog = AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(CatalogPath);
            if (catalog == null) return;

            bool missingPrefab = false;
            if (catalog.definitions != null)
            {
                for (int i = 0; i < catalog.definitions.Count; i++)
                {
                    var d = catalog.definitions[i];
                    if (d != null && d.enabled && d.prefab == null && d.sourceModelFallback != null)
                    {
                        missingPrefab = true;
                        break;
                    }
                }
            }

            if (missingPrefab)
            {
                ImportAndSyncAll(reapplyDefaults: false, showDialog: false);
            }
        }

        [MenuItem("Tools/Scary Party/Setup e Uso Único/Cidade Modular/Importar e Sincronizar Conteúdo Urbano", false, 278)]
        public static void ImportAndSyncMenuItem()
        {
            ImportAndSyncAll(reapplyDefaults: false, showDialog: true);
        }

        [MenuItem("Tools/Scary Party/Setup e Uso Único/Cidade Modular/Reaplicar Defaults nos Prefabs Urbanos", false, 279)]
        public static void ReapplyDefaultsMenuItem()
        {
            if (!EditorUtility.DisplayDialog(
                "Reaplicar Defaults Urbanos",
                "Isso recriará os prefabs normalizados e sobrescreverá os offsets/colisores padrão nas definições urbanas (preservando GUIDs). Continuar?",
                "Reaplicar", "Cancelar"))
            {
                return;
            }

            ImportAndSyncAll(reapplyDefaults: true, showDialog: true);
        }

        public static UrbanPropCatalog ImportAndSyncAll(bool reapplyDefaults, bool showDialog)
        {
            EnsureDirectories();
            Dictionary<string, Material> mats = EnsureSharedMaterials();

            SpecDescriptor[] specs = BuildCanonicalSpecs();
            var catalog = LoadOrCreateAsset<UrbanPropCatalog>(CatalogPath);
            Undo.RecordObject(catalog, "Sync Urban Prop Catalog");

            var inventory = LoadOrCreateAsset<UrbanAssetInventory>(InventoryPath);
            inventory.generatedAtIso = DateTime.UtcNow.ToString("O");
            inventory.entries.Clear();

            int createdCount = 0;
            int updatedCount = 0;
            int skippedMissingCount = 0;

            for (int i = 0; i < specs.Length; i++)
            {
                SpecDescriptor s = specs[i];
                string srcPath = $"{SourceModelsRoot}/{s.SourceRelPath}";
                string defPath = $"{DataRoot}/PropDef_{s.PropId}.asset";
                string prefabPath = $"{PrefabsRoot}/{s.CategorySubfolder}/{s.PrefabName}.prefab";

                GameObject sourceFbx = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
                bool defExisted = AssetDatabase.LoadAssetAtPath<UrbanPropDefinition>(defPath) != null;
                var def = LoadOrCreateAsset<UrbanPropDefinition>(defPath);

                Undo.RecordObject(def, "Sync Urban Prop Definition");
                if (!defExisted || reapplyDefaults || string.IsNullOrWhiteSpace(def.propId))
                {
                    ApplyDefaultsToDefinition(def, s, sourceFbx, mats);
                }
                else
                {
                    if (def.sourceModelFallback == null && sourceFbx != null) def.sourceModelFallback = sourceFbx;
                    if (def.primaryMaterial == null && !string.IsNullOrEmpty(s.PrimaryMat)) def.primaryMaterial = mats[s.PrimaryMat];
                    if (def.secondaryMaterial == null && !string.IsNullOrEmpty(s.SecondaryMat)) def.secondaryMaterial = mats[s.SecondaryMat];
                    if (def.tertiaryMaterial == null && !string.IsNullOrEmpty(s.TertiaryMat)) def.tertiaryMaterial = mats[s.TertiaryMat];
                }

                GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (sourceFbx != null && (existingPrefab == null || reapplyDefaults))
                {
                    GameObject tempRoot = UrbanPrefabRuntimeFactory.BuildWrappedInstanceFromSource(
                        def, sourceFbx, Vector3.zero, Quaternion.identity, null);
                    tempRoot.name = s.PrefabName;

                    try
                    {
                        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabPath);
                        def.prefab = savedPrefab;
                        if (existingPrefab == null) createdCount++;
                        else updatedCount++;
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(tempRoot);
                    }
                }
                else if (existingPrefab != null && def.prefab == null)
                {
                    def.prefab = existingPrefab;
                }
                else if (sourceFbx == null)
                {
                    skippedMissingCount++;
                    def.enabled = false;
                    def.importStatusNotes = $"Fonte ausente em {srcPath}.";
                }

                // Mede bounds reais do prefab ou fallback em coordenadas locais
                Bounds measuredBounds = default;
                bool hasBounds = false;
                GameObject measureTarget = def.prefab != null ? def.prefab : def.sourceModelFallback;
                if (measureTarget != null)
                {
                    GameObject tempMeasure = def.prefab != null
                        ? UnityEngine.Object.Instantiate(def.prefab, Vector3.zero, Quaternion.identity)
                        : UrbanPrefabRuntimeFactory.BuildWrappedInstanceFromSource(def, def.sourceModelFallback, Vector3.zero, Quaternion.identity, null);
                    try
                    {
                        hasBounds = UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(tempMeasure.transform, tempMeasure, out measuredBounds);
                        if (hasBounds)
                        {
                            def.measuredLocalBoundsCenter = measuredBounds.center;
                            def.measuredLocalBoundsSize = measuredBounds.size;
                            def.importStatusNotes = $"OK | Bounds={measuredBounds.size.x:F2}x{measuredBounds.size.y:F2}x{measuredBounds.size.z:F2} minY={measuredBounds.min.y:F3}";
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(tempMeasure);
                    }
                }

                EditorUtility.SetDirty(def);

                if (!catalog.definitions.Contains(def))
                {
                    catalog.definitions.Add(def);
                }

                inventory.entries.Add(new UrbanAssetInventoryEntry
                {
                    propId = def.propId,
                    sourceFbxPath = srcPath,
                    prefabPath = prefabPath,
                    sourcePresent = sourceFbx != null,
                    prefabPresent = def.prefab != null,
                    enabled = def.enabled,
                    measuredBoundsCenter = hasBounds ? measuredBounds.center : Vector3.zero,
                    measuredBoundsSize = hasBounds ? measuredBounds.size : Vector3.zero,
                    pivotBaseLocalY = hasBounds ? new Vector3(0f, measuredBounds.min.y, 0f) : Vector3.zero,
                    materialSlotsCount = CountMaterialSlots(def.prefab),
                    colliderCount = def.prefab != null ? def.prefab.GetComponentsInChildren<Collider>(true).Length : def.colliders.Count,
                    anchorCount = def.anchors.Count,
                    status = def.enabled && def.prefab != null ? "OK" : (sourceFbx == null ? "MISSING_SOURCE" : "FALLBACK_ONLY"),
                    notes = def.importStatusNotes
                });
            }

            catalog.RebuildIndex();
            EditorUtility.SetDirty(catalog);

            var propProfile = EnsurePropProfile(PropProfilePath, lowDensity: false);
            var lowPropProfile = EnsurePropProfile(LowDensityPropProfilePath, lowDensity: true);
            var courtProfile = EnsureCourtProfile(mats);
            var plazaProfile = EnsurePlazaProfile(mats);

            BindProfilesToKnownCityConfigs(catalog, propProfile, courtProfile, plazaProfile);

            inventory.catalogSignatureHex = "0x" + catalog.ComputeDeterministicSignature().ToString("X8");
            EditorUtility.SetDirty(inventory);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary = $"Importação urbana concluída (idempotente).\n" +
                             $"Prefabs criados: {createdCount} | Atualizados: {updatedCount} | Fontes ausentes: {skippedMissingCount}\n" +
                             $"Catálogo v{catalog.catalogVersion} (Assinatura {inventory.catalogSignatureHex}) com {catalog.definitions.Count} definições.\n" +
                             $"Perfis ligados aos CityConfigs conhecidos ({lowPropProfile.name} disponível para baixa densidade).";
            Debug.Log($"[UrbanAssetImporter] {summary}");
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Importador Urbano ScaryParty", summary, "OK");
            }

            return catalog;
        }

        private static int CountMaterialSlots(GameObject root)
        {
            if (root == null) return 0;
            int total = 0;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].sharedMaterials != null)
                {
                    total += renderers[i].sharedMaterials.Length;
                }
            }
            return total;
        }

        private static void BindProfilesToKnownCityConfigs(
            UrbanPropCatalog catalog,
            UrbanPropProfile propProfile,
            CourtProfile courtProfile,
            PlazaProfile plazaProfile)
        {
            string[] guids = AssetDatabase.FindAssets("t:CityConfig");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                CityConfig cfg = AssetDatabase.LoadAssetAtPath<CityConfig>(path);
                if (cfg == null) continue;

                bool changed = false;
                if (cfg.urbanCatalog == null) { cfg.urbanCatalog = catalog; changed = true; }
                if (cfg.urbanPropProfile == null) { cfg.urbanPropProfile = propProfile; changed = true; }
                if (cfg.courtProfile == null) { cfg.courtProfile = courtProfile; changed = true; }
                if (cfg.plazaProfile == null) { cfg.plazaProfile = plazaProfile; changed = true; }
                if (changed)
                {
                    EditorUtility.SetDirty(cfg);
                }
            }
        }

        private static UrbanPropProfile EnsurePropProfile(string assetPath, bool lowDensity)
        {
            bool existed = AssetDatabase.LoadAssetAtPath<UrbanPropProfile>(assetPath) != null;
            var profile = LoadOrCreateAsset<UrbanPropProfile>(assetPath);
            if (!existed && lowDensity)
            {
                profile.densityMultiplier = 0.5f;
                profile.busStopMinSpacing = 65f;
                profile.busStopMaxSpacing = 95f;
                profile.maxBusStopsPerCity = 6;
                profile.bikeRackMinSpacing = 22f;
                profile.maxBikeRacksPerCity = 8;
                profile.maxStreetSignsPerIntersection = 1;
                profile.trafficSignPlacementProbability = 0.4f;
                profile.castShadowsOnSmallProps = false;
                EditorUtility.SetDirty(profile);
            }
            else if (!existed)
            {
                EditorUtility.SetDirty(profile);
            }
            return profile;
        }

        private static CourtProfile EnsureCourtProfile(Dictionary<string, Material> mats)
        {
            var profile = LoadOrCreateAsset<CourtProfile>(CourtProfilePath);
            bool dirty = false;
            if (profile.courtSurfaceMaterial == null) { profile.courtSurfaceMaterial = mats["Mat_Urban_CourtSurface"]; dirty = true; }
            if (profile.courtLineMaterial == null) { profile.courtLineMaterial = mats["Mat_Urban_CourtLine"]; dirty = true; }
            if (profile.approachPadMaterial == null) { profile.approachPadMaterial = mats["Mat_Urban_PlazaWalkway"]; dirty = true; }
            if (dirty) EditorUtility.SetDirty(profile);
            return profile;
        }

        private static PlazaProfile EnsurePlazaProfile(Dictionary<string, Material> mats)
        {
            var profile = LoadOrCreateAsset<PlazaProfile>(PlazaProfilePath);
            bool dirty = false;
            if (profile.walkwayMaterial == null) { profile.walkwayMaterial = mats["Mat_Urban_PlazaWalkway"]; dirty = true; }
            if (profile.grassBedMaterial == null) { profile.grassBedMaterial = mats["Mat_Urban_PlazaGrass"]; dirty = true; }
            if (profile.curbMaterial == null) { profile.curbMaterial = mats["Mat_Urban_PlazaCurb"]; dirty = true; }
            if (dirty) EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void ApplyDefaultsToDefinition(
            UrbanPropDefinition def,
            SpecDescriptor s,
            GameObject sourceFbx,
            Dictionary<string, Material> mats)
        {
            def.propId = s.PropId;
            def.displayName = s.DisplayName;
            def.category = s.Category;
            def.enabled = sourceFbx != null;
            def.sourceModelFallback = sourceFbx;
            def.visualScale = s.VisualScale;
            def.visualPositionOffset = Vector3.zero;
            def.visualRotationOffset = s.VisualRot;
            def.autoCenterChildName = s.AutoCenterChild;
            def.footprintSize = s.Footprint;
            def.supportFootprintSize = s.SupportFootprint;
            def.clearanceMargin = s.ClearanceMargin;
            def.minFreeHeadHeight = s.MinFreeHeight;
            def.canopyOverhangSize = s.CanopyOverhang;
            def.canopyClearanceHeight = s.CanopyClearance;
            def.placementSide = s.PlacementSide;
            def.collisionMode = s.CollisionMode;
            def.selectionWeight = s.SelectionWeight;
            def.minSpacing = s.MinSpacing;
            def.castShadows = s.CastShadows;
            def.materialRole = s.MaterialRole;
            def.visualCategoryId = s.VisualCategoryId;
            def.primaryMaterial = !string.IsNullOrEmpty(s.PrimaryMat) && mats.TryGetValue(s.PrimaryMat, out var m1) ? m1 : null;
            def.secondaryMaterial = !string.IsNullOrEmpty(s.SecondaryMat) && mats.TryGetValue(s.SecondaryMat, out var m2) ? m2 : null;
            def.tertiaryMaterial = !string.IsNullOrEmpty(s.TertiaryMat) && mats.TryGetValue(s.TertiaryMat, out var m3) ? m3 : null;
            def.colliders = new List<UrbanColliderSpec>(s.Colliders ?? Array.Empty<UrbanColliderSpec>());
            def.anchors = new List<UrbanAnchorSpec>(s.Anchors ?? Array.Empty<UrbanAnchorSpec>());
        }

        private static void EnsureDirectories()
        {
            string[] folders =
            {
                "Assets/Piaaria/Art/City/Urban",
                SourceModelsRoot,
                SourceModelsRoot + "/Courts",
                SourceModelsRoot + "/Plazas",
                SourceModelsRoot + "/StreetProps",
                PrefabsRoot,
                PrefabsRoot + "/Courts",
                PrefabsRoot + "/Plazas",
                PrefabsRoot + "/StreetProps",
                MaterialsRoot,
                UrbanArtRoot + "/Textures",
                DataRoot
            };

            for (int i = 0; i < folders.Length; i++)
            {
                if (!AssetDatabase.IsValidFolder(folders[i]))
                {
                    string parent = Path.GetDirectoryName(folders[i]).Replace("\\", "/");
                    string leaf = Path.GetFileName(folders[i]);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }

        private static Dictionary<string, Material> EnsureSharedMaterials()
        {
            Shader shader = Shader.Find(VisualStyleShaderUtility.ShaderOpaque) ?? Shader.Find("Universal Render Pipeline/Lit");
            var map = new Dictionary<string, Material>(StringComparer.Ordinal);

            (string name, Color color, bool emissive)[] specs =
            {
                ("Mat_Urban_MetalDark",        new Color(0.20f, 0.22f, 0.25f, 1f), false),
                ("Mat_Urban_FenceGalvanized",  new Color(0.62f, 0.66f, 0.70f, 1f), false),
                ("Mat_Urban_GoalWhite",        new Color(0.92f, 0.93f, 0.95f, 1f), false),
                ("Mat_Urban_CourtSurface",     new Color(0.18f, 0.42f, 0.62f, 1f), false),
                ("Mat_Urban_CourtLine",        new Color(0.94f, 0.94f, 0.90f, 1f), false),
                ("Mat_Urban_PlazaWalkway",     new Color(0.76f, 0.73f, 0.67f, 1f), false),
                ("Mat_Urban_PlazaGrass",       new Color(0.27f, 0.56f, 0.25f, 1f), false),
                ("Mat_Urban_PlazaCurb",        new Color(0.56f, 0.54f, 0.50f, 1f), false),
                ("Mat_Urban_BenchWood",        new Color(0.58f, 0.36f, 0.19f, 1f), false),
                ("Mat_Urban_TreeTrunk",        new Color(0.38f, 0.23f, 0.13f, 1f), false),
                ("Mat_Urban_TreeFoliage",      new Color(0.21f, 0.54f, 0.22f, 1f), false),
                ("Mat_Urban_BusStopCanopy",    new Color(0.20f, 0.36f, 0.31f, 1f), false),
                ("Mat_Urban_BusStopAccent",    new Color(0.84f, 0.25f, 0.18f, 1f), false),
                ("Mat_Urban_SignPlate",        new Color(0.16f, 0.44f, 0.29f, 1f), false),
                ("Mat_Urban_TrafficLens",      new Color(0.25f, 0.25f, 0.25f, 1f), true)
            };

            for (int i = 0; i < specs.Length; i++)
            {
                string path = $"{MaterialsRoot}/{specs[i].name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader)
                    {
                        name = specs[i].name,
                        enableInstancing = true
                    };
                    VisualStyleShaderUtility.SetColorSafe(mat, "_MainColor", specs[i].color);
                    VisualStyleShaderUtility.SetColorSafe(mat, "_BaseColor", specs[i].color);
                    VisualStyleShaderUtility.SetColorSafe(mat, "_Color", specs[i].color);
                    if (specs[i].emissive)
                    {
                        VisualStyleShaderUtility.SetFloatSafe(mat, "_UseEmission", 1f);
                        VisualStyleShaderUtility.SetColorSafe(mat, "_EmissionColor", Color.black);
                    }
                    AssetDatabase.CreateAsset(mat, path);
                }
                map[specs[i].name] = mat;
            }

            return map;
        }

        private static T LoadOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static SpecDescriptor[] BuildCanonicalSpecs()
        {
            // Convenção Blender -> Unity FBX (rot_x=-90 no root do mesh): local +Z do wrapper recebe frente do prop.
            return new[]
            {
                new SpecDescriptor(
                    UrbanPropCatalog.IdCourtGoal, "Gol de Quadra", "Urban_Court_Goal", "Courts", "Courts/gol.fbx",
                    UrbanPropCategory.CourtGoal, Vector3.one, new Vector3(0f, 90f, 0f), "GOL",
                    new Vector2(2.98f, 1.54f), new Vector2(2.98f, 1.54f), 0.35f, 2.05f, Vector2.zero, 0f,
                    UrbanPlacementSide.CourtPerimeter, UrbanCollisionMode.SolidBlocking, 1f, 6f, true,
                    VisualSemanticRole.Metal, VisualCategoryIds.Props,
                    "Mat_Urban_GoalWhite", "Mat_Urban_FenceGalvanized", null,
                    new[]
                    {
                        new UrbanColliderSpec { name = "Post_Left",  kind = UrbanColliderKind.Box, localCenter = new Vector3(-1.43f, 1.02f, 0.71f), localSize = new Vector3(0.12f, 2.04f, 0.12f) },
                        new UrbanColliderSpec { name = "Post_Right", kind = UrbanColliderKind.Box, localCenter = new Vector3( 1.43f, 1.02f, 0.71f), localSize = new Vector3(0.12f, 2.04f, 0.12f) },
                        new UrbanColliderSpec { name = "Crossbar",   kind = UrbanColliderKind.Box, localCenter = new Vector3( 0.00f, 1.98f, 0.71f), localSize = new Vector3(2.98f, 0.12f, 0.12f) },
                        new UrbanColliderSpec { name = "Net_Back",   kind = UrbanColliderKind.Box, localCenter = new Vector3( 0.00f, 1.00f, -0.68f), localSize = new Vector3(2.86f, 2.00f, 0.16f) },
                        new UrbanColliderSpec { name = "Net_Left",   kind = UrbanColliderKind.Box, localCenter = new Vector3(-1.41f, 1.00f, -0.02f), localSize = new Vector3(0.12f, 2.00f, 1.40f) },
                        new UrbanColliderSpec { name = "Net_Right",  kind = UrbanColliderKind.Box, localCenter = new Vector3( 1.41f, 1.00f, -0.02f), localSize = new Vector3(0.12f, 2.00f, 1.40f) }
                    },
                    new[]
                    {
                        new UrbanAnchorSpec { anchorName = "MouthCenter", localPosition = new Vector3(0f, 0f, 0.77f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "BackExtent",  localPosition = new Vector3(0f, 0f, -0.77f), localEulerAngles = Vector3.zero }
                    }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdCourtFenceSolid, "Grade Fechada (2m)", "Urban_Court_Fence_Solid", "Courts", "Courts/grade.fbx",
                    UrbanPropCategory.CourtFence, Vector3.one, new Vector3(0f, 90f, 0f), "grade",
                    new Vector2(2.0f, 0.12f), new Vector2(2.0f, 0.12f), 0.10f, 3.0f, Vector2.zero, 0f,
                    UrbanPlacementSide.CourtPerimeter, UrbanCollisionMode.SolidBlocking, 0.78f, 0f, true,
                    VisualSemanticRole.Metal, VisualCategoryIds.Props,
                    "Mat_Urban_FenceGalvanized", null, null,
                    new[] { new UrbanColliderSpec { name = "FenceWall", kind = UrbanColliderKind.Box, localCenter = new Vector3(0f, 1.50f, 0f), localSize = new Vector3(2.00f, 3.00f, 0.10f) } },
                    new[]
                    {
                        new UrbanAnchorSpec { anchorName = "SegmentStart", localPosition = new Vector3(-1f, 0f, 0f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "SegmentEnd",   localPosition = new Vector3( 1f, 0f, 0f), localEulerAngles = Vector3.zero }
                    }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdCourtFenceHole01, "Grade Furada Variante 1 (2m)", "Urban_Court_Fence_Hole01", "Courts", "Courts/grade_furada_1.fbx",
                    UrbanPropCategory.CourtFence, Vector3.one, new Vector3(0f, 90f, 0f), "grade_furada1",
                    new Vector2(2.0f, 0.12f), new Vector2(2.0f, 0.12f), 0.10f, 3.0f, Vector2.zero, 0f,
                    UrbanPlacementSide.CourtPerimeter, UrbanCollisionMode.SolidBlocking, 0.11f, 0f, true,
                    VisualSemanticRole.Metal, VisualCategoryIds.Props,
                    "Mat_Urban_FenceGalvanized", null, null,
                    new[] { new UrbanColliderSpec { name = "FenceWall", kind = UrbanColliderKind.Box, localCenter = new Vector3(0f, 1.50f, 0f), localSize = new Vector3(2.00f, 3.00f, 0.10f) } },
                    new[]
                    {
                        new UrbanAnchorSpec { anchorName = "SegmentStart", localPosition = new Vector3(-1f, 0f, 0f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "SegmentEnd",   localPosition = new Vector3( 1f, 0f, 0f), localEulerAngles = Vector3.zero }
                    }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdCourtFenceHole02, "Grade Furada Variante 2 (2m)", "Urban_Court_Fence_Hole02", "Courts", "Courts/grade_furada_2.fbx",
                    UrbanPropCategory.CourtFence, Vector3.one, new Vector3(0f, 90f, 0f), "grade_furada2",
                    new Vector2(2.0f, 0.12f), new Vector2(2.0f, 0.12f), 0.10f, 3.0f, Vector2.zero, 0f,
                    UrbanPlacementSide.CourtPerimeter, UrbanCollisionMode.SolidBlocking, 0.11f, 0f, true,
                    VisualSemanticRole.Metal, VisualCategoryIds.Props,
                    "Mat_Urban_FenceGalvanized", null, null,
                    new[] { new UrbanColliderSpec { name = "FenceWall", kind = UrbanColliderKind.Box, localCenter = new Vector3(0f, 1.50f, 0f), localSize = new Vector3(2.00f, 3.00f, 0.10f) } },
                    new[]
                    {
                        new UrbanAnchorSpec { anchorName = "SegmentStart", localPosition = new Vector3(-1f, 0f, 0f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "SegmentEnd",   localPosition = new Vector3( 1f, 0f, 0f), localEulerAngles = Vector3.zero }
                    }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdPlazaTree01, "Árvore 01 (Recuperada)", "Urban_Tree_01", "Plazas", "Plazas/arvore1.fbx",
                    UrbanPropCategory.Tree, new Vector3(0.62f, 0.62f, 0.62f), Vector3.zero, "Cube",
                    new Vector2(3.15f, 3.65f), new Vector2(0.85f, 0.85f), 0.45f, 4.26f, new Vector2(3.15f, 3.65f), 1.85f,
                    UrbanPlacementSide.PlazaInterior, UrbanCollisionMode.TrunkOnlyWalkUnder, 0.34f, 3.5f, true,
                    VisualSemanticRole.GenericOpaque, VisualCategoryIds.Props,
                    "Mat_Urban_TreeTrunk", "Mat_Urban_TreeFoliage", null,
                    new[] { new UrbanColliderSpec { name = "TrunkCollider", kind = UrbanColliderKind.Capsule, localCenter = new Vector3(0f, 1.20f, 0f), radius = 0.35f, height = 2.40f } },
                    new[] { new UrbanAnchorSpec { anchorName = "TrunkBase", localPosition = Vector3.zero, localEulerAngles = Vector3.zero } }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdPlazaTree02, "Árvore 02", "Urban_Tree_02", "Plazas", "Plazas/arvore2.fbx",
                    UrbanPropCategory.Tree, new Vector3(0.58f, 0.58f, 0.58f), Vector3.zero, "Cube.002",
                    new Vector2(3.85f, 3.50f), new Vector2(0.85f, 0.85f), 0.45f, 4.86f, new Vector2(3.85f, 3.50f), 2.10f,
                    UrbanPlacementSide.PlazaInterior, UrbanCollisionMode.TrunkOnlyWalkUnder, 0.33f, 3.5f, true,
                    VisualSemanticRole.GenericOpaque, VisualCategoryIds.Props,
                    "Mat_Urban_TreeTrunk", "Mat_Urban_TreeFoliage", null,
                    new[] { new UrbanColliderSpec { name = "TrunkCollider", kind = UrbanColliderKind.Capsule, localCenter = new Vector3(0f, 1.25f, 0f), radius = 0.36f, height = 2.50f } },
                    new[] { new UrbanAnchorSpec { anchorName = "TrunkBase", localPosition = Vector3.zero, localEulerAngles = Vector3.zero } }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdPlazaTree03, "Árvore 03", "Urban_Tree_03", "Plazas", "Plazas/arvore3.fbx",
                    UrbanPropCategory.Tree, new Vector3(0.62f, 0.62f, 0.62f), Vector3.zero, "Cube.001",
                    new Vector2(3.40f, 4.45f), new Vector2(0.85f, 0.85f), 0.45f, 4.70f, new Vector2(3.40f, 4.45f), 2.10f,
                    UrbanPlacementSide.PlazaInterior, UrbanCollisionMode.TrunkOnlyWalkUnder, 0.33f, 3.5f, true,
                    VisualSemanticRole.GenericOpaque, VisualCategoryIds.Props,
                    "Mat_Urban_TreeTrunk", "Mat_Urban_TreeFoliage", null,
                    new[] { new UrbanColliderSpec { name = "TrunkCollider", kind = UrbanColliderKind.Capsule, localCenter = new Vector3(0f, 1.25f, 0f), radius = 0.36f, height = 2.50f } },
                    new[] { new UrbanAnchorSpec { anchorName = "TrunkBase", localPosition = Vector3.zero, localEulerAngles = Vector3.zero } }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdPlazaBench, "Banco de Praça", "Urban_Plaza_Bench", "Plazas", "Plazas/BANCO.fbx",
                    UrbanPropCategory.Bench, new Vector3(0.24f, 0.24f, 0.24f), new Vector3(0f, 90f, 0f), "Cube.005",
                    new Vector2(1.52f, 0.72f), new Vector2(1.52f, 0.72f), 0.75f, 1.60f, Vector2.zero, 0f,
                    UrbanPlacementSide.PlazaInterior, UrbanCollisionMode.SolidBlocking, 1f, 2.4f, true,
                    VisualSemanticRole.Wood, VisualCategoryIds.Props,
                    "Mat_Urban_BenchWood", "Mat_Urban_MetalDark", null,
                    new[]
                    {
                        new UrbanColliderSpec { name = "SeatBox",     kind = UrbanColliderKind.Box, localCenter = new Vector3(0f, 0.22f, 0.05f), localSize = new Vector3(1.48f, 0.44f, 0.60f) },
                        new UrbanColliderSpec { name = "BackrestBox", kind = UrbanColliderKind.Box, localCenter = new Vector3(0f, 0.58f,-0.27f), localSize = new Vector3(1.48f, 0.92f, 0.14f) }
                    },
                    new[]
                    {
                        new UrbanAnchorSpec { anchorName = "Seat_Left",  localPosition = new Vector3(-0.36f, 0.42f, 0.06f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "Seat_Right", localPosition = new Vector3( 0.36f, 0.42f, 0.06f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "Approach",   localPosition = new Vector3( 0.00f, 0.00f, 0.72f), localEulerAngles = Vector3.zero }
                    }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdStreetBusStop, "Ponto de Ônibus", "Urban_BusStop", "StreetProps", "StreetProps/ponto_de_onibus.fbx",
                    UrbanPropCategory.BusStop, new Vector3(0.48f, 0.48f, 0.48f), new Vector3(0f, -90f, 0f), "banco",
                    new Vector2(2.84f, 2.39f), new Vector2(2.84f, 0.85f), 0.40f, 2.39f, new Vector2(2.84f, 2.39f), 1.85f,
                    UrbanPlacementSide.SidewalkOrRecess, UrbanCollisionMode.CanopyWalkUnder, 1f, 45f, true,
                    VisualSemanticRole.GenericOpaque, VisualCategoryIds.Props,
                    "Mat_Urban_BusStopCanopy", "Mat_Urban_BusStopAccent", "Mat_Urban_MetalDark",
                    new[]
                    {
                        new UrbanColliderSpec { name = "RearSpine",  kind = UrbanColliderKind.Box, localCenter = new Vector3(0f, 0.92f,-0.33f), localSize = new Vector3(2.25f, 1.85f, 0.22f) },
                        new UrbanColliderSpec { name = "BenchSeat",  kind = UrbanColliderKind.Box, localCenter = new Vector3(0f, 0.22f, 0.04f), localSize = new Vector3(2.14f, 0.44f, 0.38f) },
                        new UrbanColliderSpec { name = "AdPanel",    kind = UrbanColliderKind.Box, localCenter = new Vector3(1.20f, 0.85f, 0.11f), localSize = new Vector3(0.22f, 1.66f, 0.92f) }
                    },
                    new[]
                    {
                        new UrbanAnchorSpec { anchorName = "WaitPoint", localPosition = new Vector3(-0.26f, 0f, 0.42f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "Approach",  localPosition = new Vector3( 0.00f, 0f, 0.82f), localEulerAngles = Vector3.zero }
                    }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdStreetBikeRack, "Bicicletário", "Urban_BicycleRack", "StreetProps", "StreetProps/biicletario.fbx",
                    UrbanPropCategory.BikeRack, new Vector3(0.35f, 0.35f, 0.35f), new Vector3(0f, -90f, 0f), "NurbsPath.001",
                    new Vector2(1.54f, 0.86f), new Vector2(1.54f, 0.86f), 0.45f, 0.90f, Vector2.zero, 0f,
                    UrbanPlacementSide.SidewalkOrRecess, UrbanCollisionMode.SolidBlocking, 1f, 12f, false,
                    VisualSemanticRole.Metal, VisualCategoryIds.Props,
                    "Mat_Urban_MetalDark", "Mat_Urban_FenceGalvanized", null,
                    new[] { new UrbanColliderSpec { name = "RackBounds", kind = UrbanColliderKind.Box, localCenter = new Vector3(0f, 0.40f, 0f), localSize = new Vector3(1.54f, 0.80f, 0.86f) } },
                    new[] { new UrbanAnchorSpec { anchorName = "Approach", localPosition = new Vector3(0f, 0f, 0.75f), localEulerAngles = Vector3.zero } }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdStreetNameSign, "Placa de Rua", "Urban_StreetSign", "StreetProps", "StreetProps/placaderua.fbx",
                    UrbanPropCategory.StreetSign, new Vector3(0.62f, 0.62f, 0.62f), new Vector3(0f, -90f, 0f), "Cylinder.004",
                    new Vector2(0.42f, 0.42f), new Vector2(0.22f, 0.22f), 0.20f, 2.35f, new Vector2(0.85f, 0.87f), 1.65f,
                    UrbanPlacementSide.IntersectionCorner, UrbanCollisionMode.SolidBlocking, 1f, 4f, false,
                    VisualSemanticRole.RoadSign, VisualCategoryIds.Streets,
                    "Mat_Urban_SignPlate", "Mat_Urban_MetalDark", null,
                    new[] { new UrbanColliderSpec { name = "Pole", kind = UrbanColliderKind.Capsule, localCenter = new Vector3(0f, 1.15f, 0f), radius = 0.08f, height = 2.30f } },
                    new[] { new UrbanAnchorSpec { anchorName = "PlateAnchor", localPosition = new Vector3(0.40f, 1.97f, -0.38f), localEulerAngles = Vector3.zero } }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdStreetTrafficSign, "Placa de Trânsito", "Urban_TrafficSign", "StreetProps", "StreetProps/placadetransito.fbx",
                    UrbanPropCategory.TrafficSign, new Vector3(0.62f, 0.62f, 0.62f), new Vector3(0f, -90f, 0f), "Cylinder.003",
                    new Vector2(0.40f, 0.40f), new Vector2(0.22f, 0.22f), 0.20f, 2.35f, new Vector2(0.76f, 0.16f), 1.65f,
                    UrbanPlacementSide.IntersectionApproach, UrbanCollisionMode.SolidBlocking, 1f, 8f, false,
                    VisualSemanticRole.RoadSign, VisualCategoryIds.Streets,
                    "Mat_Urban_SignPlate", "Mat_Urban_MetalDark", null,
                    new[] { new UrbanColliderSpec { name = "Pole", kind = UrbanColliderKind.Capsule, localCenter = new Vector3(0f, 1.15f, 0f), radius = 0.08f, height = 2.30f } },
                    new[] { new UrbanAnchorSpec { anchorName = "PlateAnchor", localPosition = new Vector3(0f, 1.97f, 0.08f), localEulerAngles = Vector3.zero } }
                ),
                new SpecDescriptor(
                    UrbanPropCatalog.IdStreetTrafficLight, "Semáforo Urbano", "Urban_TrafficLight", "StreetProps", "StreetProps/semaforo.fbx",
                    UrbanPropCategory.TrafficLight, new Vector3(0.58f, 0.58f, 0.58f), new Vector3(0f, -90f, 0f), "poste.002",
                    new Vector2(0.50f, 0.50f), new Vector2(0.26f, 0.26f), 0.18f, 3.79f, new Vector2(0.50f, 0.50f), 2.68f,
                    UrbanPlacementSide.IntersectionCorner, UrbanCollisionMode.SolidBlocking, 1f, 4f, true,
                    VisualSemanticRole.TrafficLightBody, VisualCategoryIds.Streets,
                    "Mat_Urban_MetalDark", "Mat_Urban_MetalDark", "Mat_Urban_TrafficLens",
                    new[] { new UrbanColliderSpec { name = "Pole", kind = UrbanColliderKind.Capsule, localCenter = new Vector3(0f, 1.35f, 0f), radius = 0.09f, height = 2.70f } },
                    new[]
                    {
                        new UrbanAnchorSpec { anchorName = "RedLens",    localPosition = new Vector3(0f, 3.55f, 0.16f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "YellowLens", localPosition = new Vector3(0f, 3.23f, 0.16f), localEulerAngles = Vector3.zero },
                        new UrbanAnchorSpec { anchorName = "GreenLens",  localPosition = new Vector3(0f, 2.89f, 0.16f), localEulerAngles = Vector3.zero }
                    }
                )
            };
        }
    }
}
