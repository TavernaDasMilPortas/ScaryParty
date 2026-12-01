using UnityEngine;
using Unity.Netcode;
using ScaryParty.Pizzeria.Network;
using ScaryParty.Pizzeria.Domain.Types;
using ScaryParty.Cutscenes;

namespace ScaryParty.Audio
{
    // Original FL Studio arrangement: 12 equal relative-time sections, eight phase-locked stems.
    public sealed class PizzaFrenzyDirector : MonoBehaviour
    {
        public const string ResourceFolder = "PizzaFrenzy";
        public static readonly string[] StemNames = {
            "Main Piano", "Bright Piano 1", "Bright Piano 2", "Bright Piano 3",
            "Beat Piano 1", "Beat Piano 2", "Beat Piano 3", "Dark Piano"
        };
        // Bit order matches StemNames. 0 = Main, 1..3 = Bright, 4..6 = Beat, 7 = Dark.
        public static readonly int[] StageMasks = {
            1, 3, 7, 15, 31, 63, 127, 241, 129, 7, 3, 1
        };
        public const float StemGain = 0.24f;
        public static PizzaFrenzyDirector Instance { get; private set; }
        public static int StageFor(float progress) => Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(progress) * 12), 0, 11);
        public static string FileStem(int i) => "Pizza Frenzy - " + StemNames[i];
        public int CurrentStage { get; private set; }
        public bool IsPlaying => playing;
        public bool IsPreview { get; private set; }
        public float PreviewProgress { get; set; }
        public float CurrentProgress { get; private set; }

        private AudioSource[] sources;
        private readonly float[] gains = new float[8];
        private float envelope;
        private float duration;
        private int lastNight = int.MinValue;
        private bool playing;
        private bool attempted;
        private PizzeriaNetworkState lastState;
        private bool wasActive;
        private float lastElapsed;
        private float lastRemaining;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() { EnsureInstance(); }

        public static PizzaFrenzyDirector EnsureInstance()
        {
            if (Instance != null) return Instance;
            return new GameObject("[Pizza Frenzy Music]").AddComponent<PizzaFrenzyDirector>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private bool Prepare()
        {
            if (sources != null) return true;
            if (attempted) return false;
            attempted = true;
            var clips = new AudioClip[8];
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = Resources.Load<AudioClip>(ResourceFolder + "/" + FileStem(i));
                if (clips[i] == null || clips[i].samples != 302400 || clips[i].frequency != 44100 || clips[i].channels != 2)
                {
                    Debug.LogWarning("[Pizza Frenzy] Missing or invalid stem: " + FileStem(i) +
                        ". Run Tools > Piaaria > Audio > Pizza Frenzy Studio.");
                    return false;
                }
                if (clips[i].loadState == AudioDataLoadState.Unloaded) clips[i].LoadAudioData();
            }
            sources = new AudioSource[8];
            for (int i = 0; i < sources.Length; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = true;
                src.spatialBlend = 0;
                src.dopplerLevel = 0;
                src.priority = 64;
                src.volume = 0;
                src.clip = clips[i];
                sources[i] = src;
            }
            return true;
        }

        private bool StartLoops()
        {
            if (!Prepare()) return false;
            foreach (var src in sources)
                if (src.clip.loadState != AudioDataLoadState.Loaded) return false;
            double start = AudioSettings.dspTime + 0.15;
            for (int i = 0; i < sources.Length; i++)
            {
                sources[i].Stop();
                sources[i].timeSamples = 0;
                sources[i].volume = 0;
                sources[i].PlayScheduled(start);
                gains[i] = 0;
            }
            envelope = 0;
            playing = true;
            return true;
        }

        private void StopLoops()
        {
            if (sources != null)
                foreach (var src in sources) { src.volume = 0; src.Stop(); }
            playing = false;
            envelope = 0;
            System.Array.Clear(gains, 0, gains.Length);
        }

        public void SetPreview(bool enabled)
        {
            if (IsPreview == enabled) return;
            StopLoops();
            IsPreview = enabled;
            wasActive = false;
            lastNight = int.MinValue;
            duration = 0;
        }

        private void Update()
        {
            var net = PizzeriaNetworkState.Instance;
            var nm = NetworkManager.Singleton;
            bool hasState = net != null && net.IsSpawned && nm != null && nm.IsClient && nm.IsListening;
            bool active = false, duck = false;
            float progress = 0;
            if (IsPreview)
            {
                active = true;
                progress = Mathf.Clamp01(PreviewProgress);
            }
            else if (hasState)
            {
                var n = net.NightState.Value;
                active = n.Phase == (byte)NightPhase.Active;
                bool changed = lastState != net || lastNight != n.NightNumber;
                bool restarted = active && wasActive && n.ElapsedSeconds + 1f < lastElapsed
                    && n.RemainingSeconds > lastRemaining + 1f;
                if (changed || restarted || (active && !wasActive))
                {
                    StopLoops();
                    duration = 0;
                }
                lastState = net;
                lastNight = n.NightNumber;
                lastElapsed = n.ElapsedSeconds;
                lastRemaining = n.RemainingSeconds;
                if (active && !n.UnlimitedShiftTime)
                {
                    duration = Mathf.Max(duration, n.ElapsedSeconds + n.RemainingSeconds);
                    if (duration > 0.001f)
                        progress = Mathf.Clamp01(1f - n.RemainingSeconds / duration);
                }
                duck = n.IsShiftClockPaused || CutscenePlaybackService.IsNightTimerPaused;
            }
            else
            {
                lastState = null;
                lastNight = int.MinValue;
                duration = 0;
            }

            if (!IsPreview && !hasState)
            {
                StopLoops();
                wasActive = false;
                return;
            }

            wasActive = active;
            CurrentProgress = progress;
            if (active) CurrentStage = StageFor(progress);
            if (active && !playing && !StartLoops()) return;
            if (!playing) return;

            float dt = Time.unscaledDeltaTime;
            float targetEnvelope = active ? (duck ? 0f : 1f) : 0f;
            envelope = Mathf.MoveTowards(envelope, targetEnvelope, dt / (active ? 0.4f : 0.65f));
            int mask = StageMasks[CurrentStage];
            float blend = 1f - Mathf.Exp(-dt / 0.09f);
            float volume = Mathf.Clamp01(PlayerPrefs.GetFloat("MusicVolume", 0.8f));
            for (int i = 0; i < sources.Length; i++)
            {
                float target = (mask & (1 << i)) != 0 ? 1f : 0f;
                gains[i] = Mathf.Lerp(gains[i], target, blend);
                sources[i].volume = gains[i] * envelope * StemGain * volume;
            }
            if (!active && envelope <= 0f) StopLoops();
        }

        private void OnDestroy()
        {
            StopLoops();
            if (Instance == this) Instance = null;
        }
    }
}
