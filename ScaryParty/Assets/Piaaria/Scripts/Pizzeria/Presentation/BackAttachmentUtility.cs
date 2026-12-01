using ScaryParty.Player;
using ScaryParty.Pizzeria.Authoring;
using UnityEngine;

namespace ScaryParty.Pizzeria.Presentation
{
    /// <summary>Shared preview/runtime rules. Back attachments never inherit global hand bindings.</summary>
    public static class BackAttachmentUtility
    {
        public const string BackpackKey = "DeliveryBackpack";
        public const string BackpackResource = "Attachments/Profile_DeliveryBackpack";

        public static ItemPoseOffset DefaultWeaponPose => new ItemPoseOffset
        {
            position = new Vector3(-.08f, .04f, -.15f),
            rotationEuler = new Vector3(15f, 90f, 38f), scale = Vector3.one
        };
        public static ItemPoseOffset DefaultBackpackPose => new ItemPoseOffset
        {
            position = new Vector3(0f, .05f, -.22f),
            rotationEuler = new Vector3(0f, 180f, 0f), scale = Vector3.one
        };

        public static Transform DefaultMount(Transform root)
        {
            if (root == null) return null;
            var character = root.GetComponentInChildren<CharacterVisualController>(true);
            if (character != null && character.ChestBone != null) return character.ChestBone;
            var animator = root.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.isHuman)
                return animator.GetBoneTransform(HumanBodyBones.Chest)
                    ?? animator.GetBoneTransform(HumanBodyBones.Spine) ?? root;
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                if (string.Equals(bone.name, "chest", System.StringComparison.OrdinalIgnoreCase)) return bone;
            return root;
        }

        public static Transform Resolve(Transform root, Transform fallback, BoneAttachmentBinding binding, ref ItemPoseOffset pose)
        {
            var character = root != null ? root.GetComponentInChildren<CharacterVisualController>(true) : null;
            var bone = binding.Resolve(character != null ? character.transform : null);
            if (bone == null) return fallback;
            pose.position += binding.Point;
            return bone;
        }

        // A visual-only copy of the actual bag, including its proportions and materials.
        // Both the editor and gameplay use this normalization before applying the saved pose.
        public static GameObject CreateBackpackModel(DeliveryBagAuthoring source)
        {
            var renderer = source != null ? source.BagRenderer : null;
            var mesh = renderer != null ? renderer.GetComponent<MeshFilter>() : null;
            if (mesh == null || mesh.sharedMesh == null) return null;
            var root = new GameObject("DeliveryBackpackModel");
            var model = new GameObject("BagMesh");
            model.transform.SetParent(root.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            model.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            var scale = source.BagVisual.lossyScale;
            var size = Vector3.Scale(mesh.sharedMesh.bounds.size, scale);
            float largest = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            model.transform.localScale = largest > .0001f ? scale * (.65f / largest) : Vector3.one * .5f;
            model.transform.localRotation = Application.isPlaying ? source.VisualLocalRotation : source.BagVisual.localRotation;
            return root;
        }
    }
}
