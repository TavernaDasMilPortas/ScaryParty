using System;
using NUnit.Framework;
using ScaryParty.City.Editor.Urban;
using ScaryParty.City.SpecialLots;
using ScaryParty.City.UrbanProps;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.City.Editor.Tests
{
    [TestFixture]
    public class PlazaAssemblyTests
    {
        [Test]
        public void Test01_AllFourArchetypesProduceConnectedWalkwaysBenchesAndTrees()
        {
            var profile = AssetDatabase.LoadAssetAtPath<PlazaProfile>(UrbanAssetImporter.PlazaProfilePath);
            var catalog = AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath);
            Assert.IsNotNull(profile);
            Assert.IsNotNull(catalog);

            foreach (PlazaLayoutArchetype arch in Enum.GetValues(typeof(PlazaLayoutArchetype)))
            {
                var lot = new SpecialLotLayout
                {
                    lotId = $"TestPlaza_{arch}",
                    lotType = SpecialLotType.Plaza,
                    plazaArchetype = arch,
                    usableSize = new Vector2(22f, 16f),
                    externalMargin = 1.0f,
                    localSeed = 404 + (int)arch,
                    visualSeed = 808 + (int)arch
                };

                var plan = PlazaAssembler.ComputePlazaPlan(lot, profile, catalog);
                Assert.GreaterOrEqual(plan.walkwayRects.Count, 2, $"{arch} sem rede de caminhos.");
                Assert.GreaterOrEqual(plan.entrances.Count, 2, $"{arch} deve conectar pelo menos 2 acessos.");
                Assert.GreaterOrEqual(plan.benches.Count, 1, $"{arch} sem bancos acessíveis.");
                Assert.GreaterOrEqual(plan.trees.Count, 1, $"{arch} sem árvores válidas nos canteiros.");

                for (int i = 0; i < plan.trees.Count; i++)
                {
                    for (int j = i + 1; j < plan.trees.Count; j++)
                    {
                        float d = Vector3.Distance(plan.trees[i].localPosition, plan.trees[j].localPosition);
                        Assert.GreaterOrEqual(d, profile.minTreeSpacing - 0.01f, "Árvores muito próximas.");
                    }
                }
            }
        }

        [Test]
        public void Test02_DisabledTree01FallsBackExplicitlyToValidVariants()
        {
            var profile = AssetDatabase.LoadAssetAtPath<PlazaProfile>(UrbanAssetImporter.PlazaProfilePath);
            var catalog = AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath);
            var tree1 = catalog.GetById(UrbanPropCatalog.IdPlazaTree01);
            bool prevEnabled = tree1.enabled;

            try
            {
                tree1.enabled = false;
                var lot = new SpecialLotLayout
                {
                    lotId = "FallbackTreePlaza",
                    lotType = SpecialLotType.Plaza,
                    plazaArchetype = PlazaLayoutArchetype.Central,
                    usableSize = new Vector2(24f, 18f),
                    externalMargin = 1.0f,
                    localSeed = 999,
                    visualSeed = 111
                };
                var plan = PlazaAssembler.ComputePlazaPlan(lot, profile, catalog);
                Assert.GreaterOrEqual(plan.warnings.Count, 1);
                Assert.IsTrue(plan.trees.TrueForAll(t => t.propId != UrbanPropCatalog.IdPlazaTree01));
                Assert.GreaterOrEqual(plan.trees.Count, 1);
            }
            finally
            {
                tree1.enabled = prevEnabled;
            }
        }
    }
}
