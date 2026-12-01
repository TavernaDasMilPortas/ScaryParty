using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using ScaryParty.Audio;

namespace ScaryParty.Combat.Monsters.Editor
{
    // Generic rigs use transform paths, not Humanoid muscle retargeting.
    // Copy rotations onto the actual target paths, retaining the target limb lengths.
    public static class EnemySeatRetargeter
    {
        private const string Root = "Assets/Piaaria/EnemyArena/Generated";
        private static readonly string[] Names = { "SitDown", "SitIdle", "StandUp" };
        [InitializeOnLoadMethod]
        private static void Schedule()
        {
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
                    Rebuild();
            };
        }

        [MenuItem("Tools/Scary Party/Inimigos/Atualizar animacoes de sentar")]
        public static void Rebuild()
        {
            var catalog = EnemyArenaCatalog.LoadShared();
            if (catalog == null || catalog.entries == null) return;
            string dir = Root + "/Retargeted";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root, "Retargeted");
            bool changed = false;
            foreach (var entry in catalog.entries)
            {
                if (entry == null || entry.model == null || !(entry.controller is AnimatorController controller)) continue;
                var animator = entry.model.GetComponentInChildren<Animator>(true);
                if (animator == null) continue;
                var targets = animator.GetComponentsInChildren<Transform>(true)
                    .GroupBy(t => t.name, StringComparer.OrdinalIgnoreCase)
                    .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var profile = Resources.Load<AnimationAudioProfile>("AnimationAudio/Enemies/" + entry.id);
                foreach (var name in Names)
                {
                    string sourcePath = "Assets/Piaaria/Art/Characters/Generated/Character_" + name + ".fbx";
                    var source = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                    if (source == null) { Debug.LogWarning("Enemy seating source not found: " + sourcePath); continue; }
                    string destPath = dir + "/" + entry.id + "_" + name + ".anim";
                    var result = AssetDatabase.LoadAssetAtPath<AnimationClip>(destPath);
                    if (result == null)
                    {
                        var candidate = new AnimationClip { name = name, frameRate = source.frameRate };
                        var mapped = new HashSet<string>();
                        foreach (var binding in AnimationUtility.GetCurveBindings(source))
                        {
                            if (binding.type != typeof(Transform) || string.IsNullOrEmpty(binding.path)) continue;
                            string bone = binding.path.Substring(binding.path.LastIndexOf('/') + 1);
                            if (!targets.TryGetValue(bone, out var target)) continue;
                            if (!binding.propertyName.StartsWith("m_LocalRotation") &&
                                !binding.propertyName.Contains("Euler") &&
                                !(bone.Equals("central", StringComparison.OrdinalIgnoreCase) && binding.propertyName.StartsWith("m_LocalPosition"))) continue;
                            var curve = AnimationUtility.GetEditorCurve(source, binding);
                            if (curve == null) continue;
                            var mappedBinding = binding;
                            mappedBinding.path = AnimationUtility.CalculateTransformPath(target, animator.transform);
                            // Root translation is only copied as relative motion for the pelvis.
                            if (binding.propertyName.StartsWith("m_LocalPosition") && curve.length > 0)
                            {
                                var sourceRoot = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                                var sourceBone = sourceRoot != null ? sourceRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Equals(bone, StringComparison.OrdinalIgnoreCase)) : null;
                                if (sourceBone == null) continue;
                                int axis = binding.propertyName.EndsWith(".x") ? 0 : binding.propertyName.EndsWith(".y") ? 1 : 2;
                                float delta = target.localPosition[axis] - sourceBone.localPosition[axis];
                                var keys = curve.keys;
                                for (int i = 0; i < keys.Length; i++) keys[i].value += delta;
                                curve = new AnimationCurve(keys);
                            }
                            AnimationUtility.SetEditorCurve(candidate, mappedBinding, curve);
                            mapped.Add(bone);
                        }
                        if (mapped.Count < 6)
                        {
                            UnityEngine.Object.DestroyImmediate(candidate);
                            Debug.LogWarning("Enemy seating retarget skipped: " + entry.id + "/" + name + " mapped " + mapped.Count + " bones. Check rig paths.");
                            continue;
                        }
                        candidate.EnsureQuaternionContinuity();
                        var settings = AnimationUtility.GetAnimationClipSettings(source);
                        settings.loopTime = name == "SitIdle";
                        AnimationUtility.SetAnimationClipSettings(candidate, settings);
                        AssetDatabase.CreateAsset(candidate, destPath);
                        result = candidate;
                        changed = true;
                    }
                    var machine = controller.layers[0].stateMachine;
                    var state = machine.states.Select(x => x.state).FirstOrDefault(x => x.name == name);
                    if (state == null) { state = machine.AddState(name); changed = true; }
                    if (state.motion != result) { state.motion = result; EditorUtility.SetDirty(state); EditorUtility.SetDirty(controller); changed = true; }
                    if (profile != null)
                    {
                        foreach (var cue in profile.cues.Where(c => c != null && (c.animation == source || c.sourcePath == sourcePath)))
                        {
                            cue.animation = result; cue.sourcePath = destPath; cue.authoredLength = result.length; cue.authoredFrameRate = result.frameRate;
                            EditorUtility.SetDirty(profile); changed = true;
                        }
                    }
                }
            }
            if (changed) AssetDatabase.SaveAssets();
        }
    }
}
