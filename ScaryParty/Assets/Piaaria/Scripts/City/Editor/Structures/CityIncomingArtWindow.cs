using UnityEditor;
using UnityEngine;
using ScaryParty.City.Editor.Modular;

namespace ScaryParty.City.Editor
{
    // Compatibility shortcut: the City Builder is now the sole authoring surface.
    public sealed class CityIncomingArtWindow : EditorWindow
    {
        [MenuItem("Tools/Scary Party/Wizards/Cidade/Importar arte urbana recebida")]
        static void Open()
        {
            ModularCityPreviewWindow.OpenWindow();
            Debug.Log("[City Builder] Abra a aba Arte urbana para importar, revisar e aprovar modelos.");
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox("O importador foi integrado à aba Arte urbana do City Builder.", MessageType.Info);
            if (GUILayout.Button("Abrir City Builder")) { Open(); Close(); }
        }
    }
}
