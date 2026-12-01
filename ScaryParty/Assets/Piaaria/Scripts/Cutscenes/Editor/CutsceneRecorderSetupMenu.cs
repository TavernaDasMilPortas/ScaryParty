using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Timeline;
#if SCARYPARTY_UNITY_RECORDER
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.Recorder.Timeline;
#endif

namespace ScaryParty.Cutscenes.Editor
{
    /// <summary>
    /// Utilitário de Editor para configurar e alternar a gravação da Timeline da cutscene via Unity Recorder.
    /// Acesso via: Tools/Scary Party/Uso Comum/Cutscenes/
    /// </summary>
    public static class CutsceneRecorderSetupMenu
    {
        private const string DefaultTimelinePath = "Assets/Piaaria/Scenes/Cutscenes/CutScene.playable";
        private const double SafeStartOffsetSeconds = 0.02;

        [MenuItem("Tools/Scary Party/Uso Comum/Cutscenes/Configurar Gravação na Timeline (CutScene)", false, 180)]
        public static void SetupCutsceneRecorderTrack()
        {
#if !SCARYPARTY_UNITY_RECORDER
            EditorUtility.DisplayDialog(
                "Unity Recorder não instalado",
                "Instale o pacote 'com.unity.recorder' pelo Package Manager antes de configurar a gravação na Timeline.",
                "OK");
#else
            TimelineAsset timeline = ResolveTargetTimeline();
            if (timeline == null)
            {
                EditorUtility.DisplayDialog(
                    "Timeline não encontrada",
                    $"Selecione um TimelineAsset (.playable) no Project ou verifique se '{DefaultTimelinePath}' existe.",
                    "OK");
                return;
            }

            Undo.RecordObject(timeline, "Setup Cutscene Recorder Track");

            RecorderTrack recorderTrack = timeline.GetOutputTracks().OfType<RecorderTrack>().FirstOrDefault();
            if (recorderTrack == null)
            {
                recorderTrack = timeline.CreateTrack<RecorderTrack>(null, "Recorder Track");
            }
            recorderTrack.muted = false;

            double contentDuration = ComputeNonRecorderDuration(timeline);
            if (contentDuration <= SafeStartOffsetSeconds + 0.1)
            {
                contentDuration = Math.Max(timeline.duration, 5.0);
            }

            TimelineClip timelineClip = recorderTrack.GetClips().FirstOrDefault();
            if (timelineClip == null)
            {
                timelineClip = recorderTrack.CreateDefaultClip();
            }

            timelineClip.displayName = "Record Cutscene (Game View)";
            timelineClip.start = SafeStartOffsetSeconds;
            timelineClip.duration = Math.Max(0.1, contentDuration - SafeStartOffsetSeconds);

            var recorderClip = timelineClip.asset as RecorderClip;
            if (recorderClip == null)
            {
                Debug.LogError("[CutsceneRecorderSetupMenu] Falha ao obter RecorderClip da RecorderTrack.");
                return;
            }

            var movieSettings = recorderClip.settings as MovieRecorderSettings;
            if (movieSettings == null)
            {
                movieSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
                movieSettings.name = "CutsceneMovieRecorderSettings";
                AssetDatabase.AddObjectToAsset(movieSettings, timeline);
                recorderClip.settings = movieSettings;
            }
            else if (!AssetDatabase.Contains(movieSettings))
            {
                AssetDatabase.AddObjectToAsset(movieSettings, timeline);
            }

            movieSettings.Enabled = true;
            movieSettings.CaptureAlpha = false;
            movieSettings.CaptureAudio = true;
            movieSettings.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = 1920,
                OutputHeight = 1080
            };
            movieSettings.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };

            float fps = timeline.editorSettings != null && timeline.editorSettings.frameRate > 1.0
                ? (float)timeline.editorSettings.frameRate
                : 60f;
            movieSettings.FrameRatePlayback = FrameRatePlayback.Constant;
            movieSettings.FrameRate = fps;
            movieSettings.OutputFile = $"Recordings/{timeline.name}_<Take>";

            EditorUtility.SetDirty(movieSettings);
            EditorUtility.SetDirty(recorderClip);
            EditorUtility.SetDirty(recorderTrack);
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();

            Selection.activeObject = timeline;
            Debug.Log($"[CutsceneRecorderSetupMenu] RecorderTrack configurada em '{AssetDatabase.GetAssetPath(timeline)}' (Game View 1920x1080, MP4 {fps:0} FPS, {timelineClip.start:0.00}s -> {timelineClip.end:0.00}s).");

            EditorUtility.DisplayDialog(
                "Gravação da Cutscene Configurada",
                $"Timeline: {timeline.name}\n" +
                $"• Source: Game View (1920x1080)\n" +
                $"• Formato: MP4 + Áudio ({fps:0} FPS Constant)\n" +
                $"• Intervalo: {timelineClip.start:0.00}s até {timelineClip.end:0.00}s\n" +
                $"• Saída: Recordings/{timeline.name}_<Take>.mp4\n\n" +
                "Ao dar Play no jogo e disparar a cutscene aditiva, o CutscenePlaybackService detectará automaticamente a RecorderTrack ativa, ocultará o Skip/cursor e usará GameTime.",
                "OK");
#endif
        }

        [MenuItem("Tools/Scary Party/Uso Comum/Cutscenes/Alternar Gravação da Timeline (Mute-Unmute)", false, 181)]
        public static void ToggleCutsceneRecorderMute()
        {
#if !SCARYPARTY_UNITY_RECORDER
            EditorUtility.DisplayDialog(
                "Unity Recorder não instalado",
                "Instale o pacote 'com.unity.recorder' pelo Package Manager primeiro.",
                "OK");
#else
            TimelineAsset timeline = ResolveTargetTimeline();
            if (timeline == null)
            {
                Debug.LogWarning($"[CutsceneRecorderSetupMenu] Timeline não encontrada em '{DefaultTimelinePath}'.");
                return;
            }

            RecorderTrack recorderTrack = timeline.GetOutputTracks().OfType<RecorderTrack>().FirstOrDefault();
            if (recorderTrack == null)
            {
                EditorUtility.DisplayDialog(
                    "Recorder Track não encontrada",
                    "Execute primeiro 'Configurar Gravação na Timeline (CutScene)' no menu Tools/Scary Party/Uso Comum/Cutscenes/.",
                    "OK");
                return;
            }

            Undo.RecordObject(recorderTrack, "Toggle Cutscene Recorder Mute");
            recorderTrack.muted = !recorderTrack.muted;
            EditorUtility.SetDirty(recorderTrack);
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();

            string estado = recorderTrack.muted ? "DESATIVADA (Muted - gameplay normal)" : "ATIVADA (Unmuted - gravação no Play)";
            Debug.Log($"[CutsceneRecorderSetupMenu] RecorderTrack em '{timeline.name}' agora está {estado}.");
#endif
        }

        private static TimelineAsset ResolveTargetTimeline()
        {
            if (Selection.activeObject is TimelineAsset selectedTimeline)
                return selectedTimeline;

            return AssetDatabase.LoadAssetAtPath<TimelineAsset>(DefaultTimelinePath);
        }

#if SCARYPARTY_UNITY_RECORDER
        private static double ComputeNonRecorderDuration(TimelineAsset timeline)
        {
            double maxEnd = 0.0;
            foreach (var track in timeline.GetOutputTracks())
            {
                if (track == null || track is RecorderTrack)
                    continue;

                foreach (var clip in track.GetClips())
                {
                    if (clip.end > maxEnd)
                        maxEnd = clip.end;
                }
            }
            return maxEnd;
        }
#endif
    }
}
