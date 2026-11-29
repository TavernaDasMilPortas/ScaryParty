using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ScaryParty.Pizzeria.Stations;

namespace ScaryParty.Pizzeria.Editor
{
    public static class NpcWorkPointAlignmentUtility
    {
        [MenuItem("Tools/Scary Party/Uso Comum/Inspeção/Alinhar NpcWorkPoints para Estações", false, 196)]
        public static void AlignWorkPointsToStations()
        {
            NpcWorkPoint[] workPoints = null;
            var prefabStage = PrefabStageUtility.GetCurrentPrefabStage();

            if (prefabStage != null && prefabStage.prefabContentsRoot != null)
            {
                workPoints = prefabStage.prefabContentsRoot.GetComponentsInChildren<NpcWorkPoint>(true);
            }
            else if (Selection.activeGameObject != null)
            {
                workPoints = Selection.activeGameObject.GetComponentsInChildren<NpcWorkPoint>(true);
            }

            if (workPoints == null || workPoints.Length == 0)
            {
                workPoints = Object.FindObjectsByType<NpcWorkPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            }

            if (workPoints == null || workPoints.Length == 0)
            {
                UnityEngine.Debug.LogWarning("[NpcWorkPointAlignment] Nenhum NpcWorkPoint encontrado na cena, seleção ou Prefab aberto.");
                return;
            }

            int alignedCount = 0;
            int skippedCount = 0;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Alinhar NpcWorkPoints para Estações");

            foreach (var wp in workPoints)
            {
                if (wp == null) continue;

                Vector3 targetPos;
                if (!TryResolveTargetPosition(wp, out targetPos))
                {
                    skippedCount++;
                    continue;
                }

                Vector3 dir = targetPos - wp.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f)
                {
                    skippedCount++;
                    continue;
                }

                Undo.RecordObject(wp.transform, "Alinhar NpcWorkPoint");
                wp.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                EditorUtility.SetDirty(wp.transform);
                alignedCount++;
            }

            Undo.CollapseUndoOperations(undoGroup);

            if (prefabStage != null)
            {
                EditorSceneManager.MarkSceneDirty(prefabStage.scene);
            }
            else if (alignedCount > 0)
            {
                EditorSceneManager.MarkAllScenesDirty();
            }

            UnityEngine.Debug.Log($"[NpcWorkPointAlignment] {alignedCount} NpcWorkPoints alinhados para suas estações ({skippedCount} ignorados). Salve o Prefab/Cena com Ctrl+S.");
        }

        private static bool TryResolveTargetPosition(NpcWorkPoint wp, out Vector3 targetPos)
        {
            Component station = wp.targetStation;
            if (station == null)
            {
                station = wp.GetComponentInParent<StationView>();
            }
            if (station == null)
            {
                station = wp.GetComponentInParent<DiningTableStation>();
            }

            if (station is StationView sv && sv.slotAnchors != null && sv.slotAnchors.Length > 0)
            {
                if (wp.slotIndex >= 0 && wp.slotIndex < sv.slotAnchors.Length && sv.slotAnchors[wp.slotIndex] != null)
                {
                    targetPos = sv.slotAnchors[wp.slotIndex].position;
                    return true;
                }
            }

            if (station != null)
            {
                targetPos = station.transform.position;
                return true;
            }

            if (wp.transform.parent != null)
            {
                targetPos = wp.transform.parent.position;
                return true;
            }

            targetPos = Vector3.zero;
            return false;
        }
    }
}
