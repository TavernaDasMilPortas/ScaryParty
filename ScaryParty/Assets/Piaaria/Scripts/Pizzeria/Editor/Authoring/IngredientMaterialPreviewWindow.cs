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
            window.ingredient = definition;
            window.RefreshModels();
            window.Show();
        }

        private void RefreshModels()
        {
            models = VisualStyleAssetDiscoveryService.CollectIngredientModels(ingredient);
            labels = models.ConvertAll(m => m.label + " — " + m.model.name).ToArray();
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, models.Count - 1));
            Rebuild();
        }

        private void Rebuild()
        {
            Release();
            profile = IngredientMaterialStudio.ActiveProfile;
            if (profile == null || models == null || models.Count == 0) return;
            var rules = VisualStyleMaterialFactory.LoadLibrary(profile.styleId)?.ruleSet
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
                target.transientToonMaterial = IngredientMaterialStudio.MappedMaterial(profile, target.originalMaterial);
            preview.RenderSlot(slot, profile);
        }

        private void OnGUI()
        {
            if (ingredient == null)
            {
                EditorGUILayout.HelpBox("Abra a prévia na aba Materiais e Cores de um ingrediente.", MessageType.Info);
                return;
            }
            if (models == null) RefreshModels();
            EditorGUILayout.LabelField("Ingrediente", ingredient.ingredientName);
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
            EditorGUILayout.HelpBox("Preview de materiais gerados, sem tonalidade de cozimento. Slots sem mapeamento ficam originais; sincronize pelo Studio.", MessageType.Info);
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
        }

        private void OnDisable() => Release();
    }
}
