using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ScaryParty.City.Showcase;
namespace ScaryParty.City.Editor
{
    public static class CityShowcaseSetup
    {
        public static void CreateScene(CityGenerator source)
        {
            if (Application.isPlaying || source == null || source.config == null) return;
            int selectedSeed = source.CurrentSeed != 0 ? source.CurrentSeed : source.config.seed;
            var cfg = source.config; var pizza = source.pizzeriaPrefab;
            var street = source.streetMaterial; var sidewalk = source.sidewalkMaterial; var intersection = source.intersectionMaterial;
            var building = source.buildingMaterials; var yellow = source.roadMarkingYellowMaterial; var white = source.roadMarkingWhiteMaterial; var cross = source.crosswalkMaterial;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("City Generation Showcase"); var generator = root.AddComponent<CityGenerator>();
            generator.enabled = false; // Explicit preparation is the only generation trigger in this scene.
            generator.config = cfg; generator.pizzeriaPrefab = pizza; generator.streetMaterial = street; generator.sidewalkMaterial = sidewalk;
            generator.intersectionMaterial = intersection; generator.buildingMaterials = building; generator.roadMarkingYellowMaterial = yellow; generator.roadMarkingWhiteMaterial = white; generator.crosswalkMaterial = cross;
            var director = root.AddComponent<CityGenerationShowcase>(); director.generator = generator; director.dedicatedScene = true;
            if (selectedSeed != 0) { director.seeds[0] = selectedSeed; director.useCurrentSeed = false; }
            var camera = new GameObject("Showcase Camera").AddComponent<Camera>(); camera.tag = "MainCamera"; camera.backgroundColor = new Color(.04f, .06f, .09f); camera.clearFlags = CameraClearFlags.SolidColor;
            director.showcaseCamera = camera;
            var light = new GameObject("Showcase Sun").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.2f; light.transform.rotation = Quaternion.Euler(50, -30, 0);
            Selection.activeGameObject = root;
            EditorUtility.DisplayDialog("Showcase", "Salve esta cena com um nome próprio. Entre em Play Mode e use Preparar cidade. A cena de gameplay não foi modificada.", "OK");
        }
    }
    [CustomEditor(typeof(CityGenerationShowcase))]
    public sealed class CityShowcaseEditor : Sirenix.OdinInspector.Editor.OdinEditor
    {
        string folder = "CityCaptures";
        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(CityShowcaseCapture.Running)) base.OnInspectorGUI();
            folder = EditorGUILayout.TextField("Pasta de vídeos (fora de Assets)", folder);
            EditorGUILayout.HelpBox("Recorder opcional. Cada seed produz um clipe separado, após geração e NavMesh prontos. Capture em Play Mode na cena dedicada.", MessageType.Info);
            using (new EditorGUI.DisabledScope(!Application.isPlaying || CityShowcaseCapture.Running))
                if (GUILayout.Button("Gravar lista de seeds")) CityShowcaseCapture.Begin((CityGenerationShowcase)target, folder);
            if (CityShowcaseCapture.Running && GUILayout.Button("Cancelar gravação")) CityShowcaseCapture.Stop();
        }
    }
    // Optional Recorder bridge: no hard assembly dependency and no package installation side effects.
    [InitializeOnLoad]
    public static class CityShowcaseCapture
    {
        public static bool Running => director != null;
        static CityGenerationShowcase director;
        static object controller;
        static ScriptableObject settings, movie;
        static int index, phase, warmFrames;
        static string directory, output;
        static Type settingsType, movieType, controllerType;
        static int[] seeds;
        static int captureFramerate;
        static float timeScale;
        static CityShowcaseCapture() { AssemblyReloadEvents.beforeAssemblyReload += Stop; EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.ExitingPlayMode) Stop(); }; }
        static Type Find(string name) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(name); if (t != null) return t; } return null; }
        static void Set(object obj, string name, object value)
        {
            var prop = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (prop == null || !prop.CanWrite) throw new InvalidOperationException("Recorder incompatível: " + name);
            if (value != null && !prop.PropertyType.IsInstanceOfType(value) && value is IConvertible) value = Convert.ChangeType(value, prop.PropertyType, System.Globalization.CultureInfo.InvariantCulture);
            prop.SetValue(obj, value);
        }
        static object Call(object obj, string name, params object[] args)
        {
            var methods = obj.GetType().GetMethods();
            foreach (var m in methods) if (m.Name == name && m.GetParameters().Length == args.Length) return m.Invoke(obj, args);
            throw new MissingMethodException(name);
        }
        public static void Begin(CityGenerationShowcase d, string destination)
        {
            if (Running || !d.CanPrepare || d.Busy || d.seeds.Count == 0) return;
            settingsType = Find("UnityEditor.Recorder.RecorderControllerSettings"); movieType = Find("UnityEditor.Recorder.MovieRecorderSettings"); controllerType = Find("UnityEditor.Recorder.RecorderController");
            if (settingsType == null || movieType == null || controllerType == null) { Debug.LogWarning("Instale Unity Recorder no Package Manager para gravar. Reprodução disponível sem o pacote."); return; }
            directory = Path.GetFullPath(destination); string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            if (directory.StartsWith(assets, StringComparison.OrdinalIgnoreCase) || directory == Path.GetFullPath(Application.dataPath)) { Debug.LogError("Escolha pasta fora de Assets."); return; }
            try
            {
                Directory.CreateDirectory(directory); director = d; seeds = d.seeds.ToArray();
                var random = new System.Random(); for (int i = 0; i < seeds.Length; i++) if (seeds[i] == 0) seeds[i] = random.Next(1, int.MaxValue);
                captureFramerate = Time.captureFramerate; timeScale = Time.timeScale; Time.timeScale = 1;
                index = 0; phase = 0; EditorApplication.update += Tick;
            }
            catch (Exception e) { Debug.LogException(e); Stop(); }
        }
        static void Tick()
        {
            try
            {
                if (director == null || !Application.isPlaying) { Stop(); return; }
                if (phase == 0) { director.PrepareSeed(seeds[index]); phase = 1; return; }
                if (phase == 1)
                {
                    if (director.Busy) return;
                    if (!director.Prepared) throw new Exception("Preparação falhou: " + director.status);
                    warmFrames = Time.frameCount + 5; phase = 2; return;
                }
                if (phase == 2)
                {
                    if (Time.frameCount < warmFrames) return;
                    output = Path.Combine(directory, "city_" + (index + 1).ToString("D3") + "_s" + seeds[index] + "_" + Guid.NewGuid().ToString("N").Substring(0, 6));
                    settings = ScriptableObject.CreateInstance(settingsType); movie = ScriptableObject.CreateInstance(movieType);
                    Set(movie, "Enabled", true); Set(movie, "OutputFile", output);
                    var inputType = Find("UnityEditor.Recorder.Input.GameViewInputSettings");
                    if (inputType == null) throw new Exception("Recorder GameViewInputSettings ausente.");
                    var input = Activator.CreateInstance(inputType); Set(input, "OutputWidth", 1920); Set(input, "OutputHeight", 1080); Set(movie, "ImageInputSettings", input);
                    Call(settings, "AddRecorderSettings", movie); Call(settings, "SetRecordModeToManual"); Set(settings, "FrameRate", 30f); director.showcaseCamera.aspect = 1920f/1080f;
                    controller = Activator.CreateInstance(controllerType, settings); Call(controller, "PrepareRecording");
                    var result = Call(controller, "StartRecording"); if (result is bool ok && !ok) throw new Exception("Recorder recusou início.");
                    director.Play(); phase = 3; return;
                }
                if (phase == 3 && !director.Playing)
                {
                    if (!director.Prepared || director.stage != 7) throw new Exception("Apresentação cancelada antes do fim.");
                    CloseRecorder();
                    File.WriteAllText(output + ".json", JsonUtility.ToJson(new CaptureMetadata { seed = director.effectiveSeed, config = director.generator.config.name, signature = director.generator.LastManifest != null ? director.generator.LastManifest.manifestHashHex : "", seconds = 8 * director.secondsPerStage + director.finalHold }, true));
                    director.Cancel(); index++; if (index >= seeds.Length) { Stop(); return; } phase = 0;
                }
            }
            catch (Exception e) { Debug.LogException(e); Stop(); }
        }
        [Serializable] class CaptureMetadata { public int seed; public string config; public string signature; public float seconds; }
        static void CloseRecorder()
        {
            if (controller != null) { try { Call(controller, "StopRecording"); } finally { controller = null; } }
            if (movie != null) UnityEngine.Object.DestroyImmediate(movie); if (settings != null) UnityEngine.Object.DestroyImmediate(settings); movie = settings = null;
        }
        public static void Stop()
        {
            EditorApplication.update -= Tick;
            bool active = director != null;
            try { CloseRecorder(); } catch (Exception e) { Debug.LogWarning(e.Message); }
            finally { if (active) { director.Cancel(); Time.captureFramerate = captureFramerate; Time.timeScale = timeScale; } director = null; }
        }
    }
}
