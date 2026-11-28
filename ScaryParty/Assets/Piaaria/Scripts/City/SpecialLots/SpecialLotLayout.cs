using System;
using System.Collections.Generic;
using ScaryParty.City.UrbanProps;
using UnityEngine;

namespace ScaryParty.City.SpecialLots
{
    /// <summary>
    /// Dados puros e determinísticos de um lote especial planejado (quadra esportiva ou praça).
    /// Consumido por SpecialLotGenerator, CourtAssembler, PlazaAssembler, minimapa e validação.
    /// </summary>
    [Serializable]
    public class SpecialLotLayout
    {
        public string lotId;
        public SpecialLotType lotType;
        public string presetId;
        public int blockIndex;
        public ZoneType blockZone;

        public Vector3 worldCenter;
        public float yawDegrees;
        public Vector2 usableSize;
        public Vector2 reservedSize;
        public float externalMargin;
        public int targetEntrances;
        public PlazaLayoutArchetype plazaArchetype;

        public int localSeed;
        public int visualSeed;

        public int sourceEdgeIndex;
        public Vector3 edgeOutwardNormal;

        public BlockFiller.OBB2D reservedLotOBB;
        public List<BlockFiller.OBB2D> accessCorridorOBBs = new List<BlockFiller.OBB2D>();
        public List<Vector3> boundaryCorners = new List<Vector3>();
        public List<SpecialLotAnchorData> anchors = new List<SpecialLotAnchorData>();
        public List<PlazaPathSegmentData> walkways = new List<PlazaPathSegmentData>();

        public string GetDisplayLabel()
        {
            return lotType == SpecialLotType.Court ? "Quadra" : "Praça";
        }
    }
}
