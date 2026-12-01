using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ScaryParty.City.Structures;
using ScaryParty.City.UrbanProps;

namespace ScaryParty.City.Editor
{
    public sealed class CityIncomingArtWindow : EditorWindow
    {
        const string Art = "Assets/Piaaria/CityArt/Incoming/";
        sealed class Entry
        {
            public string id, file, note;
            public bool selected, manual;
            public Entry(string id, string file, string note = "", bool manual = false)
            { this.id = id; this.file = file; this.note = note; this.manual = manual; selected = !manual; }
        }
        readonly Entry[] entries = {
            new Entry("bilheteria", "bilheteria_cinema"), new Entry("mesas", "mesa_padaria", "Cadeira separada para composição posterior."),
            new Entry("caixote", "caixas_mercado"), new Entry("caixa", "pilha_de_caixas", "Dinâmico: conferir colisão."),
            new Entry("cone", "cone"), new Entry("pneus", "pneus_empilhados"), new Entry("vaso", "vaso"),
            new Entry("relogio", "relogio", "Confirmar altura de praça.", true), new Entry("antena", "torre_radio", "Confirmar escala e telhado.", true),
            new Entry("poste", "poste", "Confirmar anchor Wire e altura dos fios.", true)
        };
        Vector2 scroll;
        string report = "Selecione Analisar antes de aplicar.";
        bool ready;
        [MenuItem("Tools/Scary Party/Wizards/Cidade/Importar arte urbana recebida")]
        static void Open() => GetWindow<CityIncomingArtWindow>("Arte urbana");
        static CityPiece Piece(Entry e) => AssetDatabase.LoadAssetAtPath<CityPiece>(CityStructureAuthoring.Root + "/p_" + e.id + ".asset");
        static GameObject Model(Entry e) => AssetDatabase.LoadAssetAtPath<GameObject>(Art + e.file + ".fbx");
        void OnGUI()
        {
            EditorGUILayout.HelpBox("Importa apenas o visual. Conserva dimensões de referência, colocação, rotação, colisores, anchors, regras de geração e IDs. Não sobrescreve fontes existentes. Saia do Play Mode.", MessageType.Info);
            if (AssetDatabase.LoadAssetAtPath<CityStructureCatalog>(CityStructureAuthoring.Root + "/structures.asset") == null)
                EditorGUILayout.HelpBox("Crie e vincule o catálogo de estruturas no Builder primeiro.", MessageType.Warning);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var e in entries)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    var p = Piece(e); var m = Model(e);
                    e.selected = EditorGUILayout.ToggleLeft(e.id + " <- " + e.file + ".fbx", e.selected);
                    EditorGUILayout.LabelField(p == null ? "Peça ausente" : p.source != null ? "Já possui fonte; será preservada" : "Referência: " + p.referenceSize.ToString("F2"));
                    if (m == null) EditorGUILayout.LabelField("FBX ausente");
                    if (!string.IsNullOrEmpty(e.note)) EditorGUILayout.HelpBox(e.note, e.manual ? MessageType.Warning : MessageType.None);
                }
            }
            ready = EditorGUILayout.ToggleLeft("Marcar selecionados como Ready (somente após conferir arte)", ready);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button("Analisar encaixes (sem gravar)")) Run(false);
                if (GUILayout.Button("Aplicar selecionados") && EditorUtility.DisplayDialog("Aplicar arte", "Gravar somente peças ainda sem fonte? Não ativa regras de geração.", "Aplicar", "Cancelar")) Run(true);
            }
            EditorGUILayout.LabelField("Relatório", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(report, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(180), GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
        void Run(bool write)
        {
            var log = new System.Text.StringBuilder();
            foreach (var e in entries.Where(x => x.selected))
            {
                CityPiece draft = null; GameObject built = null;
                try
                {
                    var p = Piece(e); var model = Model(e);
                    if (p == null || model == null) throw new Exception("Peça ou FBX ausente.");
                    if (p.source != null) throw new Exception("Fonte existente preservada.");
                    if (model.GetComponentsInChildren<MeshFilter>(true).Length == 0 || model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0) throw new Exception("Modelo não é exclusivamente estático.");
                    // Override references use renderer paths; do not silently invalidate them.
                    foreach (var guid in AssetDatabase.FindAssets("t:CityStructurePreset"))
                    {
                        var preset = AssetDatabase.LoadAssetAtPath<CityStructurePreset>(AssetDatabase.GUIDToAssetPath(guid));
                        if (preset != null && preset.parts.Any(part => part != null && part.piece == p && part.materialOverrides != null && part.materialOverrides.Count > 0))
                            throw new Exception("Preset possui overrides de materiais; remapear manualmente.");
                    }
                    draft = Instantiate(p); draft.source = model;
                    draft.rendererPaths.Clear(); draft.materials.Clear();
                    draft.artState = CityArtState.Adjusting;
                    CityStructureAuthoring.Fit(draft, -1);
                    CityStructureAuthoring.ScanSlots(draft);
                    // Force only the temporary probe available; preserve the saved availability flag.
                    bool available = draft.available; draft.available = true;
                    built = CityPieceAssembler.Build(draft, null, true); draft.available = available;
                    if (!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(built.transform, built.transform.Find("Visual").gameObject, out var bounds)) throw new Exception("Sem bounds visuais.");
                    var target = p.referenceSize;
                    if (Mathf.Abs(bounds.center.x) + bounds.extents.x > target.x * .5f + .01f || Mathf.Abs(bounds.center.z) + bounds.extents.z > target.z * .5f + .01f || bounds.min.y < -.01f || bounds.max.y > target.y + .01f)
                        throw new Exception("Arte ultrapassa referência; revisar offset/escala.");
                    string warning = e.manual ? " [revisão manual obrigatória]" : "";
                    if (write)
                    {
                        draft.artState = ready && !e.manual ? CityArtState.Ready : CityArtState.Adjusting;
                        CityStructureAuthoring.SavePiece(p, draft);
                    }
                    log.AppendLine(e.id + ": " + (write ? "salvo" : "encaixe calculado") + "; escala " + draft.scale.ToString("G4") + "; arte " + bounds.size.ToString("F2") + "; alvo " + target.ToString("F2") + warning);
                }
                catch (Exception ex) { log.AppendLine(e.id + ": ignorado — " + ex.Message); }
                finally { if (built != null) DestroyImmediate(built); if (draft != null) DestroyImmediate(draft); }
            }
            report = log.Length == 0 ? "Nenhuma peça selecionada." : log.ToString();
            UnityEngine.Debug.Log(report);
        }
    }
}
