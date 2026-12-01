using System.IO;
using System.Linq;
using ScaryParty.Cutscenes;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ScaryParty.EditorTools
{
    /// <summary>
    /// Configura o Unity Recorder com presets prontos de alta qualidade para gravar a cutscene do projeto.
    /// Menu: Tools/Scary Party/Uso Comum/Cutscenes/Preparar Unity Recorder (Cutscene)
    /// </summary>
    public static class CutsceneRecorderSetup
    {
        private const string CutsceneDefinitionPath = "Assets/Piaaria/Cutscene/CutsceneDefinition.asset";
        private const string CutsceneScenePath = "Assets/Piaaria/Scenes/Cutscenes/CutScene.unity";
        private const string OutputFolderRelative = "Recordings/Cutscenes";
        private const string PresetPrefix = "Cutscene_";
        private const float DefaultDurationSeconds = 27.1f;

        [MenuItem("Tools/Scary Party/Uso Comum/Cutscenes/Preparar Unity Recorder (Cutscene)", false, 180)]
        public static void PrepareAndOpenRecorder()
        {
            ConfigureGlobalRecorder();
            OpenRecorderWindow();
        }

        public static string ConfigureGlobalRecorder()
        {
            float durationSeconds = ResolveCutsceneDuration();

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outputDirectory = Path.Combine(projectRoot, OutputFolderRelative);
            Directory.CreateDirectory(outputDirectory);

            var controllerSettings = RecorderControllerSettings.GetGlobalSettings();

            // Remove presets anteriores criados por esta ferramenta para manter a operação idempotente.
            var existingCutsceneRecorders = controllerSettings.RecorderSettings
                .Where(r => r != null && r.name != null && r.name.StartsWith(PresetPrefix))
                .ToList();

            foreach (var oldRecorder in existingCutsceneRecorders)
            {
                controllerSettings.RemoveRecorder(oldRecorder);
            }

            // Configuração global: Frame Rate constante 60 FPS e intervalo exato da cutscene.
            controllerSettings.SetRecordModeToTimeInterval(0f, durationSeconds);
            controllerSettings.FrameRatePlayback = FrameRatePlayback.Constant;
            controllerSettings.FrameRate = 60.0f;
            controllerSettings.CapFrameRate = true;
            controllerSettings.ExitPlayMode = true;

            // 1) Principal (ATIVO): 1080p 60fps MP4 High — pronto para gravar e compartilhar.
            var mp41080 = CreateMp4Preset(
                "Cutscene_1080p_60fps_MP4",
                outputDirectory,
                1920,
                1080,
                enabled: true);
            controllerSettings.AddRecorderSettings(mp41080);

            // 2) Opcional (desativado): 4K 60fps MP4 High — marque o checkbox se quiser gravar em 4K.
            var mp44k = CreateMp4Preset(
                "Cutscene_4K_60fps_MP4",
                outputDirectory,
                3840,
                2160,
                enabled: false);
            controllerSettings.AddRecorderSettings(mp44k);

            // 3) Opcional (desativado): 1080p 60fps ProRes 422 HQ (.mov) — master para edição/cenas escuras sem banding.
            var proRes1080 = CreateProResPreset(
                "Cutscene_1080p_60fps_ProRes422HQ",
                outputDirectory,
                1920,
                1080,
                enabled: false);
            controllerSettings.AddRecorderSettings(proRes1080);

            controllerSettings.Save();

            // Evita que um Play Mode Start Scene antigo (ex.: LobbyScene) sobrescreva CutScene.unity ao gravar.
            if (EditorSceneManager.playModeStartScene != null)
            {
                Debug.Log($"[CutsceneRecorderSetup] Limpando playModeStartScene ('{EditorSceneManager.playModeStartScene.name}') para gravar a cena aberta.");
                EditorSceneManager.playModeStartScene = null;
            }

            var activeScene = EditorSceneManager.GetActiveScene();
            string sceneNote = activeScene.path == CutsceneScenePath
                ? "Cena CutScene já está aberta."
                : $"Abra '{CutsceneScenePath}' antes de clicar em START RECORDING.";

            string summary =
                $"[CutsceneRecorderSetup] Unity Recorder configurado (0s..{durationSeconds:F2}s, Constant 60 FPS, saída em '{OutputFolderRelative}'). {sceneNote}";
            Debug.Log(summary);
            return summary;
        }

        public static void OpenRecorderWindow()
        {
            var controllerSettings = RecorderControllerSettings.GetGlobalSettings();
            var window = EditorWindow.GetWindow<RecorderWindow>(false, "Recorder", true);
            window.SetRecorderControllerSettings(controllerSettings);
            window.Show();
            window.Focus();
        }

        private static float ResolveCutsceneDuration()
        {
            var def = AssetDatabase.LoadAssetAtPath<CutsceneDefinition>(CutsceneDefinitionPath);
            if (def != null && def.durationSeconds > 0.1f)
            {
                // Pequena margem (0.05s) para não cortar o último frame da Timeline.
                return Mathf.Ceil((def.durationSeconds + 0.05f) * 100f) / 100f;
            }

            return DefaultDurationSeconds;
        }

        private static MovieRecorderSettings CreateMp4Preset(string presetName, string outputDirectory, int width, int height, bool enabled)
        {
            var settings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            settings.name = presetName;
            settings.Enabled = enabled;
            settings.CaptureAudio = true;
            settings.CaptureAlpha = false;
            settings.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = width,
                OutputHeight = height
            };
            settings.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
                EncodingProfile = CoreEncoderSettings.H264EncodingProfile.High
            };
            settings.OutputFile = $"{outputDirectory.Replace('\\', '/').TrimEnd('/')}/{presetName}_{DefaultWildcard.Take}";
            return settings;
        }

        private static MovieRecorderSettings CreateProResPreset(string presetName, string outputDirectory, int width, int height, bool enabled)
        {
            var settings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            settings.name = presetName;
            settings.Enabled = enabled;
            settings.CaptureAudio = true;
            settings.CaptureAlpha = false;
            settings.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = width,
                OutputHeight = height
            };
            settings.EncoderSettings = new ProResEncoderSettings
            {
                Format = ProResEncoderSettings.OutputFormat.ProRes422HQ
            };
            settings.OutputFile = $"{outputDirectory.Replace('\\', '/').TrimEnd('/')}/{presetName}_{DefaultWildcard.Take}";
            return settings;
        }
    }
}
