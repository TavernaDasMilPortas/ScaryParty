using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ScaryParty.Pizzeria.Editor.Authoring;

namespace ScaryParty.Pizzeria.Editor.Tests
{
    public class IngredientMaterialTransactionTests
    {
        [Test]
        public void DraftColors_CreateIsolatedSlots_AndRollbackNewAssets()
        {
            const string folder = "Assets/__IngredientColorTransactionTest";
            Assert.IsFalse(AssetDatabase.IsValidFolder(folder));
            AssetDatabase.CreateFolder("Assets", "__IngredientColorTransactionTest");
            GameObject instance = null;
            try
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                Assert.IsNotNull(shader);
                var source = new Material(shader);
                string property = IngredientMaterialStudio.ColorProperty(source);
                Assert.IsNotNull(property);
                source.SetColor(property, Color.red);
                AssetDatabase.CreateAsset(source, folder + "/source.mat");
                instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
                instance.GetComponent<Renderer>().sharedMaterial = source;
                var prefab = PrefabUtility.SaveAsPrefabAsset(instance, folder + "/source.prefab");
                string variantPath;
                string copyPath;
                using (var edit = new IngredientAssetEdit())
                {
                    var colors = new Dictionary<Material, Color> { { source, Color.green } };
                    var copies = new Dictionary<Material, Material>();
                    var variants = new Dictionary<GameObject, GameObject>();
                    var variant = edit.ApplyMaterialColors(prefab, colors, copies, variants);
                    Assert.AreSame(variant, edit.ApplyMaterialColors(prefab, colors, copies, variants));
                    Assert.AreEqual(Color.red, source.GetColor(property));
                    Assert.AreEqual(Color.green, variant.GetComponent<Renderer>().sharedMaterial.GetColor(property));
                    Assert.AreSame(source, prefab.GetComponent<Renderer>().sharedMaterial);
                    variantPath = AssetDatabase.GetAssetPath(variant);
                    copyPath = AssetDatabase.GetAssetPath(copies[source]);
                    // Intentionally do not commit.
                }
                Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(variantPath));
                Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(copyPath));
                Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath(folder + "/source.prefab"));
            }
            finally
            {
                if (instance != null) Object.DestroyImmediate(instance);
                AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
