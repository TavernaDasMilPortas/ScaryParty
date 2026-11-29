using System;

namespace ScaryParty.City.UrbanProps
{
    public enum UrbanPropCategory
    {
        CourtGoal = 0,
        CourtFence = 1,
        Tree = 2,
        Bench = 3,
        BusStop = 4,
        BikeRack = 5,
        StreetSign = 6,
        TrafficSign = 7,
        TrafficLight = 8
    }

    public enum UrbanColliderKind
    {
        None = 0,
        Box = 1,
        Capsule = 2
    }

    public enum UrbanCollisionMode
    {
        SolidBlocking = 0,
        TrunkOnlyWalkUnder = 1,
        CanopyWalkUnder = 2
    }

    public enum UrbanPlacementSide
    {
        SidewalkOrRecess = 0,
        PlazaInterior = 1,
        CourtPerimeter = 2,
        IntersectionCorner = 3,
        IntersectionApproach = 4
    }
}
