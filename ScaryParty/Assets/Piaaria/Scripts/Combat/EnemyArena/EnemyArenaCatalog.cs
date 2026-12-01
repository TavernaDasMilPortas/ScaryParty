using System;
using UnityEngine;
using ScaryParty.Pizzeria.Domain.Services;
namespace ScaryParty.Combat.Monsters
{
    [CreateAssetMenu(menuName = "Scary Party/Enemy Arena/Catalog")]
    public sealed class EnemyArenaCatalog : ScriptableObject
    {
        [Serializable] public sealed class Entry
        {
            public string id;
            public NpcSpecies species;
            public GameObject model;
            public RuntimeAnimatorController controller;
            public Vector3 modelScale = Vector3.one;
            public Vector3 modelOffset;
        }
        public static EnemyArenaCatalog LoadShared() => Resources.Load<EnemyArenaCatalog>("EnemyPresentationCatalog");
        public Entry FindVariant(NpcSpecies species, ulong id)
        {
            var matches = Array.FindAll(entries, e => e != null && e.species == species && e.model != null && e.controller != null);
            return matches.Length == 0 ? null : matches[(int)(id % (ulong)matches.Length)];
        }
        public static Animator InstantiateVisual(Entry entry, Transform parent)
        {
            if (entry == null || entry.model == null || entry.controller == null) return null;
            var model = Instantiate(entry.model, parent, false);
            model.transform.localPosition = entry.modelOffset;
            model.transform.localScale = entry.modelScale;
            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null) { Destroy(model); return null; }
            animator.runtimeAnimatorController = entry.controller;
            animator.applyRootMotion = false;
            return animator;
        }
        public static void AttachPresentation(MonsterNpcController monster, Animator animator, Entry entry)
        {
            if (monster == null || animator == null || entry == null) return;
            monster.UseAuthoredAnimations = true;
            var driver = monster.gameObject.AddComponent<MonsterAnimationDriver>();
            driver.animator = animator;
            var profile = Resources.Load<ScaryParty.Audio.AnimationAudioProfile>("AnimationAudio/Enemies/" + entry.id);
            if (profile != null)
                monster.gameObject.AddComponent<ScaryParty.Audio.AnimationAudioPlayer>().Configure(profile, animator);
        }
        public Entry[] entries = Array.Empty<Entry>();
    }
}
