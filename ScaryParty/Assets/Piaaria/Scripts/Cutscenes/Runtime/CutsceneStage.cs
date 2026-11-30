using System;
using System.Collections.Generic;
using ScaryParty.VisualStyles;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace ScaryParty.Cutscenes
{
    public sealed class CutsceneStage : MonoBehaviour
    {
        [Header("Stage Roots")]
        public Transform generatedRoot;
        public Transform authoringRoot;

        [Header("Playback References")]
        public PlayableDirector director;
        public Camera outputCamera;
        public AudioListener cutsceneAudioListener;

        [Header("Isolation")]
        public Vector3 stageSpatialOffset = new Vector3(0f, -500f, 0f);
        public Volume[] stageVolumes;
        public List<GameObject> spawnedActors = new List<GameObject>();

        [Header("Local Player & Poster Overrides")]
        public bool applyLocalPlayerColor = true;
        public string playerBodyMeshName = "Plane.002";
        public int[] playerBodyMaterialSlots = new[] { 2 };
        public string posterMeshName = "Plane.004";
        public Material posterMaterial;

        public void EnsureRoots()
        {
            if (generatedRoot == null)
            {
                var gen = new GameObject("Generated");
                gen.transform.SetParent(transform, false);
                generatedRoot = gen.transform;
            }

            if (authoringRoot == null)
            {
                var auth = new GameObject("Authoring");
                auth.transform.SetParent(transform, false);
                authoringRoot = auth.transform;
            }
        }

        /// <summary>
        /// Aplica overrides visuais locais na cutscene (cor do jogador em Plane.007 e material do poster em Plane.004).
        /// </summary>
        public void ApplyRuntimeVisualOverrides()
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            bool hasSavedColor = applyLocalPlayerColor && PlayerPrefs.HasKey("PlayerColorR");
            Color playerColor = hasSavedColor
                ? new Color(
                    PlayerPrefs.GetFloat("PlayerColorR", 1f),
                    PlayerPrefs.GetFloat("PlayerColorG", 1f),
                    PlayerPrefs.GetFloat("PlayerColorB", 1f),
                    1f)
                : Color.white;

            MaterialPropertyBlock block = hasSavedColor ? new MaterialPropertyBlock() : null;

            foreach (var r in renderers)
            {
                if (r == null) continue;

                if (hasSavedColor && !string.IsNullOrEmpty(playerBodyMeshName) &&
                    string.Equals(r.gameObject.name, playerBodyMeshName, StringComparison.OrdinalIgnoreCase))
                {
                    var mats = r.sharedMaterials;
                    if (mats != null && mats.Length > 0)
                    {
                        int appliedCount = 0;
                        if (playerBodyMaterialSlots != null && playerBodyMaterialSlots.Length > 0)
                        {
                            foreach (int slot in playerBodyMaterialSlots)
                            {
                                if (slot >= 0 && slot < mats.Length)
                                {
                                    VisualStyleShaderUtility.ApplyColorBlockToSlot(r, slot, playerColor, block);
                                    appliedCount++;
                                }
                            }
                        }
                        else
                        {
                            VisualStyleShaderUtility.ApplyColorBlockToSlot(r, mats.Length - 1, playerColor, block);
                            appliedCount = 1;
                        }

                        Debug.Log($"[CutsceneStage] Applied player color {playerColor} to {appliedCount} slot(s) on '{r.gameObject.name}' (totalSlots={mats.Length}).");
                    }
                }

                if (posterMaterial != null && !string.IsNullOrEmpty(posterMeshName) &&
                    string.Equals(r.gameObject.name, posterMeshName, StringComparison.OrdinalIgnoreCase))
                {
                    r.sharedMaterial = posterMaterial;
                }
            }
        }
    }
}
