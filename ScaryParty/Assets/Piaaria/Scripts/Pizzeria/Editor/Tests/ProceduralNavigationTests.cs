#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using ScaryParty.Navigation.Core;
using ScaryParty.Pizzeria.Authoring;

namespace ScaryParty.Pizzeria.Editor.Tests
{
    public class ProceduralNavigationTests
    {
        [Test]
        public void PedestrianMask_ExcludesRoadAndUnknownAreas()
        {
            int road = NavMesh.GetAreaFromName(NavigationRegion.AreaRoad);
            Assert.GreaterOrEqual(road, 0);
            int mask = NavigationRegion.GetPedestrianAreaMask();
            Assert.AreEqual(0, mask & (1 << road));
            Assert.AreEqual(0, NavigationRegion.GetAreaMask("MissingArea_ForRegressionTest"));
            foreach (string area in new[] { NavigationRegion.AreaSidewalk, NavigationRegion.AreaCrosswalk, NavigationRegion.AreaPizzeriaInterior })
                Assert.AreNotEqual(0, mask & NavigationRegion.GetAreaMask(area), area);
        }

        [Test]
        public void PizzeriaSources_IdentifyFloorsAndIgnoreMovingDoorAndRoof()
        {
            var root = new GameObject("TestPizzeria");
            try
            {
                var floor = new GameObject("CustomSlab");
                floor.transform.SetParent(root.transform);
                floor.AddComponent<PizzeriaNodeIdentity>().category = PizzeriaHierarchyCategory.Architecture_Floors;
                Assert.IsTrue(NavigationWorldManager.IsInteriorFloor(floor.transform, root.transform));
                var parking = new GameObject("ParkingLotPad");
                parking.transform.SetParent(root.transform);
                Assert.IsTrue(NavigationWorldManager.IsInteriorFloor(parking.transform, root.transform));
                var door = new GameObject("abertura.001");
                door.transform.SetParent(root.transform);
                var doorChild = new GameObject("Visual");
                doorChild.transform.SetParent(door.transform);
                Assert.IsTrue(NavigationWorldManager.IgnoreInterior(doorChild.transform, root.transform));
                var roof = new GameObject("CustomRoof");
                roof.transform.SetParent(root.transform);
                roof.AddComponent<PizzeriaNodeIdentity>().category = PizzeriaHierarchyCategory.Architecture_Ceilings;
                Assert.IsTrue(NavigationWorldManager.IgnoreInterior(roof.transform, root.transform));
                var wall = new GameObject("parede");
                wall.transform.SetParent(root.transform);
                Assert.IsFalse(NavigationWorldManager.IsInteriorFloor(wall.transform, root.transform));
                Assert.IsFalse(NavigationWorldManager.IgnoreInterior(wall.transform, root.transform));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
#endif
