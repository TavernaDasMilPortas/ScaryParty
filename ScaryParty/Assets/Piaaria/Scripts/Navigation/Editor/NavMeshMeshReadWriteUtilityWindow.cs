#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.Navigation.Editor
{
    /// <summary>
    /// Utilitário Editor para inspecionar e habilitar Read/Write (isReadable)
    /// em modelos (FBX/OBJ) referenciados por prefabs, objetos ou pastas selecionadas,
    /// garantindo recorte exato de malhas no NavMeshBuilder em builds finais.
    /// </summary>
    public class NavMeshMeshReadWriteUtilityWindow : EditorWindow
    {
        private class ModelEntry
        {
            public string assetPath;
            public bool isReadable;
            public bool selected;
            public int meshCount;
        }

        private Object _targetAsset;
        private Vector2 _scroll;
        private readonly List<ModelEntry> _entries = new List<ModelEntry>();
        private string _statusMessage = "Selecione um Prefab, Modelo ou Pasta e clique em Analisar.";

        [MenuItem("Tools/Scary Party/Uso Comum/Inspeção/Habilitar Read-Write em Malhas (NavMesh)", false, 195)]
        public static void Open()
        {
            var window = GetWindow<NavMeshMeshReadWriteUtilityWindow>("Read/Write Malhas (NavMesh)");
            window.minSize = new Vector2(460f, 320f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Habilitar Read/Write em Malhas para NavMesh", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Selecione um Prefab (ex.: Pizzaria), um Modelo (FBX) ou uma Pasta no Project. " +
                "O utilitário lista os modelos importados com Read/Write desabilitado para que possam ser reimportados com segurança.",
                MessageType.Info);

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                _targetAsset = EditorGUILayout.ObjectField("Alvo (Prefab/Pasta/FBX)", _targetAsset, typeof(Object), true);
                if (GUILayout.Button("Usar Seleção", GUILayout.Width(100f)))
                {
                    _targetAsset = Selection.activeObject;
                    ScanSelection();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Analisar Alvo", GUILayout.Height(26f)))
                {
                    if (_targetAsset != null) ScanTargets(new[] { _targetAsset });
                    else ScanSelection();
                }

                bool hasPending = _entries.Exists(e => !e.isReadable && e.selected);
                using (new EditorGUI.DisabledScope(!hasPending))
                {
                    if (GUILayout.Button("Habilitar Read/Write nos Selecionados", GUILayout.Height(26f)))
                    {
                        ApplySelected();
                    }
                }
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(_statusMessage, EditorStyles.miniLabel);
            EditorGUILayout.Space(4f);

            using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
            {
                _scroll = scroll.scrollPosition;
                for (int i = 0; i < _entries.Count; i++)
                {
                    var entry = _entries[i];
                    using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUI.DisabledScope(entry.isReadable))
                        {
                            entry.selected = EditorGUILayout.Toggle(entry.selected, GUILayout.Width(18f));
                        }

                        if (GUILayout.Button(Path.GetFileName(entry.assetPath), EditorStyles.label, GUILayout.Width(180f)))
                        {
                            var asset = AssetDatabase.LoadAssetAtPath<Object>(entry.assetPath);
                            EditorGUIUtility.PingObject(asset);
                        }

                        EditorGUILayout.LabelField(entry.isReadable ? "Read/Write: ON" : "Read/Write: OFF",
                            entry.isReadable ? EditorStyles.miniLabel : EditorStyles.boldLabel, GUILayout.Width(105f));
                        EditorGUILayout.LabelField($"({entry.meshCount} malha(s))", EditorStyles.miniLabel, GUILayout.Width(85f));
                        EditorGUILayout.LabelField(entry.assetPath, EditorStyles.miniLabel);
                    }
                }
            }
        }

        private void ScanSelection()
        {
            if (Selection.objects == null || Selection.objects.Length == 0)
            {
                _entries.Clear();
                _statusMessage = "Nenhum objeto selecionado.";
                return;
            }
            ScanTargets(Selection.objects);
        }

        private void ScanTargets(Object[] targets)
        {
            _entries.Clear();
            var meshCountsByPath = new Dictionary<string, int>();
            var visitedMeshes = new HashSet<Mesh>();

            foreach (var target in targets)
            {
                if (target == null) continue;
                if (target is GameObject go)
                {
                    CollectFromGameObject(go, visitedMeshes, meshCountsByPath);
                    continue;
                }

                string path = AssetDatabase.GetAssetPath(target);
                if (string.IsNullOrEmpty(path)) continue;

                if (AssetDatabase.IsValidFolder(path))
                {
                    foreach (string guid in AssetDatabase.FindAssets("t:Model t:Prefab", new[] { path }))
                    {
                        string subPath = AssetDatabase.GUIDToAssetPath(guid);
                        CollectFromAssetPath(subPath, visitedMeshes, meshCountsByPath);
                    }
                }
                else
                {
                    CollectFromAssetPath(path, visitedMeshes, meshCountsByPath);
                }
            }

            foreach (var kvp in meshCountsByPath)
            {
                var importer = AssetImporter.GetAtPath(kvp.Key) as ModelImporter;
                if (importer == null) continue;
                _entries.Add(new ModelEntry
                {
                    assetPath = kvp.Key,
                    isReadable = importer.isReadable,
                    selected = !importer.isReadable,
                    meshCount = kvp.Value
                });
            }

            _entries.Sort((a, b) => string.CompareOrdinal(a.assetPath, b.assetPath));
            int disabledCount = _entries.FindAll(e => !e.isReadable).Count;
            _statusMessage = $"{_entries.Count} modelo(s) encontrado(s); {disabledCount} com Read/Write desabilitado.";
        }

        private static void CollectFromAssetPath(string assetPath, HashSet<Mesh> visitedMeshes, Dictionary<string, int> meshCountsByPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (go != null) CollectFromGameObject(go, visitedMeshes, meshCountsByPath);
        }

        private static void CollectFromGameObject(GameObject go, HashSet<Mesh> visitedMeshes, Dictionary<string, int> meshCountsByPath)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                RegisterMesh(mf.sharedMesh, visitedMeshes, meshCountsByPath);
            foreach (var mc in go.GetComponentsInChildren<MeshCollider>(true))
                RegisterMesh(mc.sharedMesh, visitedMeshes, meshCountsByPath);
        }

        private static void RegisterMesh(Mesh mesh, HashSet<Mesh> visitedMeshes, Dictionary<string, int> meshCountsByPath)
        {
            if (mesh == null || !visitedMeshes.Add(mesh)) return;
            string path = AssetDatabase.GetAssetPath(mesh);
            if (string.IsNullOrEmpty(path)) return;
            meshCountsByPath[path] = meshCountsByPath.TryGetValue(path, out int count) ? count + 1 : 1;
        }

        private void ApplySelected()
        {
            var toUpdate = _entries.FindAll(e => !e.isReadable && e.selected);
            if (toUpdate.Count == 0) return;

            if (!EditorUtility.DisplayDialog(
                "Habilitar Read/Write",
                $"Reimportar {toUpdate.Count} modelo(s) com Read/Write Enabled (isReadable = true)?\nIsso atualizará os arquivos .meta correspondentes.",
                "Sim, habilitar", "Cancelar"))
            {
                return;
            }

            int updated = 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var entry in toUpdate)
                {
                    var importer = AssetImporter.GetAtPath(entry.assetPath) as ModelImporter;
                    if (importer == null || importer.isReadable) continue;
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                    entry.isReadable = true;
                    entry.selected = false;
                    updated++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }

            _statusMessage = $"Read/Write habilitado em {updated} modelo(s).";
            UnityEngine.Debug.Log($"[NavMeshReadWriteUtility] {_statusMessage}");
        }
    }
}
#endif
