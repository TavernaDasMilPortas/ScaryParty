using ScaryParty.Pizzeria.Authoring;
using ScaryParty.Pizzeria.Presentation;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    internal static class BackAttachmentProfileEditor
    {
        private const string Folder = "Assets/Piaaria/Resources/Attachments";
        private const string ProfilePath = Folder + "/Profile_DeliveryBackpack.asset";

        public static ItemPresentationProfile GetBackpackProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<ItemPresentationProfile>(ProfilePath);
            if (profile != null) return profile;
            EnsureFolder(Folder);
            profile = ScriptableObject.CreateInstance<ItemPresentationProfile>();
            profile.presentationKey = BackAttachmentUtility.BackpackKey;
            profile.backPose = BackAttachmentUtility.DefaultBackpackPose;
            profile.gripPointName = string.Empty;
            profile.notes = "Encaixe nas costas. A gameplay preserva a malha e os materiais da mochila equipada. " +
                "visualPrefab é apenas a referência de prévia; salvar no Attachment Studio ativa useBackPose.";
            AssetDatabase.CreateAsset(profile, ProfilePath);
            AssetDatabase.SaveAssets();
            StudioAssetPicker.Clear();
            return profile;
        }

        public static DeliveryBagAuthoring FindSource()
        {
            var selected = Selection.activeGameObject;
            var source = selected != null ? selected.GetComponentInChildren<DeliveryBagAuthoring>(true) : null;
            if (source != null && source.BagRenderer != null) return source;
            foreach (var bag in Object.FindObjectsByType<DeliveryBagAuthoring>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (bag.BagRenderer != null) return bag;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Piaaria/Prefabs/Pizzeria/PizzeriaModular_Manual.prefab");
            if (prefab != null)
                foreach (var bag in prefab.GetComponentsInChildren<DeliveryBagAuthoring>(true))
                    if (bag.BagRenderer != null) return bag;
            return null;
        }

        public static void CaptureReference(ItemPresentationProfile profile, DeliveryBagAuthoring source)
        {
            if (profile == null || source == null) return;
            var model = BackAttachmentUtility.CreateBackpackModel(source);
            if (model == null) return;
            try
            {
                EnsureFolder(Folder);
                var prefab = PrefabUtility.SaveAsPrefabAsset(model, Folder + "/Visual_DeliveryBackpack.prefab");
                if (prefab == null) return;
                Undo.RecordObject(profile, "Atualizar referência da mochila");
                profile.visualPrefab = prefab;
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(model); }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
