using System;
using System.Collections.Generic;
using ScaryParty.City;
using ScaryParty.City.Modular;
using ScaryParty.Cutscenes;
using ScaryParty.VisualStyles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ScaryParty.City.Editor.Modular
{
    /// <summary>
    /// Utilitário de Editor para gerar prédios modulares de fundo na cena da Cutscene,
    /// posicionados diretamente no campo de visão das câmeras reais da Timeline e usando
    /// o mesmo sistema modular (CityModuleCatalog) e coloração da cena de gameplay.
    /// </summary>
    public class CutsceneBackgroundBuildingsWindow : EditorWindow
    {
        private sealed class CameraShotEntry
        {
            public string name;
            public double sampleTime;
            public Vector3 position;
            public Quaternion rotation;
            public bool selected;
            public bool generateRoad;
        }

        private const string ContainerName = "Cutscene_BackgroundBuildings";
        private const string DefaultCityConfigPath = "Assets/Piaaria/ScriptableObjects/DefaultCityConfig.asset";
        private const string DefaultCatalogPath = "Assets/Piaaria/ScriptableObjects/City/Modular/CityModuleCatalog.asset";

        private CityModuleCatalog _catalog;
        private ModularBuildingProfile _profile;

        private int _seed = 12345;
        private int _buildingsPerCamera = 6;
        private float _distanceMin = 24f;
        private float _distanceMax = 42f;
        private float _lateralSpread = 32f;
        private float _groundYOffset = -1.5f;
        private int _minWidthModules = 3;
        private int _maxWidthModules = 6;
        private int _minDepthModules = 2;
        private int _maxDepthModules = 4;
        private int _minFloors = 2;
        private int _maxFloors = 5;

        [Header("Rua e Calçada")]
        private bool _generateRoads = true;
        private float _roadWidth = 10f;
        private float _roadLength = 36f;
        private float _roadDistanceOffset = 0f;
        private float _sidewalkWidth = 2.5f;
        private float _sidewalkHeight = 0.15f;

        private readonly List<CameraShotEntry> _cameraShots = new List<CameraShotEntry>();
        private Vector2 _scrollPos;

        [MenuItem("Tools/Scary Party/Wizards/Cidade/Prédios de Fundo (Cutscene)", false, 65)]
        public static void ShowWindow()
        {
            var window = GetWindow<CutsceneBackgroundBuildingsWindow>("Prédios de Fundo (Cutscene)");
            window.minSize = new Vector2(400f, 520f);
        }

        private void OnEnable()
        {
            LoadDefaultAssets();
            RefreshSceneCameras();
        }

        private void LoadDefaultAssets()
        {
            if (_catalog == null || _profile == null)
            {
                CityConfig defaultConfig = AssetDatabase.LoadAssetAtPath<CityConfig>(DefaultCityConfigPath);
                if (defaultConfig != null)
                {
                    if (_catalog == null) _catalog = defaultConfig.modularCatalog;
                    if (_profile == null) _profile = defaultConfig.modularBuildingProfile;
                }
            }

            if (_catalog == null)
            {
                _catalog = AssetDatabase.LoadAssetAtPath<CityModuleCatalog>(DefaultCatalogPath);
            }
        }

        private void RefreshSceneCameras()
        {
            _cameraShots.Clear();

            CutsceneStage stage = FindFirstObjectByType<CutsceneStage>();
            if (stage == null || stage.director == null)
            {
                return;
            }

            TimelineAsset timeline = stage.director.playableAsset as TimelineAsset;
            if (timeline == null)
            {
                return;
            }

            foreach (TrackAsset track in timeline.GetOutputTracks())
            {
                if (!(track is CutsceneCameraTrack)) continue;

                foreach (TimelineClip clip in track.GetClips())
                {
                    CutsceneCameraClip camClip = clip.asset as CutsceneCameraClip;
                    if (camClip == null || camClip.template == null) continue;

                    double midTime = clip.start + clip.duration * 0.5;
                    if (camClip.template.TryEvaluate(midTime, out Vector3 pos, out Quaternion rot, out _))
                    {
                        Vector3 worldPos = stage.transform.TransformPoint(pos);
                        Quaternion worldRot = stage.transform.rotation * rot;

                        bool defaultSelected =
                            clip.displayName.Contains("08") ||
                            clip.displayName.Contains("11") ||
                            clip.displayName.Contains("05");

                        bool defaultRoad =
                            clip.displayName.Contains("08") ||
                            clip.displayName.Contains("11");

                        _cameraShots.Add(new CameraShotEntry
                        {
                            name = clip.displayName,
                            sampleTime = midTime,
                            position = worldPos,
                            rotation = worldRot,
                            selected = defaultSelected,
                            generateRoad = defaultRoad
                        });
                    }
                }
            }
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Prédios Modulares de Fundo — Cutscene", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Lê as câmeras reais da Timeline do CutsceneStage e gera prédios com o kit modular (CityModuleCatalog) exatamente no campo de visão de cada câmera marcada.",
                MessageType.Info);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Assets do Sistema Modular", EditorStyles.boldLabel);
            _catalog = (CityModuleCatalog)EditorGUILayout.ObjectField("City Module Catalog", _catalog, typeof(CityModuleCatalog), false);
            _profile = (ModularBuildingProfile)EditorGUILayout.ObjectField("Building Profile (Opcional)", _profile, typeof(ModularBuildingProfile), false);

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Câmeras da Cutscene na Cena", EditorStyles.boldLabel);
                if (GUILayout.Button("Atualizar Câmeras", GUILayout.Width(130)))
                {
                    RefreshSceneCameras();
                }
            }

            if (_cameraShots.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Nenhum CutsceneStage com Timeline/CutsceneCameraTrack encontrado na cena ativa. Abra a cena CutScene.unity.",
                    MessageType.Warning);
            }
            else
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    foreach (CameraShotEntry shot in _cameraShots)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            shot.selected = EditorGUILayout.ToggleLeft(
                                $"{shot.name}  (Pos: {shot.position.x:F1}, {shot.position.y:F1}, {shot.position.z:F1})",
                                shot.selected);

                            using (new EditorGUI.DisabledScope(!_generateRoads || !shot.selected))
                            {
                                shot.generateRoad = EditorGUILayout.ToggleLeft("Rua", shot.generateRoad, GUILayout.Width(50));
                            }

                            if (GUILayout.Button("Focar", GUILayout.Width(58)))
                            {
                                FocusSceneViewOnShot(shot);
                            }
                        }
                    }
                }
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Posicionamento no Campo de Visão", EditorStyles.boldLabel);
            _seed = EditorGUILayout.IntField("Seed", _seed);
            _buildingsPerCamera = EditorGUILayout.IntSlider("Prédios por Câmera", _buildingsPerCamera, 1, 20);
            _distanceMin = EditorGUILayout.FloatField("Distância Mínima (m)", _distanceMin);
            _distanceMax = EditorGUILayout.FloatField("Distância Máxima (m)", _distanceMax);
            _lateralSpread = EditorGUILayout.FloatField("Abertura Lateral (m)", _lateralSpread);
            _groundYOffset = EditorGUILayout.FloatField("Offset Y do Chão (rel. câmera)", _groundYOffset);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Dimensões Modulares (módulos de 2m / andares de 3m)", EditorStyles.boldLabel);
            _minWidthModules = EditorGUILayout.IntSlider("Largura Mín (módulos)", _minWidthModules, 2, 10);
            _maxWidthModules = EditorGUILayout.IntSlider("Largura Máx (módulos)", Mathf.Max(_minWidthModules, _maxWidthModules), 2, 12);
            _minDepthModules = EditorGUILayout.IntSlider("Profundidade Mín (módulos)", _minDepthModules, 2, 8);
            _maxDepthModules = EditorGUILayout.IntSlider("Profundidade Máx (módulos)", Mathf.Max(_minDepthModules, _maxDepthModules), 2, 10);
            _minFloors = EditorGUILayout.IntSlider("Andares Mín", _minFloors, 1, 8);
            _maxFloors = EditorGUILayout.IntSlider("Andares Máx", Mathf.Max(_minFloors, _maxFloors), 1, 12);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Rua e Calçada", EditorStyles.boldLabel);
            _generateRoads = EditorGUILayout.Toggle("Gerar Rua na Frente", _generateRoads);
            if (_generateRoads)
            {
                _roadWidth = EditorGUILayout.FloatField("Largura da Rua (m)", _roadWidth);
                _roadLength = EditorGUILayout.FloatField("Comprimento da Rua (m)", _roadLength);
                _roadDistanceOffset = EditorGUILayout.FloatField("Offset Distância da Rua (m)", _roadDistanceOffset);
                _sidewalkWidth = EditorGUILayout.FloatField("Largura da Calçada (m)", _sidewalkWidth);
                _sidewalkHeight = EditorGUILayout.FloatField("Altura da Calçada (m)", _sidewalkHeight);
            }

            EditorGUILayout.Space(12);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Gerar Prédios", GUILayout.Height(34)))
                {
                    GenerateBuildings();
                }

                if (GUILayout.Button("Limpar Gerados", GUILayout.Height(34)))
                {
                    ClearGeneratedBuildings();
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private static void FocusSceneViewOnShot(CameraShotEntry shot)
        {
            SceneView sv = SceneView.lastActiveSceneView;
            if (sv == null) return;

            sv.LookAt(shot.position + (shot.rotation * Vector3.forward) * 15f, shot.rotation, 15f);
            sv.Repaint();
        }

        private void GenerateBuildings()
        {
            if (_catalog == null)
            {
                EditorUtility.DisplayDialog(
                    "Catálogo Ausente",
                    "Atribua um CityModuleCatalog antes de gerar os prédios modulares.",
                    "OK");
                return;
            }

            if (_cameraShots.Count == 0)
            {
                RefreshSceneCameras();
            }

            List<CameraShotEntry> activeShots = _cameraShots.FindAll(s => s.selected);
            if (activeShots.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "Nenhuma Câmera Selecionada",
                    "Marque pelo menos uma câmera da lista para posicionar os prédios no campo de visão dela.",
                    "OK");
                return;
            }

            ModularBuildingProfile activeProfile = _profile;
            bool createdTempProfile = false;
            if (activeProfile == null)
            {
                activeProfile = CreateInstance<ModularBuildingProfile>();
                createdTempProfile = true;
            }

            try
            {
                Transform parent = GetOrCreateContainer();
                var rng = new System.Random(_seed);
                int totalCreated = 0;

                foreach (CameraShotEntry shot in activeShots)
                {
                    Vector3 fwdXZ = Vector3.ProjectOnPlane(shot.rotation * Vector3.forward, Vector3.up);
                    if (fwdXZ.sqrMagnitude < 0.001f) fwdXZ = Vector3.forward;
                    fwdXZ.Normalize();

                    Vector3 rightXZ = Vector3.Cross(Vector3.up, fwdXZ).normalized;
                    Quaternion facingCamera = Quaternion.LookRotation(-fwdXZ, Vector3.up);
                    float groundY = shot.position.y + _groundYOffset;

                    for (int i = 0; i < _buildingsPerCamera; i++)
                    {
                        // Distribui uniformemente ao longo da abertura lateral + leve variação aleatória
                        float t = _buildingsPerCamera == 1 ? 0.5f : (float)i / (_buildingsPerCamera - 1);
                        float jitter = ((float)rng.NextDouble() - 0.5f) * (_lateralSpread / Mathf.Max(1, _buildingsPerCamera));
                        float lateral = (t - 0.5f) * _lateralSpread + jitter;

                        float dist = Mathf.Lerp(_distanceMin, _distanceMax, (float)rng.NextDouble());

                        Vector3 worldPos = shot.position + fwdXZ * dist + rightXZ * lateral;
                        worldPos.y = groundY;

                        int wMods = rng.Next(_minWidthModules, _maxWidthModules + 1);
                        int dMods = rng.Next(_minDepthModules, _maxDepthModules + 1);
                        int floors = rng.Next(_minFloors, _maxFloors + 1);

                        int buildingSeed = _seed + totalCreated * 7919 + 17;
                        string bId = $"BG_{shot.name}_{i + 1:00}";

                        BuildingLayout layout = ModularBuildingAssembler.CreateProceduralLayout(
                            wMods, dMods, floors, activeProfile, worldPos, facingCamera, buildingSeed, bId, 0);

                        GameObject building = ModularBuildingAssembler.AssembleBuilding(layout, _catalog, parent);
                        if (building == null) continue;

                        // Remove colisores e portais de gameplay dos prédios decorativos de fundo
                        foreach (Collider col in building.GetComponentsInChildren<Collider>(true))
                        {
                            DestroyImmediate(col);
                        }

                        BuildingPortal portal = building.GetComponent<BuildingPortal>();
                        if (portal != null) DestroyImmediate(portal);

                        CityBuilding cb = building.GetComponent<CityBuilding>();
                        if (cb != null) DestroyImmediate(cb);

                        Undo.RegisterCreatedObjectUndo(building, "Gerar Prédios Modulares (Cutscene)");
                        totalCreated++;
                    }

                    if (_generateRoads && shot.generateRoad)
                    {
                        GenerateRoadForShot(shot, fwdXZ, facingCamera, groundY, parent);
                    }
                }

                Debug.Log($"[CutsceneBackgroundBuildings] {totalCreated} prédios modulares gerados em '{ContainerName}' (Seed: {_seed}).");
            }
            finally
            {
                if (createdTempProfile && activeProfile != null)
                {
                    DestroyImmediate(activeProfile);
                }
            }
        }

        private void GenerateRoadForShot(CameraShotEntry shot, Vector3 fwdXZ, Quaternion facingCamera, float groundY, Transform parent)
        {
            float roadLength = Mathf.Max(10f, _roadLength);
            float roadCenterDist = Mathf.Max(4f, _distanceMin - (_roadWidth * 0.5f + _sidewalkWidth + 1f) + _roadDistanceOffset);
            Vector3 roadCenter = shot.position + fwdXZ * roadCenterDist;
            roadCenter.y = groundY;

            GameObject roadRoot = new GameObject($"BG_Road_{shot.name}");
            roadRoot.transform.SetParent(parent, false);
            roadRoot.transform.position = roadCenter;
            roadRoot.transform.rotation = facingCamera;
            Undo.RegisterCreatedObjectUndo(roadRoot, "Gerar Rua de Fundo (Cutscene)");

            Material streetMat = VisualStyleManager.ResolveMaterialOrFallback(
                null, VisualSemanticRole.Street, VisualCategoryIds.Streets);
            Material sidewalkMat = VisualStyleManager.ResolveMaterialOrFallback(
                null, VisualSemanticRole.Sidewalk, VisualCategoryIds.Streets);
            Material yellowMat = VisualStyleManager.ResolveMaterialOrFallback(
                null, VisualSemanticRole.RoadYellow, VisualCategoryIds.Streets);

            // Asfalto central
            CreateRoadStripPart("Asphalt", roadRoot.transform,
                new Vector3(0f, -0.05f, 0f),
                new Vector3(roadLength, 0.1f, _roadWidth),
                streetMat);

            // Calçada traseira (encostada nos prédios) e calçada frontal (lado da câmera)
            float sidewalkOffsetZ = (_roadWidth * 0.5f) + (_sidewalkWidth * 0.5f);
            CreateRoadStripPart("Sidewalk_Back", roadRoot.transform,
                new Vector3(0f, _sidewalkHeight * 0.5f, -sidewalkOffsetZ),
                new Vector3(roadLength, _sidewalkHeight, _sidewalkWidth),
                sidewalkMat);

            CreateRoadStripPart("Sidewalk_Front", roadRoot.transform,
                new Vector3(0f, _sidewalkHeight * 0.5f, sidewalkOffsetZ),
                new Vector3(roadLength, _sidewalkHeight, _sidewalkWidth),
                sidewalkMat);

            // Faixa amarela dupla central
            const float lineWidth = 0.25f;
            const float lineSeparation = 0.22f;
            CreateRoadStripPart("CenterLine_A", roadRoot.transform,
                new Vector3(0f, 0.01f, lineSeparation),
                new Vector3(roadLength, 0.02f, lineWidth),
                yellowMat);

            CreateRoadStripPart("CenterLine_B", roadRoot.transform,
                new Vector3(0f, 0.01f, -lineSeparation),
                new Vector3(roadLength, 0.02f, lineWidth),
                yellowMat);
        }

        private static void CreateRoadStripPart(string partName, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;

            Collider col = part.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);

            Renderer rend = part.GetComponent<Renderer>();
            if (rend != null && mat != null)
            {
                rend.sharedMaterial = mat;
            }
        }

        private static Transform GetOrCreateContainer()
        {
            GameObject existing = GameObject.Find(ContainerName);
            if (existing != null)
            {
                return existing.transform;
            }

            var container = new GameObject(ContainerName);
            Undo.RegisterCreatedObjectUndo(container, "Criar Container de Prédios de Fundo");
            return container.transform;
        }

        private static void ClearGeneratedBuildings()
        {
            GameObject existing = GameObject.Find(ContainerName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
                Debug.Log($"[CutsceneBackgroundBuildings] Container '{ContainerName}' removido.");
            }
        }
    }
}
