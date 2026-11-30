using System;
using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using Unity.Netcode;
using ScaryParty.City.Structures;
namespace ScaryParty.City.Showcase
{
    [DisallowMultipleComponent]
    public sealed class CityGenerationShowcase : MonoBehaviour
    {
        [HideInInspector] public bool dedicatedScene;
        public CityGenerator generator;
        public Camera showcaseCamera;
        public List<int> seeds = new List<int> { 12345, 67890, 24680 };
        public bool useCurrentSeed = true;
        [Min(0.1f)] public float secondsPerStage = 3;
        [Min(0)] public float finalHold = 4;
        [Range(15, 80)] public float pitch = 45;
        public float yaw = 30;
        public bool showLabels = true;
        [ReadOnly] public int effectiveSeed;
        [ReadOnly] public int stage = -1;
        [ReadOnly] public string status = "Preparar em cena dedicada, no Play Mode.";
        public bool Prepared { get; private set; }
        public bool Playing { get; private set; }
        public bool Paused { get; private set; }
        public bool Busy { get; private set; }
        public static readonly string[] Stages = { "Território e quarteirões", "Ruas e cruzamentos", "Calçadas e reservas", "Pizzaria", "Construções e lotes", "Mobiliário urbano", "Entregas", "Cidade completa" };
        sealed class VisualState { public Renderer renderer; public bool enabled; public int stage; public int order; }
        readonly int[] stageOrders = new int[8];
        readonly List<VisualState> visuals = new List<VisualState>();
        readonly List<(Light light, bool enabled)> lights = new List<(Light, bool)>();
        readonly List<GameObject> guides = new List<GameObject>();
        readonly List<Material> guideMaterials = new List<Material>();
        int seedIndex;
        float elapsed;
                Bounds cityBounds;
        Vector3 cameraPosition; Quaternion cameraRotation; float cameraNear, cameraFar, cameraAspect; bool cameraEnabled;
        bool cameraSaved;
        CityConfig originalConfig, temporaryConfig;
        Coroutine preparation;
        readonly List<UnityEngine.Object> generatedResources = new List<UnityEngine.Object>();
        HashSet<int> resourcesBefore;
        void BeginResourceTracking()
        {
            resourcesBefore = new HashSet<int>();
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) resourcesBefore.Add(m.GetInstanceID());
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) resourcesBefore.Add(m.GetInstanceID());
        }
        void EndResourceTracking()
        {
            void Track(UnityEngine.Object resource)
            {
                if (resource == null || resourcesBefore.Contains(resource.GetInstanceID())) return;
#if UNITY_EDITOR
                if (UnityEditor.EditorUtility.IsPersistent(resource)) return;
#endif
                generatedResources.Add(resource);
            }
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) Track(m);
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) Track(m);
            resourcesBefore = null;
        }
        void ReleaseGeneratedResources()
        {
            if (generator != null && generator.ShowcaseMode) generator.ClearCity();
            foreach (var obj in generatedResources) if (obj != null) Destroy(obj);
            generatedResources.Clear();
        }
        public bool CanPrepare => Application.isEditor && dedicatedScene && Application.isPlaying && generator != null && generator.config != null && showcaseCamera != null && !generator.IsSpawned && (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening);
        [Button("Preparar cidade")]
        public void Prepare()
        {
            if (Busy || !CanPrepare) { status = "Use Play Mode na cena dedicada sem sessão de rede."; return; }
            int seed = useCurrentSeed && generator.CurrentSeed != 0 ? generator.CurrentSeed : useCurrentSeed && generator.config != null ? generator.config.seed : seeds.Count > 0 ? seeds[Mathf.Clamp(seedIndex, 0, seeds.Count - 1)] : 0;
            PrepareSeed(seed);
        }
        public void PrepareSeed(int seed)
        {
            if (!CityPieceAssembler.Finite(secondsPerStage) || secondsPerStage < .1f || !CityPieceAssembler.Finite(finalHold) || finalHold < 0) throw new InvalidOperationException("Duração das etapas inválida.");
            if (Busy || !CanPrepare) throw new InvalidOperationException("Showcase indisponível neste contexto.");
            if (seed == 0) seed = new System.Random().Next(1, int.MaxValue);
            ResetPresentation(); ReleaseGeneratedResources(); effectiveSeed = seed;
            preparation = StartCoroutine(PrepareRoutine());
        }
        IEnumerator PrepareRoutine()
        {
            Busy = true; Prepared = false; status = "Preparando seed " + effectiveSeed;
            if (!cameraSaved) { cameraPosition = showcaseCamera.transform.position; cameraRotation = showcaseCamera.transform.rotation; cameraAspect = showcaseCamera.aspect; cameraNear = showcaseCamera.nearClipPlane; cameraFar = showcaseCamera.farClipPlane; cameraEnabled = showcaseCamera.enabled; cameraSaved = true; }
            showcaseCamera.enabled = false;
            if (originalConfig == null) originalConfig = generator.config;
            if (temporaryConfig != null) Destroy(temporaryConfig);
            temporaryConfig = Instantiate(originalConfig); temporaryConfig.gerarEmTempoReal = false;
            temporaryConfig.maxTrafficVehicles = 0; temporaryConfig.enablePedestrians = false;
            generator.config = temporaryConfig; generator.ShowcaseMode = true;
            bool success = false;
            BeginResourceTracking();
            try { success = generator.TryGenerateOfflineWithSeed(effectiveSeed); }
            catch (Exception e) { status = e.Message; Debug.LogException(e); }
            finally { EndResourceTracking(); }
            if (!success) { Busy = false; Cancel(); yield break; }
            // Freeze generated gameplay behaviours before their first Start, while allowing navigation to finish.
            foreach (var behaviour in generator.GeneratedRoot.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(behaviour is ScaryParty.Navigation.Core.NavigationWorldManager) && !(behaviour is Unity.AI.Navigation.NavMeshSurface)) { behaviour.StopAllCoroutines(); behaviour.enabled = false; }
            foreach (var body in generator.GeneratedRoot.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            foreach (var p in generator.GeneratedRoot.GetComponentsInChildren<ParticleSystem>(true)) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var audio in generator.GeneratedRoot.GetComponentsInChildren<AudioSource>(true)) { audio.Stop(); audio.enabled = false; }
            try { Capture(); HideAll(); BuildGuides(); FrameCity(); }
            catch (Exception e) { status = e.Message; success = false; }
            if (!success) { Busy = false; Cancel(); yield break; }
            showcaseCamera.enabled = true;
            double start = Time.realtimeSinceStartupAsDouble;
            while (!generator.NavigationReady)
            {
                if (Time.realtimeSinceStartupAsDouble - start > 120) { status = "NavMesh não ficou pronto. Captura bloqueada."; Busy = false; Cancel(); yield break; }
                yield return null;
            }
            yield return null; yield return new WaitForEndOfFrame();
            Prepared = true; Busy = false; preparation = null; status = "Seed " + effectiveSeed + " pronta";
        }
        void Capture()
        {
            visuals.Clear(); lights.Clear(); Array.Clear(stageOrders, 0, stageOrders.Length); var seen = new HashSet<Renderer>(); bool hasBounds = false;
            foreach (var g in generator.GetRevealGroups())
            {
                int order = stageOrders[g.stage]++;
                foreach (var r in g.root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!seen.Add(r)) continue;
                    var filter = r.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh != null && filter.sharedMesh.name == "UnifiedRoadMesh" && filter.sharedMesh.subMeshCount == 2)
                    {
                        // Separate only the presentation renderers; the real collider and generated city stay intact.
                        for (int sub = 0; sub < 2; sub++)
                        {
                            var obj = new GameObject(sub == 0 ? "Showcase_Asphalt" : "Showcase_Sidewalk");
                            obj.transform.SetParent(r.transform, false);
                            var mesh = Instantiate(filter.sharedMesh); var triangles = filter.sharedMesh.GetTriangles(sub);
                            mesh.subMeshCount = 1; mesh.SetTriangles(triangles, 0); generatedResources.Add(mesh);
                            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                            var proxy = obj.AddComponent<MeshRenderer>(); proxy.sharedMaterial = r.sharedMaterials[sub];
                            seen.Add(proxy); visuals.Add(new VisualState { renderer = proxy, enabled = r.enabled, stage = sub + 1, order = stageOrders[sub + 1]++ });
                        }
                        r.enabled = false;
                    }
                    else visuals.Add(new VisualState { renderer = r, enabled = r.enabled, stage = g.stage, order = order });
                    if (r.gameObject.activeInHierarchy) { if (!hasBounds) { cityBounds = r.bounds; hasBounds = true; } else cityBounds.Encapsulate(r.bounds); }
                }
            }
            foreach (var r in generator.GeneratedRoot.GetComponentsInChildren<Renderer>(true))
                if (seen.Add(r)) visuals.Add(new VisualState { renderer = r, enabled = r.enabled, stage = 4, order = stageOrders[4]++ });
            foreach (var light in generator.GeneratedRoot.GetComponentsInChildren<Light>(true)) lights.Add((light, light.enabled));
            if (!hasBounds) cityBounds = new Bounds(Vector3.zero, Vector3.one * 50);
        }
        void HideAll() { foreach (var v in visuals) if (v.renderer != null) v.renderer.enabled = false; foreach (var v in lights) if (v.light != null) v.light.enabled = false; foreach (var g in guides) if (g != null) g.SetActive(false); }
        [Button("Reproduzir")]
        public void Play() { if (!Prepared || Busy) return; Restart(); Playing = true; status = "Apresentando seed " + effectiveSeed; }
        [Button("Pausar / Continuar")]
        public void TogglePause() { if (Playing) Paused = !Paused; }
        [Button("Próxima etapa")]
        public void NextStage() { if (!Prepared) return; elapsed = Mathf.Min(8 * secondsPerStage + finalHold, (stage + 1) * secondsPerStage); ApplyTime(); }
        [Button("Reiniciar apresentação")]
        public void Restart() { if (!Prepared) return; Playing = false; Paused = false; elapsed = 0; stage = -1; HideAll(); FrameCity(); ApplyTime(); }
        [Button("Mostrar cidade completa")]
        public void ShowComplete() { if (!Prepared) return; elapsed = 8 * secondsPerStage + finalHold; ApplyTime(); Playing = false; }
        [Button("Próxima seed")]
        public void NextSeed() { if (Busy || seeds.Count == 0) return; seedIndex = (seedIndex + 1) % seeds.Count; useCurrentSeed = false; Prepare(); }
        [Button("Sortear lista")]
        public void RandomizeSeeds() { if (Busy || Playing) return; var rng = new System.Random(); for (int i = 0; i < seeds.Count; i++) seeds[i] = rng.Next(1, int.MaxValue); }
        void Update() { if (!Playing || Paused) return; elapsed += Time.deltaTime; ApplyTime(); if (elapsed >= 8 * secondsPerStage + finalHold) { Playing = false; status = "Concluído — seed " + effectiveSeed; } }
        void ApplyTime()
        {
            stage = Mathf.Clamp(Mathf.FloorToInt(elapsed / Mathf.Max(.1f, secondsPerStage)), 0, 7);
            float fraction = Mathf.Clamp01(elapsed / Mathf.Max(.1f, secondsPerStage) - stage);
            foreach (var v in visuals) if (v.renderer != null) v.renderer.enabled = v.enabled && (v.stage < stage || v.stage == stage && (stage == 7 || fraction >= (float)v.order / Mathf.Max(1, stageOrders[v.stage])));
            foreach (var l in lights) if (l.light != null) l.light.enabled = l.enabled && stage == 7;
            for (int i = 0; i < guides.Count; i++) if (guides[i] != null) guides[i].SetActive(stage < 7 && (i == 0 || i == 1 && stage >= 1 || i == 2 && stage >= 6));
            if (stage == 7) FrameCity(yaw + Mathf.Min(finalHold + secondsPerStage, elapsed - 7 * secondsPerStage) * 3);
        }
        void FrameCity(float? angle = null)
        {
            var camera = showcaseCamera; camera.transform.rotation = Quaternion.Euler(pitch, angle ?? yaw, 0);
            float vf = camera.fieldOfView * Mathf.Deg2Rad * .5f;
            float hf = Mathf.Atan(Mathf.Tan(vf) * Mathf.Max(.1f, camera.aspect));
            float distance = cityBounds.extents.magnitude / Mathf.Sin(Mathf.Min(vf, hf)) * 1.15f;
            camera.transform.position = cityBounds.center - camera.transform.forward * distance;
            camera.nearClipPlane = .1f; camera.farClipPlane = distance + cityBounds.size.magnitude + 100;
        }
        void BuildGuides()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader == null) return;
            var mat = new Material(shader); mat.color = new Color(.1f, .8f, 1); guideMaterials.Add(mat);
            var blocks = new GameObject("Showcase_BlockGuides"); guides.Add(blocks);
            foreach (var b in generator.CityData.blocks)
            {
                if (b.polygon == null || b.polygon.Length < 3) continue;
                var go = new GameObject("Block"); go.transform.SetParent(blocks.transform); var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = mat; line.widthMultiplier = .15f; line.loop = true; line.positionCount = b.polygon.Length;
                for (int i = 0; i < b.polygon.Length; i++) line.SetPosition(i, b.polygon[i] + Vector3.up * .25f);
            }
            var roads = new GameObject("Showcase_RoadGuides"); guides.Add(roads);
            var graph = generator.CityData.streetGraph;
            foreach (var edge in graph.edges)
            {
                var go = new GameObject("Edge"); go.transform.SetParent(roads.transform); var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = mat; line.widthMultiplier = .2f; line.positionCount = 2;
                line.SetPosition(0, graph.nodes[edge.nodeA].worldPosition + Vector3.up * .3f); line.SetPosition(1, graph.nodes[edge.nodeB].worldPosition + Vector3.up * .3f);
            }
            var deliveries = new GameObject("Showcase_DeliveryGuides"); guides.Add(deliveries);
            foreach (var point in generator.GeneratedRoot.GetComponentsInChildren<DeliveryPoint>(true))
            {
                var go = new GameObject("Delivery_" + point.AddressId); go.transform.SetParent(deliveries.transform);
                var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = mat; line.widthMultiplier = .12f; line.positionCount = 2;
                line.SetPosition(0, point.transform.position + Vector3.up * .1f); line.SetPosition(1, point.transform.position + Vector3.up * 4);
            }
            blocks.SetActive(false); roads.SetActive(false); deliveries.SetActive(false);
        }
        void OnGUI()
        {
            if (!showLabels || !Prepared || stage < 0) return;
            GUI.Label(new Rect(24, 24, 600, 50), "SEED " + effectiveSeed + "  •  " + Stages[stage], new GUIStyle(GUI.skin.label) { fontSize = 24 });
        }
        void ResetPresentation()
        {
            Playing = false; Paused = false; Prepared = false; stage = -1;
            foreach (var v in visuals) if (v.renderer != null) v.renderer.enabled = v.enabled;
            foreach (var l in lights) if (l.light != null) l.light.enabled = l.enabled;
            visuals.Clear(); lights.Clear();
            foreach (var g in guides) if (g != null) Destroy(g); guides.Clear();
            foreach (var m in guideMaterials) if (m != null) Destroy(m); guideMaterials.Clear();
        }
        [Button("Cancelar")]
        public void Cancel()
        {
            if (preparation != null) StopCoroutine(preparation); preparation = null; Busy = false;
            ResetPresentation();
            ReleaseGeneratedResources();
            if (generator != null && generator.ShowcaseMode) { generator.ClearCity(); generator.ShowcaseMode = false; if (originalConfig != null) generator.config = originalConfig; }
            if (temporaryConfig != null) Destroy(temporaryConfig); temporaryConfig = null; originalConfig = null;
            if (showcaseCamera != null && cameraSaved) { showcaseCamera.transform.SetPositionAndRotation(cameraPosition, cameraRotation); showcaseCamera.aspect = cameraAspect; showcaseCamera.nearClipPlane = cameraNear; showcaseCamera.farClipPlane = cameraFar; showcaseCamera.enabled = cameraEnabled; } cameraSaved = false;
        }
        void OnDisable() { Cancel(); }
    }
}
