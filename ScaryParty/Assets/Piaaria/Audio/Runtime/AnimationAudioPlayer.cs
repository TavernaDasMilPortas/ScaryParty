using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ScaryParty.Audio
{
    // Cosmetic, read-only observer. No RPC, controller writes, animation events or
    // locomotion changes. Root component survives CharacterVisual regeneration.
    [DisallowMultipleComponent]
    public sealed class AnimationAudioPlayer : MonoBehaviour
    {
        [SerializeField] private AnimationAudioProfile profile;
        [SerializeField] private Animator fallbackAnimator;
        private OwnerNetworkAnimator networkAnimator;
        private NetworkObject networkObject;
        private Animator animator;
        private RuntimeAnimatorController controller;
        private AudioListener listener;
        private float nextListenerSearch;
        private AudioSource[] sources;
        private readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>(8);
        private readonly Dictionary<AnimationAudioCue, float> lastPlayed = new Dictionary<AnimationAudioCue, float>();
        private AnimationClip previousClip;
        private int previousState;
        private float previousPhase;
        private bool armed;
        private bool hasGrounded, hasSpeed, hasSitting;
        private bool _groundKnown, _wasGrounded;
        private float _airSince;
        private static readonly int Grounded = Animator.StringToHash("Grounded");
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Sitting = Animator.StringToHash("IsSitting");

        private void Awake()
        {
            networkAnimator = GetComponent<OwnerNetworkAnimator>();
            networkObject = GetComponent<NetworkObject>();
            if (profile == null) profile = Resources.Load<AnimationAudioProfile>(AnimationAudioProfile.PlayerResource);
        }

        public void Configure(AnimationAudioProfile newProfile, Animator newAnimator)
        {
            StopVoices();
            profile = newProfile;
            fallbackAnimator = newAnimator;
            animator = null;
            lastPlayed.Clear();
            ResetClock();
        }

        private void LateUpdate()
        {
            if (profile == null || !profile.playbackEnabled || profile.cues == null || profile.cues.Count == 0 ||
                (networkObject != null && (!networkObject.IsSpawned || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsClient)))
            {
                _groundKnown = false;
                ResetClock();
                StopVoices();
                return;
            }
            var candidate = networkAnimator != null ? networkAnimator.Animator : null;
            if (candidate == null || !candidate.isActiveAndEnabled) candidate = fallbackAnimator;
            if (candidate == null || !candidate.isActiveAndEnabled)
            {
                if (animator != null && animator.isActiveAndEnabled) candidate = animator;
                else candidate = GetComponentInChildren<Animator>();
            }
            if (candidate == null || !candidate.isActiveAndEnabled || candidate.runtimeAnimatorController == null || !candidate.isInitialized)
            { ResetClock(); return; }
            if (candidate != animator || candidate.runtimeAnimatorController != controller)
            {
                animator = candidate;
                controller = animator.runtimeAnimatorController;
                hasGrounded = hasSpeed = hasSitting = false;
                foreach (var p in animator.parameters)
                {
                    if (p.nameHash == Grounded && p.type == AnimatorControllerParameterType.Bool) hasGrounded = true;
                    if (p.nameHash == Sitting && p.type == AnimatorControllerParameterType.Bool) hasSitting = true;
                    if (p.nameHash == Speed && p.type == AnimatorControllerParameterType.Float) hasSpeed = true;
                }
                _groundKnown = false;
                ResetClock();
            }
            // Only the human profile uses grounded transitions for landing audio.
            if (hasGrounded && profile.name == "PlayerAudioProfile")
            {
                bool grounded = animator.GetBool(Grounded);
                if (_groundKnown && !grounded && _wasGrounded) _airSince = Time.time;
                if (_groundKnown && grounded && !_wasGrounded && Time.time - _airSince >= .15f && Time.time - _airSince < 8f)
                    GameplaySoundLibrary.PlayLanding(transform.position);
                if (!_groundKnown) _airSince = Time.time;
                _groundKnown = true; _wasGrounded = grounded;
            }
            if (animator.layerCount == 0) { ResetClock(); return; }
            // Follow the incoming clip during crossfade so short attacks and frame-zero cues are audible.
            bool transitioning = animator.IsInTransition(0);
            var state = transitioning ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            clips.Clear();
            if (transitioning) animator.GetNextAnimatorClipInfo(0, clips);
            else animator.GetCurrentAnimatorClipInfo(0, clips);
            AnimationClip dominant = null;
            float weight = 0f, priorWeight = 0f;
            foreach (var info in clips)
            {
                if (info.clip == null) continue;
                if (info.clip == previousClip) priorWeight = info.weight;
                if (info.weight > weight) { weight = info.weight; dominant = info.clip; }
            }
            // Hysteresis near the Walk/Run boundary. Never fire both clips.
            if (armed && previousState == state.fullPathHash && priorWeight >= 0.4f && weight - priorWeight <= 0.15f)
            { dominant = previousClip; weight = priorWeight; }
            if (dominant == null || weight < (transitioning ? 0.01f : 0.4f)) { ResetClock(); return; }
            float phase = state.normalizedTime;
            float before = previousPhase;
            if (!armed || previousClip != dominant || previousState != state.fullPathHash || phase < previousPhase)
            {
                previousClip = dominant; previousState = state.fullPathHash; armed = true;
                // Don't replay stale events when joining a clip halfway through.
                before = phase >= 0f && phase <= .35f ? -.0001f : phase;
            }
            previousPhase = phase;
            bool footstepsAllowed = (!hasGrounded || animator.GetBool(Grounded)) &&
                (!hasSitting || !animator.GetBool(Sitting)) && (!hasSpeed || animator.GetFloat(Speed) > 0.1f);
            // The project's base locomotion tree uses aligned, looping clips with
            // timeScale=1. State normalizedTime is a phase approximation for blends.
            // Incoming-state cues are bounded to the first 35% to avoid stale events.
            int emitted = 0;
            foreach (var cue in profile.cues)
            {
                if (emitted >= 4) break;
                if (cue == null || !cue.enabled || cue.animation != dominant ||
                    (cue.category == AnimationAudioCategory.Passo && !footstepsAllowed) ||
                    !AnimationAudioClock.Crossed(before, phase, cue.phase, state.loop)) continue;
                if (lastPlayed.TryGetValue(cue, out float last) && Time.unscaledTime - last < Mathf.Max(0, cue.minimumInterval)) continue;
                float chance = Mathf.Clamp01(cue.probability);
                if (chance <= 0f || (chance < 1f && Random.value >= chance)) continue;
                if (!WithinAudibleDistance()) continue;
                var sound = cue.ChooseSound();
                if (sound == null) continue;
                var source = AcquireVoice(cue.priority);
                if (source == null) continue;
                source.outputAudioMixerGroup = profile.outputGroup;
                source.spatialBlend = Mathf.Clamp01(profile.spatialBlend);
                source.maxDistance = Mathf.Max(1.1f, profile.maxDistance);
                source.pitch = Mathf.Clamp(cue.pitch + Random.Range(-cue.pitchVariation, cue.pitchVariation), 0.1f, 3f);
                source.priority = Mathf.Clamp(cue.priority, 0, 256);
                source.volume = Mathf.Clamp01(cue.volume + Random.Range(-cue.volumeVariation, cue.volumeVariation)) * Mathf.Clamp01(profile.masterVolume);
                source.clip = sound;
                source.Play();
                lastPlayed[cue] = Time.unscaledTime;
                emitted++;
            }
        }

        private bool WithinAudibleDistance()
        {
            if (listener == null || !listener.isActiveAndEnabled)
            {
                if (Time.unscaledTime >= nextListenerSearch)
                {
                    nextListenerSearch = Time.unscaledTime + 1f;
                    listener = FindFirstObjectByType<AudioListener>();
                }
                if (listener == null || !listener.isActiveAndEnabled) return false;
            }
            float distance = Mathf.Max(1f, profile.maxDistance);
            return profile.spatialBlend <= 0f || (listener.transform.position - transform.position).sqrMagnitude <= distance * distance;
        }

        private AudioSource AcquireVoice(int priority)
        {
            int count = Mathf.Clamp(profile.voices, 1, 8);
            if (sources == null)
            {
                sources = new AudioSource[count];
                var child = new GameObject("AnimationAudioVoices");
                child.transform.SetParent(transform, false);
                child.transform.localPosition = Vector3.up * 0.15f;
                for (int i = 0; i < count; i++)
                {
                    var source = child.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = false;
                    source.dopplerLevel = 0;
                    source.rolloffMode = AudioRolloffMode.Logarithmic;
                    source.minDistance = 1f;
                    sources[i] = source;
                }
            }
            AudioSource replace = null;
            foreach (var source in sources)
            {
                if (source == null) continue;
                if (!source.isPlaying) return source;
                if (source.priority > priority && (replace == null || source.priority > replace.priority)) replace = source;
            }
            if (replace != null) replace.Stop();
            return replace;
        }

        private void ResetClock() { armed = false; previousClip = null; }
        private void StopVoices()
        {
            if (sources == null) return;
            foreach (var source in sources) if (source != null && source.isPlaying) source.Stop();
        }
        private void OnDisable() { _groundKnown = false; ResetClock(); StopVoices(); lastPlayed.Clear(); }
    }
}
