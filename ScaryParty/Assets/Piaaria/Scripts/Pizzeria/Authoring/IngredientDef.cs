using UnityEngine;
using ScaryParty.Pizzeria.Domain.Types;

namespace ScaryParty.Pizzeria.Authoring
{
    [CreateAssetMenu(fileName = "Ingredient_", menuName = "Scary Party/Pizzeria/Ingredient Def")]
    public class IngredientDef : ScriptableObject
    {
        [Tooltip("ID numérico único e estável")]
        public int id;
        public string ingredientName;
        public ItemCategory category;
        public bool requiresPrep;
        [Tooltip("Asset do ingrediente resultante após preparo (se houver)")]
        public IngredientDef preparedIngredient;
        [Tooltip("ID de fallback para migração e compatibilidade")]
        public int preparedIngredientId;
        public Color placeholderColor = Color.white;
        [Tooltip("Modelo 3D do ingrediente na bancada, recipiente/pote ou na mão do personagem")]
        public GameObject placeholderPrefab;
        [Tooltip("Modelo 3D posicionado sobre a pizza (ex: fatia individual, presunto_pizza ou camada de cobertura)")]
        public GameObject pizzaVisualPrefab;

        public int EffectivePreparedIngredientId =>
            (preparedIngredient != null && preparedIngredient != this && preparedIngredient.id != id)
                ? preparedIngredient.id
                : preparedIngredientId;

        public GameObject EffectivePizzaVisualPrefab =>
            pizzaVisualPrefab != null
                ? pizzaVisualPrefab
                : (preparedIngredient != null && preparedIngredient != this ? preparedIngredient.pizzaVisualPrefab : null);
    }
}
