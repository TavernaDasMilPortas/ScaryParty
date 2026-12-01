#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ScaryParty.Audio.Editor
{
    public sealed class AnimationAudioStudio : EditorWindow
    {
        private const string ProfilePath = "Assets/Piaaria/Resources/AnimationAudio/PlayerAudioProfile.asset";
        private const string CanonicalModel = "Assets/Piaaria/Art/Characters/Generated/Character.fbx";
        private const string Generated = "Assets/Piaaria/Art/Characters/Generated/";
        private sealed class Entry
        {
            public string path;
            public AnimationClip clip;
            public bool runtime;
            public string label;
        }
        private sealed class AudioEntry
        {
            public string path;
            public AudioClip clip;
            public string origin;
            public string category;
            public string searchText;
        }

        private readonly List<AudioEntry> audioEntries = new List<AudioEntry>();
        private readonly List<AudioEntry> filteredAudio = new List<AudioEntry>();
        private readonly HashSet<AudioClip> selectedSounds = new HashSet<AudioClip>();
        private bool audioCatalogDirty = true;
        private int libraryTab, audioOrigin, audioCategory, audioPage;
        private string audioSearch = "";
        private Vector2 audioScroll;
        private const int AudioPageSize = 50;
        private static readonly string[] AudioOrigins = { "Todos", "P.I.A.R.I.A.", "Terceiros", "Pacotes", "Outros" };
        private static readonly string[] AudioCategories = { "Todos", "Passos", "Aterrissagem / pulo", "Música", "Cutscene", "Interface", "Foley / equipamentos", "Outros" };
        private readonly List<Entry> entries = new List<Entry>();
        private readonly HashSet<AnimationClip> liveClips = new HashSet<AnimationClip>();
        private AnimationAudioProfile profile;
        private Entry selected;
        private int selectedCue = -1;
        private string search = "";
        private int filter;
        private Vector2 catalogScroll, inspectorScroll;
        private PreviewRenderUtility preview;
        private GameObject instance, model;
        private Bounds bounds;
        private Vector2 orbit = new Vector2(135, 12);
        private float zoom = 1f, phase, playbackRate = 1f;
        private bool playing, loop = true, previewAudio = true, audioUsed, showProfileSettings;
        private double previousTick;
        private int dragCue = -1;
        private string status = "";
        private const int PreviewVoiceCount = 8;
        private GameObject previewAudioHost;
        private AudioSource[] previewAudioSources;
        private AudioListener previewAudioListener;
        private int nextPreviewVoiceIndex;
        private static readonly string[] filters = { "Projeto", "Todos", ".blend", "Jogador" };

        [MenuItem("Tools/Scary Party/Audio/Animation & Audio Studio")]
        public static void Open() => GetWindow<AnimationAudioStudio>("PIARIA Audio Studio");

        private void OnEnable()
        {
            minSize = new Vector2(790, 540);
            profile = AssetDatabase.LoadAssetAtPath<AnimationAudioProfile>(ProfilePath);
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            Undo.undoRedoPerformed += UndoChanged;
            EditorApplication.projectChanged += MarkAudioCatalogDirty;
            RefreshCatalog();
            audioCatalogDirty = true;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            Undo.undoRedoPerformed -= UndoChanged;
            EditorApplication.projectChanged -= MarkAudioCatalogDirty;
            playing = false;
            StopAudio();
            CleanupAudioHost();
            CleanupPreview();
        }

        private void PlayModeChanged(PlayModeStateChange change)
        {
            playing = false;
            StopAudio();
            CleanupAudioHost();
            CleanupPreview();
            if (change == PlayModeStateChange.EnteredEditMode) BuildPreview();
            Repaint();
        }

        private void UndoChanged() { selectedCue = -1; Repaint(); }

        private void MarkAudioCatalogDirty() { audioCatalogDirty = true; Repaint(); }

        private static string GetAudioOrigin(string path)
        {
            if (path.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase)) return "Pacotes";
            if (path.StartsWith("Assets/Piaaria/", StringComparison.OrdinalIgnoreCase)) return "P.I.A.R.I.A.";
            if (path.StartsWith("Assets/ThirdParty/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("Assets/Plugins/", StringComparison.OrdinalIgnoreCase)) return "Terceiros";
            return "Outros";
        }

        // Convenience tags inferred from name/path, never a restriction on visibility.
        private static string GetAudioCategory(string path, string name)
        {
            string value = (path + " " + name).ToLowerInvariant();
            if (value.Contains("cutscene") || value.Contains("cinematic")) return "Cutscene";
            if (value.Contains("footstep") || value.Contains("passo") || value.Contains("concrete_") ||
                value.Contains("walk_step") || value.Contains("run_step")) return "Passos";
            if (value.Contains("landing") || value.Contains("player_land") || value.Contains("jump") ||
                value.Contains("aterriss") || value.Contains("pulo")) return "Aterrissagem / pulo";
            if (value.Contains("/music/") || value.Contains("soundtrack") || value.Contains("musica") ||
                value.Contains("música") || value.Contains("bgm")) return "Música";
            if (value.Contains("uiclick") || value.Contains("ui_click") || value.Contains("uihover") ||
                value.Contains("/ui/") || value.Contains("interface")) return "Interface";
            if (value.Contains("foley") || value.Contains("equip") || value.Contains("cloth") || value.Contains("weapon"))
                return "Foley / equipamentos";
            return "Outros";
        }

        private void RefreshAudioLibrary()
        {
            audioCatalogDirty = false;
            audioEntries.Clear();
            var seen = new HashSet<AudioClip>();
            var paths = new HashSet<string>(StringComparer.Ordinal);
            // FindAssets searches Assets and Packages by default. LoadAllAssetsAtPath
            // also includes imported AudioClip subassets, not just standalone WAV/OGG.
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || !paths.Add(path)) continue;
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AudioClip>())
                {
                    if (clip == null || !seen.Add(clip)) continue;
                    string origin = GetAudioOrigin(path);
                    string category = GetAudioCategory(path, clip.name);
                    audioEntries.Add(new AudioEntry { path = path, clip = clip, origin = origin,
                        category = category, searchText = clip.name + " " + path + " " + origin + " " + category });
                }
            }
            audioEntries.Sort((a,b) => {
                int cmp = string.Compare(a.clip.name,b.clip.name,StringComparison.OrdinalIgnoreCase);
                return cmp != 0 ? cmp : string.Compare(a.path,b.path,StringComparison.OrdinalIgnoreCase);
            });
            selectedSounds.RemoveWhere(c => c == null || !seen.Contains(c));
            ApplyAudioFilters();
        }

        private void ApplyAudioFilters()
        {
            filteredAudio.Clear();
            string[] terms = audioSearch.Split(new[] {' '}, StringSplitOptions.RemoveEmptyEntries);
            foreach (var entry in audioEntries)
            {
                if (entry.clip == null) continue;
                if (audioOrigin != 0 && entry.origin != AudioOrigins[audioOrigin]) continue;
                if (audioCategory != 0 && entry.category != AudioCategories[audioCategory]) continue;
                if (!terms.All(term => entry.searchText.IndexOf(term,StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                filteredAudio.Add(entry);
            }
            audioPage = 0;
            audioScroll = Vector2.zero;
        }

        private AudioClip[] GetSelectedAudio()
        {
            return audioEntries.Where(e => e.clip != null && selectedSounds.Contains(e.clip)).Select(e => e.clip).ToArray();
        }

        private void AddAudioVariants(AudioClip[] sounds)
        {
            if (!ValidCue() || sounds == null || sounds.Length == 0) return;
            var cue = profile.cues[selectedCue];
            Undo.RecordObject(profile,"Adicionar variações de áudio");
            if (cue.sounds == null) cue.sounds = new List<AudioClip>();
            foreach (var sound in sounds)
                if (sound != null && !cue.sounds.Contains(sound)) cue.sounds.Add(sound);
            EditorUtility.SetDirty(profile);
        }

        private void DrawAudioLibrary()
        {
            if (audioCatalogDirty) RefreshAudioLibrary();
            EditorGUILayout.LabelField("Biblioteca de áudio", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            audioSearch = EditorGUILayout.TextField("Buscar", audioSearch);
            audioOrigin = EditorGUILayout.Popup("Origem",audioOrigin,AudioOrigins);
            audioCategory = EditorGUILayout.Popup("Categoria",audioCategory,AudioCategories);
            if (EditorGUI.EndChangeCheck()) ApplyAudioFilters();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(filteredAudio.Count + " / " + audioEntries.Count + " áudios",EditorStyles.miniLabel);
                if (GUILayout.Button("Atualizar",GUILayout.Width(70))) RefreshAudioLibrary();
                if (GUILayout.Button("Parar",GUILayout.Width(50))) { playing = false; StopAudio(); }
            }
            EditorGUILayout.HelpBox("Marque um ou vários sons. Arraste o nome para a timeline, ou use os botões abaixo. Vários sons no mesmo evento são variações aleatórias.",MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Marcar página"))
                    for (int i=audioPage*AudioPageSize;i<Math.Min(filteredAudio.Count,(audioPage+1)*AudioPageSize);i++)
                        if (filteredAudio[i].clip != null) selectedSounds.Add(filteredAudio[i].clip);
                if (GUILayout.Button("Limpar seleção")) selectedSounds.Clear();
            }
            int pageCount = Mathf.Max(1,Mathf.CeilToInt(filteredAudio.Count/(float)AudioPageSize));
            audioPage = Mathf.Clamp(audioPage,0,pageCount-1);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(audioPage == 0))
                    if (GUILayout.Button("<",GUILayout.Width(28))) { audioPage--; audioScroll = Vector2.zero; }
                GUILayout.FlexibleSpace();
                GUILayout.Label((audioPage+1) + " / " + pageCount,EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(audioPage >= pageCount-1))
                    if (GUILayout.Button(">",GUILayout.Width(28))) { audioPage++; audioScroll = Vector2.zero; }
            }
            audioScroll = EditorGUILayout.BeginScrollView(audioScroll,GUILayout.ExpandHeight(true));
            int end = Math.Min(filteredAudio.Count,(audioPage+1)*AudioPageSize);
            for (int i=audioPage*AudioPageSize;i<end;i++)
            {
                var entry = filteredAudio[i];
                if (entry.clip == null) continue;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        bool marked = selectedSounds.Contains(entry.clip);
                        bool next = EditorGUILayout.Toggle(marked,GUILayout.Width(17));
                        if (next != marked)
                        {
                            if (next) selectedSounds.Add(entry.clip);
                            else selectedSounds.Remove(entry.clip);
                        }
                        Rect nameRect = GUILayoutUtility.GetRect(new GUIContent(entry.clip.name),EditorStyles.label,GUILayout.ExpandWidth(true));
                        GUI.Label(nameRect,new GUIContent(entry.clip.name,entry.path),EditorStyles.label);
                        HandleAudioDrag(nameRect,entry.clip);
                        if (GUILayout.Button("Ouvir",GUILayout.Width(45))) { playing = false; StopAudio(); PlayAudio(entry.clip); }
                        if (GUILayout.Button("↗",GUILayout.Width(23))) EditorGUIUtility.PingObject(entry.clip);
                        using (new EditorGUI.DisabledScope(profile == null || selected?.clip == null))
                            if (GUILayout.Button("+",GUILayout.Width(24))) { playing = false; StopAudio(); AddCue(new[] {entry.clip}); }
                    }
                    EditorGUILayout.LabelField(entry.origin + " · " + entry.category + " · " + entry.clip.length.ToString("0.00") + "s",EditorStyles.miniLabel);
                }
            }
            if (filteredAudio.Count == 0) EditorGUILayout.LabelField("Nenhum áudio encontrado.",EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField(selectedSounds.Count + " selecionado(s)",EditorStyles.miniBoldLabel);
            using (new EditorGUI.DisabledScope(profile == null || selected?.clip == null || selectedSounds.Count == 0))
            {
                if (GUILayout.Button("Inserir no frame " + Mathf.RoundToInt(phase*LastFrame)))
                { playing = false; StopAudio(); AddCue(GetSelectedAudio()); }
            }
            using (new EditorGUI.DisabledScope(!ValidCue() || selectedSounds.Count == 0))
                if (GUILayout.Button("Adicionar ao evento selecionado"))
                { playing = false; StopAudio(); AddAudioVariants(GetSelectedAudio()); }
            if (selectedSounds.Count > 0)
                EditorGUILayout.LabelField("A seleção é mantida ao mudar a busca, filtro ou página.",EditorStyles.wordWrappedMiniLabel);
        }

        private void HandleAudioDrag(Rect rect, AudioClip clip)
        {
            Event e = Event.current;
            if (e.type != EventType.MouseDrag || e.button != 0 || !rect.Contains(e.mousePosition)) return;
            var sounds = selectedSounds.Contains(clip) ? GetSelectedAudio() : new[] {clip};
            if (sounds.Length == 0) return;
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences = sounds.Cast<Object>().ToArray();
            DragAndDrop.StartDrag(sounds.Length == 1 ? clip.name : sounds.Length + " sons");
            e.Use();
        }

        private static IEnumerable<AnimationClip> LoadClips(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase));
        }

        private void CollectMotion(Motion motion)
        {
            if (motion is AnimationClip clip) liveClips.Add(clip);
            else if (motion is BlendTree tree) foreach (var child in tree.children) CollectMotion(child.motion);
        }

        private void CollectStates(AnimatorStateMachine machine)
        {
            if (machine == null) return;
            foreach (var state in machine.states) CollectMotion(state.state.motion);
            foreach (var child in machine.stateMachines) CollectStates(child.stateMachine);
        }

        private void RefreshCatalog()
        {
            playing = false; StopAudio();
            string oldPath = selected?.path;
            AnimationClip oldClip = selected?.clip;
            entries.Clear(); liveClips.Clear();
            foreach (string path in new[] {
                "Assets/Piaaria/Animations/Characters/CharacterAnimator.controller",
                "Assets/Piaaria/Resources/CharacterAnimator.controller" })
            {
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (controller != null && controller.layers.Length > 0) CollectStates(controller.layers[0].stateMachine);
            }
            var enemyCatalog = ScaryParty.Combat.Monsters.EnemyArenaCatalog.LoadShared();
            if (enemyCatalog != null)
                foreach (var enemy in enemyCatalog.entries)
                    if (enemy != null && enemy.controller is AnimatorController ec && ec.layers.Length > 0)
                        CollectStates(ec.layers[0].stateMachine);
            string[] paths = AssetDatabase.GetAllAssetPaths();
            foreach (string path in paths)
            {
                if (!path.StartsWith("Assets/", StringComparison.Ordinal)) continue;
                string ext = Path.GetExtension(path).ToLowerInvariant();
                bool blend = ext == ".blend";
                if (!blend && ext != ".fbx" && ext != ".anim" && ext != ".dae") continue;
                if (!blend && ext != ".anim" && AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.importAnimation) continue;
                // Source Blender names are known in this repository. Author against the
                // generated runtime clip, not the disconnected original source.
                string target = null;
                switch (Path.GetFileName(path).ToLowerInvariant())
                {
                    case "personagemanda.blend": target = Generated + "Character_Walk.fbx"; break;
                    case "personagemcorrendo.blend": target = Generated + "Character_Run.fbx"; break;
                    case "personagempreparando.blend": target = Generated + "Character_Prepare.fbx"; break;
                }
                if (target != null)
                {
                    var candidates = LoadClips(target).ToArray();
                    var mapped = candidates.FirstOrDefault(liveClips.Contains) ?? candidates.FirstOrDefault();
                    if (mapped != null)
                    {
                        bool runtime = liveClips.Contains(mapped);
                        entries.Add(new Entry { path = path, clip = mapped, runtime = runtime,
                            label = Path.GetFileName(path) + " → " + mapped.name + (runtime ? " [gameplay]" : " [preview]") });
                    }
                }
                var imported = LoadClips(path).ToArray();
                foreach (var clip in imported)
                    entries.Add(new Entry { path = path, clip = clip, runtime = liveClips.Contains(clip),
                        label = Path.GetFileName(path) + " / " + clip.name + (liveClips.Contains(clip) ? " [gameplay]" : " [preview]") });
                if (blend && imported.Length == 0 && !entries.Any(e => e.path == path))
                    entries.Add(new Entry { path = path, label = Path.GetFileName(path) + " [sem clipe importado]" });
            }
            entries.Sort((a,b) => {
                int cmp = b.runtime.CompareTo(a.runtime);
                return cmp != 0 ? cmp : string.Compare(a.label,b.label,StringComparison.OrdinalIgnoreCase);
            });
            selected = entries.FirstOrDefault(e => e.path == oldPath && e.clip == oldClip);
            if (selected == null) selected = entries.FirstOrDefault(e => e.runtime && e.clip != null && e.clip.name == "Walk") ?? entries.FirstOrDefault();
            SelectEntry(selected);
            status = entries.Count + " entradas; " + entries.Where(e => e.path.EndsWith(".blend", StringComparison.OrdinalIgnoreCase)).Select(e => e.path).Distinct().Count() + " arquivos Blender.";
            Repaint();
        }

        private static string EnemyVariant(AnimationClip clip)
        {
            if (clip == null) return null;
            string path = AssetDatabase.GetAssetPath(clip);
            if (path.StartsWith("Assets/Piaaria/EnemyArena/Models/") && path.EndsWith(".fbx"))
                return Path.GetFileNameWithoutExtension(path);
            if (path.StartsWith("Assets/Piaaria/EnemyArena/Generated/Retargeted/"))
                return Path.GetFileNameWithoutExtension(path).Split('_')[0];
            return null;
        }

        private void SelectEntry(Entry entry)
        {
            playing = false; StopAudio();
            selected = entry; selectedCue = -1; phase = 0f; zoom = 1f;
            model = null;
            if (entry?.clip != null)
            {
                string enemy = EnemyVariant(entry.clip);
                string path = enemy != null ? "Assets/Piaaria/EnemyArena/Models/" + enemy + ".fbx" :
                    entry.runtime ? CanonicalModel : AssetDatabase.GetAssetPath(entry.clip);
                if (enemy != null)
                    profile = AssetDatabase.LoadAssetAtPath<AnimationAudioProfile>("Assets/Piaaria/Resources/AnimationAudio/Enemies/" + enemy + ".asset") ?? profile;
                else if (profile != null && AssetDatabase.GetAssetPath(profile).Contains("/AnimationAudio/Enemies/"))
                    profile = AssetDatabase.LoadAssetAtPath<AnimationAudioProfile>(ProfilePath);
                if (AssetImporter.GetAtPath(path) is ModelImporter) model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) model = AssetDatabase.LoadAssetAtPath<GameObject>(CanonicalModel);
            }
            BuildPreview();
        }

        private void CleanupPreview()
        {
            if (preview != null) preview.Cleanup();
            preview = null; instance = null;
        }

        private void BuildPreview()
        {
            CleanupPreview();
            if (model == null || selected?.clip == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                preview = new PreviewRenderUtility();
                // Imported model only: no gameplay prefab, scripts or network objects.
                instance = Instantiate(model);
                instance.hideFlags = HideFlags.HideAndDontSave;
                foreach (var a in instance.GetComponentsInChildren<Animator>(true)) a.enabled = false;
                foreach (var a in instance.GetComponentsInChildren<UnityEngine.Animation>(true)) a.enabled = false;
                preview.AddSingleGO(instance);
                Sample();
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.up * 0.8f, Vector3.one);
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                preview.cameraFieldOfView = 35f;
                preview.lights[0].intensity = 1.3f;
                preview.lights[0].transform.rotation = Quaternion.Euler(40, 40, 0);
                preview.lights[1].intensity = 0.8f;
                preview.ambientColor = Color.gray;
            }
            catch (Exception ex) { status = "Preview indisponível: " + ex.Message; CleanupPreview(); }
        }

        private void Sample()
        {
            if (instance == null || selected?.clip == null) return;
            try { selected.clip.SampleAnimation(instance, Mathf.Clamp01(phase) * selected.clip.length); }
            catch (Exception ex) { playing = false; status = "Falha ao amostrar clipe: " + ex.Message; }
        }

        private int LastFrame => selected?.clip == null ? 1 : Mathf.Max(1, Mathf.RoundToInt(selected.clip.length * selected.clip.frameRate));
        private void SetFrame(int frame) { phase = Mathf.Clamp01((float)frame / LastFrame); Sample(); Repaint(); }

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float delta = (float)Math.Min(0.1, Math.Max(0, now - previousTick));
            previousTick = now;
            if (!playing || selected?.clip == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            float before = phase;
            float after = phase + delta * playbackRate / Mathf.Max(0.001f, selected.clip.length);
            if (!loop) after = Mathf.Min(after, 1f);
            if (previewAudio && profile != null && profile.cues != null)
                foreach (var cue in profile.cues)
                    if (cue != null && cue.enabled && cue.animation == selected.clip &&
                        AnimationAudioClock.Crossed(before, after, cue.phase, loop))
                        PlayAudio(cue.ChooseSound(), cue);
            phase = loop ? Mathf.Repeat(after, 1f) : after;
            if (!loop && phase >= 1f) playing = false;
            Sample(); Repaint();
        }

        private void TriggerFrameZeroCues()
        {
            if (!previewAudio || profile?.cues == null || selected?.clip == null) return;
            foreach (var cue in profile.cues)
                if (cue != null && cue.enabled && cue.animation == selected.clip && cue.phase <= 0.0001f)
                    PlayAudio(cue.ChooseSound(), cue);
        }

        private void EnsurePreviewAudioHost()
        {
            if (previewAudioHost != null && previewAudioSources != null && previewAudioSources.Length == PreviewVoiceCount)
                return;

            CleanupAudioHost();
            previewAudioHost = new GameObject("__PIARIA_AudioStudio_PreviewHost")
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            previewAudioListener = previewAudioHost.AddComponent<AudioListener>();
            previewAudioListener.enabled = false;

            previewAudioSources = new AudioSource[PreviewVoiceCount];
            for (int i = 0; i < PreviewVoiceCount; i++)
            {
                var src = previewAudioHost.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.bypassEffects = true;
                src.bypassListenerEffects = true;
                src.bypassReverbZones = true;
                previewAudioSources[i] = src;
            }
            nextPreviewVoiceIndex = 0;
        }

        private void SyncPreviewAudioListener()
        {
            if (previewAudioListener == null) return;
            bool sceneHasActiveListener = false;
            var listeners = Resources.FindObjectsOfTypeAll<AudioListener>();
            foreach (var l in listeners)
            {
                if (l == null || l == previewAudioListener) continue;
                if (!l.isActiveAndEnabled) continue;
                if (EditorUtility.IsPersistent(l)) continue;
                if ((l.gameObject.hideFlags & HideFlags.HideAndDontSave) != 0) continue;
                sceneHasActiveListener = true;
                break;
            }
            previewAudioListener.enabled = !sceneHasActiveListener;
        }

        private void CleanupAudioHost()
        {
            if (previewAudioHost != null)
            {
                DestroyImmediate(previewAudioHost);
                previewAudioHost = null;
            }
            previewAudioSources = null;
            previewAudioListener = null;
        }

        private AudioSource AcquirePreviewVoice()
        {
            EnsurePreviewAudioHost();
            if (previewAudioSources == null || previewAudioSources.Length == 0) return null;

            for (int i = 0; i < previewAudioSources.Length; i++)
            {
                int idx = (nextPreviewVoiceIndex + i) % previewAudioSources.Length;
                var candidate = previewAudioSources[idx];
                if (candidate != null && !candidate.isPlaying)
                {
                    nextPreviewVoiceIndex = (idx + 1) % previewAudioSources.Length;
                    return candidate;
                }
            }

            var stolen = previewAudioSources[nextPreviewVoiceIndex];
            nextPreviewVoiceIndex = (nextPreviewVoiceIndex + 1) % previewAudioSources.Length;
            return stolen;
        }

        // Uses a hidden multi-voice AudioSource pool so sounds play to completion and overlap
        // naturally without cutting off previous cues; falls back to AudioUtil if unavailable.
        private void PlayAudio(AudioClip clip, AnimationAudioCue cue = null)
        {
            if (clip == null) return;

            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                try
                {
                    EnsurePreviewAudioHost();
                    SyncPreviewAudioListener();
                    var source = AcquirePreviewVoice();
                    if (source != null)
                    {
                        float master = profile != null ? Mathf.Clamp01(profile.masterVolume) : 1f;
                        if (cue != null)
                        {
                            source.volume = Mathf.Clamp01(cue.volume + UnityEngine.Random.Range(-cue.volumeVariation, cue.volumeVariation)) * master;
                            source.pitch = Mathf.Clamp(cue.pitch + UnityEngine.Random.Range(-cue.pitchVariation, cue.pitchVariation), 0.1f, 3f);
                        }
                        else
                        {
                            source.volume = master;
                            source.pitch = 1f;
                        }
                        source.clip = clip;
                        source.Play();
                        if (source.isPlaying)
                        {
                            audioUsed = true;
                            return;
                        }
                    }
                }
                catch { /* Fallback to UnityEditor.AudioUtil below. */ }
            }

            try
            {
                var type = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
                var method = type?.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
                if (method == null) { status = "Audição indisponível nesta Unity. Selecione o áudio no Project."; return; }
                method.Invoke(null, new object[] { clip, 0, false }); audioUsed = true;
            }
            catch (Exception ex) { status = "Audição indisponível: " + ex.Message; }
        }

        private void StopAudio()
        {
            if (previewAudioSources != null)
            {
                foreach (var src in previewAudioSources)
                    if (src != null && src.isPlaying) src.Stop();
            }
            if (!audioUsed) return;
            audioUsed = false;
            try
            {
                var type = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
                type?.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    null, Type.EmptyTypes, null)?.Invoke(null, null);
            }
            catch { /* Preview is optional. */ }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("PIARIA — Animation & Audio Studio", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Selecione a animação, posicione o cursor, adicione os sons e salve. Nenhum FBX ou Animator é alterado.", MessageType.Info);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorGUILayout.HelpBox("Feche o Play Mode para editar e visualizar. O áudio de gameplay é testado no jogo.", MessageType.Warning); return; }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Atualizar catálogo", EditorStyles.toolbarButton)) { RefreshCatalog(); MarkAudioCatalogDirty(); }
                if (GUILayout.Button("Salvar perfil", EditorStyles.toolbarButton) && profile != null)
                { EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile); status = "Perfil salvo."; }
                GUILayout.FlexibleSpace();
                GUILayout.Label(status, EditorStyles.miniLabel);
            }
            if (profile == null)
            { EditorGUILayout.HelpBox("Perfil padrão não encontrado. Reimporte a branch ou selecione o perfil abaixo.", MessageType.Warning); }
            var nextProfile = (AnimationAudioProfile)EditorGUILayout.ObjectField("Perfil de áudio", profile, typeof(AnimationAudioProfile), false);
            if (nextProfile != profile) { profile = nextProfile; selectedCue = -1; dragCue = -1; }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(275)))
                {
                    libraryTab = GUILayout.Toolbar(libraryTab,new[] {"Animações","Biblioteca de áudio"});
                    if (libraryTab == 1) DrawAudioLibrary();
                    else
                    {
                    search = EditorGUILayout.TextField("Buscar", search);
                    filter = GUILayout.Toolbar(filter, filters);
                    catalogScroll = EditorGUILayout.BeginScrollView(catalogScroll);
                    foreach (var entry in entries)
                    {
                        if (filter == 0 && !entry.path.StartsWith("Assets/Piaaria/", StringComparison.Ordinal) && !entry.path.EndsWith(".blend", StringComparison.OrdinalIgnoreCase)) continue;
                        if (filter == 2 && !entry.path.EndsWith(".blend", StringComparison.OrdinalIgnoreCase)) continue;
                        if (filter == 3 && !entry.runtime) continue;
                        if (!string.IsNullOrEmpty(search) && (entry.label + " " + entry.path).IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        int count = profile?.cues?.Count(c => c != null && c.animation != null && c.animation == entry.clip) ?? 0;
                        var content = new GUIContent(entry.label + (count > 0 ? " (" + count + ")" : ""), entry.path);
                        if (GUILayout.Toggle(selected == entry, content, EditorStyles.miniButton, GUILayout.Height(24)) && selected != entry) SelectEntry(entry);
                    }
                    EditorGUILayout.EndScrollView();
                    }
                }
                using (new EditorGUILayout.VerticalScope())
                {
                    if (selected == null) { EditorGUILayout.LabelField("Nenhuma animação encontrada."); return; }
                    EditorGUILayout.LabelField(selected.label, EditorStyles.boldLabel);
                    EditorGUILayout.SelectableLabel(selected.path, EditorStyles.miniLabel, GUILayout.Height(18));
                    if (selected.clip == null)
                    { EditorGUILayout.HelpBox("Arquivo Blender encontrado, mas sem AnimationClip importado. Verifique a importação no Unity/Blender. Nenhum arquivo será reimportado automaticamente.", MessageType.Warning); return; }
                    if (!selected.runtime) EditorGUILayout.HelpBox("Esta animação pode ser sonorizada e testada aqui, mas não é uma animação da camada base de um personagem. Integração em gameplay ainda não habilitada.", MessageType.Warning);
                    if (profile != null && AssetDatabase.GetAssetPath(profile) != ProfilePath)
                    {
                        string enemy = EnemyVariant(selected.clip);
                        bool bound = enemy != null && AssetDatabase.GetAssetPath(profile).EndsWith("/Enemies/" + enemy + ".asset");
                        EditorGUILayout.HelpBox(bound ? "Perfil do inimigo conectado à arena e à gameplay." :
                            "Atenção: este perfil não corresponde ao personagem selecionado.", bound ? MessageType.Info : MessageType.Warning);
                    }
                    var nextModel = (GameObject)EditorGUILayout.ObjectField("Modelo de preview", model, typeof(GameObject), false);
                    if (nextModel != model)
                    {
                        if (nextModel == null || AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nextModel)) is ModelImporter) { model = nextModel; BuildPreview(); }
                        else status = "Selecione um modelo importado (FBX/BLEND), não um prefab de gameplay.";
                    }
                    DrawPreview(GUILayoutUtility.GetRect(100, 220, GUILayout.ExpandWidth(true)));
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("|<", GUILayout.Width(34))) { playing = false; SetFrame(0); }
                        if (GUILayout.Button("<", GUILayout.Width(34))) { playing = false; SetFrame(Mathf.RoundToInt(phase * LastFrame)-1); }
                        if (GUILayout.Button(playing ? "Pausar" : "Reproduzir", GUILayout.Width(90)))
                        {
                            playing = !playing;
                            if (playing && phase >= 1f) SetFrame(0);
                            previousTick = EditorApplication.timeSinceStartup;
                            if (playing && phase <= 0.0001f) TriggerFrameZeroCues();
                            if (!playing) StopAudio();
                        }
                        if (GUILayout.Button(">", GUILayout.Width(34))) { playing = false; SetFrame(Mathf.RoundToInt(phase * LastFrame)+1); }
                        loop = GUILayout.Toggle(loop,"Loop");
                        previewAudio = GUILayout.Toggle(previewAudio,"Áudio");
                        GUILayout.Label(playbackRate.ToString("0.0") + "x");
                        playbackRate = GUILayout.HorizontalSlider(playbackRate,0.25f,2f,GUILayout.Width(65));
                    }
                    int oldFrame = Mathf.RoundToInt(phase * LastFrame);
                    int newFrame = EditorGUILayout.IntSlider("Frame", oldFrame, 0, LastFrame);
                    if (oldFrame != newFrame) { playing = false; SetFrame(newFrame); }
                    DrawTimeline(GUILayoutUtility.GetRect(100, 68, GUILayout.ExpandWidth(true)));
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(profile == null))
                            if (GUILayout.Button("+ Adicionar som neste frame")) AddCue(null);
                        using (new EditorGUI.DisabledScope(!ValidCue()))
                        {
                            if (GUILayout.Button("Duplicar")) DuplicateCue();
                            if (GUILayout.Button("Excluir")) DeleteCue();
                        }
                    }
                    inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
                    DrawInspector();
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        private void DrawPreview(Rect rect)
        {
            var e = Event.current;
            if (rect.Contains(e.mousePosition))
            {
                if (e.type == EventType.MouseDrag && e.button == 0) { orbit += e.delta; orbit.y = Mathf.Clamp(orbit.y,-75,75); e.Use(); Repaint(); }
                if (e.type == EventType.ScrollWheel) { zoom = Mathf.Clamp(zoom + e.delta.y * 0.04f,0.35f,3f); e.Use(); Repaint(); }
            }
            if (preview == null || instance == null)
            {
                GUI.Box(rect, "Sem modelo de preview. Selecione um FBX/BLEND importado.");
                return;
            }
            if (e.type != EventType.Repaint) return;
            float radius = Mathf.Max(0.3f, bounds.extents.magnitude);
            var rotation = Quaternion.Euler(orbit.y,orbit.x,0);
            preview.camera.transform.rotation = rotation;
            preview.camera.transform.position = bounds.center - rotation * Vector3.forward * radius * 3.5f * zoom;
            preview.camera.nearClipPlane = 0.01f; preview.camera.farClipPlane = radius * 30f + 100f;
            preview.BeginPreview(rect, GUIStyle.none);
            preview.Render(true);
            preview.EndAndDrawPreview(rect);
        }

        private bool ValidCue() => profile != null && profile.cues != null && selectedCue >= 0 && selectedCue < profile.cues.Count &&
            profile.cues[selectedCue] != null && profile.cues[selectedCue].animation == selected?.clip;

        private void DrawTimeline(Rect rect)
        {
            EditorGUI.DrawRect(rect, new Color(0.16f,0.17f,0.19f));
            Rect track = new Rect(rect.x + 14, rect.y + 23, Mathf.Max(1, rect.width - 28), 30);
            EditorGUI.DrawRect(track, new Color(0.25f,0.26f,0.29f));
            for (int i=0;i<=4;i++)
            {
                float x = track.x + track.width*i/4f;
                GUI.Label(new Rect(x-10,rect.y+2,50,18), Mathf.RoundToInt(LastFrame*i/4f).ToString(), EditorStyles.miniLabel);
                EditorGUI.DrawRect(new Rect(x,track.y,1,track.height),new Color(0.45f,0.45f,0.45f));
            }
            var e = Event.current;
            int hit = -1;
            if (profile?.cues != null)
            {
                float animLength = Mathf.Max(0.001f, selected.clip.length);
                var placedXs = new List<float>();
                for (int i = 0; i < profile.cues.Count; i++)
                {
                    var cue = profile.cues[i];
                    if (cue == null || cue.animation != selected.clip) continue;
                    float x = track.x + track.width * cue.phase;
                    int overlap = 0;
                    foreach (float px in placedXs)
                        if (Mathf.Abs(px - x) < 10f) overlap++;
                    placedXs.Add(x);

                    float markerY = overlap == 0 ? track.y + 4 : track.y + 2 + (overlap % 3) * 9;
                    float markerH = overlap == 0 ? 22f : 10f;

                    float maxClipLength = 0f;
                    string firstSoundName = "sem som";
                    int soundCount = 0;
                    if (cue.sounds != null)
                    {
                        foreach (var s in cue.sounds)
                        {
                            if (s == null) continue;
                            if (soundCount == 0) firstSoundName = s.name;
                            soundCount++;
                            if (s.length > maxClipLength) maxClipLength = s.length;
                        }
                    }

                    // Barra translúcida indicando a duração real do AudioClip a partir do frame de disparo.
                    if (maxClipLength > 0.001f)
                    {
                        float fullWidth = (maxClipLength / animLength) * track.width;
                        float clampedWidth = Mathf.Min(fullWidth, track.xMax - x);
                        if (clampedWidth > 2f)
                        {
                            Color barColor = i == selectedCue
                                ? new Color(1f, 0.92f, 0.25f, 0.34f)
                                : cue.enabled
                                    ? new Color(0.23f, 0.75f, 0.5f, 0.28f)
                                    : new Color(0.55f, 0.55f, 0.55f, 0.2f);
                            EditorGUI.DrawRect(new Rect(x, markerY, clampedWidth, markerH), barColor);

                            // Se o áudio ultrapassa o fim da animação, marca a borda direita.
                            if (x + fullWidth > track.xMax + 1f)
                            {
                                Color capColor = i == selectedCue
                                    ? new Color(1f, 0.92f, 0.25f, 0.9f)
                                    : new Color(0.35f, 0.9f, 0.65f, 0.85f);
                                EditorGUI.DrawRect(new Rect(track.xMax - 3f, markerY, 3f, markerH), capColor);
                            }
                        }
                    }

                    Rect marker = new Rect(x - 6 + (overlap > 0 ? (overlap % 3) * 3 : 0), markerY, 12, markerH);
                    EditorGUI.DrawRect(marker, i == selectedCue ? Color.yellow : cue.enabled ? new Color(0.23f, 0.75f, 0.5f) : Color.gray);
                    if (soundCount > 1 && overlap == 0)
                        GUI.Label(marker, soundCount.ToString(), EditorStyles.centeredGreyMiniLabel);

                    int cueFrame = Mathf.RoundToInt(cue.phase * LastFrame);
                    string durationText = maxClipLength > 0.001f
                        ? (x + (maxClipLength / animLength) * track.width > track.xMax + 1f
                            ? $"{maxClipLength:0.00}s (continua após o fim da animação)"
                            : $"{maxClipLength:0.00}s")
                        : "sem áudio";
                    GUI.Label(marker, new GUIContent("", $"Frame {cueFrame} · {firstSoundName} · {durationText}"));
                    if (marker.Contains(e.mousePosition)) hit = i;
                }
            }
            float cursor = track.x + track.width * phase;
            EditorGUI.DrawRect(new Rect(cursor,track.y-4,2,track.height+8),new Color(1f,0.3f,0.25f));
            if (track.Contains(e.mousePosition) && e.type == EventType.MouseDown && e.button == 0)
            {
                playing = false;
                if (hit >= 0) { selectedCue = hit; dragCue = hit; Undo.RecordObject(profile,"Mover evento sonoro"); }
                SetFrame(Mathf.RoundToInt(Mathf.Clamp01((e.mousePosition.x-track.x)/track.width)*LastFrame)); e.Use();
            }
            if (dragCue >= 0 && e.type == EventType.MouseDrag && profile != null && dragCue < profile.cues.Count)
            {
                float t = Mathf.Round(Mathf.Clamp01((e.mousePosition.x-track.x)/track.width)*LastFrame)/LastFrame;
                profile.cues[dragCue].phase = Mathf.Min(0.9999f,t); EditorUtility.SetDirty(profile); phase = t; Sample(); e.Use(); Repaint();
            }
            if (e.rawType == EventType.MouseUp) dragCue = -1;
            if (track.Contains(e.mousePosition) && profile != null && (e.type == EventType.DragUpdated || e.type == EventType.DragPerform))
            {
                var sounds = DragAndDrop.objectReferences.OfType<AudioClip>().ToArray();
                if (sounds.Length > 0)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (e.type == EventType.DragPerform)
                    { playing = false; StopAudio(); DragAndDrop.AcceptDrag(); SetFrame(Mathf.RoundToInt(Mathf.Clamp01((e.mousePosition.x-track.x)/track.width)*LastFrame)); AddCue(sounds); }
                    e.Use();
                }
            }
        }

        private void AddCue(AudioClip[] sounds)
        {
            if (profile == null || selected?.clip == null) return;
            Undo.RecordObject(profile,"Adicionar evento sonoro");
            if (profile.cues == null) profile.cues = new List<AnimationAudioCue>();
            var cue = new AnimationAudioCue { id = Guid.NewGuid().ToString("N"), animation = selected.clip,
                sourcePath = AssetDatabase.GetAssetPath(selected.clip), authoredLength = selected.clip.length,
                authoredFrameRate = selected.clip.frameRate, phase = Mathf.Min(phase,0.9999f) };
            if (sounds != null) cue.sounds.AddRange(sounds);
            profile.cues.Add(cue); selectedCue = profile.cues.Count-1; EditorUtility.SetDirty(profile);
        }

        private void DuplicateCue()
        {
            if (!ValidCue()) return;
            Undo.RecordObject(profile,"Duplicar evento sonoro");
            var copy = JsonUtility.FromJson<AnimationAudioCue>(JsonUtility.ToJson(profile.cues[selectedCue]));
            // Restore Unity object references explicitly.
            copy.animation = profile.cues[selectedCue].animation;
            copy.sounds = new List<AudioClip>(profile.cues[selectedCue].sounds ?? new List<AudioClip>());
            copy.id = Guid.NewGuid().ToString("N");
            profile.cues.Add(copy); selectedCue = profile.cues.Count-1; EditorUtility.SetDirty(profile);
        }

        private void DeleteCue()
        {
            if (!ValidCue()) return;
            Undo.RecordObject(profile,"Excluir evento sonoro");
            profile.cues.RemoveAt(selectedCue); selectedCue = -1; EditorUtility.SetDirty(profile);
        }

        private void DrawInspector()
        {
            if (profile == null) return;
            var so = new SerializedObject(profile);
            so.Update();
            EditorGUILayout.PropertyField(so.FindProperty("playbackEnabled"),new GUIContent("Áudio no gameplay"));
            showProfileSettings = EditorGUILayout.Foldout(showProfileSettings,"Configurações gerais do perfil",true);
            if (showProfileSettings)
            {
                foreach (var field in new[] { "outputGroup", "masterVolume", "spatialBlend", "maxDistance", "voices" })
                    EditorGUILayout.PropertyField(so.FindProperty(field));
            }
            int missing = profile.cues?.Count(c => c == null || c.animation == null) ?? 0;
            if (missing > 0)
            {
                EditorGUILayout.HelpBox(missing + " evento(s) sem animação. Selecione o perfil no Project para corrigir referências.", MessageType.Warning);
                if (GUILayout.Button("Selecionar perfil no Project")) Selection.activeObject = profile;
            }
            if (profile.cues != null && selected?.clip != null)
            {
                var animCueIndices = new List<int>();
                for (int i = 0; i < profile.cues.Count; i++)
                    if (profile.cues[i] != null && profile.cues[i].animation == selected.clip)
                        animCueIndices.Add(i);

                if (animCueIndices.Count > 0)
                {
                    EditorGUILayout.LabelField($"Eventos desta animação ({animCueIndices.Count})", EditorStyles.boldLabel);
                    foreach (int idx in animCueIndices)
                    {
                        var c = profile.cues[idx];
                        int frame = Mathf.RoundToInt(c.phase * LastFrame);
                        var validSounds = c.sounds?.Where(s => s != null).ToList();
                        string soundSummary = (validSounds == null || validSounds.Count == 0)
                            ? "sem som"
                            : validSounds.Count == 1
                                ? $"{validSounds[0].name} ({validSounds[0].length:0.00}s)"
                                : $"{validSounds[0].name} (+{validSounds.Count - 1}, máx. {validSounds.Max(s => s.length):0.00}s)";
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            bool isSel = idx == selectedCue;
                            if (GUILayout.Toggle(isSel, $"Frame {frame} · {soundSummary}", EditorStyles.miniButton) && !isSel)
                                selectedCue = idx;
                            if (GUILayout.Button("×", GUILayout.Width(22)))
                            {
                                Undo.RecordObject(profile, "Excluir evento sonoro");
                                profile.cues.RemoveAt(idx);
                                if (selectedCue == idx) selectedCue = -1;
                                else if (selectedCue > idx) selectedCue--;
                                EditorUtility.SetDirty(profile);
                                GUIUtility.ExitGUI();
                            }
                        }
                    }
                    EditorGUILayout.Space(4);
                }
            }
            if (ValidCue())
            {
                var cue = profile.cues[selectedCue];
                if (!Mathf.Approximately(cue.authoredLength,selected.clip.length) || !Mathf.Approximately(cue.authoredFrameRate,selected.clip.frameRate))
                {
                    EditorGUILayout.HelpBox("A duração ou FPS do clipe mudou. Revise a posição do som.", MessageType.Warning);
                    if (GUILayout.Button("Confirmar sincronização revisada"))
                    { Undo.RecordObject(profile,"Confirmar revisão"); cue.authoredLength=selected.clip.length; cue.authoredFrameRate=selected.clip.frameRate; EditorUtility.SetDirty(profile); }
                }
                var prop = so.FindProperty("cues").GetArrayElementAtIndex(selectedCue);
                foreach (var field in new[] {"enabled","category","phase","sounds","volume","volumeVariation","pitch","pitchVariation","probability","minimumInterval","priority"})
                {
                    var childProp = prop.FindPropertyRelative(field);
                    if (field == "sounds" && childProp != null) childProp.isExpanded = true;
                    EditorGUILayout.PropertyField(childProp, true);
                }
                if (GUILayout.Button("Ouvir som isolado")) PlayAudio(cue.ChooseSound(), cue);
            }
            else EditorGUILayout.HelpBox("Clique em um marcador para editar. Arraste áudios da Biblioteca ou da janela Project para a timeline.",MessageType.None);
            if (so.ApplyModifiedProperties()) EditorUtility.SetDirty(profile);
            EditorGUILayout.LabelField("Audição do editor: reprodução completa com sobreposição, volume e pitch. Espacialização 3D e mix final são validados em Play Mode.",EditorStyles.wordWrappedMiniLabel);
        }
    }

    public static class AnimationAudioStudioChecks
    {
        [MenuItem("Tools/Scary Party/Audio/Validar relógio de eventos")]
        private static void Run()
        {
            Check(!AnimationAudioClock.Crossed(0.1f,0.2f,0.3f,true),"antes do evento");
            Check(AnimationAudioClock.Crossed(0.1f,0.3f,0.25f,true),"cruzamento");
            Check(!AnimationAudioClock.Crossed(0.25f,0.3f,0.25f,true),"sem duplicação");
            Check(AnimationAudioClock.Crossed(0.95f,1.05f,0f,true),"virada do loop");
            Check(AnimationAudioClock.Crossed(1.1f,1.3f,0.2f,true),"segundo ciclo");
            Check(!AnimationAudioClock.Crossed(0.9f,1.1f,0f,false),"sem loop");
            Check(!AnimationAudioClock.Crossed(0.8f,0.2f,0.5f,true),"seek reverso");
            Check(!AnimationAudioClock.Crossed(0f,3f,0.5f,true),"salto grande");
            Debug.Log("[Animation Audio Studio] 8 verificações do relógio passaram.");
        }
        private static void Check(bool ok,string name) { if (!ok) throw new Exception("Falha: " + name); }
    }
}
#endif
