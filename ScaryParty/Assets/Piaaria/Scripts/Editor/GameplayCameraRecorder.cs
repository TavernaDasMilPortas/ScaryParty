using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ScaryParty.EditorTools
{
    /// <summary>
    /// Permite gravar vídeos de gameplay em tempo real durante o Play Mode
    /// usando Ctrl+R (ou F9 como alternativa sem conflito com Assets/Refresh).
    /// Usa FrameRatePlayback.Variable + Game View por padrão para manter a gameplay fluida.
    /// </summary>
    [InitializeOnLoad]
    public static class GameplayCameraRecorder
    {
        private const string OutputFolderRelative = "Recordings/Gameplay";
        private const string CameraOnlyPrefKey = "ScaryParty.GameplayRecorder.CameraOnlyNoUI";
        private const string MenuTogglePath = "Tools/Scary Party/Uso Comum/Gravação/Gravar Gameplay (Alternar)";
        private const string MenuCameraOnlyPath = "Tools/Scary Party/Uso Comum/Gravação/Gravar Somente Câmera sem UI (Mais Pesado)";
        private const string MenuOpenFolderPath = "Tools/Scary Party/Uso Comum/Gravação/Abrir Pasta de Gravações";

        private static RecorderController _controller;
        private static RecorderControllerSettings _controllerSettings;
        private static MovieRecorderSettings _movieSettings;
        private static GameplayCameraRecorderRunner _runner;
        private static string _lastOutputFullPath;
        private static double _recordStartRealtime;
        private static bool _recordingUsedCameraOnly;

        public static bool IsRecording => _controller != null && _controller.IsRecording();

        /// <summary>
        /// Quando falso (padrão), captura direto do framebuffer da Game View (1 passe de render, muito mais leve).
        /// Quando verdadeiro, usa CameraInputSettings (Camera.main sem UI, porém renderiza a câmera uma 2ª vez).
        /// </summary>
        public static bool CameraOnlyNoUI
        {
            get => EditorPrefs.GetBool(CameraOnlyPrefKey, false);
            set => EditorPrefs.SetBool(CameraOnlyPrefKey, value);
        }

        public static double RecordingElapsedSeconds =>
            IsRecording ? Math.Max(0.0, EditorApplication.timeSinceStartup - _recordStartRealtime) : 0.0;

        static GameplayCameraRecorder()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                EnsureRunner();
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                if (IsRecording)
                {
                    StopRecording();
                }
                DestroyRunner();
            }
        }

        private static void EnsureRunner()
        {
            if (_runner != null) return;
            var go = new GameObject("__ScaryParty_GameplayCameraRecorder")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<GameplayCameraRecorderRunner>();
        }

        private static void DestroyRunner()
        {
            if (_runner != null)
            {
                UnityEngine.Object.DestroyImmediate(_runner.gameObject);
                _runner = null;
            }
        }

        [MenuItem(MenuTogglePath, false, 181)]
        public static void ToggleRecording()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[GameplayCameraRecorder] Entre em Play Mode para gravar a gameplay.");
                return;
            }

            if (IsRecording)
                StopRecording();
            else
                StartRecording();
        }

        [MenuItem(MenuTogglePath, true, 181)]
        private static bool ToggleRecordingValidate() => EditorApplication.isPlaying;

        [MenuItem(MenuCameraOnlyPath, false, 182)]
        private static void ToggleCameraOnlyMode()
        {
            CameraOnlyNoUI = !CameraOnlyNoUI;
            Menu.SetChecked(MenuCameraOnlyPath, CameraOnlyNoUI);
            Debug.Log($"[GameplayCameraRecorder] Modo somente câmera (sem UI): {(CameraOnlyNoUI ? "ATIVADO (renderiza câmera 2x)" : "DESATIVADO (Game View rápida)")}.");
        }

        [MenuItem(MenuCameraOnlyPath, true, 182)]
        private static bool ToggleCameraOnlyModeValidate()
        {
            Menu.SetChecked(MenuCameraOnlyPath, CameraOnlyNoUI);
            return true;
        }

        [MenuItem(MenuOpenFolderPath, false, 183)]
        private static void OpenRecordingsFolder()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outputDirectory = Path.Combine(projectRoot, OutputFolderRelative);
            Directory.CreateDirectory(outputDirectory);
            EditorUtility.RevealInFinder(outputDirectory);
        }

        public static void StartRecording()
        {
            if (!Application.isPlaying) return;
            if (IsRecording) return;

            bool useCameraOnly = CameraOnlyNoUI;
            if (useCameraOnly && Camera.main == null)
            {
                Debug.LogWarning("[GameplayCameraRecorder] Nenhuma Camera.main ativa encontrada; usando Game View.");
                useCameraOnly = false;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outputDirectory = Path.Combine(projectRoot, OutputFolderRelative);
            Directory.CreateDirectory(outputDirectory);

            string fileBaseName = $"Gameplay_{DateTime.Now:yyyyMMdd_HHmmss}";
            string outputFileNoExt = Path.Combine(outputDirectory, fileBaseName);
            _lastOutputFullPath = outputFileNoExt + ".mp4";

            CleanupSettings();

            // Modo Tempo Real: não trava Time.captureFramerate e não deixa a gameplay em câmera lenta.
            _controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            _controllerSettings.hideFlags = HideFlags.HideAndDontSave;
            _controllerSettings.SetRecordModeToManual();
            _controllerSettings.FrameRatePlayback = FrameRatePlayback.Variable;
            _controllerSettings.FrameRate = 60.0f;
            _controllerSettings.CapFrameRate = false;
            _controllerSettings.ExitPlayMode = false;

            _movieSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            _movieSettings.hideFlags = HideFlags.HideAndDontSave;
            _movieSettings.name = useCameraOnly ? "Gameplay_MainCamera_1080p_RT" : "Gameplay_GameView_1080p_RT";
            _movieSettings.Enabled = true;
            _movieSettings.CaptureAudio = true;
            _movieSettings.CaptureAlpha = false;

            if (useCameraOnly)
            {
                _movieSettings.ImageInputSettings = new CameraInputSettings
                {
                    Source = ImageSource.MainCamera,
                    OutputWidth = 1920,
                    OutputHeight = 1080,
                    CaptureUI = false
                };
            }
            else
            {
                _movieSettings.ImageInputSettings = new GameViewInputSettings
                {
                    OutputWidth = 1920,
                    OutputHeight = 1080
                };
            }

            _movieSettings.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.Medium,
                EncodingProfile = CoreEncoderSettings.H264EncodingProfile.Main
            };
            _movieSettings.OutputFile = outputFileNoExt;

            _controllerSettings.AddRecorderSettings(_movieSettings);

            _controller = new RecorderController(_controllerSettings);
            _controller.PrepareRecording();
            bool started = _controller.StartRecording();
            if (started)
            {
                _recordingUsedCameraOnly = useCameraOnly;
                _recordStartRealtime = EditorApplication.timeSinceStartup;
                Debug.Log($"[GameplayCameraRecorder] ● REC iniciado (Tempo Real Variable FPS, 1080p, fonte={(useCameraOnly ? "Camera.main sem UI" : "Game View rápida")}). Pressione Ctrl+R ou F9 para parar.");
            }
            else
            {
                Debug.LogError("[GameplayCameraRecorder] Falha ao iniciar a gravação de gameplay.");
                CleanupSettings();
            }
        }

        public static void StopRecording()
        {
            if (_controller != null)
            {
                try
                {
                    if (_controller.IsRecording())
                        _controller.StopRecording();
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[GameplayCameraRecorder] Erro ao finalizar gravação: {ex.Message}");
                }
                _controller = null;
            }

            _recordingUsedCameraOnly = false;
            CleanupSettings();

            if (!string.IsNullOrEmpty(_lastOutputFullPath))
            {
                Debug.Log($"[GameplayCameraRecorder] ■ Gravação finalizada! Arquivo salvo em: {_lastOutputFullPath}");
            }
        }

        private static void CleanupSettings()
        {
            if (_movieSettings != null)
            {
                UnityEngine.Object.DestroyImmediate(_movieSettings);
                _movieSettings = null;
            }

            if (_controllerSettings != null)
            {
                UnityEngine.Object.DestroyImmediate(_controllerSettings);
                _controllerSettings = null;
            }
        }

        private sealed class GameplayCameraRecorderRunner : MonoBehaviour
        {
            private GUIStyle _badgeStyle;

            private void Update()
            {
                if (!Application.isPlaying) return;

                var kb = Keyboard.current;
                if (kb == null) return;

                bool ctrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                bool togglePressed = (ctrlHeld && kb.rKey.wasPressedThisFrame) || kb.f9Key.wasPressedThisFrame;
                if (togglePressed)
                {
                    ToggleRecording();
                }
            }

            private void OnGUI()
            {
                // Só exibe o selo REC na Game View quando gravando via CameraInputSettings (sem UI),
                // para nunca "queimar" o selo dentro do vídeo gravado pela Game View.
                if (!IsRecording || !_recordingUsedCameraOnly) return;

                if (_badgeStyle == null)
                {
                    _badgeStyle = new GUIStyle(GUI.skin.box)
                    {
                        alignment = TextAnchor.MiddleLeft,
                        fontSize = 13,
                        fontStyle = FontStyle.Bold,
                        padding = new RectOffset(10, 10, 4, 4)
                    };
                    _badgeStyle.normal.textColor = new Color(1f, 0.35f, 0.35f, 1f);
                }

                var elapsed = TimeSpan.FromSeconds(RecordingElapsedSeconds);
                string label = $"● REC {elapsed.Minutes:00}:{elapsed.Seconds:00}  (Ctrl+R / F9)";
                GUI.Box(new Rect(14, 14, 215, 28), label, _badgeStyle);
            }
        }
    }
}
