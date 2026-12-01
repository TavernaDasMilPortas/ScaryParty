using System;
using System.Collections.Generic;
using System.Linq;
using Sirenix.OdinInspector;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;
using ScaryParty.City.Structures;
using ScaryParty.City.UrbanProps;
namespace ScaryParty.City.Editor.Modular
{
    public partial class ModularCityPreviewWindow
    {
        [TabGroup("Tabs", "Estruturas"), OnInspectorGUI] private void DrawStructureStudio()
        {
            EditorGUILayout.HelpBox("Preset: origem na frente (+Z), fundo em -Z. Ajustes ficam em rascunho até Salvar. Peças são compartilhadas: salvar uma peça atualiza todos os presets que a usam.", MessageType.Info);
            if (GUILayout.Button("Criar/abrir catálogo inicial (preserva ajustes existentes)")) _structures = CityStructureAuthoring.Seed();
            if (GUILayout.Button("Aplicar reformulação das estruturas (vitrines, toldos, bilheteria, props repetíveis)", GUILayout.Height(26)) &&
                EditorUtility.DisplayDialog("Aplicar reformulação", "Atualizar os 9 presets e props do catálogo (prédios adaptáveis com vitrine/toldo, bilheteria na parede lisa com cor do prédio, props repetíveis, estacionamento com placeholders e parquinho/carrinho desligados)?", "Aplicar", "Cancelar"))
            {
                RunStructureAction(() =>
                {
                    _structures = CityStructureAuthoring.ApplyReformulatedStructures();
                    if (_structureSource != null) SelectStructure(_structureSource, true);
                }, popupOnError: true, successMessage: "Reformulação das estruturas aplicada com sucesso.");
            }
            _structures = (CityStructureCatalog)EditorGUILayout.ObjectField("Catálogo", _structures, typeof(CityStructureCatalog), false);
            if (_structures != null)
            {
                using (var so = new SerializedObject(_structures))
                { so.Update(); EditorGUILayout.PropertyField(so.FindProperty("dynamicNetworkPrefab")); EditorGUILayout.PropertyField(so.FindProperty("allowPlaceholders")); EditorGUILayout.PropertyField(so.FindProperty("parcelProbability")); EditorGUILayout.PropertyField(so.FindProperty("props"), true); if (so.ApplyModifiedProperties()) EditorUtility.SetDirty(_structures); }
                if (GUILayout.Button("Vincular catálogo ao CityConfig selecionado") && activeConfig != null)
                { Undo.RecordObject(activeConfig, "Vincular estruturas"); activeConfig.structureCatalog = _structures; EditorUtility.SetDirty(activeConfig); AssetDatabase.SaveAssets(); }
                var options = _structures.presets.Where(p => p != null).ToArray();
                if (options.Length > 0)
                {
                    int current = Array.IndexOf(options, _structureSource);
                    int next = EditorGUILayout.Popup("Preset", current, options.Select(p => p.displayName).ToArray());
                    if (next >= 0 && next < options.Length && options[next] != _structureSource) SelectStructure(options[next]);
                }
                if (GUILayout.Button("Novo preset"))
                {
                    string path = EditorUtility.SaveFilePanelInProject("Novo preset", "structure", "asset", "Salvar preset");
                    if (!string.IsNullOrEmpty(path))
                    { var p = CreateInstance<CityStructurePreset>(); p.id = Guid.NewGuid().ToString("N"); p.displayName = "Nova estrutura"; AssetDatabase.CreateAsset(p, path); _structures.presets.Add(p); EditorUtility.SetDirty(_structures); SelectStructure(p); }
                }
            }
            if (_structureDraft == null) return;
            EditorGUILayout.Space(8);
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("GERAÇÃO DO PRESET SELECIONADO", EditorStyles.boldLabel);
            _structureDraft.generate = EditorGUILayout.ToggleLeft("Gerar esta estrutura na cidade", _structureDraft.generate);
            EditorGUILayout.LabelField(_structureDraft.generate ? "Ativo: disponível para substituir lotes elegíveis após salvar." : "Inativo: só aparece na prévia; não participa da geração.", EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("Salvar este preset", GUILayout.Height(30))) RunStructureAction(SaveStructurePreset);
            EditorGUILayout.EndVertical();
            using (var so = new SerializedObject(_structureDraft))
            {
                so.Update(); var it = so.GetIterator(); bool first = true;
                while (it.NextVisible(first)) { first = false; if (it.name == "m_Script" || it.name == "generate") continue; EditorGUILayout.PropertyField(it, true); }
                so.ApplyModifiedProperties();
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Salvar preset")) RunStructureAction(SaveStructurePreset);
            if (GUILayout.Button("Descartar rascunho")) SelectStructure(_structureSource, true);
            if (GUILayout.Button("Atualizar prévia")) RunStructureAction(RebuildStructurePreview);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Abrir peça da composição", EditorStyles.boldLabel);
            foreach (var part in _structureDraft.parts)
                if (part != null && part.piece != null && GUILayout.Button(part.id + " — " + part.piece.name)) SelectPiece(part.piece);
            var piece = (CityPiece)EditorGUILayout.ObjectField("Editar peça compartilhada", _pieceSource, typeof(CityPiece), false);
            if (piece != _pieceSource) SelectPiece(piece);
            if (GUILayout.Button("Nova peça nesta composição"))
            {
                string path=EditorUtility.SaveFilePanelInProject("Nova peça","piece","asset","Salvar definição de peça");
                if(!string.IsNullOrEmpty(path))
                {
                    var newPiece=CreateInstance<CityPiece>(); newPiece.id=Guid.NewGuid().ToString("N");
                    AssetDatabase.CreateAsset(newPiece,path);
                    Undo.RecordObject(_structureDraft,"Adicionar peça");
                    _structureDraft.parts.Add(new CityStructurePart { id="part_"+newPiece.id.Substring(0,8),piece=newPiece,position=new Vector3(0,0,-1) });
                    SelectPiece(newPiece);
                }
            }
            if (_pieceDraft != null) DrawStructurePiece();
            if (!string.IsNullOrEmpty(_structureStatus)) EditorGUILayout.HelpBox(_structureStatus, _structureStatusIsError ? MessageType.Error : MessageType.Info);
            _showReference = EditorGUILayout.ToggleLeft("Mostrar volumes de referência e pessoa de 1,80 m", _showReference);
            _showCollision = EditorGUILayout.ToggleLeft("Mostrar colisores e anchors", _showCollision);
            _showLabels = EditorGUILayout.ToggleLeft("Mostrar nomes dos objetos na prévia 3D", _showLabels);
            if (_structureDraft.adaptToLot)
            {
                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.LabelField("Simulação de lote no preview (tamanhos/andares variados)", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                using (new EditorGUILayout.HorizontalScope())
                {
                    _previewLotWidth = EditorGUILayout.IntSlider("Largura (m)", Mathf.Max(Mathf.RoundToInt(_structureDraft.lotSize.x), _previewLotWidth), Mathf.Max(6, Mathf.RoundToInt(_structureDraft.lotSize.x)), 16);
                    _previewLotWidth = (_previewLotWidth / 2) * 2;
                    _previewLotDepth = EditorGUILayout.IntSlider("Prof. (m)", Mathf.Max(Mathf.RoundToInt(_structureDraft.lotSize.y), _previewLotDepth), Mathf.Max(6, Mathf.RoundToInt(_structureDraft.lotSize.y)), 16);
                    _previewLotDepth = (_previewLotDepth / 2) * 2;
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    int minF = Mathf.Clamp(_structureDraft.minFloors, 1, 10);
                    int maxF = Mathf.Clamp(Mathf.Max(minF, _structureDraft.maxFloors), minF, 10);
                    _previewFloors = EditorGUILayout.IntSlider("Andares", Mathf.Clamp(_previewFloors, minF, maxF), minF, maxF);
                    _previewSeed = EditorGUILayout.IntField("Seed", _previewSeed, GUILayout.Width(130));
                    if (GUILayout.Button("Nova seed", GUILayout.Width(80))) { _previewSeed = UnityEngine.Random.Range(1, 99999); }
                }
                if (EditorGUI.EndChangeCheck()) RunStructureAction(RebuildStructurePreview);
                EditorGUILayout.EndVertical();
            }
            if (_incomingPreviewActive) RunStructureAction(RebuildStructurePreview);
            DrawStructureViewport(GUILayoutUtility.GetRect(100, 380, GUILayout.ExpandWidth(true)));
        }
        void SaveStructurePreset()
        {
            if (_pieceDraft != null && EditorJsonUtility.ToJson(_pieceDraft) != _pieceBaseline) throw new Exception("Salve ou descarte os ajustes da peça antes de salvar o preset.");
            if (!_structureDraft.Validate(_structures == null || _structures.allowPlaceholders, out var reason, _structureDraft.generate)) throw new Exception(reason);
            if (_structureDraft.generate) { RebuildStructurePreview(); ValidateStructureEnvelope(); }
            Undo.RecordObject(_structureSource, "Salvar preset");
            string assetName = _structureSource.name;
            EditorUtility.CopySerialized(_structureDraft, _structureSource);
            _structureSource.name = assetName; _structureSource.hideFlags = HideFlags.None;
            EditorUtility.SetDirty(_structureSource); AssetDatabase.SaveAssets();
            _structureBaseline = EditorJsonUtility.ToJson(_structureDraft);
        }
        private CityStructureCatalog _structures;
        private CityStructurePreset _structureSource, _structureDraft;
        private CityPiece _pieceSource, _pieceDraft;
        private PreviewRenderUtility _structurePreview;
        private GameObject _structureObject;
        private string _structureStatus, _structureBaseline, _pieceBaseline;
        private bool _structureStatusIsError;
        private bool _showReference = true, _showCollision = true, _showLabels = true;
        private float _structureYaw = 35, _structurePitch = 25, _structureZoom = 1.4f;
        private int _previewLotWidth = 8, _previewLotDepth = 10, _previewFloors = 2, _previewSeed = 12345;
        void SelectStructure(CityStructurePreset p, bool discard = false)
        {
            if (!discard && _structureDraft != null && EditorJsonUtility.ToJson(_structureDraft) != _structureBaseline && !EditorUtility.DisplayDialog("Rascunho de preset", "Descartar os ajustes não salvos deste preset?", "Descartar", "Continuar editando")) return;
            if (_structureDraft != null) DestroyImmediate(_structureDraft);
            _structureSource = p; _structureDraft = p != null ? Instantiate(p) : null;
            if (_structureDraft != null)
            {
                _structureDraft.name = p.name;
                _structureDraft.hideFlags = HideFlags.HideAndDontSave;
                _structureBaseline = EditorJsonUtility.ToJson(_structureDraft);
                RunStructureAction(RebuildStructurePreview);
            }
            else
            {
                CleanupStructurePreview(false);
            }
        }
        void SelectPiece(CityPiece p, bool discard = false)
        {
            if (!discard && _pieceDraft != null && EditorJsonUtility.ToJson(_pieceDraft) != _pieceBaseline && !EditorUtility.DisplayDialog("Rascunho de peça", "Descartar os ajustes não salvos desta peça?", "Descartar", "Continuar editando")) return;
            if (_pieceDraft != null) DestroyImmediate(_pieceDraft);
            _pieceSource = p; _pieceDraft = p != null ? Instantiate(p) : null;
            if (_pieceDraft != null) { _pieceDraft.name=p.name; _pieceDraft.hideFlags = HideFlags.HideAndDontSave; _pieceBaseline=EditorJsonUtility.ToJson(_pieceDraft); }
        }
        void RunStructureAction(Action action, bool popupOnError = false, string successMessage = "Concluído. Confira a prévia e a auditoria de geração.")
        {
            try
            {
                action();
                _structureStatusIsError = false;
                _structureStatus = successMessage;
            }
            catch (Exception e)
            {
                _structureStatusIsError = true;
                _structureStatus = e.Message;
                Debug.LogWarning("[City Builder] " + e.Message);
                if (popupOnError)
                {
                    EditorUtility.DisplayDialog("Não foi possível salvar", e.Message, "OK");
                }
            }
        }
        void DrawStructurePiece(bool incoming = false)
        {
            GUI.enabled = true;
            EditorGUILayout.LabelField("Peça — ajustes compartilhados", EditorStyles.boldLabel);
            if (incoming)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 nextRotation = EditorGUILayout.Vector3Field("Rotation", _pieceDraft.rotation);
                float nextScale = Mathf.Max(0.0001f, EditorGUILayout.FloatField("Scale", _pieceDraft.scale));
                Vector3 nextOffset = EditorGUILayout.Vector3Field("Offset", _pieceDraft.offset);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(_pieceDraft, "Ajustar transform da peça");
                    _pieceDraft.rotation = nextRotation;
                    _pieceDraft.scale = nextScale;
                    _pieceDraft.offset = nextOffset;
                    _incomingPreviewKey = null;
                }

                DrawPieceMeshSelector(true);

                GUI.enabled = true;
                using (var so = new SerializedObject(_pieceDraft))
                {
                    so.Update();
                    var materialsProp = so.FindProperty("materials");
                    if (materialsProp != null) EditorGUILayout.PropertyField(materialsProp, true);
                    if (so.ApplyModifiedProperties()) _incomingPreviewKey = null;
                }
                GUI.enabled = true;
            }
            else
            {
                using (var so = new SerializedObject(_pieceDraft))
                {
                    so.Update(); var it = so.GetIterator(); bool first = true;
                    while (it.NextVisible(first)) { first = false; if (it.name == "m_Script") continue; EditorGUILayout.PropertyField(it, true); }
                    so.ApplyModifiedProperties();
                }
                GUI.enabled = true;
                DrawPieceMeshSelector(false);
            }

            GUI.enabled = true;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Encaixar")) RunStructureAction(() => CityStructureAuthoring.Fit(_pieceDraft, -1));
            if (GUILayout.Button("Largura")) RunStructureAction(() => CityStructureAuthoring.Fit(_pieceDraft, 0));
            if (GUILayout.Button("Altura")) RunStructureAction(() => CityStructureAuthoring.Fit(_pieceDraft, 1));
            if (GUILayout.Button("Profundidade")) RunStructureAction(() => CityStructureAuthoring.Fit(_pieceDraft, 2));
            if (GUILayout.Button("Girar Y 90°")) { Undo.RecordObject(_pieceDraft, "Girar peça"); _pieceDraft.rotation.y += 90; }
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("Remapear slots após trocar o modelo")) RunStructureAction(() => { Undo.RecordObject(_pieceDraft, "Remapear slots"); _pieceDraft.materials.Clear(); CityStructureAuthoring.ScanSlots(_pieceDraft); });
            if (GUILayout.Button("Mapear slots de materiais")) RunStructureAction(() => CityStructureAuthoring.ScanSlots(_pieceDraft));
            if (GUILayout.Button("Converter materiais pelo preset ativo")) RunStructureAction(() => CityStructureAuthoring.ConvertMaterials(_pieceDraft));
            if (GUILayout.Button("Criar cópias base editáveis dos materiais")) RunStructureAction(() =>
            {
                CityStructureAuthoring.ScanSlots(_pieceDraft); CityStructureAuthoring.Folder(CityStructureAuthoring.Root + "/Materials");
                string id = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(_pieceSource)).Substring(0, 10);
                for (int i = 0; i < _pieceDraft.materials.Count; i++)
                { var b = _pieceDraft.materials[i]; if (b.source == null) continue; AssetDatabase.TryGetGUIDAndLocalFileIdentifier(b.source, out string sourceGuid, out long sourceLocalId); string key = Hash128.Compute(sourceGuid + ":" + sourceLocalId + ":" + b.rendererPath + ":" + b.slot).ToString().Substring(0, 12); string path = CityStructureAuthoring.Root + "/Materials/" + id + "_" + (incoming ? key : i.ToString()) + ".mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(path); if (mat == null) { mat = new Material(b.source); AssetDatabase.CreateAsset(mat, path); } b.material = mat; }
                AssetDatabase.SaveAssets();
            });
            if (incoming)
            {
                DrawIncomingMaterialColors();
                GUI.enabled = true;
                if (GUILayout.Button("Atualizar prévia dos ajustes")) RunStructureAction(RebuildIncomingPreview);
                if (GUILayout.Button("Descartar ajustes da peça")) { SelectPiece(_pieceSource, true); _incomingPreviewKey = null; }
            }
            else
            {
                if (GUILayout.Button("Salvar peça e reconstruir prefab")) RunStructureAction(() => { CityStructureAuthoring.SavePiece(_pieceSource, _pieceDraft, allowExceedBounds: true); _pieceBaseline=EditorJsonUtility.ToJson(_pieceDraft); RebuildStructurePreview(); }, popupOnError: true, successMessage: "Peça salva e prefab reconstruído.");
                if (GUILayout.Button("Prévia dos ajustes sem salvar")) RunStructureAction(RebuildStructurePreview);
                if (GUILayout.Button("Descartar ajustes da peça")) SelectPiece(_pieceSource, true);
            }
        }

        void DrawPieceMeshSelector(bool incoming)
        {
            GUI.enabled = true;
            GameObject meshSource = _pieceDraft.source != null ? _pieceDraft.source : (incoming ? _incomingModel : null);
            if (meshSource == null) return;

            var entries = CollectValidMeshEntries(meshSource);
            if (entries.Count == 0) return;

            bool isUnstagedCandidate = _pieceDraft.source == null;
            bool allSelected = isUnstagedCandidate || _pieceDraft.rendererPaths.Count == 0;
            int activeCount = allSelected
                ? entries.Count
                : entries.Count(e => _pieceDraft.rendererPaths.Contains(e.path));

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField($"Meshes selecionadas ({activeCount}/{entries.Count} ativas — vazio = todas)", EditorStyles.boldLabel);
            if (isUnstagedCandidate)
            {
                EditorGUILayout.HelpBox("Placeholder em revisão: ao marcar, desmarcar ou isolar uma mesh abaixo, o modelo candidato será vinculado no rascunho automaticamente.", MessageType.Info);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Todas", GUILayout.Width(68)))
                {
                    ApplyMeshSelectionChange(incoming, isUnstagedCandidate, entries, () => _pieceDraft.rendererPaths.Clear());
                }
                using (new EditorGUI.DisabledScope(allSelected || activeCount == 0 || activeCount >= entries.Count))
                {
                    if (GUILayout.Button("Inverter", GUILayout.Width(72)))
                    {
                        ApplyMeshSelectionChange(incoming, isUnstagedCandidate, entries, () =>
                        {
                            var nextPaths = entries
                                .Where(e => !_pieceDraft.rendererPaths.Contains(e.path))
                                .Select(e => e.path)
                                .ToList();
                            _pieceDraft.rendererPaths.Clear();
                            if (nextPaths.Count > 0 && nextPaths.Count < entries.Count)
                                _pieceDraft.rendererPaths.AddRange(nextPaths);
                        });
                    }
                }
                _autoFitOnMeshChange = EditorGUILayout.ToggleLeft("Auto-encaixar ao mudar meshes", _autoFitOnMeshChange);
            }

            foreach (var entry in entries)
            {
                bool included = allSelected || _pieceDraft.rendererPaths.Contains(entry.path);
                string label = (string.IsNullOrEmpty(entry.path) ? "(raiz)" : entry.path) + $"  [{entry.size.x:F2}×{entry.size.y:F2}×{entry.size.z:F2} m]";
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool next = EditorGUILayout.ToggleLeft(label, included);
                    if (next != included)
                    {
                        ApplyMeshSelectionChange(incoming, isUnstagedCandidate, entries, () =>
                        {
                            if (next)
                            {
                                if (_pieceDraft.rendererPaths.Count > 0 && !_pieceDraft.rendererPaths.Contains(entry.path))
                                    _pieceDraft.rendererPaths.Add(entry.path);
                                if (_pieceDraft.rendererPaths.Count >= entries.Count)
                                    _pieceDraft.rendererPaths.Clear();
                            }
                            else
                            {
                                if (entries.Count <= 1)
                                {
                                    _structureStatus = "O modelo possui apenas 1 mesh; mantenha-a selecionada.";
                                    return;
                                }
                                if (_pieceDraft.rendererPaths.Count == 0)
                                {
                                    foreach (var other in entries)
                                        if (other.path != entry.path) _pieceDraft.rendererPaths.Add(other.path);
                                }
                                else
                                {
                                    if (_pieceDraft.rendererPaths.Count <= 1)
                                    {
                                        _structureStatus = "Mantenha ao menos uma mesh selecionada.";
                                        return;
                                    }
                                    _pieceDraft.rendererPaths.Remove(entry.path);
                                }
                            }
                        });
                    }

                    if (entries.Count > 1 && GUILayout.Button("Só esta", GUILayout.Width(64)))
                    {
                        ApplyMeshSelectionChange(incoming, isUnstagedCandidate, entries, () =>
                        {
                            _pieceDraft.rendererPaths.Clear();
                            _pieceDraft.rendererPaths.Add(entry.path);
                        });
                    }
                }
            }
            EditorGUILayout.EndVertical();
        }

        private readonly struct MeshSelectorEntry
        {
            public readonly string path;
            public readonly Vector3 size;
            public MeshSelectorEntry(string path, Vector3 size) { this.path = path; this.size = size; }
        }

        private static List<MeshSelectorEntry> CollectValidMeshEntries(GameObject source)
        {
            var result = new List<MeshSelectorEntry>();
            if (source == null) return result;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                string path = CityPieceAssembler.Path(renderer.transform, source.transform);
                if (!seen.Add(path)) continue;
                Vector3 localSize = Vector3.Scale(filter.sharedMesh.bounds.size, renderer.transform.lossyScale);
                localSize = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
                result.Add(new MeshSelectorEntry(path, localSize));
            }
            return result;
        }

        private void ApplyMeshSelectionChange(bool incoming, bool isUnstagedCandidate, List<MeshSelectorEntry> entries, Action mutatePaths)
        {
            RunStructureAction(() =>
            {
                if (isUnstagedCandidate)
                {
                    if (!incoming || _incomingModel == null) return;
                    StageIncomingModel();
                }

                Undo.RecordObject(_pieceDraft, "Selecionar mesh");
                mutatePaths();

                if (_pieceDraft.source != null && _autoFitOnMeshChange)
                {
                    CityStructureAuthoring.Fit(_pieceDraft, -1);
                }
                if (_pieceDraft.source != null)
                {
                    CityStructureAuthoring.ScanSlots(_pieceDraft);
                }
                _incomingPreviewKey = null;
            });
        }
        void RebuildStructurePreview()
        {
            CleanupStructurePreview(false);
            _incomingPreviewActive = false;
            _incomingPreviewKey = null;
            if (_structureDraft == null) return;
            _structurePreview = new PreviewRenderUtility();
            var previewDraft = Instantiate(_structureDraft);
            var previewPieces = new System.Collections.Generic.List<CityPiece>();
            try
            {
                foreach (var part in previewDraft.parts)
                {
                    if (part == null || part.piece == null) continue;
                    var piece = Instantiate(part.piece == _pieceSource && _pieceDraft != null ? _pieceDraft : part.piece);
                    piece.available = true; if (piece.source == null) piece.artState = CityArtState.Placeholder;
                    previewPieces.Add(piece); part.piece = piece;
                }
                ScaryParty.City.Modular.BuildingLayout simulatedLayout = null;
                if (previewDraft.adaptToLot)
                {
                    int wMod = Mathf.Max(Mathf.FloorToInt(previewDraft.lotSize.x / 2f), Mathf.FloorToInt(_previewLotWidth / 2f));
                    int dMod = Mathf.Max(Mathf.FloorToInt(previewDraft.lotSize.y / 2f), Mathf.FloorToInt(_previewLotDepth / 2f));
                    int minF = Mathf.Clamp(previewDraft.minFloors, 1, 10);
                    int maxF = Mathf.Clamp(Mathf.Max(minF, previewDraft.maxFloors), minF, 10);
                    simulatedLayout = new ScaryParty.City.Modular.BuildingLayout
                    {
                        widthModules = wMod,
                        depthModules = dMod,
                        floorCount = Mathf.Clamp(_previewFloors, minF, maxF),
                        localSeed = _previewSeed,
                        buildingId = "preview"
                    };
                }
                _structureObject = CityStructureAssembler.Build(previewDraft, catalog, null, Vector3.zero, Quaternion.identity, _previewSeed, "preview", 0, true, simulatedLayout);
            }
            finally { foreach(var piece in previewPieces) DestroyImmediate(piece); DestroyImmediate(previewDraft); }
            // Preview never registers actors in gameplay: PreviewRenderUtility owns this root.
            _structurePreview.AddSingleGO(_structureObject);
            Repaint();
        }
        void ValidateStructureEnvelope()
        {
            if (_structureObject == null) return;
            foreach (var part in _structureDraft.parts)
            {
                var t = _structureObject.transform.Find(part.id); if (t == null) continue;
                if (!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(_structureObject.transform, t.gameObject, out var b)) continue;
                if (b.min.x < -_structureDraft.lotSize.x / 2 - .05f || b.max.x > _structureDraft.lotSize.x / 2 + .05f || b.min.z < -_structureDraft.lotSize.y - .05f || b.max.z > .05f)
                    throw new Exception("Peça fora do lote reservado: " + part.id + ". Ajuste offsets ou amplie o lote.");
            }
        }
        void DrawStructureViewport(Rect rect)
        {
            // PreviewRenderUtility and Handles share IMGUI state with the surrounding inspector.
            // Never let the viewport disable or tint subsequent edit/save controls.
            bool enabled = GUI.enabled;
            Color color = GUI.color, contentColor = GUI.contentColor, backgroundColor = GUI.backgroundColor;
            Matrix4x4 matrix = GUI.matrix;
            try { DrawStructureViewportCore(rect); }
            finally
            {
                GUI.enabled = enabled;
                GUI.color = color; GUI.contentColor = contentColor; GUI.backgroundColor = backgroundColor;
                GUI.matrix = matrix;
            }
        }
        void DrawStructureViewportCore(Rect rect)
        {
            if (_structurePreview == null || _structureObject == null) { EditorGUI.DrawRect(rect, new Color(.12f, .15f, .19f)); return; }
            if (rect.Contains(Event.current.mousePosition))
            {
                if (Event.current.type == EventType.MouseDrag) { _structureYaw += Event.current.delta.x; _structurePitch = Mathf.Clamp(_structurePitch + Event.current.delta.y, 5, 80); Event.current.Use(); Repaint(); }
                if (Event.current.type == EventType.ScrollWheel) { _structureZoom = Mathf.Clamp(_structureZoom + Event.current.delta.y * .05f, .6f, 4); Event.current.Use(); Repaint(); }
            }
            // Only render during Repaint. Layout and mouse events must remain available for IMGUI controls.
            if (Event.current.type != EventType.Repaint || rect.width <= 1f || rect.height <= 1f) return;
            if (!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(_structureObject.transform, _structureObject, out var bounds)) return;
            if (_incomingPreviewActive && _pieceDraft != null)
            {
                bounds.Encapsulate(new Bounds(Vector3.up * _pieceDraft.referenceSize.y * .5f, _pieceDraft.referenceSize));
            }
            var cam = _structurePreview.camera; cam.transform.rotation = Quaternion.Euler(_structurePitch, _structureYaw, 0);
            cam.transform.position = bounds.center - cam.transform.forward * Mathf.Max(3, bounds.size.magnitude * _structureZoom);
            cam.nearClipPlane = .01f; cam.farClipPlane = 2000;
            _structurePreview.lights[0].intensity = 1.2f; _structurePreview.lights[0].transform.rotation = Quaternion.Euler(45, 30, 0);
            Texture texture = null;
            _structurePreview.BeginPreview(rect, GUIStyle.none);
            try { _structurePreview.Render(true); }
            finally { texture = _structurePreview.EndPreview(); }
            if (texture != null) GUI.DrawTexture(rect, texture);
            DrawStructureOverlays(rect, cam);
            GUI.Label(new Rect(rect.x + 8, rect.y + 8, rect.width - 16, 25), "Arraste para orbitar • Scroll para zoom • " + bounds.size.ToString("F2") + " m");
        }
        void DrawStructureOverlays(Rect rect, Camera cam)
        {
            Vector3 Project(Vector3 world)
            { var p = cam.WorldToViewportPoint(world); return new Vector3(rect.x + p.x * rect.width, rect.yMax - p.y * rect.height, p.z); }
            void Line(Vector3 a, Vector3 b, Color color)
            {
                var pa = Project(a); var pb = Project(b);
                if (pa.z <= 0 || pb.z <= 0 || !rect.Contains(new Vector2(pa.x,pa.y)) || !rect.Contains(new Vector2(pb.x,pb.y))) return;
                Handles.color = color; Handles.DrawAAPolyLine(2, new Vector3(pa.x,pa.y), new Vector3(pb.x,pb.y));
            }
            void Box(Transform t, Vector3 center, Vector3 size, Color color)
            {
                var corners = new Vector3[8];
                for (int i=0;i<8;i++) corners[i]=t.TransformPoint(center + Vector3.Scale(size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                for(int i=0;i<8;i++) for(int axis=0;axis<3;axis++) if((i&(1<<axis))==0) Line(corners[i],corners[i|(1<<axis)],color);
            }
            void DrawBadge(Vector3 worldPos, string text, Color accent)
            {
                if (string.IsNullOrEmpty(text)) return;
                var p = Project(worldPos);
                if (p.z <= 0 || !rect.Contains(new Vector2(p.x, p.y))) return;
                var style = EditorStyles.whiteMiniLabel;
                var content = new GUIContent(text);
                Vector2 sz = style.CalcSize(content);
                float w = Mathf.Min(sz.x + 12f, rect.width - 12f);
                float h = sz.y + 4f;
                float x = Mathf.Clamp(p.x - w * 0.5f, rect.x + 4f, rect.xMax - w - 4f);
                float y = Mathf.Clamp(p.y - h - 4f, rect.y + 26f, rect.yMax - h - 4f);
                var bgRect = new Rect(x, y, w, h);
                EditorGUI.DrawRect(bgRect, new Color(0.06f, 0.08f, 0.11f, 0.82f));
                EditorGUI.DrawRect(new Rect(bgRect.x, bgRect.y, 3f, bgRect.height), accent);
                GUI.Label(new Rect(bgRect.x + 6f, bgRect.y + 1f, bgRect.width - 8f, bgRect.height), content, style);
            }
            Handles.BeginGUI();
            var oldColor = Handles.color;
            try
            {
                if (_showReference && _incomingPreviewActive && _pieceDraft != null)
                {
                    Box(_structureObject.transform, Vector3.up * _pieceDraft.referenceSize.y * .5f, _pieceDraft.referenceSize, new Color(1,.7f,.15f));
                }
                if (_showReference && !_incomingPreviewActive && _structureDraft != null)
                {
                    Vector2 previewLot = _structureDraft.adaptToLot
                        ? new Vector2(Mathf.Max(_structureDraft.lotSize.x, (_previewLotWidth / 2) * 2), Mathf.Max(_structureDraft.lotSize.y, (_previewLotDepth / 2) * 2))
                        : _structureDraft.lotSize;
                    Box(_structureObject.transform, new Vector3(0,.02f,-previewLot.y*.5f),new Vector3(previewLot.x,.04f,previewLot.y),Color.cyan);
                    foreach (var part in _structureDraft.parts)
                    {
                        if (part == null || part.piece == null) continue;
                        var piece = part.piece == _pieceSource && _pieceDraft != null ? _pieceDraft : part.piece;
                        for (int ci = 0; ci < _structureObject.transform.childCount; ci++)
                        {
                            var t = _structureObject.transform.GetChild(ci);
                            if (t.name != part.id && !t.name.StartsWith(part.id + "_", StringComparison.Ordinal)) continue;
                            Box(t,Vector3.up*piece.referenceSize.y*.5f,piece.referenceSize,new Color(1,.7f,.15f));
                        }
                    }
                    // A measuring silhouette outside the lot; never part of the exported prefab.
                    var foot = new Vector3(-previewLot.x*.5f-.6f,0,0);
                    Line(foot,foot+Vector3.up*1.8f,Color.white);
                    Line(foot+Vector3.up*1.3f-Vector3.right*.3f,foot+Vector3.up*1.3f+Vector3.right*.3f,Color.white);
                    Line(foot+Vector3.up*.8f,foot-Vector3.right*.2f,Color.white);
                    Line(foot+Vector3.up*.8f,foot+Vector3.right*.2f,Color.white);
                }
                if (_showLabels)
                {
                    if (!_incomingPreviewActive && _structureDraft != null)
                    {
                        foreach (var part in _structureDraft.parts)
                        {
                            if (part == null || part.piece == null) continue;
                            var piece = part.piece == _pieceSource && _pieceDraft != null ? _pieceDraft : part.piece;
                            bool isSelected = part.piece == _pieceSource;
                            for (int ci = 0; ci < _structureObject.transform.childCount; ci++)
                            {
                                var t = _structureObject.transform.GetChild(ci);
                                if (t.name != part.id && !t.name.StartsWith(part.id + "_", StringComparison.Ordinal)) continue;
                                Vector3 anchorPos = t.TransformPoint(Vector3.up * piece.referenceSize.y);
                                if (UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(_structureObject.transform, t.gameObject, out var partBounds))
                                {
                                    anchorPos = _structureObject.transform.TransformPoint(new Vector3(partBounds.center.x, partBounds.max.y, partBounds.center.z));
                                }
                                string label = $"{t.name} ({piece.name})";
                                DrawBadge(anchorPos, label, isSelected ? new Color(0.25f, 0.9f, 0.45f) : new Color(1f, 0.75f, 0.2f));
                            }
                        }
                    }
                    else if (_incomingPreviewActive && _pieceDraft != null)
                    {
                        var visual = _structureObject.transform.Find("Visual");
                        if (visual != null)
                        {
                            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                if (renderer == null) continue;
                                var rb = renderer.bounds;
                                Vector3 anchorPos = new Vector3(rb.center.x, rb.max.y, rb.center.z);
                                string name = renderer.gameObject.name;
                                DrawBadge(anchorPos, name, new Color(0.35f, 0.8f, 1f));
                            }
                        }
                    }
                }
                if (_showCollision)
                {
                    foreach(var collider in _structureObject.GetComponentsInChildren<BoxCollider>()) Box(collider.transform,collider.center,collider.size,Color.green);
                    foreach(var collider in _structureObject.GetComponentsInChildren<CapsuleCollider>()) Box(collider.transform,collider.center,new Vector3(collider.radius*2,collider.height,collider.radius*2),Color.green);
                    foreach(var t in _structureObject.GetComponentsInChildren<Transform>())
                    {
                        if(t.parent==null || t.parent.name!="Anchors")continue;
                        var p=Project(t.position); if(p.z<=0 || !rect.Contains(new Vector2(p.x,p.y)))continue;
                        Line(t.position-Vector3.right*.15f,t.position+Vector3.right*.15f,Color.magenta);
                        Line(t.position-Vector3.up*.15f,t.position+Vector3.up*.15f,Color.magenta);
                        GUI.Label(new Rect(p.x+4,p.y,160,20),t.name);
                    }
                }
            }
            finally { Handles.color=oldColor; Handles.EndGUI(); }
        }

        // Incoming art uses the same draft, authoring operations and viewport as Structures.
        private sealed class IncomingEntry
        {
            public readonly string id, model, note;
            public bool selected;
            public IncomingEntry(string id, string model, string note = "", bool manual = false)
            { this.id=id; this.model=model; this.note=note; selected=!manual; }
        }
        private readonly IncomingEntry[] _incomingEntries = {
            new IncomingEntry("bilheteria","bilheteria_cinema"), new IncomingEntry("mesas","mesa_padaria","Cadeira é uma peça complementar."),
            new IncomingEntry("caixote","caixas_mercado"), new IncomingEntry("caixa","pilha_de_caixas","Conferir colisão dinâmica."),
            new IncomingEntry("cone","cone"), new IncomingEntry("pneus","pneus_empilhados"), new IncomingEntry("vaso","vaso"),
            new IncomingEntry("relogio","relogio","Conferir altura na praça.",true),
            new IncomingEntry("antena","torre_radio","Conferir telhado e roofAnchor.",true),
            new IncomingEntry("poste","poste","Conferir anchor Wire a 5,7 m.",true)
        };
        const string IncomingRoot = "Assets/Piaaria/CityArt/Incoming/";
        private bool _incomingPreviewActive, _incomingBefore, _incomingShowBatch = true, _autoFitOnMeshChange = true;
        private string _incomingPreviewKey, _incomingReport;
        private GameObject _incomingModel;
        private CityPiece _incomingModelFor;

        static CityPiece IncomingPiece(IncomingEntry entry) =>
            AssetDatabase.LoadAssetAtPath<CityPiece>(CityStructureAuthoring.Root + "/p_" + entry.id + ".asset");
        static GameObject IncomingModel(IncomingEntry entry) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(IncomingRoot + entry.model + ".fbx");

        [TabGroup("Tabs", "Arte urbana"), OnInspectorGUI]
        private void DrawIncomingArt()
        {
            // This tab owns its editing controls. Odin may inherit a disabled GUI state
            // from another drawer; protect the local state without enabling other tabs.
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorGUILayout.HelpBox("Saia do Play Mode e aguarde a compilação/importação terminar para editar.", MessageType.Warning);
                return;
            }
            bool previousEnabled = GUI.enabled;
            GUIHelper.PushGUIEnabled(true);
            try
            {
                GUI.enabled = true;
                DrawIncomingArtControls();
            }
            finally
            {
                GUIHelper.PopGUIEnabled();
                GUI.enabled = previousEnabled;
            }
        }
        private void DrawIncomingArtControls()
        {
            EditorGUILayout.HelpBox("Importe, confira e aprove peças urbanas na mesma ferramenta. Dourado = volume original; verde = colisores; magenta = anchors. O encaixe preserva o contrato lógico e não ativa a geração.", MessageType.Info);
            if (Application.isPlaying) { EditorGUILayout.HelpBox("Saia do Play Mode para editar.", MessageType.Warning); return; }
            if (_structures == null && activeConfig != null) _structures = activeConfig.structureCatalog;
            if (_structures == null) _structures = AssetDatabase.LoadAssetAtPath<CityStructureCatalog>(CityStructureAuthoring.Root + "/structures.asset");
            if (_structures == null && GUILayout.Button("Criar/abrir catálogo inicial")) RunStructureAction(() => _structures = CityStructureAuthoring.Seed());
            if (_structures != null && activeConfig != null && activeConfig.structureCatalog != _structures && GUILayout.Button("Vincular catálogo ao CityConfig selecionado"))
            { Undo.RecordObject(activeConfig, "Vincular estruturas"); activeConfig.structureCatalog=_structures; EditorUtility.SetDirty(activeConfig); AssetDatabase.SaveAssets(); }
            _incomingShowBatch = EditorGUILayout.Foldout(_incomingShowBatch, "Modelos recebidos — seleção e processamento em lote", true);
            if (_incomingShowBatch)
            {
                foreach (var entry in _incomingEntries)
                {
                    var p = IncomingPiece(entry); var m = IncomingModel(entry);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        entry.selected=EditorGUILayout.Toggle(entry.selected,GUILayout.Width(18));
                        string state=p==null?"sem peça":p.source==null?"Placeholder":p.artState.ToString();
                        EditorGUILayout.LabelField(entry.id + " — " + state + (m==null?" | FBX ausente":""),GUILayout.ExpandWidth(true));
                        using(new EditorGUI.DisabledScope(p==null))
                            if(GUILayout.Button("Revisar",GUILayout.Width(72))) OpenIncomingPiece(p,m);
                    }
                    if (!string.IsNullOrEmpty(entry.note) && p != null && p == _pieceSource) EditorGUILayout.HelpBox(entry.note,MessageType.Warning);
                }
                using(new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Analisar selecionados")) RunIncomingBatch(false);
                    if (GUILayout.Button("Preparar selecionados (Adjusting)") && EditorUtility.DisplayDialog("Preparar arte","Gravar encaixes válidos apenas para peças sem modelo? A geração não será ativada.","Preparar","Cancelar")) RunIncomingBatch(true);
                }
                if(!string.IsNullOrEmpty(_incomingReport)) EditorGUILayout.HelpBox(_incomingReport,MessageType.Info);
            }
            var target=(CityPiece)EditorGUILayout.ObjectField("Peça de destino",_pieceSource,typeof(CityPiece),false);
            if(target!=_pieceSource) OpenIncomingPiece(target,null);
            if(_pieceDraft==null) return;
            if(_incomingModelFor!=_pieceSource) { _incomingModelFor=_pieceSource; _incomingModel=_pieceDraft.source; _incomingPreviewKey=null; }
            _incomingModel=(GameObject)EditorGUILayout.ObjectField("Modelo FBX / prefab",_incomingModel,typeof(GameObject),false);
            using(new EditorGUI.DisabledScope(_incomingModel==null || _incomingModel==_pieceDraft.source))
                if(GUILayout.Button("Vincular modelo e encaixar (rascunho)")) RunStructureAction(StageIncomingModel);
            EditorGUILayout.LabelField("Estado salvo: "+_pieceSource.artState+" | Rascunho: "+_pieceDraft.artState,EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Referência preservada (m): "+_pieceDraft.referenceSize.ToString("F2"));
            if(!_pieceDraft.available) EditorGUILayout.HelpBox("Peça indisponível no catálogo. Ready não modifica esta flag; altere-a na aba Estruturas quando desejado.",MessageType.Warning);
            EditorGUILayout.LabelField("Colisores: "+_pieceDraft.colliders.Count+" | Anchors: "+_pieceDraft.anchors.Count+" | Física: "+_pieceDraft.physics);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Toggle(!_incomingBefore,"Depois — rascunho",EditorStyles.miniButtonLeft)) _incomingBefore=false;
                if(GUILayout.Toggle(_incomingBefore,"Antes — placeholder",EditorStyles.miniButtonRight)) _incomingBefore=true;
            }
            _showReference=EditorGUILayout.ToggleLeft("Mostrar volume original",_showReference);
            _showCollision=EditorGUILayout.ToggleLeft("Mostrar colisores e anchors",_showCollision);
            _showLabels=EditorGUILayout.ToggleLeft("Mostrar nomes dos objetos na prévia 3D",_showLabels);
            // Rebuild only when the selected draft or the before/after mode changes.
            string key=IncomingPreviewKey();
            if(!_incomingPreviewActive || key!=_incomingPreviewKey) { try { RebuildIncomingPreview(); } catch(Exception ex) { _structureStatus="Prévia: "+ex.Message; } }
            try { DrawStructureViewport(GUILayoutUtility.GetRect(100,340,GUILayout.ExpandWidth(true))); }
            catch (Exception ex) { _structureStatus = "Prévia: " + ex.Message; }
            // Even when a preview fails, transformations and saving remain available.
            GUI.enabled = true;
            DrawStructurePiece(true);
            GUI.enabled = true;
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Salvar rascunho")) RunStructureAction(() => SaveIncoming(false), popupOnError: true, successMessage: "Rascunho salvo com sucesso.");
                using(new EditorGUI.DisabledScope(_pieceDraft.source==null))
                    if(GUILayout.Button("Salvar e marcar Ready") && EditorUtility.DisplayDialog("Aprovar arte","Você conferiu frente, escala, materiais e colisores? A geração não será ativada automaticamente.","Aprovar","Cancelar"))
                        RunStructureAction(() => SaveIncoming(true), popupOnError: true, successMessage: "Peça salva e marcada como Ready.");
            }
            if(GUILayout.Button("Salvar Ready e avançar") && _pieceDraft.source!=null &&
                EditorUtility.DisplayDialog("Aprovar e avançar","Salvar a peça como Ready e abrir a próxima correspondência ainda não aprovada?","Aprovar","Cancelar"))
                RunStructureAction(() => { SaveIncoming(true); AdvanceIncoming(); }, popupOnError: true, successMessage: "Peça salva como Ready e próxima peça aberta.");
            if(GUILayout.Button("Restaurar placeholder (rascunho)") && EditorUtility.DisplayDialog("Restaurar placeholder","Remover a fonte visual do rascunho? Colisores, anchors, IDs e dimensões serão preservados. Salve para confirmar.","Restaurar","Cancelar"))
                RunStructureAction(() => { CheckIncomingOverrides(_pieceSource); Undo.RecordObject(_pieceDraft,"Restaurar placeholder"); _pieceDraft.source=null; _pieceDraft.rendererPaths.Clear(); _pieceDraft.materials.Clear(); _pieceDraft.artState=CityArtState.Placeholder; _incomingModel=null; _incomingBefore=false; _incomingPreviewKey=null; });
            if(!string.IsNullOrEmpty(_structureStatus)) EditorGUILayout.HelpBox(_structureStatus, _structureStatusIsError ? MessageType.Error : MessageType.Info);
        }

        string IncomingPreviewKey() => _pieceDraft==null ? "" : _pieceSource.GetInstanceID()+":"+_incomingBefore+":"+EditorJsonUtility.ToJson(_pieceDraft);
        void OpenIncomingPiece(CityPiece piece, GameObject candidate)
        {
            if(piece!=_pieceSource) SelectPiece(piece);
            if(_pieceSource!=piece) return; // User cancelled discarding unsaved edits.
            _incomingModelFor=piece;
            _incomingModel=candidate!=null?candidate:_pieceDraft!=null?_pieceDraft.source:null;
            _incomingBefore=false; _incomingPreviewKey=null;
        }
        static void CheckIncomingOverrides(CityPiece piece)
        {
            foreach(var guid in AssetDatabase.FindAssets("t:CityStructurePreset"))
            {
                var preset=AssetDatabase.LoadAssetAtPath<CityStructurePreset>(AssetDatabase.GUIDToAssetPath(guid));
                if(preset!=null && preset.parts!=null && preset.parts.Any(part=>part!=null && part.piece==piece && part.materialOverrides!=null && part.materialOverrides.Count>0))
                    throw new Exception("A peça possui overrides de materiais em um preset. Remapeie-os na composição antes de trocar o modelo.");
            }
        }
        static void PrepareIncomingDraft(CityPiece draft, GameObject model)
        {
            if(model==null || !EditorUtility.IsPersistent(model) || model.GetComponentsInChildren<MeshFilter>(true).Length==0 || model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length>0)
                throw new Exception("Escolha um FBX/prefab estático do Project, sem skinned mesh.");
            draft.source=model; draft.rendererPaths.Clear(); draft.materials.Clear(); draft.artState=CityArtState.Adjusting;
            CityStructureAuthoring.Fit(draft,-1);
            CityStructureAuthoring.ScanSlots(draft);
        }
        void StageIncomingModel()
        {
            if(_pieceDraft.source!=null && !EditorUtility.DisplayDialog("Trocar modelo existente","Substituir somente a fonte do rascunho? Os materiais serão remapeados.","Trocar","Cancelar")) return;
            CheckIncomingOverrides(_pieceSource);
            var draft=Instantiate(_pieceDraft);
            try
            {
                PrepareIncomingDraft(draft,_incomingModel);
                Undo.RecordObject(_pieceDraft,"Vincular arte urbana");
                string draftName=_pieceDraft.name; EditorUtility.CopySerialized(draft,_pieceDraft); _pieceDraft.name=draftName; _pieceDraft.hideFlags=HideFlags.HideAndDontSave;
                _incomingBefore=false; _incomingPreviewKey=null;
            }
            finally { DestroyImmediate(draft); }
        }
        static Bounds ValidateIncomingFit(CityPiece draft, bool allowExceedReference = false)
        {
            var probe=Instantiate(draft); GameObject go=null;
            try
            {
                probe.available=true;
                if(probe.source==null) probe.artState=CityArtState.Placeholder;
                go=CityPieceAssembler.Build(probe,null,true);
                if(!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(go.transform,go.transform.Find("Visual").gameObject,out var bounds))
                    throw new Exception("Modelo sem bounds visuais.");
                var target=draft.referenceSize;
                if(Mathf.Abs(bounds.center.x)+bounds.extents.x>target.x*.5f+.01f || Mathf.Abs(bounds.center.z)+bounds.extents.z>target.z*.5f+.01f || bounds.min.y<-.01f || bounds.max.y>target.y+.01f)
                {
                    string message =
                        $"Arte ultrapassa volume de referência.\n" +
                        $"• Atual: X=[{bounds.min.x:F2}..{bounds.max.x:F2}], Y=[{bounds.min.y:F2}..{bounds.max.y:F2}], Z=[{bounds.min.z:F2}..{bounds.max.z:F2}] m (tamanho {bounds.size.x:F2}×{bounds.size.y:F2}×{bounds.size.z:F2} m)\n" +
                        $"• Limite: X=[{-target.x*.5f:F2}..{target.x*.5f:F2}], Y=[0.00..{target.y:F2}], Z=[{-target.z*.5f:F2}..{target.z*.5f:F2}] m";
                    if (allowExceedReference)
                        Debug.LogWarning("[City Builder] " + message + " (salvamento permitido mesmo fora do volume).");
                    else
                        throw new Exception(message + "\nClique em 'Encaixar' ou ajuste escala, rotação ou offset antes de salvar.");
                }
                return bounds;
            }
            finally { if(go!=null) DestroyImmediate(go); DestroyImmediate(probe); }
        }
        void SaveIncoming(bool ready)
        {
            if(ready && _pieceDraft.source==null) throw new Exception("Vincule um modelo antes de aprovar.");
            if(_pieceSource.source!=_pieceDraft.source) CheckIncomingOverrides(_pieceSource);
            var draft=Instantiate(_pieceDraft);
            try
            {
                draft.artState=draft.source==null?CityArtState.Placeholder:ready?CityArtState.Ready:CityArtState.Adjusting;
                ValidateIncomingFit(draft, allowExceedReference: true);
                CityStructureAuthoring.SavePiece(_pieceSource, draft, allowExceedBounds: true);
                SelectPiece(_pieceSource,true); _incomingPreviewKey=null;
            }
            finally { DestroyImmediate(draft); }
        }
        void AdvanceIncoming()
        {
            int index=Array.FindIndex(_incomingEntries,e=>IncomingPiece(e)==_pieceSource);
            for(int n=1;n<=_incomingEntries.Length;n++)
            {
                var entry=_incomingEntries[(index+n)%_incomingEntries.Length];
                var p=IncomingPiece(entry); var m=IncomingModel(entry);
                if(p!=null && p!=_pieceSource && p.artState!=CityArtState.Ready && (m!=null || p.source!=null))
                { OpenIncomingPiece(p,m); return; }
            }
        }
        void RunIncomingBatch(bool write)
        {
            if(write && _pieceDraft!=null && EditorJsonUtility.ToJson(_pieceDraft)!=_pieceBaseline)
            { _incomingReport="Salve ou descarte o rascunho atual antes de preparar em lote."; return; }
            var log=new System.Text.StringBuilder();
            foreach(var entry in _incomingEntries.Where(e=>e.selected))
            {
                CityPiece draft=null;
                try
                {
                    var p=IncomingPiece(entry); var model=IncomingModel(entry);
                    if(p==null || model==null) throw new Exception("Peça ou FBX ausente.");
                    if(p.source!=null) throw new Exception("Modelo existente preservado.");
                    CheckIncomingOverrides(p);
                    draft=Instantiate(p); PrepareIncomingDraft(draft,model);
                    var bounds=ValidateIncomingFit(draft);
                    if(write) CityStructureAuthoring.SavePiece(p,draft);
                    log.AppendLine(entry.id+": "+(write?"Adjusting salvo":"encaixe válido")+" | "+bounds.size.ToString("F2")+" m");
                }
                catch(Exception e) { log.AppendLine(entry.id+": ignorado — "+e.Message); }
                finally { if(draft!=null) DestroyImmediate(draft); }
            }
            if(write && _pieceSource!=null) SelectPiece(_pieceSource,true);
            _incomingPreviewKey=null; _incomingReport=log.Length==0?"Nenhum item selecionado.":log.ToString();
        }
        void RebuildIncomingPreview()
        {
            CleanupStructurePreview(false);
            _incomingPreviewActive=true; _incomingPreviewKey=IncomingPreviewKey();
            if(_pieceDraft==null) return;
            var probe=Instantiate(_pieceDraft);
            try
            {
                probe.available=true;
                if(_incomingBefore || probe.source==null) { probe.source=null; probe.artState=CityArtState.Placeholder; }
                _structureObject=CityPieceAssembler.Build(probe,null,true);
                _structurePreview=new PreviewRenderUtility();
                _structurePreview.AddSingleGO(_structureObject);
            }
            catch { CleanupStructurePreview(false); throw; }
            finally { DestroyImmediate(probe); }
            Repaint();
        }
        void DrawIncomingMaterialColors()
        {
            EditorGUILayout.LabelField("Cores dos materiais",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Crie cópias base editáveis antes de mudar cores. A edição dessas cópias grava o asset de material (Undo disponível); converter gera materiais pelo preset ativo. A aprovação da peça é separada.",MessageType.None);
            foreach(var binding in _pieceDraft.materials)
            {
                if(binding==null || binding.material==null) continue;
                var mat=binding.material;
                var property=mat.HasProperty("_BaseColor")?"_BaseColor":mat.HasProperty("_Color")?"_Color":null;
                if(property==null) continue;
                bool editable=AssetDatabase.GetAssetPath(mat).StartsWith(CityStructureAuthoring.Root+"/Materials/",StringComparison.Ordinal) && mat!=binding.source;
                using(new EditorGUI.DisabledScope(!editable))
                {
                    EditorGUI.BeginChangeCheck();
                    var color=EditorGUILayout.ColorField(mat.name+" / "+binding.slot,mat.GetColor(property));
                    if(EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(mat,"Cor base urbana"); mat.SetColor(property,color);
                        EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets(); _incomingPreviewKey=null;
                    }
                }
            }
        }

        void CleanupStructurePreview(bool drafts = true)
        {
            if (_structureObject != null) DestroyImmediate(_structureObject); _structureObject = null;
            _structurePreview?.Cleanup(); _structurePreview = null;
            if (drafts) { if (_structureDraft != null) DestroyImmediate(_structureDraft); if (_pieceDraft != null) DestroyImmediate(_pieceDraft); }
        }
    }
}
