using UnityEditor;
using UnityEngine;
using System.Linq;
using ScaryParty.Pizzeria.Presentation;

namespace ScaryParty.EditorTools
{
    // Explicit authoring step: preserves prefab GUID and all gameplay anchors.
    public sealed class DeliveryMotorcycleImportWindow : EditorWindow
    {
        const string PrefabPath = "Assets/Piaaria/Playtest/Prefabs/Visual_DeliveryMotorcycle.prefab";
        GameObject model;
        Vector3 offset;
        Vector3 rotation;
        float scale = 1f;
        static readonly string[] PlaceholderNames = { "Chassis", "WheelBack", "WheelFront", "Handlebar", "SeatCushion", "Headlight", "DeliveryCargoBox" };

        [MenuItem("P.I.A.R.I.A./Vehicles/Import Delivery Motorcycle")]
        static void Open() => GetWindow<DeliveryMotorcycleImportWindow>("Delivery Motorcycle");

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Select the imported FBX motorcycle. Adjust orientation, scale and offset before replacing placeholder geometry. Gameplay colliders and anchors are preserved. Inspect anchors in Prefab Mode afterwards.", MessageType.Info);
            model = (GameObject)EditorGUILayout.ObjectField("Motorcycle model", model, typeof(GameObject), false);
            offset = EditorGUILayout.Vector3Field("Local offset", offset);
            rotation = EditorGUILayout.Vector3Field("Local rotation", rotation);
            scale = EditorGUILayout.FloatField("Uniform scale", scale);
            using (new EditorGUI.DisabledScope(model == null || !(scale > 0f) || float.IsInfinity(scale) || float.IsNaN(scale)))
                if (GUILayout.Button("Replace visual geometry")) Apply();
            if (GUILayout.Button("Select target prefab"))
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        void Apply()
        {
            if (!AssetDatabase.Contains(model) || !model.GetComponentsInChildren<MeshRenderer>(true).Any())
            { Debug.LogError("Select an imported motorcycle model with mesh renderers."); return; }
            if (AssetDatabase.GetAssetPath(model) == PrefabPath)
            { Debug.LogError("Cannot nest the target prefab inside itself."); return; }
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var rig = root.GetComponent<EntityVisualAnchorRig>();
                if (rig == null || rig.seatAnchor == null || rig.handlebarLeftAnchor == null || rig.handlebarRightAnchor == null || rig.leftDismountAnchor == null || rig.rightDismountAnchor == null || rig.cargoAnchor == null)
                    throw new System.InvalidOperationException("Motorcycle anchor contract incomplete.");
                var anchors = new[] {rig.seatAnchor, rig.handlebarLeftAnchor, rig.handlebarRightAnchor, rig.leftDismountAnchor, rig.rightDismountAnchor, rig.cargoAnchor};
                var previous = root.transform.Cast<Transform>().Where(t => PlaceholderNames.Contains(t.name) || t.name == "FinalMotorcycleModel").ToArray();
                if (previous.Any(t => anchors.Any(a => a == t || a.IsChildOf(t))))
                    throw new System.InvalidOperationException("A gameplay anchor belongs to old geometry; move it to the prefab root first.");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.scene);
                if (instance == null) throw new System.InvalidOperationException("Could not instantiate model asset.");
                instance.name = "FinalMotorcycleModel";
                instance.transform.SetParent(root.transform, false);
                instance.transform.localPosition = offset;
                instance.transform.localRotation = Quaternion.Euler(rotation);
                instance.transform.localScale = Vector3.one * scale;
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var col in instance.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
                foreach (var rb in instance.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
                foreach (var old in previous) DestroyImmediate(old.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success) throw new System.InvalidOperationException("Could not save motorcycle prefab.");
                Debug.Log("Motorcycle visual replaced. Verify seat/grip alignment, materials and multiplayer before merging.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
