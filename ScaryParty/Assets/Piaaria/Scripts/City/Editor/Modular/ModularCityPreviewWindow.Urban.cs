using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ScaryParty.City.Editor.Urban;
using ScaryParty.City.Modular;
using ScaryParty.City.SpecialLots;
using ScaryParty.City.UrbanProps;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.City.Editor.Modular
{
    public enum UrbanPreviewMode
    {
        IndividualProp = 0,
        CompleteCourt = 1,
        CompletePlaza = 2,
        MixedBlock = 3,
        CitySummary = 4
    }

    public partial class ModularCityPreviewWindow
    {
        // ==========================================
        // ABA: VISÃO GERAL E CONFIGURAÇÕES URBANAS
        // ==========================================
        [TabGroup("Tabs", "Visão Geral")]
        [Title("Centro de Controle da Cidade Procedural & Expansão Urbana")]
        [InfoBox("Selecione qualquer CityConfig por nome sem navegar em pastas. Alterações em assets só são persistidas ao clicar em Salvar.")]
        [ValueDropdown(nameof(GetAllCityConfigs))]
        [OnValueChanged(nameof(OnActiveConfigDropdownChanged))]
        [LabelText("Configuração Ativa (CityConfig)")]
        public CityConfig selectedConfigAsset;

        [TabGroup("Tabs", "Visão Geral")]
        [ShowInInspector, ReadOnly, MultiLineProperty(5)]
        [LabelText("Estado Atual na Cena")]
        public string LiveSceneSummary => BuildLiveSceneSummary();

        [TabGroup("Tabs", "Visão Geral")]
        [HorizontalGroup("Tabs/Visão Geral/SeedRow")]
        [LabelText("Seed de Trabalho")]
        public int urbanWorkingSeed = 12345;

        [TabGroup("Tabs", "Visão Geral")]
        [HorizontalGroup("Tabs/Visão Geral/SeedRow")]
        [Button("Copiar Seed da Cena", ButtonSizes.Small)]
        private void CopySeedFromScene()
        {
            CityGenerator gen = FindFirstObjectByType<CityGenerator>();
            if (gen != null && gen.CurrentSeed != 0) urbanWorkingSeed = gen.CurrentSeed;
            else if (activeConfig != null && activeConfig.seed != 0) urbanWorkingSeed = activeConfig.seed;
        }

        [TabGroup("Tabs", "Visão Geral")]
        [ButtonGroup("Tabs/Visão Geral/QuickOps")]
        [Button("Gerar Nova Seed", ButtonSizes.Large), GUIColor(0.30f, 0.85f, 0.45f)]
        private void OverviewGenerateNewSeed()
        {
            GenerateCityNewSeed();
            CopySeedFromScene();
        }

        [TabGroup("Tabs", "Visão Geral")]
        [ButtonGroup("Tabs/Visão Geral/QuickOps")]
        [Button("Regerar Mesma Seed", ButtonSizes.Large)]
        private void OverviewRegenerateSameSeed()
        {
            CityGenerator gen = FindFirstObjectByType<CityGenerator>();
            if (gen == null)
            {
                EditorUtility.DisplayDialog("Aviso", "Nenhum CityGenerator encontrado na cena aberta.", "OK");
                return;
            }
            EnsureCityConfigAssigned(gen);
            int seed = urbanWorkingSeed != 0 ? urbanWorkingSeed : (gen.CurrentSeed != 0 ? gen.CurrentSeed : 12345);
            gen.RegenerateSameSeed(seed);
        }

        [TabGroup("Tabs", "Visão Geral")]
        [ButtonGroup("Tabs/Visão Geral/QuickOps")]
        [Button("Limpar Cidade", ButtonSizes.Large), GUIColor(1f, 0.45f, 0.40f)]
        private void OverviewClearCity() => ClearCityAction();

        [TabGroup("Tabs", "Visão Geral")]
        [ButtonGroup("Tabs/Visão Geral/ImportOps")]
        [Button("Importar / Sincronizar Assets Urbanos", ButtonSizes.Medium), GUIColor(0.35f, 0.75f, 1f)]
        private void OverviewImportUrban()
        {
            urbanCatalog = UrbanAssetImporter.ImportAndSyncAll(reapplyDefaults: false, showDialog: true);
            InitUrbanEditorState();
            RebuildUrbanPreviewObject();
        }

        [TabGroup("Tabs", "Visão Geral")]
        [ButtonGroup("Tabs/Visão Geral/ImportOps")]
        [Button("Executar Auditoria Completa", ButtonSizes.Medium)]
        private void OverviewRunAudit() => RunUrbanFullAudit();

        [TabGroup("Tabs", "Configurações")]
        [Title("Parâmetros Efetivos do CityConfig Selecionado")]
        [InlineEditor(InlineEditorModes.FullEditor, Expanded = true)]
        [ShowIf(nameof(HasActiveConfig))]
        public CityConfig editableCityConfigRef => activeConfig;

        [TabGroup("Tabs", "Configurações")]
        [ButtonGroup("Tabs/Configurações/SaveBar")]
        [Button("Salvar CityConfig em Disco", ButtonSizes.Large), GUIColor(0.30f, 0.85f, 0.45f)]
        [ShowIf(nameof(HasActiveConfig))]
        private void SaveActiveCityConfig()
        {
            if (activeConfig == null) return;
            Undo.RecordObject(activeConfig, "Save CityConfig");
            EditorUtility.SetDirty(activeConfig);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Cidade Studio] CityConfig '{activeConfig.name}' salvo.");
        }

        [TabGroup("Tabs", "Configurações")]
        [ButtonGroup("Tabs/Configurações/SaveBar")]
        [Button("Alternar Baixa Densidade (Props)", ButtonSizes.Large)]
        [ShowIf(nameof(HasActiveConfig))]
        private void ToggleLowDensityPropProfile()
        {
            if (activeConfig == null) return;
            var low = AssetDatabase.LoadAssetAtPath<UrbanPropProfile>(UrbanAssetImporter.LowDensityPropProfilePath);
            var def = AssetDatabase.LoadAssetAtPath<UrbanPropProfile>(UrbanAssetImporter.PropProfilePath);
            Undo.RecordObject(activeConfig, "Switch Prop Density Profile");
            activeConfig.urbanPropProfile = (activeConfig.urbanPropProfile == low && def != null) ? def : (low != null ? low : def);
            selectedPropProfile = activeConfig.urbanPropProfile;
            EditorUtility.SetDirty(activeConfig);
        }

        // ==========================================
        // ABA: LOTES ESPECIAIS (QUADRAS E PRAÇAS)
        // ==========================================
        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [Title("Perfis de Quadras Esportivas")]
        [ValueDropdown(nameof(GetAllCourtProfiles))]
        [LabelText("Perfil de Quadra")]
        public CourtProfile selectedCourtProfile;

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [InlineEditor(InlineEditorModes.FullEditor, Expanded = true)]
        [ShowIf("@selectedCourtProfile != null")]
        public CourtProfile CourtProfileInspector => selectedCourtProfile;

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [ButtonGroup("Tabs/Lotes (Quadras/Praças)/CourtCrud")]
        [Button("Novo Perfil Quadra")]
        private void CreateCourtProfile() => selectedCourtProfile = CreateOrDuplicateUrbanAsset<CourtProfile>(null, "CourtProfile");

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [ButtonGroup("Tabs/Lotes (Quadras/Praças)/CourtCrud")]
        [Button("Duplicar Quadra"), EnableIf("@selectedCourtProfile != null")]
        private void DuplicateCourtProfile() => selectedCourtProfile = CreateOrDuplicateUrbanAsset(selectedCourtProfile, selectedCourtProfile.name + "_Copy");

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [ButtonGroup("Tabs/Lotes (Quadras/Praças)/CourtCrud")]
        [Button("Desabilitar / Ativar"), EnableIf("@selectedCourtProfile != null")]
        private void ToggleCourtProfileEnabled()
        {
            if (selectedCourtProfile == null) return;
            Undo.RecordObject(selectedCourtProfile, "Toggle CourtProfile");
            selectedCourtProfile.enabled = !selectedCourtProfile.enabled;
            EditorUtility.SetDirty(selectedCourtProfile);
        }

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [ButtonGroup("Tabs/Lotes (Quadras/Praças)/CourtCrud")]
        [Button("Excluir Quadra"), GUIColor(1f, 0.5f, 0.45f), EnableIf("@selectedCourtProfile != null")]
        private void DeleteCourtProfileSafe()
        {
            if (TrySafeDeleteAsset(selectedCourtProfile)) selectedCourtProfile = null;
        }

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [Title("Perfis de Praças Públicas")]
        [ValueDropdown(nameof(GetAllPlazaProfiles))]
        [LabelText("Perfil de Praça")]
        public PlazaProfile selectedPlazaProfile;

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [InlineEditor(InlineEditorModes.FullEditor, Expanded = true)]
        [ShowIf("@selectedPlazaProfile != null")]
        public PlazaProfile PlazaProfileInspector => selectedPlazaProfile;

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [ButtonGroup("Tabs/Lotes (Quadras/Praças)/PlazaCrud")]
        [Button("Novo Perfil Praça")]
        private void CreatePlazaProfile() => selectedPlazaProfile = CreateOrDuplicateUrbanAsset<PlazaProfile>(null, "PlazaProfile");

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [ButtonGroup("Tabs/Lotes (Quadras/Praças)/PlazaCrud")]
        [Button("Duplicar Praça"), EnableIf("@selectedPlazaProfile != null")]
        private void DuplicatePlazaProfile() => selectedPlazaProfile = CreateOrDuplicateUrbanAsset(selectedPlazaProfile, selectedPlazaProfile.name + "_Copy");

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [ButtonGroup("Tabs/Lotes (Quadras/Praças)/PlazaCrud")]
        [Button("Desabilitar / Ativar"), EnableIf("@selectedPlazaProfile != null")]
        private void TogglePlazaProfileEnabled()
        {
            if (selectedPlazaProfile == null) return;
            Undo.RecordObject(selectedPlazaProfile, "Toggle PlazaProfile");
            selectedPlazaProfile.enabled = !selectedPlazaProfile.enabled;
            EditorUtility.SetDirty(selectedPlazaProfile);
        }

        [TabGroup("Tabs", "Lotes (Quadras/Praças)")]
        [ButtonGroup("Tabs/Lotes (Quadras/Praças)/PlazaCrud")]
        [Button("Excluir Praça"), GUIColor(1f, 0.5f, 0.45f), EnableIf("@selectedPlazaProfile != null")]
        private void DeletePlazaProfileSafe()
        {
            if (TrySafeDeleteAsset(selectedPlazaProfile)) selectedPlazaProfile = null;
        }

        // ==========================================
        // ABA: CATÁLOGO URBANO & DISTRIBUIÇÃO
        // ==========================================
        [TabGroup("Tabs", "Catálogo Urbano")]
        [ValueDropdown(nameof(GetAllUrbanCatalogs))]
        [LabelText("Catálogo Urbano Ativo")]
        public UrbanPropCatalog urbanCatalog;

        [TabGroup("Tabs", "Catálogo Urbano")]
        [LabelText("Filtrar Categoria")]
        public bool filterByCategory = false;

        [TabGroup("Tabs", "Catálogo Urbano")]
        [ShowIf(nameof(filterByCategory))]
        public UrbanPropCategory categoryFilter = UrbanPropCategory.Bench;

        [TabGroup("Tabs", "Catálogo Urbano")]
        [ValueDropdown(nameof(GetFilteredUrbanProps))]
        [OnValueChanged(nameof(OnUrbanPropSelectionChanged))]
        [LabelText("Definição de Prop")]
        public UrbanPropDefinition selectedUrbanProp;

        [TabGroup("Tabs", "Catálogo Urbano")]
        [ButtonGroup("Tabs/Catálogo Urbano/PropCrud")]
        [Button("Novo Prop")]
        private void CreateUrbanProp()
        {
            var created = CreateOrDuplicateUrbanAsset<UrbanPropDefinition>(null, "PropDef_Custom");
            if (created != null)
            {
                created.propId = "custom_" + DateTime.UtcNow.ToString("HHmmss");
                if (urbanCatalog != null && !urbanCatalog.definitions.Contains(created))
                {
                    Undo.RecordObject(urbanCatalog, "Add Prop To Catalog");
                    urbanCatalog.definitions.Add(created);
                    EditorUtility.SetDirty(urbanCatalog);
                }
                selectedUrbanProp = created;
                AssetDatabase.SaveAssets();
            }
        }

        [TabGroup("Tabs", "Catálogo Urbano")]
        [ButtonGroup("Tabs/Catálogo Urbano/PropCrud")]
        [Button("Duplicar c/ Novo ID"), EnableIf("@selectedUrbanProp != null")]
        private void DuplicateUrbanProp()
        {
            var dup = CreateOrDuplicateUrbanAsset(selectedUrbanProp, selectedUrbanProp.name + "_Copy");
            if (dup != null)
            {
                dup.propId = selectedUrbanProp.propId + "_copy_" + UnityEngine.Random.Range(100, 999);
                if (urbanCatalog != null && !urbanCatalog.definitions.Contains(dup))
                {
                    Undo.RecordObject(urbanCatalog, "Add Duplicated Prop");
                    urbanCatalog.definitions.Add(dup);
                    EditorUtility.SetDirty(urbanCatalog);
                }
                selectedUrbanProp = dup;
                AssetDatabase.SaveAssets();
            }
        }

        [TabGroup("Tabs", "Catálogo Urbano")]
        [ButtonGroup("Tabs/Catálogo Urbano/PropCrud")]
        [Button("Ativar / Desativar"), EnableIf("@selectedUrbanProp != null")]
        private void ToggleUrbanPropEnabled()
        {
            if (selectedUrbanProp == null) return;
            Undo.RecordObject(selectedUrbanProp, "Toggle Prop Enabled");
            selectedUrbanProp.enabled = !selectedUrbanProp.enabled;
            EditorUtility.SetDirty(selectedUrbanProp);
        }

        [TabGroup("Tabs", "Catálogo Urbano")]
        [ButtonGroup("Tabs/Catálogo Urbano/PropCrud")]
        [Button("Excluir c/ Dependências"), GUIColor(1f, 0.5f, 0.45f), EnableIf("@selectedUrbanProp != null")]
        private void DeleteUrbanPropSafe()
        {
            if (TrySafeDeleteAsset(selectedUrbanProp)) selectedUrbanProp = null;
        }

        [TabGroup("Tabs", "Catálogo Urbano")]
        [InlineEditor(InlineEditorModes.FullEditor, Expanded = true)]
        [ShowIf("@selectedUrbanProp != null")]
        public UrbanPropDefinition UrbanPropInspector => selectedUrbanProp;

        [TabGroup("Tabs", "Distribuição")]
        [Title("Regras de Distribuição de Mobiliário de Rua")]
        [ValueDropdown(nameof(GetAllPropProfiles))]
        [LabelText("Perfil de Mobiliário")]
        public UrbanPropProfile selectedPropProfile;

        [TabGroup("Tabs", "Distribuição")]
        [ButtonGroup("Tabs/Distribuição/DistOps")]
        [Button("Criar Novo Perfil")]
        private void CreatePropProfile() => selectedPropProfile = CreateOrDuplicateUrbanAsset<UrbanPropProfile>(null, "UrbanPropProfile");

        [TabGroup("Tabs", "Distribuição")]
        [ButtonGroup("Tabs/Distribuição/DistOps")]
        [Button("Duplicar Perfil"), EnableIf("@selectedPropProfile != null")]
        private void DuplicatePropProfile() => selectedPropProfile = CreateOrDuplicateUrbanAsset(selectedPropProfile, selectedPropProfile.name + "_Copy");

        [TabGroup("Tabs", "Distribuição")]
        [ButtonGroup("Tabs/Distribuição/DistOps")]
        [Button("Salvar Perfil"), GUIColor(0.30f, 0.85f, 0.45f), EnableIf("@selectedPropProfile != null")]
        private void SavePropProfile()
        {
            if (selectedPropProfile == null) return;
            EditorUtility.SetDirty(selectedPropProfile);
            AssetDatabase.SaveAssets();
        }

        [TabGroup("Tabs", "Distribuição")]
        [InlineEditor(InlineEditorModes.FullEditor, Expanded = true)]
        [ShowIf("@selectedPropProfile != null")]
        public UrbanPropProfile PropProfileInspector => selectedPropProfile;

        // ==========================================
        // ABA: PREVIEW URBANO 3D REAL + GIZMOS
        // ==========================================
        [TabGroup("Tabs", "Preview Urbano")]
        [HorizontalGroup("Tabs/Preview Urbano/Split", 0.34f)]
        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [EnumToggleButtons, OnValueChanged(nameof(OnUrbanPreviewModeChanged))]
        [LabelText("Alvo de Preview")]
        public UrbanPreviewMode urbanPreviewMode = UrbanPreviewMode.CompleteCourt;

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [ShowIf("@urbanPreviewMode == UrbanPreviewMode.IndividualProp")]
        [ValueDropdown(nameof(GetFilteredUrbanProps))]
        [OnValueChanged(nameof(RebuildUrbanPreviewObject))]
        public UrbanPropDefinition previewPropTarget;

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [ShowIf("@urbanPreviewMode == UrbanPreviewMode.CompleteCourt")]
        [OnValueChanged(nameof(RebuildUrbanPreviewObject))]
        public CourtSizePresetKind previewCourtPreset = CourtSizePresetKind.Medium;

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [ShowIf("@urbanPreviewMode == UrbanPreviewMode.CompletePlaza")]
        [OnValueChanged(nameof(RebuildUrbanPreviewObject))]
        public PlazaLayoutArchetype previewPlazaArchetype = PlazaLayoutArchetype.Central;

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Câmera & Luz")]
        [ButtonGroup("Tabs/Preview Urbano/Split/Controls/Câmera & Luz/CamRow1")]
        [Button("Enquadrar")] private void FrameUrbanPreview() => ResetUrbanCamera(28f, 38f);

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Câmera & Luz")]
        [ButtonGroup("Tabs/Preview Urbano/Split/Controls/Câmera & Luz/CamRow1")]
        [Button("Superior")] private void TopUrbanPreview() => ResetUrbanCamera(86f, 0f);

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Câmera & Luz")]
        [ButtonGroup("Tabs/Preview Urbano/Split/Controls/Câmera & Luz/CamRow1")]
        [Button("Frontal")] private void FrontUrbanPreview() => ResetUrbanCamera(12f, 0f);

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Câmera & Luz")]
        [LabelText("Iluminação Noturna")] public bool urbanPreviewNightMode = false;

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Câmera & Luz")]
        [LabelText("Grade de Piso")] public bool urbanPreviewShowGrid = true;

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Gizmos & Diagnóstico")]
        public bool gizmoColliders = true;
        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Gizmos & Diagnóstico")]
        public bool gizmoBounds = true;
        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Gizmos & Diagnóstico")]
        public bool gizmoAnchors = true;
        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Gizmos & Diagnóstico")]
        public bool gizmoFootprintClearance = true;
        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [BoxGroup("Tabs/Preview Urbano/Split/Controls/Gizmos & Diagnóstico")]
        public bool gizmoWalkways = true;

        [VerticalGroup("Tabs/Preview Urbano/Split/Controls")]
        [Button("Atualizar Preview 3D", ButtonSizes.Medium), GUIColor(0.35f, 0.75f, 1f)]
        private void ForceRebuildUrbanPreview() => RebuildUrbanPreviewObject();

        [TabGroup("Tabs", "Preview Urbano")]
        [HorizontalGroup("Tabs/Preview Urbano/Split")]
        [VerticalGroup("Tabs/Preview Urbano/Split/Viewport")]
        [OnInspectorGUI]
        private void DrawUrbanPreviewViewport()
        {
            GUILayout.Label("Viewport 3D Urbano (Sem Instanciar Objetos na Cena)", EditorStyles.boldLabel);
            Rect rect = GUILayoutUtility.GetRect(360, 440, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
            {
                RenderUrbanPreviewViewport(rect);
            }
            HandleUrbanViewportInput(rect);
        }

        // ==========================================
        // ABA: AUDITORIA & 100 SEEDS
        // ==========================================
        [TabGroup("Tabs", "Auditoria")]
        [Title("Auditoria Urbana, Catálogo & Bateria de 100 Seeds")]
        [TextArea(12, 26), ReadOnly]
        public string urbanAuditOutput = "Clique em 'Executar Auditoria Urbana + 100 Seeds' para inspecionar catálogo, lotes e determinismo.";

        [TabGroup("Tabs", "Auditoria")]
        [ButtonGroup("Tabs/Auditoria/AuditButtons")]
        [Button("Executar Auditoria Urbana + 100 Seeds", ButtonSizes.Large), GUIColor(0.30f, 0.75f, 1f)]
        private void RunUrbanFullAudit()
        {
            var sb = new StringBuilder();
            if (urbanCatalog == null) InitUrbanEditorState();

            var valReport = UrbanAssetValidator.ValidateAll(urbanCatalog, selectedCourtProfile, selectedPlazaProfile, selectedPropProfile);
            sb.AppendLine(valReport.FormatSummary());
            sb.AppendLine();

            // Auditoria da cena atual
            CityGenerator gen = FindFirstObjectByType<CityGenerator>();
            if (gen != null && gen.CityData != null)
            {
                var manifest = gen.LastManifest ?? CityGenerationManifest.Build(gen);
                sb.AppendLine($"=== CENA ATUAL (Seed {gen.CurrentSeed}) ===");
                sb.AppendLine($"Manifesto Hash: 0x{manifest.manifestHashHex}");
                sb.AppendLine($"Quadras/Praças: {manifest.specialLotCount} | Prédios: {manifest.buildingCount} | Entregas: {manifest.deliveryPointCount} | Props Rua: {manifest.urbanPropCount}");
                if (gen.LastSpecialLotReport != null)
                {
                    var rej = gen.LastSpecialLotReport.CountRejectionsByReason();
                    sb.AppendLine($"Rejeições de Lotes: {(rej.Count == 0 ? "Nenhuma" : string.Join(", ", rej.Select(k => $"{k.Key}={k.Value}")))}");
                }
                if (gen.LastUrbanPropReport != null)
                {
                    var pre = gen.LastUrbanPropReport.RejectionsByReason;
                    sb.AppendLine($"Rejeições de Props: {(pre.Count == 0 ? "Nenhuma" : string.Join(", ", pre.Select(k => $"{k.Key}={k.Value}")))}");
                }
                sb.AppendLine();
            }

            // Bateria rápida de 100 seeds puras (SpecialLotPlanner + Court/Plaza/Occupancy/Manifest)
            if (activeConfig != null)
            {
                int totalCourts = 0, totalPlazas = 0, zeroOverlapFailures = 0, determinismFailures = 0;
                for (int s = 1; s <= 100; s++)
                {
                    List<BlockInfo> synthBlocks = BuildSyntheticAuditBlocks(s, activeConfig);
                    var lotsA = SpecialLotPlanner.PlanLots(synthBlocks, activeConfig, null, -1, s, out _);
                    var lotsB = SpecialLotPlanner.PlanLots(synthBlocks, activeConfig, null, -1, s, out _);
                    if (lotsA.Count != lotsB.Count) determinismFailures++;
                    for (int i = 0; i < lotsA.Count; i++)
                    {
                        if (lotsA[i].lotType == SpecialLotType.Court) totalCourts++;
                        else totalPlazas++;
                        for (int j = i + 1; j < lotsA.Count; j++)
                        {
                            if (lotsA[i].blockIndex == lotsA[j].blockIndex &&
                                BlockFiller.OBBOverlap(lotsA[i].reservedLotOBB, lotsA[j].reservedLotOBB, out _, out _))
                            {
                                zeroOverlapFailures++;
                            }
                        }
                    }
                }
                sb.AppendLine("=== BATERIA 100 SEEDS (PLANEJAMENTO PURO) ===");
                sb.AppendLine($"Seeds executadas: 100 | Quadras planejadas: {totalCourts} | Praças planejadas: {totalPlazas}");
                sb.AppendLine($"Falhas de Determinismo: {determinismFailures} | Sobreposições: {zeroOverlapFailures}");
            }

            urbanAuditOutput = sb.ToString();
            Debug.Log("[Cidade Studio - Auditoria]\n" + urbanAuditOutput);
        }

        [TabGroup("Tabs", "Auditoria")]
        [ButtonGroup("Tabs/Auditoria/AuditButtons")]
        [Button("Exportar Relatório (.md)", ButtonSizes.Large)]
        private void ExportUrbanAuditReport()
        {
            string defaultDir = Path.Combine(Application.dataPath, "../Docs/Release");
            Directory.CreateDirectory(defaultDir);
            string filePath = EditorUtility.SaveFilePanel("Exportar Auditoria Urbana", defaultDir, "AUDITORIA_URBANA_EDITOR", "md");
            if (string.IsNullOrEmpty(filePath)) return;
            File.WriteAllText(filePath, "# Auditoria Urbana ScaryParty\n\n```\n" + urbanAuditOutput + "\n```\n", Encoding.UTF8);
            Debug.Log("[Cidade Studio] Relatório exportado para: " + filePath);
        }

        // ==========================================
        // INTERNOS DE PREVIEW 3D & CRUD SEGURO
        // ==========================================
        private PreviewRenderUtility _urbanPreviewUtility;
        private GameObject _urbanPreviewRoot;
        private GameObject _urbanPreviewInstance;
        private float _uCamDist = 26f;
        private float _uCamPitch = 28f;
        private float _uCamYaw = 38f;
        private Vector3 _uCamTarget = new Vector3(0f, 1.5f, 0f);
        private bool _uOrbiting;
        private bool _uPanning;

        private bool HasActiveConfig => activeConfig != null;

        private void InitUrbanEditorState()
        {
            if (activeConfig == null)
            {
                activeConfig = AssetDatabase.LoadAssetAtPath<CityConfig>("Assets/Piaaria/ScriptableObjects/DefaultCityConfig.asset");
            }
            selectedConfigAsset = activeConfig;
            if (urbanCatalog == null)
            {
                urbanCatalog = activeConfig != null && activeConfig.urbanCatalog != null
                    ? activeConfig.urbanCatalog
                    : AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath);
            }
            if (selectedCourtProfile == null)
            {
                selectedCourtProfile = activeConfig != null && activeConfig.courtProfile != null
                    ? activeConfig.courtProfile
                    : AssetDatabase.LoadAssetAtPath<CourtProfile>(UrbanAssetImporter.CourtProfilePath);
            }
            if (selectedPlazaProfile == null)
            {
                selectedPlazaProfile = activeConfig != null && activeConfig.plazaProfile != null
                    ? activeConfig.plazaProfile
                    : AssetDatabase.LoadAssetAtPath<PlazaProfile>(UrbanAssetImporter.PlazaProfilePath);
            }
            if (selectedPropProfile == null)
            {
                selectedPropProfile = activeConfig != null && activeConfig.urbanPropProfile != null
                    ? activeConfig.urbanPropProfile
                    : AssetDatabase.LoadAssetAtPath<UrbanPropProfile>(UrbanAssetImporter.PropProfilePath);
            }
            if (selectedUrbanProp == null && urbanCatalog != null && urbanCatalog.definitions.Count > 0)
            {
                selectedUrbanProp = urbanCatalog.definitions[0];
            }
            if (previewPropTarget == null)
            {
                previewPropTarget = selectedUrbanProp;
            }
        }

        private void EnsureUrbanProfilesAssigned(CityConfig cfg)
        {
            if (cfg == null) return;
            if (cfg.urbanCatalog == null) cfg.urbanCatalog = urbanCatalog;
            if (cfg.courtProfile == null) cfg.courtProfile = selectedCourtProfile;
            if (cfg.plazaProfile == null) cfg.plazaProfile = selectedPlazaProfile;
            if (cfg.urbanPropProfile == null) cfg.urbanPropProfile = selectedPropProfile;
        }

        private void OnActiveConfigDropdownChanged()
        {
            activeConfig = selectedConfigAsset;
            if (activeConfig != null)
            {
                if (activeConfig.urbanCatalog != null) urbanCatalog = activeConfig.urbanCatalog;
                if (activeConfig.courtProfile != null) selectedCourtProfile = activeConfig.courtProfile;
                if (activeConfig.plazaProfile != null) selectedPlazaProfile = activeConfig.plazaProfile;
                if (activeConfig.urbanPropProfile != null) selectedPropProfile = activeConfig.urbanPropProfile;
                if (activeConfig.seed != 0) urbanWorkingSeed = activeConfig.seed;
            }
        }

        private void OnUrbanPropSelectionChanged()
        {
            if (selectedUrbanProp != null)
            {
                previewPropTarget = selectedUrbanProp;
                if (urbanPreviewMode == UrbanPreviewMode.IndividualProp) RebuildUrbanPreviewObject();
            }
        }

        private void OnUrbanPreviewModeChanged()
        {
            switch (urbanPreviewMode)
            {
                case UrbanPreviewMode.IndividualProp:
                    ResetUrbanCamera(25f, 35f, 6.5f);
                    break;
                case UrbanPreviewMode.CompleteCourt:
                    ResetUrbanCamera(30f, 35f, 32f);
                    break;
                case UrbanPreviewMode.CompletePlaza:
                    ResetUrbanCamera(30f, 35f, 28f);
                    break;
                default:
                    ResetUrbanCamera(35f, 40f, 42f);
                    break;
            }
            RebuildUrbanPreviewObject();
        }

        private void ResetUrbanCamera(float pitch, float yaw, float? dist = null)
        {
            _uCamPitch = pitch;
            _uCamYaw = yaw;
            if (dist.HasValue) _uCamDist = dist.Value;
            _uCamTarget = new Vector3(0f, 1.5f, 0f);
            Repaint();
        }

        private void InitUrbanPreviewUtility()
        {
            if (_urbanPreviewUtility == null)
            {
                _urbanPreviewUtility = new PreviewRenderUtility();
                _urbanPreviewUtility.cameraFieldOfView = 32f;
                _urbanPreviewUtility.camera.nearClipPlane = 0.05f;
                _urbanPreviewUtility.camera.farClipPlane = 300f;
                _urbanPreviewUtility.camera.clearFlags = CameraClearFlags.Color;
                _urbanPreviewUtility.camera.cullingMask = ~0;
            }
            if (_urbanPreviewRoot == null)
            {
                _urbanPreviewRoot = new GameObject("UrbanPreviewRoot") { hideFlags = HideFlags.HideAndDontSave };
                _urbanPreviewUtility.AddSingleGO(_urbanPreviewRoot);
            }
        }

        private void CleanupUrbanPreview()
        {
            if (_urbanPreviewInstance != null)
            {
                UnityEngine.Object.DestroyImmediate(_urbanPreviewInstance);
                _urbanPreviewInstance = null;
            }
            if (_urbanPreviewRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(_urbanPreviewRoot);
                _urbanPreviewRoot = null;
            }
            if (_urbanPreviewUtility != null)
            {
                _urbanPreviewUtility.Cleanup();
                _urbanPreviewUtility = null;
            }
        }

        private void RebuildUrbanPreviewObject()
        {
            InitUrbanPreviewUtility();
            if (_urbanPreviewInstance != null)
            {
                UnityEngine.Object.DestroyImmediate(_urbanPreviewInstance);
                _urbanPreviewInstance = null;
            }

            if (urbanCatalog == null) InitUrbanEditorState();

            CityConfig tempCfg = activeConfig;
            bool createdTempCfg = false;
            if (tempCfg == null)
            {
                tempCfg = ScriptableObject.CreateInstance<CityConfig>();
                createdTempCfg = true;
            }

            try
            {
                switch (urbanPreviewMode)
                {
                    case UrbanPreviewMode.IndividualProp:
                        var prop = previewPropTarget ?? selectedUrbanProp;
                        if (prop != null)
                        {
                            _urbanPreviewInstance = UrbanPrefabRuntimeFactory.InstantiateProp(prop, Vector3.zero, Quaternion.identity, _urbanPreviewRoot.transform, 1f, false);
                        }
                        break;

                    case UrbanPreviewMode.CompleteCourt:
                        var cSpec = selectedCourtProfile != null && selectedCourtProfile.presets.Count > 0
                            ? selectedCourtProfile.presets.FirstOrDefault(p => p.sizeKind == previewCourtPreset)
                            : default;
                        Vector2 cSize = cSpec.usableLength > 1f ? new Vector2(cSpec.usableLength, cSpec.usableWidth) : new Vector2(24f, 14f);
                        var courtLot = new SpecialLotLayout
                        {
                            lotId = "Preview_Court",
                            lotType = SpecialLotType.Court,
                            usableSize = cSize,
                            externalMargin = cSpec.externalMargin > 0.1f ? cSpec.externalMargin : 1.5f,
                            targetEntrances = Mathf.Max(1, cSpec.targetEntrances),
                            localSeed = urbanWorkingSeed,
                            visualSeed = urbanWorkingSeed + 17
                        };
                        _urbanPreviewInstance = CourtAssembler.AssembleCourt(courtLot, tempCfg, 0f, _urbanPreviewRoot.transform);
                        break;

                    case UrbanPreviewMode.CompletePlaza:
                        var pSpec = selectedPlazaProfile != null && selectedPlazaProfile.presets.Count > 0
                            ? selectedPlazaProfile.presets.FirstOrDefault(p => p.archetype == previewPlazaArchetype)
                            : default;
                        Vector2 pSize = pSpec.usableLength > 1f ? new Vector2(pSpec.usableLength, pSpec.usableWidth) : new Vector2(22f, 16f);
                        var plazaLot = new SpecialLotLayout
                        {
                            lotId = "Preview_Plaza",
                            lotType = SpecialLotType.Plaza,
                            plazaArchetype = previewPlazaArchetype,
                            usableSize = pSize,
                            externalMargin = 1.0f,
                            localSeed = urbanWorkingSeed,
                            visualSeed = urbanWorkingSeed + 31
                        };
                        _urbanPreviewInstance = PlazaAssembler.AssemblePlaza(plazaLot, tempCfg, 0f, _urbanPreviewRoot.transform);
                        break;

                    case UrbanPreviewMode.MixedBlock:
                        _urbanPreviewInstance = new GameObject("Preview_MixedBlock");
                        _urbanPreviewInstance.transform.SetParent(_urbanPreviewRoot.transform, false);
                        var mixedLot = new SpecialLotLayout
                        {
                            lotId = "Preview_MixedPlaza",
                            lotType = SpecialLotType.Plaza,
                            plazaArchetype = previewPlazaArchetype,
                            usableSize = new Vector2(20f, 14f),
                            externalMargin = 1.0f,
                            worldCenter = new Vector3(-8f, 0f, 0f),
                            localSeed = urbanWorkingSeed,
                            visualSeed = urbanWorkingSeed + 99
                        };
                        PlazaAssembler.AssemblePlaza(mixedLot, tempCfg, 0f, _urbanPreviewInstance.transform);
                        if (catalog != null)
                        {
                            var bLayout = ModularBuildingAssembler.CreateRecipeLayout(ModularBuildingRecipe.Shop, new Vector3(10f, 0f, 0f), Quaternion.identity, urbanWorkingSeed);
                            ModularBuildingAssembler.AssembleBuilding(bLayout, catalog, _urbanPreviewInstance.transform);
                        }
                        break;

                    case UrbanPreviewMode.CitySummary:
                        var summaryPlaza = new SpecialLotLayout
                        {
                            lotId = "Preview_CityCourt",
                            lotType = SpecialLotType.Court,
                            usableSize = new Vector2(18f, 10f),
                            externalMargin = 1.0f,
                            targetEntrances = 1,
                            localSeed = urbanWorkingSeed,
                            visualSeed = urbanWorkingSeed + 7
                        };
                        _urbanPreviewInstance = CourtAssembler.AssembleCourt(summaryPlaza, tempCfg, 0f, _urbanPreviewRoot.transform);
                        break;
                }
            }
            finally
            {
                if (createdTempCfg) UnityEngine.Object.DestroyImmediate(tempCfg);
            }

            if (_urbanPreviewInstance != null)
            {
                SetLayerRecursively(_urbanPreviewRoot, _urbanPreviewUtility.camera.gameObject.layer);
                _urbanPreviewUtility.AddSingleGO(_urbanPreviewRoot);
            }
            Repaint();
        }

        private void RenderUrbanPreviewViewport(Rect rect)
        {
            if (_urbanPreviewUtility == null || _urbanPreviewRoot == null || _urbanPreviewInstance == null)
            {
                InitUrbanPreviewUtility();
                RebuildUrbanPreviewObject();
            }
            if (_urbanPreviewUtility == null) return;

            _urbanPreviewUtility.camera.backgroundColor = urbanPreviewNightMode
                ? new Color(0.07f, 0.09f, 0.14f, 1f)
                : new Color(0.18f, 0.21f, 0.25f, 1f);

            _urbanPreviewUtility.BeginPreview(rect, GUIStyle.none);

            Quaternion camRot = Quaternion.Euler(_uCamPitch, _uCamYaw, 0f);
            Vector3 camPos = _uCamTarget - (camRot * Vector3.forward * _uCamDist);
            _urbanPreviewUtility.camera.transform.position = camPos;
            _urbanPreviewUtility.camera.transform.rotation = camRot;

            _urbanPreviewUtility.lights[0].intensity = urbanPreviewNightMode ? 0.45f : 1.35f;
            _urbanPreviewUtility.lights[0].color = urbanPreviewNightMode ? new Color(0.65f, 0.78f, 1f) : Color.white;
            _urbanPreviewUtility.lights[0].transform.rotation = Quaternion.Euler(50f, 40f, 0f);
            _urbanPreviewUtility.lights[1].intensity = urbanPreviewNightMode ? 0.35f : 0.6f;

            _urbanPreviewUtility.Render(true);
            Texture tex = _urbanPreviewUtility.EndPreview();
            if (tex != null) GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, false);

            DrawPreviewGizmoOverlay(rect);
        }

        private void DrawPreviewGizmoOverlay(Rect rect)
        {
            if (_urbanPreviewUtility == null || _urbanPreviewInstance == null) return;
            Camera cam = _urbanPreviewUtility.camera;

            GUI.BeginClip(rect);
            Handles.BeginGUI();

            Vector2 ProjectPoint(Vector3 worldPos)
            {
                Vector3 vp = cam.WorldToViewportPoint(worldPos);
                if (vp.z <= 0f) return new Vector2(-9999f, -9999f);
                return new Vector2(vp.x * rect.width, (1f - vp.y) * rect.height);
            }

            if (urbanPreviewShowGrid)
            {
                Handles.color = new Color(1f, 1f, 1f, 0.12f);
                for (int g = -20; g <= 20; g += 2)
                {
                    Vector2 a = ProjectPoint(new Vector3(g, 0f, -20f));
                    Vector2 b = ProjectPoint(new Vector3(g, 0f, 20f));
                    if (a.x > -500 && b.x > -500) Handles.DrawLine(a, b);
                    Vector2 c = ProjectPoint(new Vector3(-20f, 0f, g));
                    Vector2 d = ProjectPoint(new Vector3(20f, 0f, g));
                    if (c.x > -500 && d.x > -500) Handles.DrawLine(c, d);
                }
            }

            if (gizmoBounds && UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(_urbanPreviewInstance.transform, _urbanPreviewInstance, out Bounds localB))
            {
                Handles.color = new Color(0.25f, 0.90f, 1.0f, 0.85f);
                DrawWireBox2D(localB.center, localB.size, ProjectPoint);
            }

            if (gizmoColliders)
            {
                Handles.color = new Color(0.25f, 1.0f, 0.35f, 0.85f);
                Collider[] cols = _urbanPreviewInstance.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] == null) continue;
                    DrawWireBox2D(cols[i].bounds.center, cols[i].bounds.size, ProjectPoint);
                }
            }

            if (gizmoAnchors)
            {
                Handles.color = new Color(1.0f, 0.78f, 0.18f, 0.95f);
                Transform[] tfs = _urbanPreviewInstance.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < tfs.Length; i++)
                {
                    if (tfs[i].parent == null || tfs[i].parent.name != "Anchors") continue;
                    Vector2 sp = ProjectPoint(tfs[i].position);
                    if (sp.x > 0 && sp.x < rect.width && sp.y > 0 && sp.y < rect.height)
                    {
                        Handles.DrawSolidDisc(sp, Vector3.forward, 4f);
                        GUI.Label(new Rect(sp.x + 6f, sp.y - 8f, 130f, 18f), tfs[i].name, EditorStyles.whiteMiniLabel);
                    }
                }
            }

            if (gizmoWalkways && gizmoFootprintClearance)
            {
                Handles.color = new Color(0.95f, 0.45f, 0.85f, 0.65f);
                if (urbanPreviewMode == UrbanPreviewMode.IndividualProp && previewPropTarget != null)
                {
                    Vector2 fp = previewPropTarget.footprintSize + Vector2.one * (previewPropTarget.clearanceMargin * 2f);
                    DrawWireBox2D(Vector3.zero, new Vector3(fp.x, 0.1f, fp.y), ProjectPoint);
                }
            }

            Handles.EndGUI();
            GUI.EndClip();

            Rect legend = new Rect(rect.x + 8, rect.y + 8, 380, 20);
            EditorGUI.DrawRect(legend, new Color(0.06f, 0.08f, 0.11f, 0.78f));
            GUI.Label(legend, " Bounds=Ciano | Colliders=Verde | Anchors=Âmbar | Clearance=Magenta", EditorStyles.miniLabel);
        }

        private static void DrawWireBox2D(Vector3 center, Vector3 size, Func<Vector3, Vector2> proj)
        {
            Vector3 he = size * 0.5f;
            Vector3[] pts =
            {
                center + new Vector3(-he.x, -he.y, -he.z),
                center + new Vector3( he.x, -he.y, -he.z),
                center + new Vector3( he.x, -he.y,  he.z),
                center + new Vector3(-he.x, -he.y,  he.z),
                center + new Vector3(-he.x,  he.y, -he.z),
                center + new Vector3( he.x,  he.y, -he.z),
                center + new Vector3( he.x,  he.y,  he.z),
                center + new Vector3(-he.x,  he.y,  he.z),
            };
            Vector2[] sp = new Vector2[8];
            for (int i = 0; i < 8; i++)
            {
                sp[i] = proj(pts[i]);
                if (sp[i].x < -500f) return;
            }
            for (int i = 0; i < 4; i++)
            {
                Handles.DrawLine(sp[i], sp[(i + 1) % 4]);
                Handles.DrawLine(sp[i + 4], sp[((i + 1) % 4) + 4]);
                Handles.DrawLine(sp[i], sp[i + 4]);
            }
        }

        private void HandleUrbanViewportInput(Rect rect)
        {
            int cid = GUIUtility.GetControlID(FocusType.Passive);
            Event evt = Event.current;
            switch (evt.GetTypeForControl(cid))
            {
                case EventType.MouseDown:
                    if (rect.Contains(evt.mousePosition))
                    {
                        GUIUtility.hotControl = cid;
                        _uPanning = (evt.button == 2) || (evt.button == 0 && evt.shift);
                        _uOrbiting = !_uPanning && (evt.button == 0 || evt.button == 1);
                        evt.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == cid)
                    {
                        if (_uPanning)
                        {
                            Quaternion rot = Quaternion.Euler(_uCamPitch, _uCamYaw, 0f);
                            _uCamTarget -= ((rot * Vector3.right) * evt.delta.x - (rot * Vector3.up) * evt.delta.y) * (_uCamDist * 0.0025f);
                        }
                        else if (_uOrbiting)
                        {
                            _uCamYaw += evt.delta.x * 0.6f;
                            _uCamPitch = Mathf.Clamp(_uCamPitch + evt.delta.y * 0.6f, -80f, 89f);
                        }
                        Repaint();
                        evt.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == cid) { GUIUtility.hotControl = 0; _uOrbiting = _uPanning = false; evt.Use(); }
                    break;
                case EventType.ScrollWheel:
                    if (rect.Contains(evt.mousePosition))
                    {
                        _uCamDist = Mathf.Clamp(_uCamDist + evt.delta.y * 0.65f, 1.5f, 90f);
                        Repaint();
                        evt.Use();
                    }
                    break;
            }
        }

        private string BuildLiveSceneSummary()
        {
            CityGenerator gen = FindFirstObjectByType<CityGenerator>();
            if (gen == null) return "Nenhum CityGenerator na cena aberta.";
            if (gen.CityData == null) return $"CityGenerator presente (Config: {(gen.config != null ? gen.config.name : "Nulo")}). Cidade limpa.";
            int lotCount = gen.CityData.specialLots != null ? gen.CityData.specialLots.Count : 0;
            string hashHex = gen.LastManifest != null ? gen.LastManifest.manifestHashHex : "Pendente";
            return $"Seed: {gen.CurrentSeed} | Config: {(gen.config != null ? gen.config.name : "Nulo")}\n" +
                   $"Quadras/Blocos: {gen.CityData.blocks.Count} | Lotes Especiais: {lotCount} | Entregas: {gen.CityData.DeliveryPointCount}\n" +
                   $"Expansão Urbana: {(CityGenerator.IsUrbanExpansionEnabled(gen.config) ? "ATIVA" : "DESLIGADA (Legado)")}\n" +
                   $"Manifesto Hash: 0x{hashHex}";
        }

        private static ValueDropdownList<CityConfig> GetAllCityConfigs() => FindAssetsDropdown<CityConfig>();
        private static ValueDropdownList<UrbanPropCatalog> GetAllUrbanCatalogs() => FindAssetsDropdown<UrbanPropCatalog>();
        private static ValueDropdownList<CourtProfile> GetAllCourtProfiles() => FindAssetsDropdown<CourtProfile>();
        private static ValueDropdownList<PlazaProfile> GetAllPlazaProfiles() => FindAssetsDropdown<PlazaProfile>();
        private static ValueDropdownList<UrbanPropProfile> GetAllPropProfiles() => FindAssetsDropdown<UrbanPropProfile>();

        private ValueDropdownList<UrbanPropDefinition> GetFilteredUrbanProps()
        {
            var list = new ValueDropdownList<UrbanPropDefinition>();
            var defs = urbanCatalog != null && urbanCatalog.definitions != null && urbanCatalog.definitions.Count > 0
                ? urbanCatalog.definitions
                : FindAssetsList<UrbanPropDefinition>();

            foreach (var d in defs)
            {
                if (d == null) continue;
                if (filterByCategory && d.category != categoryFilter) continue;
                list.Add($"{d.propId} — {d.displayName}", d);
            }
            return list;
        }

        private static ValueDropdownList<T> FindAssetsDropdown<T>() where T : ScriptableObject
        {
            var list = new ValueDropdownList<T>();
            foreach (var a in FindAssetsList<T>())
            {
                list.Add(a.name, a);
            }
            return list;
        }

        private static List<T> FindAssetsList<T>() where T : ScriptableObject
        {
            string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
            var items = new List<T>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                T obj = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (obj != null) items.Add(obj);
            }
            items.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
            return items;
        }

        private static T CreateOrDuplicateUrbanAsset<T>(T source, string baseName) where T : ScriptableObject
        {
            if (!AssetDatabase.IsValidFolder(UrbanAssetImporter.DataRoot)) return null;
            T instance = source != null ? UnityEngine.Object.Instantiate(source) : ScriptableObject.CreateInstance<T>();
            string path = AssetDatabase.GenerateUniqueAssetPath($"{UrbanAssetImporter.DataRoot}/{baseName}.asset");
            AssetDatabase.CreateAsset(instance, path);
            AssetDatabase.SaveAssets();
            return instance;
        }

        private static bool TrySafeDeleteAsset(UnityEngine.Object asset)
        {
            if (asset == null) return false;
            string path = AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal)) return false;

            var refs = new List<string>();
            string[] all = AssetDatabase.FindAssets("t:ScriptableObject t:SceneAsset t:Prefab");
            for (int i = 0; i < all.Length; i++)
            {
                string candidate = AssetDatabase.GUIDToAssetPath(all[i]);
                if (candidate == path) continue;
                if (AssetDatabase.GetDependencies(candidate, false).Contains(path)) refs.Add(candidate);
            }

            if (refs.Count > 0)
            {
                EditorUtility.DisplayDialog(
                    "Exclusão Bloqueada por Dependência",
                    "Este asset está referenciado por:\n- " + string.Join("\n- ", refs.Take(8)) + "\n\nUse 'Desabilitar' ou remova as referências antes de excluir.",
                    "OK");
                return false;
            }

            if (!EditorUtility.DisplayDialog("Excluir Asset?", $"Mover '{path}' para a lixeira?", "Excluir", "Cancelar"))
                return false;

            return AssetDatabase.MoveAssetToTrash(path);
        }

        private static List<BlockInfo> BuildSyntheticAuditBlocks(int seed, CityConfig cfg)
        {
            var blocks = new List<BlockInfo>();
            int cols = Mathf.Clamp(cfg.gridWidth, 2, 6);
            int rows = Mathf.Clamp(cfg.gridHeight, 2, 6);
            float step = Mathf.Max(36f, cfg.maxStreetBranchLength * 0.85f);
            float bw = step - cfg.streetWidth - cfg.sidewalkWidth * 2f;
            var rng = new System.Random(seed);

            for (int x = 0; x < cols; x++)
            {
                for (int z = 0; z < rows; z++)
                {
                    float cx = (x - (cols - 1) * 0.5f) * step;
                    float cz = (z - (rows - 1) * 0.5f) * step;
                    float w = bw + (float)(rng.NextDouble() - 0.5d) * 4f;
                    float d = bw + (float)(rng.NextDouble() - 0.5d) * 4f;
                    float hw = w * 0.5f;
                    float hd = d * 0.5f;

                    Vector3[] poly =
                    {
                        new Vector3(cx - hw, 0f, cz - hd),
                        new Vector3(cx + hw, 0f, cz - hd),
                        new Vector3(cx + hw, 0f, cz + hd),
                        new Vector3(cx - hw, 0f, cz + hd)
                    };
                    float maxDist = Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cz));
                    ZoneType zone = maxDist <= cfg.maxStreetBranchLength * 0.6f ? ZoneType.Commercial
                        : maxDist <= cfg.maxStreetBranchLength * 1.5f ? ZoneType.Residential : ZoneType.Industrial;

                    blocks.Add(new BlockInfo
                    {
                        worldCenter = new Vector3(cx, 0f, cz),
                        size = new Vector3(w, 0f, d),
                        zoneType = zone,
                        polygon = poly,
                        area = w * d,
                        deliveryPointIndices = new List<int>()
                    });
                }
            }
            return blocks;
        }
    }
}
