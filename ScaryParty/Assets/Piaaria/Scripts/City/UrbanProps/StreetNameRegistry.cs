using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    [Serializable]
    public class LogicalStreetInfo
    {
        public int logicalStreetId;
        public StreetType streetType;
        public string streetName;
        public List<int> edgeIds = new List<int>();
    }

    /// <summary>
    /// Agrupa segmentos colineares do StreetGraph em ruas lógicas contínuas
    /// e atribui nomes determinísticos por seed sem alterar endereços de entrega.
    /// </summary>
    public class StreetNameRegistry
    {
        private readonly List<LogicalStreetInfo> _streets = new List<LogicalStreetInfo>();
        private readonly Dictionary<int, LogicalStreetInfo> _byEdgeId = new Dictionary<int, LogicalStreetInfo>();

        public IReadOnlyList<LogicalStreetInfo> Streets => _streets;

        public static StreetNameRegistry Build(StreetGraph graph, UrbanPropProfile profile, int citySeed)
        {
            var registry = new StreetNameRegistry();
            if (graph == null || graph.edges == null || graph.nodes == null || graph.edges.Count == 0)
            {
                return registry;
            }

            var sortedEdges = new List<StreetEdge>(graph.edges);
            sortedEdges.Sort((a, b) => a.id.CompareTo(b.id));

            var edgeById = new Dictionary<int, StreetEdge>(sortedEdges.Count);
            for (int i = 0; i < sortedEdges.Count; i++)
            {
                edgeById[sortedEdges[i].id] = sortedEdges[i];
            }

            var visited = new HashSet<int>();
            const float collinearCosThreshold = 0.9063f; // cos(25°)

            for (int i = 0; i < sortedEdges.Count; i++)
            {
                StreetEdge seedEdge = sortedEdges[i];
                if (!visited.Add(seedEdge.id)) continue;

                var chain = new List<int> { seedEdge.id };

                // Estende nos dois sentidos (nodeB para frente, nodeA para trás)
                ExtendChain(graph, edgeById, visited, chain, seedEdge, seedEdge.nodeB, forward: true, collinearCosThreshold);
                ExtendChain(graph, edgeById, visited, chain, seedEdge, seedEdge.nodeA, forward: false, collinearCosThreshold);

                var info = new LogicalStreetInfo
                {
                    logicalStreetId = registry._streets.Count,
                    streetType = seedEdge.streetType,
                    edgeIds = chain
                };
                registry._streets.Add(info);
                for (int c = 0; c < chain.Count; c++)
                {
                    registry._byEdgeId[chain[c]] = info;
                }
            }

            AssignDeterministicNames(registry._streets, profile, citySeed);
            return registry;
        }

        public string GetStreetNameForEdge(int edgeId)
        {
            return _byEdgeId.TryGetValue(edgeId, out var info) ? info.streetName : "Rua Central";
        }

        public LogicalStreetInfo GetStreetForEdge(int edgeId)
        {
            return _byEdgeId.TryGetValue(edgeId, out var info) ? info : null;
        }

        private static void ExtendChain(
            StreetGraph graph,
            Dictionary<int, StreetEdge> edgeById,
            HashSet<int> visited,
            List<int> chain,
            StreetEdge startEdge,
            int startNodeId,
            bool forward,
            float cosThreshold)
        {
            int curEdgeId = startEdge.id;
            int curNodeId = startNodeId;
            Vector3 curDir = GetDirectedEdgeVector(graph, startEdge, curNodeId);
            if (curDir.sqrMagnitude < 0.0001f) return;

            for (int guard = 0; guard < 64; guard++)
            {
                if (curNodeId < 0 || curNodeId >= graph.nodes.Count) break;
                StreetNode node = graph.nodes[curNodeId];
                if (node.connectedEdges == null || node.connectedEdges.Count == 0) break;

                int bestNextId = -1;
                float bestDot = cosThreshold;

                var candidates = new List<int>(node.connectedEdges);
                candidates.Sort();

                for (int k = 0; k < candidates.Count; k++)
                {
                    int candId = candidates[k];
                    if (candId == curEdgeId || visited.Contains(candId)) continue;
                    if (!edgeById.TryGetValue(candId, out StreetEdge candEdge)) continue;
                    if (candEdge.streetType != startEdge.streetType) continue;

                    int otherNode = candEdge.nodeA == curNodeId ? candEdge.nodeB : candEdge.nodeA;
                    Vector3 outDir = GetDirectedEdgeVector(graph, candEdge, otherNode);
                    float dot = Vector3.Dot(curDir, outDir);
                    if (dot >= bestDot)
                    {
                        bestDot = dot;
                        bestNextId = candId;
                    }
                }

                if (bestNextId < 0) break;
                visited.Add(bestNextId);
                if (forward) chain.Add(bestNextId);
                else chain.Insert(0, bestNextId);

                StreetEdge nextEdge = edgeById[bestNextId];
                int nextNode = nextEdge.nodeA == curNodeId ? nextEdge.nodeB : nextEdge.nodeA;
                curDir = GetDirectedEdgeVector(graph, nextEdge, nextNode);
                curEdgeId = bestNextId;
                curNodeId = nextNode;
            }
        }

        private static Vector3 GetDirectedEdgeVector(StreetGraph graph, StreetEdge edge, int toNodeId)
        {
            int fromNodeId = edge.nodeA == toNodeId ? edge.nodeB : edge.nodeA;
            if (fromNodeId < 0 || fromNodeId >= graph.nodes.Count || toNodeId < 0 || toNodeId >= graph.nodes.Count)
                return Vector3.zero;
            Vector3 v = graph.nodes[toNodeId].worldPosition - graph.nodes[fromNodeId].worldPosition;
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.zero;
        }

        private static void AssignDeterministicNames(List<LogicalStreetInfo> streets, UrbanPropProfile profile, int citySeed)
        {
            var pool = (profile != null && profile.streetNames != null && profile.streetNames.Count > 0)
                ? profile.streetNames
                : new List<string> { "Av. Central", "Rua da Pizzaria", "Rua das Oliveiras", "Rua da Praça", "Rua do Forno", "Alameda dos Ipês" };

            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < streets.Count; i++)
            {
                LogicalStreetInfo s = streets[i];
                int baseSeed = UrbanDeterminism.DeriveSeed(citySeed, UrbanDeterminism.SubsystemStreetNames, s.logicalStreetId, (int)s.streetType);
                int startIdx = Mathf.Abs(baseSeed) % pool.Count;

                string chosen = null;
                for (int offset = 0; offset < pool.Count; offset++)
                {
                    string candidate = pool[(startIdx + offset) % pool.Count];
                    if (s.streetType == StreetType.Avenue && !candidate.StartsWith("Av.", StringComparison.OrdinalIgnoreCase))
                    {
                        candidate = "Av. " + candidate.Replace("Rua ", "").Replace("Travessa ", "");
                    }

                    if (usedNames.Add(candidate))
                    {
                        chosen = candidate;
                        break;
                    }
                }

                if (string.IsNullOrEmpty(chosen))
                {
                    string baseName = pool[startIdx];
                    int suffix = 2;
                    while (!usedNames.Add($"{baseName} {ToRoman(suffix)}")) suffix++;
                    chosen = $"{baseName} {ToRoman(suffix)}";
                }

                s.streetName = chosen;
            }
        }

        private static string ToRoman(int number)
        {
            if (number == 2) return "II";
            if (number == 3) return "III";
            if (number == 4) return "IV";
            if (number == 5) return "V";
            return number.ToString();
        }
    }
}
