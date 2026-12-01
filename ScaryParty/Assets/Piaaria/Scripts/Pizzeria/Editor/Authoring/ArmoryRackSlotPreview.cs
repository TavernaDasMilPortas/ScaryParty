using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ScaryParty.Pizzeria.Presentation;

namespace ScaryParty.Combat.Editor
{
    /// <summary>
    /// Exibe prévias temporárias (não serializadas) das armas nos slots Slot_1..Slot_4 do Armory.prefab
    /// durante a edição em Prefab Mode, permitindo posicionar e rotacionar cada slot visualmente.
    /// </summary>
    public static class ArmoryRackSlotPreview
    {
        private const string PreviewRootName = "__Preview_ArmorySlotWeapon";

        private static readonly (string slotName, string profileKey, string label)[] SlotSpecs =
        {
            ("Slot_1", "Pistol", "Slot_1 (Pistola 1)"),
            ("Slot_2", "Pistol", "Slot_2 (Pistola 2)"),
            ("Slot_3", "Shotgun", "Slot_3 (Espingarda)"),
            ("Slot_4", "Club", "Slot_4 (Porrete)")
        };

        private static bool _hooksRegistered;

        public static bool IsArmoryPrefabOpen(out PrefabStage stage)
        {
            stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null || stage.prefabContentsRoot == null) return false;
            return stage.assetPath == CombatAssetInstaller.Output + "/Armory.prefab";
        }

        public static void OpenAndPopulate()
        {
            var rack = AssetDatabase.LoadAssetAtPath<GameObject>(CombatAssetInstaller.Output + "/Armory.prefab");
            if (rack == null)
            {
                EditorUtility.DisplayDialog("Armory", "Armory.prefab não encontrado. Clique em 'Instalar / atualizar animações' primeiro.", "OK");
                return;
            }

            AssetDatabase.OpenAsset(rack);
            EnsureHooks();

            if (!IsArmoryPrefabOpen(out var stage)) return;
            Populate(stage.prefabContentsRoot);

            var firstSlot = ItemVisualWrapper.FindDeepChild(stage.prefabContentsRoot.transform, "Slot_1");
            Selection.activeGameObject = firstSlot != null ? firstSlot.gameObject : stage.prefabContentsRoot;
            SceneView.lastActiveSceneView?.FrameSelected();
        }

        public static void RefreshIfOpen()
        {
            if (IsArmoryPrefabOpen(out var stage))
                Populate(stage.prefabContentsRoot);
        }

        public static void SelectSlot(int index)
        {
            if (index < 0 || index >= SlotSpecs.Length) return;
            if (!IsArmoryPrefabOpen(out var stage))
            {
                OpenAndPopulate();
                if (!IsArmoryPrefabOpen(out stage)) return;
            }

            var slot = ItemVisualWrapper.FindDeepChild(stage.prefabContentsRoot.transform, SlotSpecs[index].slotName);
            if (slot != null)
            {
                Selection.activeGameObject = slot.gameObject;
                EditorGUIUtility.PingObject(slot.gameObject);
            }
        }

        public static string GetSlotLabel(int index) => SlotSpecs[index].label;
        public static int SlotCount => SlotSpecs.Length;

        public static void ClearCurrent()
        {
            if (IsArmoryPrefabOpen(out var stage))
                ClearPreviews(stage.prefabContentsRoot);
        }

        private static void Populate(GameObject root)
        {
            if (root == null) return;
            ClearPreviews(root);

            foreach (var spec in SlotSpecs)
            {
                var slot = ItemVisualWrapper.FindDeepChild(root.transform, spec.slotName);
                if (slot == null) continue;

                var profile = AssetDatabase.LoadAssetAtPath<ItemPresentationProfile>(
                    CombatAssetInstaller.Output + "/Profile_" + spec.profileKey + ".asset");
                if (profile == null || profile.visualPrefab == null) continue;

                var previewRoot = new GameObject(PreviewRootName);
                previewRoot.transform.SetParent(slot, false);

                var posePivot = new GameObject("PosePivot");
                posePivot.transform.SetParent(previewRoot.transform, false);

                var visual = Object.Instantiate(profile.visualPrefab, posePivot.transform, false);
                visual.name = "Visual_" + spec.profileKey;
                foreach (var c in visual.GetComponentsInChildren<Collider>(true))
                    c.enabled = false;

                // Replica o alinhamento por GripPoint feito em runtime pelo ItemVisualWrapper.AttachTo
                Transform grip = !string.IsNullOrEmpty(profile.gripPointName)
                    ? ItemVisualWrapper.FindDeepChild(visual.transform, profile.gripPointName)
                    : null;

                if (grip != null)
                {
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.identity;

                    Quaternion relRot = Quaternion.Inverse(previewRoot.transform.rotation) * grip.rotation;
                    Vector3 relPos = previewRoot.transform.InverseTransformPoint(grip.position);
                    Quaternion invRot = Quaternion.Inverse(relRot);
                    posePivot.transform.localRotation = invRot;
                    posePivot.transform.localPosition = -(invRot * relPos);
                }

                profile.stationSlotPose.ApplyTo(previewRoot.transform);
                SetFlagsRecursively(previewRoot, HideFlags.HideAndDontSave | HideFlags.NotEditable);
            }

            SceneView.RepaintAll();
        }

        private static void ClearPreviews(GameObject root)
        {
            if (root == null) return;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = transforms.Length - 1; i >= 0; i--)
            {
                var t = transforms[i];
                if (t != null && t.name == PreviewRootName)
                    Object.DestroyImmediate(t.gameObject);
            }
            SceneView.RepaintAll();
        }

        private static void SetFlagsRecursively(GameObject go, HideFlags flags)
        {
            if (go == null) return;
            go.hideFlags = flags;
            foreach (Transform child in go.transform)
                SetFlagsRecursively(child.gameObject, flags);
        }

        private static void EnsureHooks()
        {
            if (_hooksRegistered) return;
            _hooksRegistered = true;
            PrefabStage.prefabStageClosing += stage =>
            {
                if (stage != null && stage.prefabContentsRoot != null)
                    ClearPreviews(stage.prefabContentsRoot);
            };
            PrefabStage.prefabSaving += root =>
            {
                if (root != null)
                    ClearPreviews(root);
            };
            PrefabStage.prefabSaved += root =>
            {
                if (IsArmoryPrefabOpen(out var stage) && stage.prefabContentsRoot == root)
                    EditorApplication.delayCall += RefreshIfOpen;
            };
        }
    }
}
