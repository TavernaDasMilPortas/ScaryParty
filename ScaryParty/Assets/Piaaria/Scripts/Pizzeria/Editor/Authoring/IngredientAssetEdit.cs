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
