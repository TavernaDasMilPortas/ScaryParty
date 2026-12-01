using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using ScaryParty.Audio;
using ScaryParty.Combat.Monsters;

namespace ScaryParty.Audio.Editor
{
    // Applies the supplied audio bundle once; existing Giulia cues and unrelated user edits stay intact.
    public sealed class ApprovedSfxImporter : AssetPostprocessor
    {
        private const string Root = "Assets/Piaaria/Audio/SFX/Approved/";
        private const string Marker = Root + "Applied_v1.txt";
        private const string ProfileRoot = "Assets/Piaaria/Resources/AnimationAudio/";
        private static bool queued, applying;

        [InitializeOnLoadMethod]
        private static void OnLoad() => Queue();
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p.StartsWith(Root, StringComparison.Ordinal) && p.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))) Queue();
        }
        private static void Queue()
        {
            if (queued || applying || File.Exists(Marker) || !Directory.Exists(Root)) return;
            queued = true;
            EditorApplication.delayCall += () =>
            {
                queued = false;
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                if (!File.Exists(Marker)) Apply(false);
            };
        }
        [MenuItem("Tools/Scary Party/Audio/Aplicar sons aprovados")]
        public static void ApplyMenu() => Apply(true);

        private static AudioClip[] Load(string prefix) =>
            AssetDatabase.FindAssets("t:AudioClip", new[] { Root.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p).StartsWith(prefix, StringComparison.Ordinal))
                .OrderBy(p => p, StringComparer.Ordinal).Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p))
                .Where(c => c != null).ToArray();

        private static void Apply(bool manual)
        {
            if (applying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Directory.Exists(Root)) { if (manual) Debug.LogWarning("Extraia PIARIA_Sons_Aprovados.zip na pasta que contém Assets."); return; }
            if (manual && File.Exists(Marker) && !EditorUtility.DisplayDialog("Sons aprovados", "Reaplicar substituições nos perfis dos monstros? Isso pode substituir ajustes manuais destes eventos.", "Reaplicar", "Cancelar")) return;
            var bat = Load("BatSwarm_"); var snarls = Load("Snarl_"); var swishes = Load("Swish_");
            var undead = Load("Undead_"); var pain = Load("Pain_"); var death = Load("Death_"); var impacts = Load("Impact_");
            var pistol = Load("Reload_Pistol"); var longGun = Load("Reload_Long"); var land = Load("Land");
            var ghostOut = Load("Ghost_Out"); var ghostIn = Load("Ghost_In"); var ghostBreath = Load("Ghost_Breath"); var ghostAttack = Load("Ghost_Attack");
            if (new[] { bat, snarls, swishes, undead, pain, death, impacts, pistol, longGun, land, ghostOut, ghostIn, ghostBreath, ghostAttack }.Any(a => a.Length == 0))
            { if (manual) Debug.LogWarning("Pacote incompleto ou importação ainda não terminou."); return; }
            var bank = AssetDatabase.LoadAssetAtPath<GameplaySoundLibrary>(ProfileRoot + "GameplaySoundLibrary.asset");
            var catalog = EnemyArenaCatalog.LoadShared();
            if (bank == null || catalog == null || catalog.entries == null) return;
            var valid = catalog.entries.Where(x => x != null && x.controller != null)
                .Select(x => new { entry = x, profile = AssetDatabase.LoadAssetAtPath<AnimationAudioProfile>(ProfileRoot + "Enemies/" + x.id + ".asset") }).ToArray();
            if (valid.Length != 7 || valid.Any(x => x.profile == null)) { Debug.LogWarning("Catálogo ou perfis de monstros incompletos."); return; }
            applying = true;
            try
            {
                Undo.RecordObject(bank, "Aplicar sons aprovados");
                bank.sharedPain = pain; bank.sharedDeath = death; bank.impacts = impacts;
                bank.reloadPistol = pistol[0]; bank.reloadLong = longGun[0]; bank.landing = land[0];
                EditorUtility.SetDirty(bank);
                foreach (var item in valid)
                {
                    var profile = item.profile; var entry = item.entry;
                    Undo.RecordObject(profile, "Aplicar sons aprovados");
                    if (profile.cues == null) profile.cues = new List<AnimationAudioCue>();
                    bool wolf = entry.id.StartsWith("Werewolf"), vamp = entry.id.StartsWith("Vampire"), zombie = entry.id.StartsWith("Zombie"), ghost = entry.id == "Ghost";
                    foreach (var cue in profile.cues)
                    {
                        if (cue == null || cue.animation == null) continue;
                        string state = cue.animation.name;
                        if (state == "Hit") { cue.enabled = false; continue; } // actual damage uses same bank for all
                        if (state == "Death" && !(cue.id ?? "").StartsWith("approved-")) Set(cue, death, .42f, 1f, AnimationAudioCategory.Voz);
                        if (state == "Attack" && !(cue.id ?? "").StartsWith("approved-"))
                        {
                            if (cue.category == AnimationAudioCategory.Voz)
                                Set(cue, zombie ? undead : snarls, .24f, wolf ? .83f : 1f, AnimationAudioCategory.Voz);
                            else Set(cue, ghost ? ghostAttack : swishes, .28f, 1f, AnimationAudioCategory.Foley);
                        }
                        if (wolf && state == "LungePrep") Set(cue, snarls, .32f, .82f, AnimationAudioCategory.Voz);
                        if (wolf && state == "Lunge") Set(cue, swishes, .4f, .87f, AnimationAudioCategory.Foley);
                        if (vamp && (state == "RoofPrep" || state == "BlinkOut"))
                        {
                            Set(cue, bat, .55f, 1f, AnimationAudioCategory.Foley); cue.phase = .08f;
                        }
                        if (vamp && state == "Land") Set(cue, land, .42f, .88f, AnimationAudioCategory.Foley);
                        if (ghost && state == "BlinkOut") Set(cue, ghostOut, .42f, 1f, AnimationAudioCategory.Foley);
                        if (ghost && state == "BlinkIn") Set(cue, ghostIn, .38f, 1f, AnimationAudioCategory.Foley);
                        if (ghost && state == "Run") { Set(cue, ghostBreath, .08f, 1f, AnimationAudioCategory.Foley); cue.minimumInterval = 4f; cue.probability = .25f; }
                    }
                    if (vamp) Add(profile, entry.controller, "Attack", "vamp-snarl", snarls, .16f, 1.17f, .18f, AnimationAudioCategory.Voz);
                    if (!ghost) Add(profile, entry.controller, "Death", "fall", land, .29f, .76f, .8f, AnimationAudioCategory.Foley);
                    EditorUtility.SetDirty(profile);
                }
                AssetDatabase.SaveAssets();
                File.WriteAllText(Marker, "Approved SFX v1 applied. Reapply through Tools only if desired.");
                AssetDatabase.ImportAsset(Marker);
                Debug.Log("P.I.A.R.I.A.: sons aprovados aplicados aos sete perfis e biblioteca compartilhada. Salve/commit os assets.");
            }
            finally { applying = false; }
        }

        private static void Set(AnimationAudioCue cue, AudioClip[] clips, float volume, float pitch, AnimationAudioCategory category)
        {
            cue.sounds = clips.ToList(); cue.volume = volume; cue.pitch = pitch;
            cue.category = category; cue.enabled = true;
        }
        private static void Add(AnimationAudioProfile profile, RuntimeAnimatorController controller, string state, string suffix,
            AudioClip[] sounds, float volume, float pitch, float phase, AnimationAudioCategory category)
        {
            var clip = controller.animationClips.FirstOrDefault(c => c != null && c.name == state);
            if (clip == null) return;
            string id = "approved-" + profile.name + "-" + suffix;
            var cue = profile.cues.FirstOrDefault(c => c != null && c.id == id);
            if (cue == null) { cue = new AnimationAudioCue { id = id }; profile.cues.Add(cue); }
            cue.animation = clip; cue.sourcePath = AssetDatabase.GetAssetPath(clip);
            cue.authoredLength = clip.length; cue.authoredFrameRate = clip.frameRate;
            cue.phase = phase; cue.priority = 100; cue.probability = 1f; cue.pitchVariation = .04f;
            Set(cue, sounds, volume, pitch, category);
        }
    }
}
