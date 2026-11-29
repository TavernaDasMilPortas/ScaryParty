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
            Vector3 localPos = plateAnchor != null ? plateAnchor.localPosition : new Vector3(0.40f, 1.97f, -0.38f);
            Vector2 plateSize = new Vector2(0.58f, 0.26f);
            float zOffset = 0.04f;

            Renderer[] renderers = signRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].name.IndexOf("Plane", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Bounds b = renderers[i].bounds;
                    localPos = signRoot.transform.InverseTransformPoint(b.center);
                    Vector3 localSize = signRoot.transform.InverseTransformVector(b.size);
                    float width = Mathf.Clamp(Mathf.Abs(localSize.x) * 0.62f, 0.36f, 0.68f);
                    float height = Mathf.Clamp(Mathf.Abs(localSize.y) * 0.42f, 0.18f, 0.34f);
                    plateSize = new Vector2(width, height);
                    zOffset = Mathf.Max(0.025f, Mathf.Abs(localSize.z) * 0.12f);
                    break;
                }
            }

            CreateStreetLabelFace(signRoot.transform, "StreetNameLabel_A", localPos + new Vector3(0f, 0f, zOffset), Quaternion.Euler(0f, 180f, 0f), streetName, plateSize);
            CreateStreetLabelFace(signRoot.transform, "StreetNameLabel_B", localPos + new Vector3(0f, 0f, -zOffset), Quaternion.identity, streetName, plateSize);
        }

        private static void CreateStreetLabelFace(Transform parent, string name, Vector3 localPos, Quaternion localRot, string streetName, Vector2 plateSize)
        {
            GameObject textGo = new GameObject(name);
            textGo.transform.SetParent(parent, false);
            textGo.transform.localPosition = localPos;
            textGo.transform.localRotation = localRot;

            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            tmp.text = streetName;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.35f;
            tmp.fontSizeMax = 1.05f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.margin = new Vector4(0.03f, 0.02f, 0.03f, 0.02f);
            tmp.rectTransform.sizeDelta = plateSize;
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
