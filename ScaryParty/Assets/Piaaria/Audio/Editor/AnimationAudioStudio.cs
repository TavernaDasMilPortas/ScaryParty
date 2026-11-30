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
            RefreshCatalog();
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            Undo.undoRedoPerformed -= UndoChanged;
            playing = false;
            StopAudio();
            CleanupPreview();
        }

        private void PlayModeChanged(PlayModeStateChange change)
        {
            playing = false;
            StopAudio();
            CleanupPreview();
            if (change == PlayModeStateChange.EnteredEditMode) BuildPreview();
            Repaint();
        }

        private void UndoChanged() { selectedCue = -1; Repaint(); }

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

        private void SelectEntry(Entry entry)
        {
            playing = false; StopAudio();
            selected = entry; selectedCue = -1; phase = 0f; zoom = 1f;
            model = null;
            if (entry?.clip != null)
            {
                string path = entry.runtime ? CanonicalModel : AssetDatabase.GetAssetPath(entry.clip);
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
                        PlayAudio(cue.ChooseSound());
            phase = loop ? Mathf.Repeat(after, 1f) : after;
            if (!loop && phase >= 1f) playing = false;
            Sample(); Repaint();
        }

        // Unity's internal editor preview is isolated from the gameplay scene.
        // Version-dependent API: fail gracefully and allow normal Unity clip preview.
        private void PlayAudio(AudioClip clip)
        {
            if (clip == null) return;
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
                if (GUILayout.Button("Atualizar catálogo", EditorStyles.toolbarButton)) RefreshCatalog();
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
                using (new EditorGUILayout.VerticalScope())
                {
                    if (selected == null) { EditorGUILayout.LabelField("Nenhuma animação encontrada."); return; }
                    EditorGUILayout.LabelField(selected.label, EditorStyles.boldLabel);
                    EditorGUILayout.SelectableLabel(selected.path, EditorStyles.miniLabel, GUILayout.Height(18));
                    if (selected.clip == null)
                    { EditorGUILayout.HelpBox("Arquivo Blender encontrado, mas sem AnimationClip importado. Verifique a importação no Unity/Blender. Nenhum arquivo será reimportado automaticamente.", MessageType.Warning); return; }
                    if (!selected.runtime) EditorGUILayout.HelpBox("Esta animação pode ser sonorizada e testada aqui, mas não é uma animação da camada base do jogador. Integração em gameplay ainda não habilitada.", MessageType.Warning);
                    if (profile != null && AssetDatabase.GetAssetPath(profile) != ProfilePath) EditorGUILayout.HelpBox("Perfil alternativo: somente o perfil padrão está conectado ao jogador.", MessageType.Warning);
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
                        { playing = !playing; if (playing && phase >= 1f) SetFrame(0); previousTick = EditorApplication.timeSinceStartup; if (!playing) StopAudio(); }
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
                for (int i=0;i<profile.cues.Count;i++)
                {
                    var cue = profile.cues[i];
                    if (cue == null || cue.animation != selected.clip) continue;
                    float x = track.x + track.width * cue.phase;
                    Rect marker = new Rect(x-6,track.y+4,12,22);
                    EditorGUI.DrawRect(marker, i == selectedCue ? Color.yellow : cue.enabled ? new Color(0.23f,0.75f,0.5f) : Color.gray);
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
                    { DragAndDrop.AcceptDrag(); SetFrame(Mathf.RoundToInt(Mathf.Clamp01((e.mousePosition.x-track.x)/track.width)*LastFrame)); AddCue(sounds); }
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
                    EditorGUILayout.PropertyField(prop.FindPropertyRelative(field),true);
                if (GUILayout.Button("Ouvir som isolado")) PlayAudio(cue.ChooseSound());
            }
            else EditorGUILayout.HelpBox("Clique em um marcador para editar. Arraste WAV/OGG da janela Project para a timeline.",MessageType.None);
            if (so.ApplyModifiedProperties()) EditorUtility.SetDirty(profile);
            EditorGUILayout.LabelField("Audição do editor: clipe bruto. Volume, pitch, distância e mix são validados em Play Mode.",EditorStyles.wordWrappedMiniLabel);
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
