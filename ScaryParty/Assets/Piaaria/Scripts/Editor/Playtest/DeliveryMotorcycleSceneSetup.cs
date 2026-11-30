using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Linq;
using ScaryParty.Pizzeria.Presentation;

namespace ScaryParty.EditorTools
{
    public static class DeliveryMotorcycleSceneSetup
    {
        const string PrefabPath = "Assets/Piaaria/Playtest/Prefabs/Visual_DeliveryMotorcycle.prefab";
        [MenuItem("P.I.A.R.I.A./Vehicles/Apply Motorcycle in GameScene")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogError("Exit Play Mode first."); return; }
            var scene = SceneManager.GetActiveScene();
            if (!scene.name.StartsWith("GameScene", System.StringComparison.Ordinal))
            { Debug.LogError("Open GameScene first."); return; }
            var model = Selection.activeObject as GameObject;
            if (model == null || !EditorUtility.IsPersistent(model) ||
                AssetDatabase.GetAssetPath(model) == PrefabPath ||
                !model.GetComponentsInChildren<MeshRenderer>(true).Any())
            { Debug.LogError("Select the imported motorcycle FBX in the Project window."); return; }
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var rig = root.GetComponent<EntityVisualAnchorRig>();
                if (rig == null) throw new System.InvalidOperationException("Missing anchor rig.");
                var anchors = new[] { rig.seatAnchor, rig.handlebarLeftAnchor, rig.handlebarRightAnchor, rig.leftDismountAnchor, rig.rightDismountAnchor, rig.cargoAnchor };
                if (anchors.Any(a => a == null)) throw new System.InvalidOperationException("Missing gameplay anchor.");
                string[] names = { "Chassis", "WheelBack", "WheelFront", "Handlebar", "SeatCushion", "Headlight", "DeliveryCargoBox", "FinalMotorcycleModel" };
                var old = root.transform.Cast<Transform>().Where(t => names.Contains(t.name)).ToArray();
                if (old.Any(t => anchors.Any(a => a == t || a.IsChildOf(t))))
                    throw new System.InvalidOperationException("Cannot remove geometry containing gameplay anchors.");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.scene);
                if (instance == null) throw new System.InvalidOperationException("Invalid model.");
                instance.name = "FinalMotorcycleModel";
                instance.transform.SetParent(root.transform, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                foreach (var c in instance.GetComponentsInChildren<Collider>(true))
                    if (c != null) { /* Runtime builder strips visual colliders; do not edit imported asset. */ }
                // Fit height/length while preserving proportions. Assumes imported model faces +Z.
                var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                if (bounds.size.z < 0.001f || bounds.size.y < 0.001f)
                    throw new System.InvalidOperationException("Invalid model bounds.");
                float scale = Mathf.Min(2.1f / bounds.size.z, 1.15f / bounds.size.y);
                instance.transform.localScale *= scale;
                bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                instance.transform.position += root.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                foreach (var t in old) Object.DestroyImmediate(t.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved) throw new System.InvalidOperationException("Could not save visual prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Motorcycle visual saved. GameScene uses it on next runtime spawn. Verify forward axis, seat and grip anchors in prefab mode before playing.");
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
