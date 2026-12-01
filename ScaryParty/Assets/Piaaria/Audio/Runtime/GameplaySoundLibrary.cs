using UnityEngine;
namespace ScaryParty.Audio
{
    // Shared, replaceable asset references for event-driven sounds (not animation events).
    [CreateAssetMenu(menuName = "PIARIA/Audio/Gameplay Sound Library")]
    public sealed class GameplaySoundLibrary : ScriptableObject
    {
        private static GameplaySoundLibrary instance;
        public static GameplaySoundLibrary Instance => instance != null ? instance : (instance = Resources.Load<GameplaySoundLibrary>("AnimationAudio/GameplaySoundLibrary"));
        public AudioClip[] gunshots;
        public AudioClip[] sharedPain, sharedDeath, impacts;
        public AudioClip reloadPistol, reloadLong, landing;
        public bool HasApprovedPain => sharedPain != null && sharedPain.Length > 0 && sharedPain[0] != null;
        public bool HasApprovedReload => reloadPistol != null || reloadLong != null;
        public bool HasApprovedLanding => landing != null;
        public AudioClip hover, click, notification, pop, popAlt, approval, angry, error, cloth, whoosh, plate;
        public AudioClip PickGunshot()
        {
            if (gunshots == null || gunshots.Length == 0) return null;
            return gunshots[Random.Range(0, gunshots.Length)];
        }
        private static AudioClip Pick(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            return clips[Random.Range(0, clips.Length)];
        }

        public static void PlayPain(Vector3 pos)
        {
            var bank = Instance;
            if (bank != null) PlaySpatial(Pick(bank.sharedPain), pos, .43f, 1f);
        }

        public static void PlayDeath(Vector3 pos)
        {
            var bank = Instance;
            if (bank != null) PlaySpatial(Pick(bank.sharedDeath), pos, .48f, 1f);
        }

        public static void PlayImpact(Vector3 pos)
        {
            var bank = Instance;
            if (bank != null) PlaySpatial(Pick(bank.impacts), pos, .37f, 1f);
        }

        public AudioClip PickImpact() => Pick(impacts);

        public static void PlayReload(Vector3 pos, bool longGun)
        {
            var bank = Instance;
            if (bank == null) return;
            var clip = longGun ? bank.reloadLong : bank.reloadPistol;
            if (clip == null) clip = longGun ? bank.reloadPistol : bank.reloadLong;
            PlaySpatial(clip, pos, .45f, 1f);
        }

        public static void PlayLanding(Vector3 pos)
        {
            var bank = Instance;
            if (bank != null) PlaySpatial(bank.landing, pos, .32f, 1f);
        }

        private static void PlaySpatial(AudioClip clip, Vector3 pos, float volume, float pitch)
        {
            if (clip == null || (Unity.Netcode.NetworkManager.Singleton != null &&
                Unity.Netcode.NetworkManager.Singleton.IsListening && !Unity.Netcode.NetworkManager.Singleton.IsClient)) return;
            var listener = FindFirstObjectByType<AudioListener>();
            if (listener == null || !listener.isActiveAndEnabled ||
                (listener.transform.position - pos).sqrMagnitude > 32f * 32f) return;
            volume *= ScaryParty.Pizzeria.Presentation.Feedback.GameFeelSettings.GetEffectiveChannelIntensity(
                ScaryParty.Pizzeria.Presentation.Feedback.GameFeelChannel.Audio);
            if (volume <= .01f) return;
            var go = new GameObject("Approved SFX");
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 2f; src.maxDistance = 32f; src.dopplerLevel = 0;
            src.pitch = pitch; src.volume = Mathf.Clamp01(volume);
            var profile = Resources.Load<AnimationAudioProfile>(AnimationAudioProfile.PlayerResource);
            if (profile != null) src.outputAudioMixerGroup = profile.outputGroup;
            src.clip = clip; src.Play();
            Destroy(go, clip.length / src.pitch + .1f);
        }

        public static void PlayArenaShot(Vector3 pos, bool shotgun)
        {
            var clip = Instance != null ? Instance.PickGunshot() : null;
            if (clip == null) return;
            var go = new GameObject("Arena shot audio");
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = .9f;
            src.minDistance = 2f; src.maxDistance = 32f; src.dopplerLevel = 0;
            src.pitch = shotgun ? .86f : 1.05f; src.volume = .65f;
            src.clip = clip; src.Play();
            Destroy(go, clip.length / src.pitch + .1f);
        }
    }
}
