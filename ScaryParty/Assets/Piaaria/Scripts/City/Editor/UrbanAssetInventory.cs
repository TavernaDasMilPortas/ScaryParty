using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.City.Editor.Urban
{
    [Serializable]
    public struct UrbanAssetInventoryEntry
    {
        public string propId;
        public string sourceFbxPath;
        public string prefabPath;
        public bool sourcePresent;
        public bool prefabPresent;
        public bool enabled;
        public Vector3 measuredBoundsCenter;
        public Vector3 measuredBoundsSize;
        public Vector3 pivotBaseLocalY;
        public int materialSlotsCount;
        public int colliderCount;
        public int anchorCount;
        public string status;
        public string notes;
    }

    /// <summary>
    /// Inventário persistente gerado pela importação e validação dos 13 modelos urbanos.
    /// </summary>
    public class UrbanAssetInventory : ScriptableObject
    {
        public string generatedAtIso;
        public string catalogSignatureHex;
        public List<UrbanAssetInventoryEntry> entries = new List<UrbanAssetInventoryEntry>();
    }
}
