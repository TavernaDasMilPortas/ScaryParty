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
        public AudioClip hover, click, notification, pop, popAlt, approval, angry, error, cloth, whoosh, plate;
        public AudioClip PickGunshot()
        {
            if (gunshots == null || gunshots.Length == 0) return null;
            return gunshots[Random.Range(0, gunshots.Length)];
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
