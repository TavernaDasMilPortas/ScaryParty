using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ScaryParty.City.Editor.Urban;
using ScaryParty.City.UrbanProps;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.City.Editor.Tests
{
    [TestFixture]
    public class UrbanImportAndCatalogTests
    {
        [Test]
        public void Test01_All13SourceModelsExistInAssets()
        {
            string[] expectedRel =
            {
                "Courts/gol.fbx",
                "Courts/grade.fbx",
                "Courts/grade_furada_1.fbx",
                "Courts/grade_furada_2.fbx",
                "Plazas/arvore1.fbx",
                "Plazas/arvore2.fbx",
                "Plazas/arvore3.fbx",
                "Plazas/BANCO.fbx",
                "StreetProps/biicletario.fbx",
                "StreetProps/placaderua.fbx",
                "StreetProps/placadetransito.fbx",
                "StreetProps/ponto_de_onibus.fbx",
                "StreetProps/semaforo.fbx"
            };

            foreach (string rel in expectedRel)
            {
                string full = Path.Combine(Application.dataPath, "Piaaria/Art/City/Urban/SourceModels", rel);
                Assert.IsTrue(File.Exists(full), $"Modelo fonte ausente: {full}");
            }
        }

        [Test]
        public void Test02_CatalogValidatesAndIsOrderIndependent()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath);
            Assert.IsNotNull(catalog, "UrbanPropCatalog.asset não encontrado.");
            Assert.IsTrue(catalog.Validate(out var errors, out _), "Erros no catálogo: " + string.Join("; ", errors));

            uint sigBefore = catalog.ComputeDeterministicSignature();
            var originalOrder = new List<UrbanPropDefinition>(catalog.definitions);
            try
            {
                catalog.definitions.Reverse();
                catalog.RebuildIndex();
                uint sigAfter = catalog.ComputeDeterministicSignature();
                Assert.AreEqual(sigBefore, sigAfter, "Assinatura do catálogo não pode depender da ordem da lista.");
                Assert.IsNotNull(catalog.GetById(UrbanPropCatalog.IdStreetTrafficLight));
            }
            finally
            {
                catalog.definitions.Clear();
                catalog.definitions.AddRange(originalOrder);
                catalog.RebuildIndex();
            }
        }

        [Test]
        public void Test03_ImporterIsIdempotentWithoutDuplicates()
        {
            var cat1 = UrbanAssetImporter.ImportAndSyncAll(reapplyDefaults: false, showDialog: false);
            int count1 = cat1.definitions.Count;
            var cat2 = UrbanAssetImporter.ImportAndSyncAll(reapplyDefaults: false, showDialog: false);
            int count2 = cat2.definitions.Count;
            Assert.AreEqual(count1, count2, "Reexecução do importador duplicou definições no catálogo.");
            Assert.AreEqual(13, count2);
        }
    }
}
