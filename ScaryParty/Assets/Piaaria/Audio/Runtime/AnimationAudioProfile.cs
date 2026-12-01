using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace ScaryParty.Audio
{
    public enum AnimationAudioCategory { Passo, Foley, Equipamento, Voz, Interacao, Outro }

    [Serializable]
    public sealed class AnimationAudioCue
    {
        public string id;
        public AnimationClip animation;
        [HideInInspector] public string sourcePath;
        [HideInInspector] public float authoredLength;
        [HideInInspector] public float authoredFrameRate;
        [Range(0, 0.9999f)] public float phase;
        public bool enabled = true;
        public AnimationAudioCategory category = AnimationAudioCategory.Passo;
        public List<AudioClip> sounds = new List<AudioClip>();
        [Range(0, 1)] public float volume = 0.8f;
        [Range(0, 1)] public float volumeVariation;
        [Range(0.5f, 2)] public float pitch = 1f;
        [Range(0, 0.5f)] public float pitchVariation = 0.05f;
        [Range(0, 1)] public float probability = 1f;
        [Min(0)] public float minimumInterval = 0.08f;
        [Range(0, 256)] public int priority = 128;

        public AudioClip ChooseSound()
        {
            if (sounds == null || sounds.Count == 0) return null;
            int start = UnityEngine.Random.Range(0, sounds.Count);
            for (int i = 0; i < sounds.Count; i++)
            {
                var clip = sounds[(start + i) % sounds.Count];
                if (clip != null) return clip;
            }
            return null;
        }
    }

    [CreateAssetMenu(menuName = "PIARIA/Audio/Perfil de animacao")]
    public sealed class AnimationAudioProfile : ScriptableObject
    {
        public const string PlayerResource = "AnimationAudio/PlayerAudioProfile";
        public bool playbackEnabled = true;
        public AudioMixerGroup outputGroup;
        [Range(0, 1)] public float masterVolume = 1f;
        [Range(0, 1)] public float spatialBlend = 1f;
        [Min(1)] public float maxDistance = 22f;
        [Range(1, 8)] public int voices = 4;
        public List<AnimationAudioCue> cues = new List<AnimationAudioCue>();
    }

    // Shared by runtime and the editor. Open-left/closed-right interval,
    // including wrap at phase zero; never replay a seek or a huge catch-up.
    public static class AnimationAudioClock
    {
        public static bool Crossed(float before, float after, float phase, bool looping)
        {
            if (float.IsNaN(before) || float.IsNaN(after) || float.IsInfinity(before) ||
                float.IsInfinity(after) || after <= before || after - before > 1.25f) return false;
            phase = Mathf.Clamp(phase, 0f, 0.9999f);
            if (!looping) return before < phase && after >= phase;
            return Mathf.Floor(after - phase) > Mathf.Floor(before - phase);
        }
    }
}
