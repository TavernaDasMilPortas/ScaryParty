using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    /// <summary>
    /// Instancia na cena o mobiliário urbano planejado por UrbanPropPlacementSolver.
    /// </summary>
    public static class UrbanPropGenerator
    {
        public static List<GameObject> Generate(
            UrbanPropPlacementPlan plan,
            CityConfig config,
            Transform urbanPropsRoot)
        {
            var spawned = new List<GameObject>();
            if (plan == null || plan.Props == null || plan.Props.Count == 0 || config == null || config.urbanCatalog == null || urbanPropsRoot == null)
            {
                return spawned;
            }

            Transform busGroup = EnsureGroup(urbanPropsRoot, "BusStops");
            Transform rackGroup = EnsureGroup(urbanPropsRoot, "BikeRacks");
            Transform streetSignGroup = EnsureGroup(urbanPropsRoot, "StreetSigns");
            Transform trafficSignGroup = EnsureGroup(urbanPropsRoot, "TrafficSigns");

            bool generate3DText = config.urbanPropProfile != null && config.urbanPropProfile.generate3DStreetNameText;

            for (int i = 0; i < plan.Props.Count; i++)
            {
                PlacedUrbanPropPlan item = plan.Props[i];
                if (!config.urbanCatalog.TryGetEnabled(item.propId, out UrbanPropDefinition def))
                {
                    continue;
                }

                Transform targetParent = item.category switch
                {
                    UrbanPropCategory.BusStop => busGroup,
                    UrbanPropCategory.BikeRack => rackGroup,
                    UrbanPropCategory.StreetSign => streetSignGroup,
                    UrbanPropCategory.TrafficSign => trafficSignGroup,
                    _ => urbanPropsRoot
                };

                GameObject go = UrbanPrefabRuntimeFactory.InstantiateProp(
                    def,
                    item.worldPosition,
                    Quaternion.Euler(0f, item.yawDegrees, 0f),
                    targetParent,
                    item.uniformScale,
                    applyVisualStyle: true);

                if (go == null) continue;
                go.name = item.instanceId;

                if (item.category == UrbanPropCategory.StreetSign && generate3DText && !string.IsNullOrEmpty(item.displayText))
                {
                    TryAttachStreetNameLabel(go, item.displayText);
                }

                spawned.Add(go);
            }

            return spawned;
        }

        private static void TryAttachStreetNameLabel(GameObject signRoot, string streetName)
        {
            if (TMP_Settings.defaultFontAsset == null) return;

            Transform plateAnchor = signRoot.transform.Find("Anchors/PlateAnchor");
            if (plateAnchor == null) return;

            GameObject textGo = new GameObject("StreetNameLabel");
            textGo.transform.SetParent(plateAnchor, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            tmp.text = streetName;
            tmp.fontSize = 1.6f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.rectTransform.sizeDelta = new Vector2(0.95f, 0.45f);
        }

        private static Transform EnsureGroup(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
