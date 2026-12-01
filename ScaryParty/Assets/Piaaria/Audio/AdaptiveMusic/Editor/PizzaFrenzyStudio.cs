using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using ScaryParty.Audio;

namespace ScaryParty.Audio.Editor
{
    public sealed class PizzaFrenzyStudio : EditorWindow
    {
        private const string Destination = "Assets/Piaaria/Audio/AdaptiveMusic/Resources/PizzaFrenzy";
        private string sourceFolder;
        private string report = "Selecione a pasta que contém os oito WAVs originais.";
        private float progress;
        private bool simulate;
        private double simulationStart;
        private Vector2 scroll;

        [MenuItem("Tools/Piaaria/Audio/Pizza Frenzy Studio")]
        public static void Open() => GetWindow<PizzaFrenzyStudio>("Pizza Frenzy Studio");

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string StemFile(int i) => PizzaFrenzyDirector.FileStem(i) + ".wav";

        private static bool HasAll(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return false;
            for (int i = 0; i < 8; i++)
                if (!File.Exists(Path.Combine(folder, StemFile(i)))) return false;
            return true;
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(sourceFolder))
                sourceFolder = DetectFolder();
            EditorApplication.update += Tick;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            if (EditorApplication.isPlaying && PizzaFrenzyDirector.Instance != null &&
                PizzaFrenzyDirector.Instance.IsPreview)
                PizzaFrenzyDirector.Instance.SetPreview(false);
        }

        private static string DetectFolder()
        {
            string repo = Path.GetFullPath(Path.Combine(ProjectRoot, ".."));
            string[] candidates = {
                Path.Combine(ProjectRoot, "Pizza Frenzy"), ProjectRoot,
                Path.Combine(repo, "Pizza Frenzy"), repo
            };
            foreach (string p in candidates) if (HasAll(p)) return p;
            return Path.Combine(ProjectRoot, "Pizza Frenzy");
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Pizza Frenzy / Adaptive Music", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Arranjo original de 12 blocos. Extraia o ZIP original na raiz do projeto Unity ou na pasta Pizza Frenzy. O OGG completo não é importado.", MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            sourceFolder = EditorGUILayout.TextField("Pasta dos WAVs", sourceFolder ?? "");
            if (GUILayout.Button("...", GUILayout.Width(32)))
            {
                string picked = EditorUtility.OpenFolderPanel("Pasta dos WAVs", ProjectRoot, "");
                if (!string.IsNullOrEmpty(picked)) sourceFolder = picked;
            }
            EditorGUILayout.EndHorizontal();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Detectar pasta automaticamente")) sourceFolder = DetectFolder();
                for (int i = 0; i < 8; i++)
                    EditorGUILayout.LabelField(PizzaFrenzyDirector.StemNames[i],
                        File.Exists(Path.Combine(sourceFolder ?? "", StemFile(i))) ? "Encontrado" : "Faltando");
                using (new EditorGUI.DisabledScope(!HasAll(sourceFolder)))
                    if (GUILayout.Button("Importar e configurar os 8 WAVs", GUILayout.Height(32))) Import();
                if (GUILayout.Button("Validar instalação")) Validate();
            }
            EditorGUILayout.HelpBox(report, MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Arranjo original / 12 blocos", EditorStyles.boldLabel);
            var line = GUILayoutUtility.GetRect(200, 26);
            float labelWidth = Mathf.Min(105, line.width * .36f);
            float cell = (line.width - labelWidth) / 12f;
            for (int j = 0; j < 12; j++)
                GUI.Label(new Rect(line.x + labelWidth + j * cell, line.y, cell, line.height), (j + 1).ToString());
            for (int i = 0; i < 8; i++)
            {
                var row = GUILayoutUtility.GetRect(200, 22);
                GUI.Label(new Rect(row.x, row.y, labelWidth, row.height), PizzaFrenzyDirector.StemNames[i]);
                Color color = i == 0 ? new Color(.32f,.65f,.32f) : i < 4 ? new Color(.3f,.65f,.7f) :
                    i < 7 ? new Color(.65f,.32f,.65f) : new Color(.42f,.33f,.72f);
                for (int j = 0; j < 12; j++)
                {
                    bool on = (PizzaFrenzyDirector.StageMasks[j] & (1 << i)) != 0;
                    EditorGUI.DrawRect(new Rect(row.x + labelWidth + j*cell, row.y+2, Mathf.Max(1,cell-2), row.height-4),
                        on ? color : new Color(.24f,.24f,.24f));
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Preview sonoro (Play Mode)", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                var d = PizzaFrenzyDirector.Instance;
                bool preview = d != null && d.IsPreview;
                if (GUILayout.Button(preview ? "Encerrar preview / voltar à gameplay" : "Iniciar preview manual"))
                {
                    d = PizzaFrenzyDirector.EnsureInstance();
                    d.SetPreview(!preview);
                    simulate = false;
                    d.PreviewProgress = progress;
                }
                using (new EditorGUI.DisabledScope(!preview))
                {
                    EditorGUI.BeginChangeCheck();
                    float remaining = EditorGUILayout.Slider("Tempo restante (%)", 100f - progress*100f, 0, 100);
                    if (EditorGUI.EndChangeCheck())
                    {
                        simulate = false;
                        progress = 1f - remaining/100f;
                        if (d != null) d.PreviewProgress = progress;
                    }
                    if (GUILayout.Button("Simular noite de 60 segundos"))
                    {
                        simulate = true;
                        progress = 0;
                        simulationStart = EditorApplication.timeSinceStartup;
                    }
                }
                if (d != null)
                    EditorGUILayout.LabelField("Estágio atual", (d.CurrentStage + 1) + " / 12");
            }
            EditorGUILayout.EndScrollView();
        }

        private void Tick()
        {
            if (!EditorApplication.isPlaying) { simulate = false; return; }
            var d = PizzaFrenzyDirector.Instance;
            if (simulate && d != null && d.IsPreview)
            {
                progress = Mathf.Clamp01((float)(EditorApplication.timeSinceStartup - simulationStart) / 60f);
                d.PreviewProgress = progress;
                if (progress >= 1f) simulate = false;
            }
            Repaint();
        }

        // Inspect RIFF before touching Assets; reject partial/wrong exports.
        private static void CheckWave(string path)
        {
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                if (new string(r.ReadChars(4)) != "RIFF") throw new InvalidDataException("Não é RIFF: " + path);
                r.ReadUInt32();
                if (new string(r.ReadChars(4)) != "WAVE") throw new InvalidDataException("Não é WAVE: " + path);
                int rate = 0, channels = 0, bits = 0, format = 0;
                long bytes = -1;
                while (r.BaseStream.Position + 8 <= r.BaseStream.Length)
                {
                    string id = new string(r.ReadChars(4));
                    uint size = r.ReadUInt32();
                    long end = r.BaseStream.Position + size + (size & 1);
                    if (end > r.BaseStream.Length) throw new InvalidDataException("WAV incompleto: " + path);
                    if (id == "fmt " && size >= 16)
                    {
                        format = r.ReadUInt16(); channels = r.ReadUInt16(); rate = r.ReadInt32();
                        r.ReadUInt32(); r.ReadUInt16(); bits = r.ReadUInt16();
                    }
                    if (id == "data") bytes = size;
                    r.BaseStream.Position = end;
                }
                if (format != 1 || rate != 44100 || channels != 2 || bits != 16 || bytes != 302400L * 4L)
                    throw new InvalidDataException("Formato esperado: PCM16 estéreo 44.1 kHz / 302400 samples: " + path);
            }
        }

        private void Import()
        {
            try
            {
                for (int i = 0; i < 8; i++) CheckWave(Path.Combine(sourceFolder, StemFile(i)));
                string targetFolder = Path.GetFullPath(Path.Combine(ProjectRoot, Destination));
                Directory.CreateDirectory(targetFolder);
                for (int i = 0; i < 8; i++)
                {
                    string name = StemFile(i);
                    string source = Path.GetFullPath(Path.Combine(sourceFolder, name));
                    string target = Path.Combine(targetFolder, name);
                    if (!string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
                        File.Copy(source, target, true);
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                for (int i = 0; i < 8; i++)
                {
                    string path = Destination + "/" + StemFile(i);
                    var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (importer == null) throw new InvalidOperationException("AudioImporter ausente: " + path);
                    var settings = importer.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                    settings.preloadAudioData = true;
                    importer.defaultSampleSettings = settings;
                    importer.forceToMono = false;
                    importer.loadInBackground = false;
                    importer.SaveAndReimport();
                }
                AssetDatabase.SaveAssets();
                Validate();
            }
            catch (Exception ex)
            {
                report = "Falha na importação: " + ex.Message + "\nCorrija a origem e rode novamente.";
                Debug.LogError("[Pizza Frenzy] " + ex);
            }
        }

        private void Validate()
        {
            int valid = 0;
            for (int i = 0; i < 8; i++)
            {
                string path = Destination + "/" + StemFile(i);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (clip != null && clip.samples == 302400 && clip.frequency == 44100 && clip.channels == 2 &&
                    importer != null && importer.defaultSampleSettings.compressionFormat == AudioCompressionFormat.PCM &&
                    importer.defaultSampleSettings.loadType == AudioClipLoadType.DecompressOnLoad &&
                    importer.defaultSampleSettings.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate &&
                    importer.defaultSampleSettings.preloadAudioData && !importer.forceToMono && !importer.loadInBackground)
                    valid++;
            }
            report = valid == 8 ? "8/8 válidos. Integração pronta. Entre em Play Mode e teste." :
                valid + "/8 válidos. Rode Importar e configurar.";
        }
    }
}
