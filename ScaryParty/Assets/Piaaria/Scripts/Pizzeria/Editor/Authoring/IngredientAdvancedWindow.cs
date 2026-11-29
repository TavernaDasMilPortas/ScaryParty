using UnityEditor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using ScaryParty.Pizzeria.Authoring;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    public sealed class IngredientAdvancedWindow : OdinEditorWindow
    {
        [ShowInInspector, InlineProperty, HideLabel]
        private object editor;

        public static void OpenFlow(IngredientDef ingredient)
        {
            var config = AssetDatabase.LoadAssetAtPath<PizzeriaConfig>("Assets/Piaaria/ScriptableObjects/Pizzeria/PizzeriaConfig_PizzeriaModular_Manual.asset");
            var window = GetWindow<IngredientAdvancedWindow>("Configurar ingrediente");
            window.editor = new IngredientSetupFlow(config, ingredient);
            window.Show();
        }

        public static void Open(IngredientDef ingredient)
        {
            var window = GetWindow<IngredientAdvancedWindow>("Poses do ingrediente");
            window.editor = new IngredientUnifiedEditor(ingredient);
            window.Show();
        }
    }
}
