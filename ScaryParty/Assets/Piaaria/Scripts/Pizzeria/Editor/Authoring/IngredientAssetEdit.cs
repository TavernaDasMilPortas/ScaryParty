using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    // Restore existing assets and remove only assets created by this operation if a write fails.
    internal sealed class IngredientAssetEdit : IDisposable
    {
        private readonly Dictionary<UnityEngine.Object, string> snapshots = new Dictionary<UnityEngine.Object, string>();
        private readonly List<string> created = new List<string>();
        private readonly int undoGroup;
        private bool committed;

        public IngredientAssetEdit()
        {
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Configurar ingrediente completo");
        }

        public void Touch(UnityEngine.Object asset)
        {
            if (asset == null || snapshots.ContainsKey(asset)) return;
            snapshots.Add(asset, EditorJsonUtility.ToJson(asset));
            Undo.RecordObject(asset, "Configurar ingrediente completo");
        }

        public T Create<T>(string folder, string name) where T : ScriptableObject
        {
            EnsureFolder(folder);
            return CreateAt<T>(AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".asset"));
        }

        public T CreateAt<T>(string path) where T : ScriptableObject
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("O destino já está ocupado por outro asset: " + path);
            EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            created.Add(path);
            return asset;
        }

        // Imported model roots can retain translations from the modelling scene.
        // Wrap only clearly displaced FBXs. A prefab authored by hand keeps its own pivot.
        public GameObject CenterImportedModel(GameObject source)
        {
            if (source == null) return null;
            string path = AssetDatabase.GetAssetPath(source);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
                AssetDatabase.LoadMainAssetAtPath(path) != source) return source;

            const string folder = "Assets/Piaaria/ScriptableObjects/Pizzeria/Guided/Modelos";
            string target = folder + "/" + source.name + "_" + AssetDatabase.AssetPathToGUID(path) +
                "_" + AssetDatabase.GetAssetDependencyHash(path) + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(target);
            if (existing != null) return existing;

            var root = new GameObject(source.name + "_Centrado");
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) return source;
                var bounds = renderers[0].bounds;
                for (int index = 1; index < renderers.Length; index++)
                    bounds.Encapsulate(renderers[index].bounds);
                float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (largest <= Mathf.Epsilon || bounds.center.magnitude <= largest) return source;

                instance.transform.position -= bounds.center;
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                EnsureFolder(folder);
                var result = PrefabUtility.SaveAsPrefabAsset(root, target, out bool saved);
                if (!saved || result == null)
                    throw new InvalidOperationException("Falha ao centralizar " + source.name);
                created.Add(target);
                return result;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // Copy only edited slots into ingredient-owned materials. Never reimport the FBX or
        // mutate another item's shared source material. Both the copies and prefab variants
        // participate in the same rollback as the ingredient definition and its catalogs.
        public GameObject ApplyMaterialColors(GameObject model, IReadOnlyDictionary<Material, Color> colors,
            Dictionary<Material, Material> copies, Dictionary<GameObject, GameObject> variants)
        {
            if (model == null || colors == null || colors.Count == 0) return model;
            if (variants.TryGetValue(model, out var cached)) return cached;
            bool needsVariant = false;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                foreach (var mat in renderer.sharedMaterials)
                    if (mat != null && colors.ContainsKey(mat)) needsVariant = true;
            if (!needsVariant) return model;

            const string folder = "Assets/Piaaria/ScriptableObjects/Pizzeria/Guided/Modelos";
            EnsureFolder(folder);
            var instance = PrefabUtility.InstantiatePrefab(model) as GameObject;
            if (instance == null) throw new InvalidOperationException("Não foi possível instanciar " + model.name);
            try
            {
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var source = materials[i];
                        if (source == null || !colors.TryGetValue(source, out var color)) continue;
                        if (!copies.TryGetValue(source, out var copy))
                        {
                            string property = IngredientMaterialStudio.ColorProperty(source);
                            if (property == null) continue;
                            copy = new Material(source);
                            copy.SetColor(property, color);
                            string matPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/IngredientColor_" + source.name.Replace('/', '_').Replace('\\', '_') + ".mat");
                            AssetDatabase.CreateAsset(copy, matPath);
                            created.Add(matPath);
                            copies.Add(source, copy);
                        }
                        materials[i] = copy;
                        changed = true;
                    }
                    if (changed)
                    {
                        renderer.sharedMaterials = materials;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    }
                }
                string prefabPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + model.name.Replace('/', '_').Replace('\\', '_') + "_Cores.prefab");
                var result = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath, out bool saved);
                if (!saved || result == null) throw new InvalidOperationException("Falha ao salvar cores de " + model.name);
                created.Add(prefabPath);
                variants.Add(model, result);
                return result;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }

        public void Commit()
        {
            foreach (var asset in snapshots.Keys) EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undoGroup);
            committed = true;
        }

        public void Dispose()
        {
            if (committed) return;
            Undo.RevertAllDownToGroup(undoGroup);
            foreach (var pair in snapshots)
            {
                if (pair.Key == null || created.Contains(AssetDatabase.GetAssetPath(pair.Key))) continue;
                EditorJsonUtility.FromJsonOverwrite(pair.Value, pair.Key);
                EditorUtility.SetDirty(pair.Key);
            }
            foreach (string path in created) AssetDatabase.DeleteAsset(path);
            AssetDatabase.SaveAssets();
        }
    }
}
