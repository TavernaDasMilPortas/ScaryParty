using System.Collections.Generic;
using NUnit.Framework;
using ScaryParty.City.Modular;
using ScaryParty.City.SpecialLots;
using ScaryParty.City.UrbanProps;
using UnityEngine;

namespace ScaryParty.City.Editor.Tests
{
    [TestFixture]
    public class SpecialLotTests
    {
        private CityConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<CityConfig>();
            _config.enableUrbanExpansion = true;
            _config.maxSpecialLotBlockShare = 0.20f;
            _config.minimumDeliveryPoints = 4;
            _config.courtProfile = ScriptableObject.CreateInstance<CourtProfile>();
            _config.plazaProfile = ScriptableObject.CreateInstance<PlazaProfile>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null)
            {
                if (_config.courtProfile != null) Object.DestroyImmediate(_config.courtProfile);
                if (_config.plazaProfile != null) Object.DestroyImmediate(_config.plazaProfile);
                Object.DestroyImmediate(_config);
            }
        }

        [Test]
        public void Test01_ConcaveAndDiagonalPolygonsStayStrictlyContained()
        {
            var blocks = new List<BlockInfo>();
            // Quarteirão côncavo em L grande + 4 retângulos + 1 diagonal
            Vector3[] lPoly =
            {
                new Vector3(-30, 0, -30), new Vector3(30, 0, -30), new Vector3(30, 0, 0),
                new Vector3(0, 0, 0), new Vector3(0, 0, 30), new Vector3(-30, 0, 30)
            };
            blocks.Add(new BlockInfo { worldCenter = new Vector3(-5, 0, -5), size = new Vector3(60, 0, 60), zoneType = ZoneType.Commercial, polygon = lPoly, area = 2700f });

            for (int i = 0; i < 6; i++)
            {
                float cx = (i + 1) * 70f;
                Vector3[] rect =
                {
                    new Vector3(cx - 22, 0, -18), new Vector3(cx + 22, 0, -18),
                    new Vector3(cx + 22, 0, 18), new Vector3(cx - 22, 0, 18)
                };
                blocks.Add(new BlockInfo { worldCenter = new Vector3(cx, 0, 0), size = new Vector3(44, 0, 36), zoneType = ZoneType.Residential, polygon = rect, area = 44f * 36f });
            }

            var lots = SpecialLotPlanner.PlanLots(blocks, _config, null, -1, 12345, out var report);
            Assert.GreaterOrEqual(lots.Count, 1);
            Assert.LessOrEqual(lots.Count, Mathf.RoundToInt(report.eligibleBlocks * 0.20f) + 1);

            foreach (var lot in lots)
            {
                Vector3[] poly = blocks[lot.blockIndex].polygon;
                foreach (var corner in lot.boundaryCorners)
                {
                    Assert.IsTrue(PolygonUtils.IsPointInPolygon(new Vector2(corner.x, corner.z), poly, 0.05f),
                        $"Lote {lot.lotId} saiu do polígono da quadra {lot.blockIndex}.");
                }
            }
        }

        [Test]
        public void Test02_TinyCityPrioritizesCapAndExcludesPizzeriaFallbackBlock()
        {
            var blocks = new List<BlockInfo>();
            for (int i = 0; i < 3; i++)
            {
                float cx = i * 80f;
                Vector3[] rect = { new Vector3(cx - 20, 0, -20), new Vector3(cx + 20, 0, -20), new Vector3(cx + 20, 0, 20), new Vector3(cx - 20, 0, 20) };
                blocks.Add(new BlockInfo { worldCenter = new Vector3(cx, 0, 0), size = new Vector3(40, 0, 40), zoneType = ZoneType.Commercial, polygon = rect, area = 1600f });
            }

            var tinyLots = SpecialLotPlanner.PlanLots(blocks, _config, null, pizzeriaFallbackBlockIndex: 0, 777, out _);
            Assert.AreEqual(0, tinyLots.Count, "Cidade muito pequena (<=3 quadras) deve respeitar Floor(3*0.20)=0 sem forçar mínimos.");

            // Com 10 quadras e fallback na quadra 0, nenhuma reserva pode ocorrer na quadra 0
            for (int i = 3; i < 10; i++)
            {
                float cx = i * 80f;
                Vector3[] rect = { new Vector3(cx - 24, 0, -24), new Vector3(cx + 24, 0, -24), new Vector3(cx + 24, 0, 24), new Vector3(cx - 24, 0, 24) };
                blocks.Add(new BlockInfo { worldCenter = new Vector3(cx, 0, 0), size = new Vector3(48, 0, 48), zoneType = ZoneType.Residential, polygon = rect, area = 2304f });
            }

            var lots = SpecialLotPlanner.PlanLots(blocks, _config, null, pizzeriaFallbackBlockIndex: 0, 777, out _);
            Assert.IsTrue(lots.TrueForAll(l => l.blockIndex != 0), "Quadra de fallback da pizzaria deve ser excluída dos lotes especiais.");
        }

        [Test]
        public void Test03_ModularBuildingsRespectSpecialLotReservations()
        {
            Vector3[] rect = { new Vector3(-25, 0, -25), new Vector3(25, 0, -25), new Vector3(25, 0, 25), new Vector3(-25, 0, 25) };
            var blocks = new List<BlockInfo>
            {
                new BlockInfo { worldCenter = Vector3.zero, size = new Vector3(50, 0, 50), zoneType = ZoneType.Commercial, polygon = rect, area = 2500f }
            };
            for (int i = 1; i < 6; i++)
            {
                float cx = i * 70f;
                Vector3[] r = { new Vector3(cx - 25, 0, -25), new Vector3(cx + 25, 0, -25), new Vector3(cx + 25, 0, 25), new Vector3(cx - 25, 0, 25) };
                blocks.Add(new BlockInfo { worldCenter = new Vector3(cx, 0, 0), size = new Vector3(50, 0, 50), zoneType = ZoneType.Residential, polygon = r, area = 2500f });
            }

            var lots = SpecialLotPlanner.PlanLots(blocks, _config, null, -1, 4242, out _);
            Assert.GreaterOrEqual(lots.Count, 1);

            var targetLot = lots[0];
            var reserved = new List<BlockFiller.OBB2D> { targetLot.reservedLotOBB };
            reserved.AddRange(targetLot.accessCorridorOBBs);

            var buildings = ModularLotPlanner.PlanBlock(blocks[targetLot.blockIndex], _config, targetLot.blockIndex, 4242, reserved);
            foreach (var b in buildings)
            {
                Vector3 fwd = (b.worldRotation * Vector3.forward).normalized;
                Vector3 right = (b.worldRotation * Vector3.right).normalized;
                Vector3 center = b.worldPosition - fwd * (b.DepthMeters * 0.5f);
                var bObb = new BlockFiller.OBB2D
                {
                    center = new Vector2(center.x, center.z),
                    halfExtents = new Vector2(b.WidthMeters * 0.5f - 0.05f, b.DepthMeters * 0.5f - 0.05f),
                    axisX = new Vector2(right.x, right.z),
                    axisZ = new Vector2(fwd.x, fwd.z)
                };
                Assert.IsFalse(BlockFiller.OBBOverlap(bObb, targetLot.reservedLotOBB, out _, out _),
                    $"Prédio modular {b.buildingId} invadiu o lote especial {targetLot.lotId}.");
            }
        }
    }
}
