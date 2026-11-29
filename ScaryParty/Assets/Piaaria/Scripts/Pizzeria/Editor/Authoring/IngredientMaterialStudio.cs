using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ScaryParty.Pizzeria.Authoring;
using ScaryParty.VisualStyles;
using ScaryParty.VisualStyles.Editor;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    /// <summary>Editor-only integration with the canonical visual style library. No duplicate conversion pipeline.</summary>
    public static class IngredientMaterialStudio
    {
        public static VisualStyleProfile ActiveProfile => VisualStyleRuntimeConfig.LoadCached()?.activeProfile;

        private static VisualConversionRuleSet Rules(VisualStyleProfile profile)
        {
            return profile.discovery.conversionRuleSet
                ?? VisualStyleMaterialFactory.LoadLibrary(profile.styleId)?.ruleSet
                ?? VisualStylePresetSeeder.EnsureDefaultRuleSet();
        }

        public static DiscoveryScanResult Scan(IngredientDef ingredient)
        {
            var profile = ActiveProfile;
            if (profile == null) return null;
            return VisualStyleAssetDiscoveryService.ScanIngredientMaterials(profile, Rules(profile),
                VisualStyleMaterialFactory.LoadManifest(profile.styleId), ingredient);
        }

        // Called only after an explicit authoring save. Failure does not roll back a successful ingredient transaction.
        public static string Sync(IngredientDef ingredient = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "Sincronização indisponível durante Play Mode.";
            var profile = ActiveProfile;
            if (profile == null) return "Nenhum preset ativo configurado no Global Cel Shading Wizard.";
            try
            {
                AssetDatabase.SaveAssets();
                var rules = Rules(profile);
                var manifest = VisualStyleMaterialFactory.LoadManifest(profile.styleId);
                var library = VisualStyleMaterialFactory.LoadLibrary(profile.styleId);
                // The generator stamps the global hashes: never stamp a partial scan against an outdated preset.
                bool full = manifest == null || library == null ||
                    manifest.profileContentHash != profile.ComputeContentHash() ||
                    manifest.ruleSetHash != rules.ComputeRuleSetHash() ||
                    library.profileContentHash != profile.ComputeContentHash();
                var scan = full
                    ? VisualStyleAssetDiscoveryService.Scan(profile, rules, manifest, VisualDiscoveryScope.GameplayReachable)
                    : VisualStyleAssetDiscoveryService.ScanIngredientMaterials(profile, rules, manifest, ingredient);
                var report = VisualStyleMaterialFactory.GenerateOrUpdateLibrary(profile, rules, scan, onlyDirtyOrNew: true);
                string status = $"Preset {profile.styleId}: {report.createdCount} criados, {report.updatedCount} atualizados, " +
                    $"{report.skippedUnchangedCount} sem alteração, {report.manualReviewCount} em revisão, {report.errorCount} erros.";
                if (report.errorCount > 0)
                    Debug.LogError("[IngredientMaterialStudio] " + status + "\n" + string.Join("\n", report.errors));
                else
                {
                    var config = VisualStyleRuntimeConfig.LoadCached();
                    library = VisualStyleMaterialFactory.LoadLibrary(profile.styleId);
                    // Only repair a missing reference; never change visual mode or switch presets here.
                    if (config != null && config.activeProfile == profile && config.activeLibrary == null && library != null)
                    {
                        Undo.RecordObject(config, "Vincular biblioteca de estilo");
                        config.activeLibrary = library;
                        EditorUtility.SetDirty(config);
                        AssetDatabase.SaveAssets();
                    }
                    ScaryParty.Pizzeria.Visual.PizzaVisualCatalog.Instance.InvalidateCache();
                    ScaryParty.Pizzeria.Editor.PizzaVisual.PizzaVisualPreviewWindow.NotifyProfileChanged();
                }
                return status;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return "Ingrediente salvo; falha ao sincronizar materiais: " + ex.Message;
            }
        }

        public static Material MappedMaterial(VisualStyleProfile profile, Material source)
        {
            if (profile == null || source == null) return null;
            var library = VisualStyleMaterialFactory.LoadLibrary(profile.styleId);
            if (library != null && library.TryGetMappedMaterial(source, out var entry) &&
                entry.sourceMaterial == source)
                return entry.targetMaterial;
            return null;
        }

        internal static string ColorProperty(Material material)
        {
            if (material == null) return null;
            foreach (string name in new[] { "_MainColor", "_BaseColor", "_Color" })
                if (material.HasProperty(name)) return name;
            return null;
        }

        // Never edit embedded import subassets or generated materials. The model importer owns those.
        private static bool CanEdit(Material material)
        {
            string path = AssetDatabase.GetAssetPath(material);
            return path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) &&
                !path.StartsWith("Assets/Piaaria/Art/VisualStyles/Generated/", StringComparison.OrdinalIgnoreCase) &&
                !path.StartsWith("Assets/ThirdParty/", StringComparison.OrdinalIgnoreCase) &&
                AssetDatabase.IsMainAsset(material) && AssetDatabase.IsOpenForEdit(material);
        }

        private static bool CanExtract(Material source)
        {
            string path = AssetDatabase.GetAssetPath(source);
            return path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                !path.StartsWith("Assets/ThirdParty/", StringComparison.OrdinalIgnoreCase) &&
                AssetDatabase.IsSubAsset(source) && AssetImporter.GetAtPath(path) is ModelImporter &&
                AssetDatabase.IsOpenForEdit(source);
        }

        private static string ExtractAndRemap(Material source)
        {
            string modelPath = AssetDatabase.GetAssetPath(source);
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null || !CanExtract(source)) return "Material não extraível.";
            if (!EditorUtility.DisplayDialog("Extrair material editável",
                "Será criada uma cópia .mat e remapeado o material deste modelo importado. Todas as instâncias do mesmo FBX passam a usar essa cópia. O arquivo FBX original não será alterado.",
                "Extrair e remapear", "Cancelar")) return "Extração cancelada.";

            const string folder = "Assets/Piaaria/Art/Pizzeria/IngredientSourceMaterials";
            VisualStylePresetSeeder.EnsureFolder(folder);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long localId);
            string token = string.IsNullOrEmpty(guid) ? Guid.NewGuid().ToString("N") : guid;
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/Ingredient_" + token.Substring(0, 12) + "_" + localId + ".mat");
            var copy = new Material(source) { name = source.name };
            AssetDatabase.CreateAsset(copy, path);
            try
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), copy);
                importer.SaveAndReimport();
                AssetDatabase.SaveAssets();
                return "Material extraído: " + path + ". Edite a cor e sincronize.";
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return "Falha ao remapear; cópia editável criada em " + path + ". " + ex.Message;
            }
        }

        public static void Draw(IngredientDef ingredient, ref DiscoveryScanResult scan, ref string status)
        {
            if (ingredient == null) return;
            var profile = ActiveProfile;
            if (profile == null)
            {
                EditorGUILayout.HelpBox("Defina um preset ativo no Global Cel Shading Wizard antes de sincronizar.", MessageType.Warning);
                return;
            }
            EditorGUILayout.LabelField("Preset ativo", profile.displayName + " / " + profile.styleId);
            EditorGUILayout.HelpBox("Edite a cor do material fonte; o preset converte cada slot separadamente. Materiais compartilhados afetam todos os objetos que os utilizam. Texturas e cores de cozimento continuam sob controle do perfil visual.", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Escanear / atualizar lista")) scan = Scan(ingredient);
                    if (GUILayout.Button("Sincronizar ingrediente"))
                    {
                        status = Sync(ingredient);
                        scan = Scan(ingredient);
                    }
                }
                if (GUILayout.Button("Sincronizar todos os ingredientes"))
                {
                    status = Sync();
                    scan = Scan(ingredient);
                }
                if (GUILayout.Button("Abrir viewport 3D Original / Preset"))
                    IngredientMaterialPreviewWindow.Open(ingredient);
                if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);
                if (scan == null || scan.targets.Any(t => t.sourceMaterial == null)) scan = Scan(ingredient);
                if (scan == null || scan.targets.Count == 0)
                {
                    EditorGUILayout.HelpBox("Nenhum material de modelo encontrado. Vincule um FBX/prefab ao ingrediente ou ao perfil de apresentação/pizza. Ingredientes procedurais usam a tonalidade do perfil.", MessageType.Info);
                    return;
                }
                foreach (var group in scan.targets.Where(t => t.sourceMaterial != null).GroupBy(t => t.sourceMaterial))
                {
                    var source = group.Key;
                    var target = MappedMaterial(profile, source);
                    EditorGUILayout.Space(4);
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        EditorGUILayout.LabelField(source.name, EditorStyles.boldLabel);
                        EditorGUILayout.ObjectField("Material original", source, typeof(Material), false);
                        EditorGUILayout.ObjectField("Material do preset", target, typeof(Material), false);
                        EditorGUILayout.LabelField("Estado", string.Join(", ", group.Select(t => t.incrementalStatus.ToString()).Distinct()));
                        EditorGUILayout.LabelField(string.Join(" | ", group.SelectMany(t => t.usageContexts)
                            .Select(s => s.Split(new[] { "::" }, StringSplitOptions.None)[0]).Distinct()), EditorStyles.wordWrappedMiniLabel);
                        string property = ColorProperty(source);
                        if (property != null)
                        {
                            bool editable = CanEdit(source);
                            using (new EditorGUI.DisabledScope(!editable))
                            {
                                EditorGUI.BeginChangeCheck();
                                Color color = EditorGUILayout.ColorField("Cor original", source.GetColor(property));
                                if (EditorGUI.EndChangeCheck())
                                {
                                    Undo.RecordObject(source, "Cor original do ingrediente");
                                    source.SetColor(property, color);
                                    EditorUtility.SetDirty(source);
                                    status = "Cor alterada. Clique em Sincronizar ingrediente para salvar e converter.";
                                }
                            }
                            if (!editable)
                            {
                                EditorGUILayout.HelpBox("Material incorporado/importado ou protegido. Extraia/remapeie o material na aba Materials do Model Importer para editar a cor com segurança.", MessageType.Info);
                                if (GUILayout.Button("Localizar material fonte")) EditorGUIUtility.PingObject(source);
                                if (CanExtract(source) && GUILayout.Button("Extrair cópia editável e remapear FBX"))
                                {
                                    status = ExtractAndRemap(source);
                                    scan = null;
                                    GUIUtility.ExitGUI();
                                }
                            }
                        }
                        if (target != null)
                        {
                            using (new EditorGUI.DisabledScope(true))
                                EditorGUILayout.ColorField("Cor convertida", VisualStyleShaderUtility.ExtractBaseColor(target, Color.white));
                        }
                    }
                }
            }
        }
    }
}
