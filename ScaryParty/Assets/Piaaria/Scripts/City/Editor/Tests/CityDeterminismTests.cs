using System.Collections.Generic;
using NUnit.Framework;
using ScaryParty.City.Editor.Urban;
using ScaryParty.City.SpecialLots;
using ScaryParty.City.UrbanProps;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.City.Editor.Tests
{
    [TestFixture]
    public class CityDeterminismTests
    {
        [Test]
        public void Test01_100SeedsPurePlanningDeterminismAndNonOverlap()
        {
            var cfg = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CityConfig>("Assets/Piaaria/ScriptableObjects/DefaultCityConfig.asset"));
            Assert.IsNotNull(cfg);
            cfg.enableUrbanExpansion = true;

            try
            {
                for (int seed = 1; seed <= 100; seed++)
                {
                    var blocks = BuildTestBlocks(seed, cols: 4, rows: 4, blockSize: 44f);
                    var lots1 = SpecialLotPlanner.PlanLots(blocks, cfg, null, -1, seed, out _);
                    var lots2 = SpecialLotPlanner.PlanLots(blocks, cfg, null, -1, seed, out _);

                    Assert.AreEqual(lots1.Count, lots2.Count, $"Seed {seed}: contagem divergente.");
                    for (int i = 0; i < lots1.Count; i++)
                    {
                        Assert.AreEqual(lots1[i].lotId, lots2[i].lotId, $"Seed {seed}: lotId divergente.");
                        Assert.AreEqual(lots1[i].worldCenter, lots2[i].worldCenter, $"Seed {seed}: posição divergente.");
                        for (int j = i + 1; j < lots1.Count; j++)
                        {
                            if (lots1[i].blockIndex == lots1[j].blockIndex)
                            {
                                Assert.IsFalse(BlockFiller.OBBOverlap(lots1[i].reservedLotOBB, lots1[j].reservedLotOBB, out _, out _),
                                    $"Seed {seed}: overlap entre {lots1[i].lotId} e {lots1[j].lotId}.");
                            }
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Test02_VisualOnlyWeightChangeAndCatalogShuffleDoNotAlterSpecialLotLayout()
        {
            var cfg = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CityConfig>("Assets/Piaaria/ScriptableObjects/DefaultCityConfig.asset"));
            var cat = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath));
            var courtProf = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CourtProfile>(UrbanAssetImporter.CourtProfilePath));
            cfg.urbanCatalog = cat;
            cfg.courtProfile = courtProf;
            cfg.enableUrbanExpansion = true;

            try
            {
                var blocks = BuildTestBlocks(42, cols: 4, rows: 4, blockSize: 44f);
                var baseline = SpecialLotPlanner.PlanLots(blocks, cfg, null, -1, 42, out _);
                uint sigBase = CityGenerationManifest.ComputeConfigAndCatalogSignature(cfg);

                // Embaralha ordem do catálogo e altera peso visual das grades
                cat.definitions.Reverse();
                cat.RebuildIndex();
                courtProf.hole1FenceWeight = 0.45f;
                courtProf.solidFenceWeight = 0.45f;
                courtProf.hole2FenceWeight = 0.10f;

                var afterVisual = SpecialLotPlanner.PlanLots(blocks, cfg, null, -1, 42, out _);
                Assert.AreEqual(baseline.Count, afterVisual.Count);
                for (int i = 0; i < baseline.Count; i++)
                {
                    Assert.AreEqual(baseline[i].lotId, afterVisual[i].lotId);
                    Assert.AreEqual(baseline[i].worldCenter, afterVisual[i].worldCenter);
                }

                // A assinatura do catálogo deve permanecer igual após apenas reordenar definições
                courtProf.hole1FenceWeight = 0.11f;
                courtProf.solidFenceWeight = 0.78f;
                courtProf.hole2FenceWeight = 0.11f;
                Assert.AreEqual(sigBase, CityGenerationManifest.ComputeConfigAndCatalogSignature(cfg));
            }
            finally
            {
                Object.DestroyImmediate(courtProf);
                Object.DestroyImmediate(cat);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Test03_FeatureOffReturnsZeroSpecialLotsAndZeroUrbanProps()
        {
            var cfg = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CityConfig>("Assets/Piaaria/ScriptableObjects/DefaultCityConfig.asset"));
            cfg.enableUrbanExpansion = false;

            try
            {
                var blocks = BuildTestBlocks(12345, cols: 4, rows: 4, blockSize: 44f);
                var lots = SpecialLotPlanner.PlanLots(blocks, cfg, null, -1, 12345, out _);
                Assert.AreEqual(0, lots.Count, "Feature off não deve planejar lotes especiais.");

                var data = ScriptableObject.CreateInstance<CityData>();
                data.Initialize(4, 4, 60f, 60f, 8f);
                var props = UrbanPropPlacementSolver.Solve(data, cfg, null, null, null, new UrbanOccupancyMap(), 12345);
                Assert.AreEqual(0, props.Props.Count, "Feature off não deve posicionar props urbanos.");
                Object.DestroyImmediate(data);
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        private static List<BlockInfo> BuildTestBlocks(int seed, int cols, int rows, float blockSize)
        {
            var blocks = new List<BlockInfo>();
            var rng = new System.Random(seed);
            float step = blockSize + 18f;
            for (int x = 0; x < cols; x++)
            {
                for (int z = 0; z < rows; z++)
                {
                    float cx = (x - (cols - 1) * 0.5f) * step;
                    float cz = (z - (rows - 1) * 0.5f) * step;
                    float w = blockSize + (float)(rng.NextDouble() - 0.5d) * 4f;
                    float d = blockSize + (float)(rng.NextDouble() - 0.5d) * 4f;
                    float hw = w * 0.5f;
                    float hd = d * 0.5f;
                    Vector3[] poly =
                    {
                        new Vector3(cx - hw, 0, cz - hd), new Vector3(cx + hw, 0, cz - hd),
                        new Vector3(cx + hw, 0, cz + hd), new Vector3(cx - hw, 0, cz + hd)
                    };
                    blocks.Add(new BlockInfo
                    {
                        worldCenter = new Vector3(cx, 0, cz),
                        size = new Vector3(w, 0, d),
                        zoneType = (x + z) % 2 == 0 ? ZoneType.Commercial : ZoneType.Residential,
                        polygon = poly,
                        area = w * d,
                        deliveryPointIndices = new List<int>()
                    });
                }
            }
            return blocks;
        }
    }
}
