using System.Collections.Generic;
using NUnit.Framework;
using ScaryParty.City.Editor.Urban;
using ScaryParty.City.UrbanProps;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.City.Editor.Tests
{
    [TestFixture]
    public class UrbanPlacementTests
    {
        [Test]
        public void Test01_StreetNameRegistryChainsCollinearSegmentsDeterministically()
        {
            var graph = new StreetGraph();
            graph.nodes.Add(new StreetNode { id = 0, worldPosition = new Vector3(0, 0, 0), connectedEdges = new List<int> { 0 } });
            graph.nodes.Add(new StreetNode { id = 1, worldPosition = new Vector3(50, 0, 0), connectedEdges = new List<int> { 0, 1 } });
            graph.nodes.Add(new StreetNode { id = 2, worldPosition = new Vector3(100, 0, 0), connectedEdges = new List<int> { 1 } });
            graph.edges.Add(new StreetEdge { id = 0, nodeA = 0, nodeB = 1, length = 50f, streetType = StreetType.Avenue });
            graph.edges.Add(new StreetEdge { id = 1, nodeA = 1, nodeB = 2, length = 50f, streetType = StreetType.Avenue });

            var profile = AssetDatabase.LoadAssetAtPath<UrbanPropProfile>(UrbanAssetImporter.PropProfilePath);
            var regA = StreetNameRegistry.Build(graph, profile, 12345);
            var regB = StreetNameRegistry.Build(graph, profile, 12345);

            Assert.AreEqual(1, regA.Streets.Count, "Segmentos colineares da mesma avenida devem compartilhar uma rua lógica.");
            Assert.AreEqual(regA.GetStreetNameForEdge(0), regA.GetStreetNameForEdge(1));
            Assert.AreEqual(regA.GetStreetNameForEdge(0), regB.GetStreetNameForEdge(0));
        }

        [Test]
        public void Test02_PropsAvoidRoadAndRespectNarrowSidewalkSkip()
        {
            var cfg = ScriptableObject.CreateInstance<CityConfig>();
            cfg.enableUrbanExpansion = true;
            cfg.streetWidth = 10f;
            cfg.sidewalkWidth = 0.9f; // Calçada muito estreita (< minWalkableCorridor + abrigo)
            cfg.sidewalkHeight = 0.15f;
            cfg.urbanCatalog = AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath);
            cfg.urbanPropProfile = ScriptableObject.Instantiate(AssetDatabase.LoadAssetAtPath<UrbanPropProfile>(UrbanAssetImporter.PropProfilePath));
            cfg.urbanPropProfile.maxLotRecessDepth = 0.1f;

            try
            {
                var data = ScriptableObject.CreateInstance<CityData>();
                data.Initialize(2, 2, 60f, 60f, 10f);
                data.streetGraph.nodes.Add(new StreetNode { id = 0, worldPosition = new Vector3(0, 0, 0), connectedEdges = new List<int> { 0 } });
                data.streetGraph.nodes.Add(new StreetNode { id = 1, worldPosition = new Vector3(80, 0, 0), connectedEdges = new List<int> { 0 } });
                data.streetGraph.edges.Add(new StreetEdge { id = 0, nodeA = 0, nodeB = 1, length = 80f, streetType = StreetType.Avenue });

                var occ = new UrbanOccupancyMap(4f);
                occ.PopulateFromCity(data, cfg, null, null, null);
                var names = StreetNameRegistry.Build(data.streetGraph, cfg.urbanPropProfile, 555);
                var plan = UrbanPropPlacementSolver.Solve(data, cfg, null, null, names, occ, 555);

                Assert.AreEqual(0, plan.Report.busStopsPlaced, "Calçada estreita sem recuo deve pular ponto de ônibus em vez de encolher ou invadir via.");
                Assert.IsTrue(plan.Report.RejectionsByReason.ContainsKey("BusStop_NarrowSidewalkNoRecess"));

                // Agora com calçada larga (3m): ponto de ônibus deve ser colocado sem invadir a pista
                cfg.sidewalkWidth = 3.0f;
                var occWide = new UrbanOccupancyMap(4f);
                occWide.PopulateFromCity(data, cfg, null, null, null);
                var planWide = UrbanPropPlacementSolver.Solve(data, cfg, null, null, names, occWide, 555);
                Assert.GreaterOrEqual(planWide.Report.busStopsPlaced, 1);

                Object.DestroyImmediate(data);
            }
            finally
            {
                Object.DestroyImmediate(cfg.urbanPropProfile);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Test03_TrafficLightMultiLensUpdatesStatesCleanly()
        {
            var root = new GameObject("TL_TestRoot");
            var rGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var yGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var gGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var tl = root.AddComponent<TrafficLight>();
                tl.SetupMultiLens(rGo.GetComponent<Renderer>(), yGo.GetComponent<Renderer>(), gGo.GetComponent<Renderer>(), 0f, new[] { 1 }, 0, Vector3.zero, 6.5f);
                Assert.IsTrue(tl.ControlsEdge(1));
                Assert.IsFalse(tl.ControlsEdge(99));

                tl.currentState = TrafficLight.TrafficLightState.Red;
                Assert.IsTrue(tl.IsRed);
                tl.currentState = TrafficLight.TrafficLightState.Yellow;
                Assert.IsTrue(tl.IsYellow);
                tl.currentState = TrafficLight.TrafficLightState.Green;
                Assert.IsTrue(tl.IsGreen);
            }
            finally
            {
                Object.DestroyImmediate(gGo);
                Object.DestroyImmediate(yGo);
                Object.DestroyImmediate(rGo);
                Object.DestroyImmediate(root);
            }
        }
    }
}
