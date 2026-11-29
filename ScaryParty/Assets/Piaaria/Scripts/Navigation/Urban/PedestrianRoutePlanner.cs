using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using ScaryParty.Navigation.Core;

namespace ScaryParty.Navigation.Urban
{
    /// <summary>
    /// High-level route planner for pedestrians.
    /// Evaluates paths across sidewalks, identifies when crosswalk crossings are needed,
    /// and ensures agents prioritize pedestrian areas over roadways.
    /// </summary>
    public static class PedestrianRoutePlanner
    {
        public static bool TryFindPedestrianPath(Vector3 start, Vector3 destination, out NavMeshPath path)
        {
            path = new NavMeshPath();
            int pedestrianMask = NavigationRegion.GetPedestrianAreaMask();

            return NavigationWorldManager.TrySampleNear(start, out var startHit, 1f, pedestrianMask) &&
                NavigationWorldManager.TrySampleNear(destination, out var destHit, 1f, pedestrianMask) &&
                NavMesh.CalculatePath(startHit.position, destHit.position, pedestrianMask, path) &&
                path.status == NavMeshPathStatus.PathComplete;
        }

        public static PedestrianCrossing FindNearestCrosswalk(Vector3 position, IReadOnlyList<PedestrianCrossing> crossings, float maxRadius = 30f)
        {
            if (crossings == null || crossings.Count == 0) return null;

            PedestrianCrossing nearest = null;
            float bestDistSqr = maxRadius * maxRadius;

            for (int i = 0; i < crossings.Count; i++)
            {
                var c = crossings[i];
                if (c == null) continue;

                float d2 = (c.transform.position - position).sqrMagnitude;
                if (d2 < bestDistSqr)
                {
                    bestDistSqr = d2;
                    nearest = c;
                }
            }

            return nearest;
        }
    }
}
