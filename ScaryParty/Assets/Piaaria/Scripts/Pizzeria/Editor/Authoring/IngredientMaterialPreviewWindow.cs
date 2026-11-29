using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using ScaryParty.Pizzeria.Authoring;
using ScaryParty.VisualStyles;
using ScaryParty.VisualStyles.Editor;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    public sealed class IngredientMaterialPreviewWindow : EditorWindow
    {
        private IngredientDef ingredient;
        private bool draftMode;
        private string draftName;
        private Dictionary<Material, Color> draftColors;
        private readonly List<Material> temporaryMaterials = new List<Material>();
        private List<(string label, GameObject model)> models;
        private string[] labels;
        private int selected;
        private VisualStylePreviewRenderer preview;
        private VisualPreviewSlotState slot;
        private VisualStyleProfile profile;

        public static void Open(IngredientDef definition)
        {
            var window = GetWindow<IngredientMaterialPreviewWindow>("Materiais • Original / Preset");
            window.minSize = new Vector2(440, 340);
            window.draftMode = false;
            window.draftColors = null;
            window.ingredient = definition;
            window.RefreshModels();
            window.Show();
        }

        public static void OpenDraft(string name, List<(string label, GameObject model)> selectedModels,
            IReadOnlyDictionary<Material, Color> colors)
        {
            var window = GetWindow<IngredientMaterialPreviewWindow>("Materiais • Original / Preset");
            window.minSize = new Vector2(440, 340);
            window.draftMode = true;
            window.ingredient = null;
            window.draftName = name;
            window.models = new List<(string, GameObject)>(selectedModels);
            window.draftColors = new Dictionary<Material, Color>();
            foreach (var pair in colors) window.draftColors[pair.Key] = pair.Value;
            window.RefreshModels();
            window.Show();
        }

        private void RefreshModels()
        {
            if (!draftMode) models = VisualStyleAssetDiscoveryService.CollectIngredientModels(ingredient);
            if (models == null) models = new List<(string, GameObject)>();
            models.RemoveAll(m => m.model == null);
            labels = models.ConvertAll(m => m.label + " — " + m.model.name).ToArray();
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, models.Count - 1));
            Rebuild();
        }

        private void Rebuild()
        {
            Release();
            profile = IngredientMaterialStudio.ActiveProfile;
            if (profile == null || models == null || models.Count == 0) return;
            var rules = profile.discovery.conversionRuleSet ?? VisualStyleMaterialFactory.LoadLibrary(profile.styleId)?.ruleSet
                ?? VisualStylePresetSeeder.EnsureDefaultRuleSet();
            preview = new VisualStylePreviewRenderer
            {
                Resolution = 512,
                ComparisonMode = VisualPreviewComparisonMode.SideBySideAB
            };
            var model = models[selected];
            slot = preview.AddCustomSampleSlot(model.label, model.model, profile, rules);
            slot.dynamicTintEnabled = false;
            // Use actual converted assets for mapped slots; leave unmapped slots original rather than misrepresent gameplay.
            foreach (var target in slot.targets)
            {
                if (!draftMode)
                {
                    target.transientToonMaterial = IngredientMaterialStudio.MappedMaterial(profile, target.originalMaterial);
                    continue;
                }
                Material source = target.originalMaterial;
                if (source == null) continue;
                bool edited = draftColors.TryGetValue(source, out Color color);
                var mapped = IngredientMaterialStudio.MappedMaterial(profile, source);
                if (!edited && mapped != null)
                {
                    target.transientToonMaterial = mapped;
                    continue;
                }
                var descriptor = target.descriptor;
                if (!descriptor.hasDeclaredMetadata)
                {
                    descriptor.hasDeclaredMetadata = true;
                    descriptor.declaredCategoryId = VisualCategoryIds.Food;
                    descriptor.declaredRole = VisualSemanticRole.FoodGeneric;
                    descriptor.declaredAllowDynamicTint = true;
                }
                var decision = rules.Evaluate(descriptor);
                Material input = source;
                string property = IngredientMaterialStudio.ColorProperty(source);
                if (edited && property != null)
                {
                    input = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
                    input.SetColor(property, color);
                    temporaryMaterials.Add(input);
                }
                if (decision.action != VisualConversionAction.Convert ||
                    decision.shaderFamily == IllustrateShaderFamily.PreserveOriginal)
                {
                    target.transientToonMaterial = input;
                    continue;
                }
                var converted = VisualStylePreviewRenderer.CreateTransientPreviewMaterial(input, decision, profile);
                if (converted != null) temporaryMaterials.Add(converted);
                target.transientToonMaterial = converted ?? input;
            }
            preview.RenderSlot(slot, profile);
        }

        private void OnGUI()
        {
            if (ingredient == null && !draftMode)
            {
                EditorGUILayout.HelpBox("Abra a prévia na aba Materiais e Cores de um ingrediente.", MessageType.Info);
                return;
            }
            if (models == null) RefreshModels();
            EditorGUILayout.LabelField("Ingrediente", draftMode ? draftName : ingredient.ingredientName);
            if (GUILayout.Button("Atualizar modelos e materiais")) RefreshModels();
            if (models.Count == 0 || profile == null || slot == null)
            {
                EditorGUILayout.HelpBox("Nenhum modelo ou preset ativo disponível.", MessageType.Info);
                return;
            }
            EditorGUI.BeginChangeCheck();
            selected = EditorGUILayout.Popup("Representação", selected, labels);
            if (EditorGUI.EndChangeCheck()) Rebuild();
            if (slot == null) return;
            EditorGUILayout.HelpBox(draftMode ? "Prévia estimada do rascunho; reabra pelo Wizard após alterar cores. Não grava assets e não inclui tonalidade de cozimento." : "Preview de materiais gerados, sem tonalidade de cozimento. Slots sem mapeamento ficam originais; sincronize pelo Studio.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            slot.yaw = EditorGUILayout.Slider("Órbita", slot.yaw, -180f, 180f);
            slot.pitch = EditorGUILayout.Slider("Inclinação", slot.pitch, -80f, 80f);
            slot.distance = EditorGUILayout.Slider("Distância", slot.distance, Mathf.Max(0.01f, slot.defaultDistance * 0.25f), Mathf.Max(0.02f, slot.defaultDistance * 3f));
            if (EditorGUI.EndChangeCheck()) preview.RenderSlot(slot, profile);
            if (GUILayout.Button("Restaurar câmera"))
            {
                slot.ResetCamera();
                preview.RenderSlot(slot, profile);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawTexture("Original", slot.originalTexture);
                DrawTexture(profile.displayName, slot.toonTexture);
            }
        }

        private static void DrawTexture(string label, Texture texture)
        {
            using (new EditorGUILayout.VerticalScope())
            {
                EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
                var rect = GUILayoutUtility.GetAspectRect(1f, GUILayout.ExpandWidth(true));
                if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, false);
            }
        }

        private void Release()
        {
            preview?.Dispose();
            preview = null;
            slot = null;
            foreach (var material in temporaryMaterials)
                if (material != null) DestroyImmediate(material);
            temporaryMaterials.Clear();
        }

        private void OnDisable() => Release();
    }
}
