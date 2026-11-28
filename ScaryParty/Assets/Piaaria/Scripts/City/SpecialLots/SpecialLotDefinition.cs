using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.City.SpecialLots
{
    public enum SpecialLotType
    {
        Court = 0,
        Plaza = 1
    }

    public enum CourtSizePresetKind
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    public enum PlazaLayoutArchetype
    {
        Linear = 0,
        Central = 1,
        Cross = 2,
        Corner = 3
    }

    [Serializable]
    public struct SpecialLotAnchorData
    {
        public string anchorId;
        public string kind;
        public Vector3 worldPosition;
        public Vector3 worldForward;
    }

    [Serializable]
    public struct PlazaPathSegmentData
    {
        public Vector3 startWorld;
        public Vector3 endWorld;
        public float width;
    }

    [Serializable]
    public struct SpecialLotCandidateRejection
    {
        public int blockIndex;
        public SpecialLotType lotType;
        public string presetId;
        public string reason;
    }

    [Serializable]
    public class SpecialLotPlanReport
    {
        public int eligibleBlocks;
        public int targetCourtCount;
        public int targetPlazaCount;
        public int acceptedCourtCount;
        public int acceptedPlazaCount;
        public int estimatedPreSpecialDeliveryEligible;
        public int estimatedPostSpecialDeliveryEligible;
        public List<SpecialLotCandidateRejection> rejections = new List<SpecialLotCandidateRejection>();

        public Dictionary<string, int> CountRejectionsByReason()
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < rejections.Count; i++)
            {
                string r = string.IsNullOrEmpty(rejections[i].reason) ? "Unknown" : rejections[i].reason;
                counts[r] = counts.TryGetValue(r, out int c) ? c + 1 : 1;
            }
            return counts;
        }
    }
}
