using NUnit.Framework;
using ScaryParty.City.Editor.Urban;
using ScaryParty.City.SpecialLots;
using ScaryParty.City.UrbanProps;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.City.Editor.Tests
{
    [TestFixture]
    public class CourtAssemblyTests
    {
        [Test]
        public void Test01_AllPresetsHaveTwoGoalsContinuousFencesAndClearEntrance()
        {
            var profile = AssetDatabase.LoadAssetAtPath<CourtProfile>(UrbanAssetImporter.CourtProfilePath);
            var catalog = AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath);
            Assert.IsNotNull(profile);
            Assert.IsNotNull(catalog);

            foreach (var spec in profile.presets)
            {
                var lot = new SpecialLotLayout
                {
                    lotId = $"Test_{spec.presetId}",
                    lotType = SpecialLotType.Court,
                    usableSize = new Vector2(spec.usableLength, spec.usableWidth),
                    externalMargin = spec.externalMargin,
                    targetEntrances = spec.targetEntrances,
                    localSeed = 1001,
                    visualSeed = 2002
                };

                var plan = CourtAssembler.ComputeCourtPlan(lot, profile, catalog);
                Assert.AreEqual(2, plan.goals.Count, $"{spec.presetId} deve ter exatamente 2 gols.");
                Assert.Less(plan.goals[0].localPosition.x, 0f);
                Assert.Greater(plan.goals[1].localPosition.x, 0f);
                Assert.GreaterOrEqual(plan.entranceLocalPositions.Count, spec.targetEntrances);

                int openCount = 0;
                int expectedTotalSegments = plan.segmentsX * 2 + plan.segmentsZ * 2;
                Assert.AreEqual(expectedTotalSegments, plan.fenceSegments.Count);

                foreach (var seg in plan.fenceSegments)
                {
                    if (seg.isEntranceOpening)
                    {
                        openCount++;
                        Assert.IsTrue(seg.side == CourtFenceSide.NorthFront || seg.side == CourtFenceSide.SouthBack,
                            "Entrada não pode coincidir com extremidade de gol.");
                        Assert.Greater(seg.indexOnSide, 0, "Entrada não pode estar na esquina.");
                        Assert.Less(seg.indexOnSide, plan.segmentsX - 1, "Entrada não pode estar na esquina.");
                    }
                    else
                    {
                        Assert.IsFalse(string.IsNullOrEmpty(seg.propId));
                    }
                }
                Assert.AreEqual(plan.entranceLocalPositions.Count, openCount);
            }
        }

        [Test]
        public void Test02_RotatedCourtAssemblySpawnsAnchorsAndCleanlyDestroys()
        {
            var cfg = ScriptableObject.CreateInstance<CityConfig>();
            cfg.courtProfile = AssetDatabase.LoadAssetAtPath<CourtProfile>(UrbanAssetImporter.CourtProfilePath);
            cfg.urbanCatalog = AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath);

            float[] yaws = { 0f, 37f, 90f, 180f, 270f };
            try
            {
                foreach (float yaw in yaws)
                {
                    var lot = new SpecialLotLayout
                    {
                        lotId = $"RotCourt_{yaw}",
                        lotType = SpecialLotType.Court,
                        usableSize = new Vector2(24f, 14f),
                        externalMargin = 1.5f,
                        targetEntrances = 1,
                        worldCenter = new Vector3(10f, 0.52f, -15f),
                        yawDegrees = yaw,
                        localSeed = 500,
                        visualSeed = 600
                    };

                    GameObject go = CourtAssembler.AssembleCourt(lot, cfg, 0.52f, null);
                    try
                    {
                        Assert.IsNotNull(go);
                        Assert.GreaterOrEqual(lot.anchors.Count, 4);
                        Assert.IsNotNull(go.transform.Find("Anchors/Center"));
                        Assert.IsNotNull(go.transform.Find("Anchors/GoalA"));
                        Assert.IsNotNull(go.transform.Find("Anchors/GoalB"));
                        Assert.IsNotNull(go.transform.Find("Anchors/Entrance_0"));
                        Assert.IsNull(go.GetComponentInChildren<Rigidbody>());
                    }
                    finally
                    {
                        if (go != null) Object.DestroyImmediate(go);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
