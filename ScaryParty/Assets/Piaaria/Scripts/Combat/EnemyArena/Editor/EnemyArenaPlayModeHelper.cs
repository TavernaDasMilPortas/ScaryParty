using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace ScaryParty.Combat.Monsters.Editor
{
    /// <summary>
    /// Garante que, ao dar Play com a cena EnemyArena aberta, o PlayMode inicie nela
    /// em vez de redirecionar para uma playModeStartScene configurada no Editor.
    /// </summary>
    [InitializeOnLoad]
    public static class EnemyArenaPlayModeHelper
    {
        static EnemyArenaPlayModeHelper()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;

            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && activeScene.name == "EnemyArena")
            {
                EditorSceneManager.playModeStartScene = null;
            }
        }
    }
}
