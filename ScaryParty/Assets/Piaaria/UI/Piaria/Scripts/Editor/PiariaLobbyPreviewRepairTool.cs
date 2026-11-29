using System.IO;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.UI.Piaria.Editor
{
    /// <summary>
    /// Ferramenta de reparo para recriar Assets/Resources/PiariaLobbyPreview.prefab
    /// como um prefab limpo (apenas componentes visuais), evitando erros de PPtr/PrefabInstance.
    /// </summary>
    public static class PiariaLobbyPreviewRepairTool
    {
        private const string SourceVisualPath = "Assets/Piaaria/Prefabs/Characters/CharacterVisual.prefab";
        private const string TargetPrefabPath = "Assets/Resources/PiariaLobbyPreview.prefab";

        [MenuItem("Tools/Scary Party/Setup/Recriar PiariaLobbyPreview")]
        public static void RecreateLobbyPreviewPrefab()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceVisualPath);
            if (source == null)
            {
                Debug.LogError($"[PiariaLobbyPreviewRepairTool] Prefab fonte não encontrado em '{SourceVisualPath}'.");
                return;
            }

            string targetDir = Path.GetDirectoryName(TargetPrefabPath);
            if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            var instance = Object.Instantiate(source);
            instance.name = "PiariaLobbyPreview";

            try
            {
                // Mantém apenas componentes visuais permitidos pelo CharacterPreviewRig.
                var components = instance.GetComponentsInChildren<Component>(true);
                for (int i = components.Length - 1; i >= 0; i--)
                {
                    var c = components[i];
                    if (c == null) continue;
                    if (c is Transform || c is Animator || c is SkinnedMeshRenderer || c is MeshRenderer || c is MeshFilter)
                        continue;

                    Object.DestroyImmediate(c);
                }

                var saved = PrefabUtility.SaveAsPrefabAsset(instance, TargetPrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (saved != null)
                {
                    Debug.Log($"[PiariaLobbyPreviewRepairTool] Prefab recriado com sucesso em '{TargetPrefabPath}'.", saved);
                    EditorGUIUtility.PingObject(saved);
                }
                else
                {
                    Debug.LogError($"[PiariaLobbyPreviewRepairTool] Falha ao salvar '{TargetPrefabPath}'.");
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
    }
}
