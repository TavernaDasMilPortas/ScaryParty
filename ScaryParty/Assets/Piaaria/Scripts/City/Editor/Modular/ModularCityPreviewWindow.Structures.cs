using System;
using System.Linq;
using Sirenix.OdinInspector;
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
            if (!string.IsNullOrEmpty(_structureStatus)) EditorGUILayout.HelpBox(_structureStatus, MessageType.Info);
            _showReference = EditorGUILayout.ToggleLeft("Mostrar volumes de referência e pessoa de 1,80 m", _showReference);
            _showCollision = EditorGUILayout.ToggleLeft("Mostrar colisores e anchors", _showCollision);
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
        private bool _showReference = true, _showCollision = true;
        private float _structureYaw = 35, _structurePitch = 25, _structureZoom = 1.4f;
        void SelectStructure(CityStructurePreset p, bool discard = false)
        {
            if (!discard && _structureDraft != null && EditorJsonUtility.ToJson(_structureDraft) != _structureBaseline && !EditorUtility.DisplayDialog("Rascunho de preset", "Descartar os ajustes não salvos deste preset?", "Descartar", "Continuar editando")) return;
            if (_structureDraft != null) DestroyImmediate(_structureDraft);
            _structureSource = p; _structureDraft = p != null ? Instantiate(p) : null;
            if (_structureDraft != null) { _structureDraft.name=p.name; _structureDraft.hideFlags = HideFlags.HideAndDontSave; _structureBaseline=EditorJsonUtility.ToJson(_structureDraft); }
        }
        void SelectPiece(CityPiece p, bool discard = false)
        {
            if (!discard && _pieceDraft != null && EditorJsonUtility.ToJson(_pieceDraft) != _pieceBaseline && !EditorUtility.DisplayDialog("Rascunho de peça", "Descartar os ajustes não salvos desta peça?", "Descartar", "Continuar editando")) return;
            if (_pieceDraft != null) DestroyImmediate(_pieceDraft);
            _pieceSource = p; _pieceDraft = p != null ? Instantiate(p) : null;
            if (_pieceDraft != null) { _pieceDraft.name=p.name; _pieceDraft.hideFlags = HideFlags.HideAndDontSave; _pieceBaseline=EditorJsonUtility.ToJson(_pieceDraft); }
        }
        void RunStructureAction(Action action)
        { try { action(); _structureStatus = "Concluído. Confira a prévia e a auditoria de geração."; } catch (Exception e) { _structureStatus = e.Message; Debug.LogWarning("[City Builder] " + e.Message); } }
        void DrawStructurePiece()
        {
            EditorGUILayout.LabelField("Peça — ajustes compartilhados", EditorStyles.boldLabel);
            using (var so = new SerializedObject(_pieceDraft))
            {
                so.Update(); var it = so.GetIterator(); bool first = true;
                while (it.NextVisible(first)) { first = false; if (it.name == "m_Script") continue; EditorGUILayout.PropertyField(it, true); }
                so.ApplyModifiedProperties();
            }
            if (_pieceDraft.source != null)
            {
                EditorGUILayout.LabelField("Meshes selecionadas (vazio = todas)");
                foreach (var renderer in _pieceDraft.source.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string path = CityPieceAssembler.Path(renderer.transform, _pieceDraft.source.transform);
                    bool selected = _pieceDraft.rendererPaths.Contains(path);
                    bool next = EditorGUILayout.ToggleLeft(string.IsNullOrEmpty(path) ? "(raiz)" : path, selected);
                    if (next != selected) { Undo.RecordObject(_pieceDraft, "Selecionar mesh"); if (next) _pieceDraft.rendererPaths.Add(path); else _pieceDraft.rendererPaths.Remove(path); }
                }
            }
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
                { var b = _pieceDraft.materials[i]; if (b.source == null) continue; string path = CityStructureAuthoring.Root + "/Materials/" + id + "_" + i + ".mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(path); if (mat == null) { mat = new Material(b.source); AssetDatabase.CreateAsset(mat, path); } b.material = mat; }
                AssetDatabase.SaveAssets();
            });
            if (GUILayout.Button("Salvar peça e reconstruir prefab")) RunStructureAction(() => { CityStructureAuthoring.SavePiece(_pieceSource, _pieceDraft); _pieceBaseline=EditorJsonUtility.ToJson(_pieceDraft); RebuildStructurePreview(); });
            if (GUILayout.Button("Prévia dos ajustes sem salvar")) RunStructureAction(RebuildStructurePreview);
            if (GUILayout.Button("Descartar ajustes da peça")) SelectPiece(_pieceSource, true);
        }
        void RebuildStructurePreview()
        {
            CleanupStructurePreview(false);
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
                _structureObject = CityStructureAssembler.Build(previewDraft, catalog, null, Vector3.zero, Quaternion.identity, 12345, "preview", 0, true);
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
            if (_structurePreview == null || _structureObject == null) { EditorGUI.DrawRect(rect, new Color(.12f, .15f, .19f)); return; }
            if (rect.Contains(Event.current.mousePosition))
            {
                if (Event.current.type == EventType.MouseDrag) { _structureYaw += Event.current.delta.x; _structurePitch = Mathf.Clamp(_structurePitch + Event.current.delta.y, 5, 80); Event.current.Use(); Repaint(); }
                if (Event.current.type == EventType.ScrollWheel) { _structureZoom = Mathf.Clamp(_structureZoom + Event.current.delta.y * .05f, .6f, 4); Event.current.Use(); Repaint(); }
            }
            if (!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(_structureObject.transform, _structureObject, out var bounds)) return;
            var cam = _structurePreview.camera; cam.transform.rotation = Quaternion.Euler(_structurePitch, _structureYaw, 0);
            cam.transform.position = bounds.center - cam.transform.forward * Mathf.Max(3, bounds.size.magnitude * _structureZoom);
            cam.nearClipPlane = .01f; cam.farClipPlane = 2000;
            _structurePreview.lights[0].intensity = 1.2f; _structurePreview.lights[0].transform.rotation = Quaternion.Euler(45, 30, 0);
            _structurePreview.BeginPreview(rect, GUIStyle.none); _structurePreview.Render(true); GUI.DrawTexture(rect, _structurePreview.EndPreview());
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
            Handles.BeginGUI();
            var oldColor = Handles.color;
            try
            {
                if (_showReference)
                {
                    Box(_structureObject.transform, new Vector3(0,.02f,-_structureDraft.lotSize.y*.5f),new Vector3(_structureDraft.lotSize.x,.04f,_structureDraft.lotSize.y),Color.cyan);
                    foreach (var part in _structureDraft.parts)
                    {
                        if (part == null || part.piece == null) continue;
                        var t = _structureObject.transform.Find(part.id); if(t==null)continue;
                        var piece = part.piece == _pieceSource && _pieceDraft != null ? _pieceDraft : part.piece;
                        Box(t,Vector3.up*piece.referenceSize.y*.5f,piece.referenceSize,new Color(1,.7f,.15f));
                    }
                    // A measuring silhouette outside the lot; never part of the exported prefab.
                    var foot = new Vector3(-_structureDraft.lotSize.x*.5f-.6f,0,0);
                    Line(foot,foot+Vector3.up*1.8f,Color.white);
                    Line(foot+Vector3.up*1.3f-Vector3.right*.3f,foot+Vector3.up*1.3f+Vector3.right*.3f,Color.white);
                    Line(foot+Vector3.up*.8f,foot-Vector3.right*.2f,Color.white);
                    Line(foot+Vector3.up*.8f,foot+Vector3.right*.2f,Color.white);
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
        void CleanupStructurePreview(bool drafts = true)
        {
            if (_structureObject != null) DestroyImmediate(_structureObject); _structureObject = null;
            _structurePreview?.Cleanup(); _structurePreview = null;
            if (drafts) { if (_structureDraft != null) DestroyImmediate(_structureDraft); if (_pieceDraft != null) DestroyImmediate(_pieceDraft); }
        }
    }
}
