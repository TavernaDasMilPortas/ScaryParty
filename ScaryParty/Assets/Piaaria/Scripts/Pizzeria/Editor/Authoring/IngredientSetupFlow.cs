using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Sirenix.OdinInspector;
using ScaryParty.Pizzeria.Authoring;
using ScaryParty.Pizzeria.Domain.Types;
using ScaryParty.Pizzeria.Presentation;
using ScaryParty.Pizzeria.Visual;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    /// <summary>Staged ingredient authoring. Asset mutations happen only on explicit save.</summary>
    [Serializable]
    public class IngredientSetupFlow
    {
        [SerializeField, HideInInspector] private PizzeriaConfig config;
        [SerializeField, HideInInspector] private IngredientDef ingredient;
        [SerializeField, HideInInspector] private IngredientDef output;
        [SerializeField, HideInInspector] private ProcessDef process;
        [SerializeField, HideInInspector] private string ingredientName = "Novo ingrediente";
        [SerializeField, HideInInspector] private string outputName;
        [SerializeField, HideInInspector] private GameObject model;
        [SerializeField, HideInInspector] private GameObject preparedModel;
        [SerializeField, HideInInspector] private GameObject pizzaModel;
        [SerializeField, HideInInspector] private ItemCategory category = ItemCategory.Topping;
        [SerializeField, HideInInspector] private bool needsPrep;
        [SerializeField, HideInInspector] private ToolCapability capability = ToolCapability.Slice;
        [SerializeField, HideInInspector] private float duration = 3;
        [SerializeField, HideInInspector] private string actionName = "Fatiar";
        [SerializeField, HideInInspector] private ProcessingStage inputStage = ProcessingStage.Raw;
        [SerializeField, HideInInspector] private ProcessingStage outputStage = ProcessingStage.Prepared;
        [SerializeField, HideInInspector] private List<StationDef> stations = new List<StationDef>();
        [SerializeField, HideInInspector] private int storageId;
        [SerializeField, HideInInspector] private bool stockEnabled = true;
        [SerializeField, HideInInspector] private int stock = 20;
        [SerializeField, HideInInspector] private int capacity = 30;
        [SerializeField, HideInInspector] private PizzaPlacementMode placement = PizzaPlacementMode.Sliced;
        [SerializeField, HideInInspector] private int step;
        [SerializeField, HideInInspector] private string status;
        private static readonly string[] Steps = { "Ingrediente", "Preparo e bancadas", "Na mão", "Visual na pizza", "Materiais e cores", "Estoque", "Revisar e salvar" };
        [NonSerialized] private Dictionary<Material, Color> draftColors;
        private Dictionary<Material, Color> DraftColors => draftColors ??= new Dictionary<Material, Color>();
        private const string CatalogPath = "Assets/Piaaria/ScriptableObjects/Pizzeria/ItemPresentationCatalog.asset";
        private const string PizzaCatalogPath = "Assets/Piaaria/Resources/PizzaVisualCatalog.asset";
        private const string Folder = "Assets/Piaaria/ScriptableObjects/Pizzeria/Guided";

        public IngredientSetupFlow(PizzeriaConfig target, IngredientDef existing = null)
        {
            config = target;
            ingredient = existing;
            if (existing != null) LoadIngredient();
            else SuggestStorage();
        }

        private void LoadIngredient()
        {
            ingredientName = ingredient.ingredientName;
            category = ingredient.category;
            model = ingredient.placeholderPrefab;
            needsPrep = ingredient.requiresPrep;
            output = ingredient.preparedIngredient;
            var candidates = ProcessesForIngredient();
            if (candidates.Count == 1) LoadProcess(candidates[0]);
            preparedModel = output != null ? output.placeholderPrefab : null;
            outputName = output != null ? output.ingredientName : ingredientName + " preparado";
            var final = output != null && needsPrep ? output : ingredient;
            var visual = Assets<PizzaIngredientVisualProfile>().FirstOrDefault(p => p.ingredientId == final.id);
            pizzaModel = final.pizzaVisualPrefab;
            if (visual != null) { if (visual.unitPrefab != null) pizzaModel = visual.unitPrefab; placement = visual.placementMode; }
            var slot = config?.initialStorageSlots?.FirstOrDefault(s => s != null && s.EffectiveIngredientId == ingredient.id);
            stockEnabled = slot != null;
            if (slot != null) { storageId = slot.storageId; stock = slot.initialStock; capacity = slot.capacity; }
            else SuggestStorage();
        }

        private List<ProcessDef> ProcessesForIngredient() => ingredient == null
            ? new List<ProcessDef>()
            : Assets<ProcessDef>().Where(p => p.EffectiveInputIngredientId == ingredient.id).ToList();

        private void LoadProcess(ProcessDef value)
        {
            process = value;
            output = value.outputIngredient;
            if (output == null) output = Assets<IngredientDef>().FirstOrDefault(i => i.id == value.EffectiveOutputIngredientId);
            actionName = value.processName;
            capability = value.requiredToolCapability;
            duration = value.baseDuration;
            inputStage = value.inputStage;
            outputStage = value.outputStage;
            outputName = output != null ? output.ingredientName : ingredientName + " preparado";
            preparedModel = output != null ? output.placeholderPrefab : null;
            stations = ConfigStations().Where(s => s.GetEffectiveProcessIds().Contains(value.id)).ToList();
        }

        [OnInspectorGUI]
        private void Draw()
        {
            EditorGUILayout.LabelField(ingredient == null ? "Criar ingrediente completo" : "Configurar " + ingredientName, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Preencha os passos e revise. Salvar conecta ingrediente, preparo, bancadas, perfis visuais e estoque. IDs são automáticos.", MessageType.Info);
            using (new EditorGUI.DisabledScope(ingredient != null))
            {
                var target = (PizzeriaConfig)EditorGUILayout.ObjectField("Pizzaria de destino", config, typeof(PizzeriaConfig), false);
                if (target != config) { config = target; stations.Clear(); SuggestStorage(); }
            }
            step = GUILayout.Toolbar(step, Steps);
            EditorGUILayout.Space();
            switch (step)
            {
                case 0: DrawIngredient(); break;
                case 1: DrawProcess(); break;
                case 2: DrawHands(); break;
                case 3: DrawPizza(); break;
                case 4: DrawMaterials(); break;
                case 5: DrawStock(); break;
                case 6: DrawReview(); break;
            }
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(step == 0))
                    if (GUILayout.Button("Voltar")) step--;
                using (new EditorGUI.DisabledScope(step == Steps.Length - 1))
                    if (GUILayout.Button("Próximo")) step++;
            }
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
        }

        private void DrawIngredient()
        {
            ingredientName = EditorGUILayout.TextField("Nome", ingredientName);
            category = (ItemCategory)EditorGUILayout.EnumPopup("Tipo de ingrediente", category);
            model = ModelField("Modelo na mão e bancada", model);
            EditorGUILayout.HelpBox("Use o modelo que o jogador segura. O perfil de encaixe será criado automaticamente. Poses já ajustadas serão preservadas.", MessageType.None);
            if (GUILayout.Button("Materiais e cores deste item")) step = 4;
            if (ingredient != null)
            {
                EditorGUILayout.LabelField("ID", ingredient.id.ToString());
                if (GUILayout.Button("Ajustar poses e opções avançadas"))
                    IngredientAdvancedWindow.Open(ingredient);
            }
        }

        private void DrawProcess()
        {
            bool previousPrep = needsPrep;
            needsPrep = EditorGUILayout.Toggle("Precisa de preparo", needsPrep);
            if (needsPrep && !previousPrep && process == null) SuggestStations();
            if (!needsPrep) return;
            var candidates = ProcessesForIngredient();
            if (candidates.Count > 1)
            {
                int selected = candidates.IndexOf(process);
                var labels = new[] { "Escolha o processo para editar" }.Concat(candidates.Select(p => p.processName)).ToArray();
                int next = EditorGUILayout.Popup("Processo", selected + 1, labels) - 1;
                if (next >= 0 && next != selected) LoadProcess(candidates[next]);
            }
            int preset = capability == ToolCapability.Slice ? 0 : capability == ToolCapability.Grate ? 1 : 2;
            int choice = EditorGUILayout.Popup("Ação", preset, new[] { "Fatiar (faca)", "Ralar (ralador)", "Manual / personalizado" });
            if (choice != preset)
            {
                capability = choice == 0 ? ToolCapability.Slice : choice == 1 ? ToolCapability.Grate : ToolCapability.None;
                actionName = choice == 0 ? "Fatiar" : choice == 1 ? "Ralar" : "Preparar";
                SuggestStations();
            }
            actionName = EditorGUILayout.TextField("Nome da ação", actionName);
            duration = EditorGUILayout.FloatField("Duração (segundos)", duration);
            outputName = EditorGUILayout.TextField("Nome após preparo", string.IsNullOrEmpty(outputName) ? ingredientName + " preparado" : outputName);
            preparedModel = ModelField("Modelo após preparo", preparedModel);
            EditorGUILayout.LabelField("Bancadas que executam o processo", EditorStyles.boldLabel);
            if (GUILayout.Button("Sugerir pelas ações já configuradas")) SuggestStations();
            foreach (var station in ConfigStations().Where(s => s.defaultStationKind == PizzeriaStationKind.Prep || s.GetEffectiveProcessIds().Count > 0))
            {
                bool selected = stations.Contains(station);
                bool value = EditorGUILayout.ToggleLeft(StationLabel(station), selected);
                if (value && !selected) stations.Add(station);
                if (!value && selected) stations.Remove(station);
            }
            EditorGUILayout.HelpBox("A seleção altera a definição da bancada e vale para todas as ocorrências que usam essa definição. Outras ações da bancada são preservadas.", MessageType.Info);
        }

        [NonSerialized] private ItemPresentationProfile initialHand;
        [NonSerialized] private ItemPresentationProfile preparedHand;
        [NonSerialized] private IngredientDef preparedHandOwner;

        private void DrawHands()
        {
            EditorGUILayout.HelpBox("Abra a prévia com o personagem. Escolha mão e perspectiva no Attachment Studio e clique em Salvar perfil após ajustar cada pose. Os ajustes entram no cadastro em Revisar e salvar.", MessageType.Info);
            DrawHandStage(needsPrep ? "Antes do preparo" : "Pronto para uso", ingredient, model, ref initialHand);
            if (needsPrep)
            {
                if (preparedHandOwner != output) preparedHand = null;
                preparedHandOwner = output;
                DrawHandStage("Após o preparo", output, preparedModel, ref preparedHand);
            }
        }

        private static void DrawHandStage(string label, IngredientDef definition, GameObject prefab, ref ItemPresentationProfile draft)
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            if (prefab == null)
            {
                EditorGUILayout.HelpBox("Selecione o modelo deste estágio no passo anterior.", MessageType.Info);
                return;
            }
            if (!GUILayout.Button("Ver e ajustar no personagem — " + label)) return;
            if (draft == null)
            {
                var catalog = AssetDatabase.LoadAssetAtPath<ItemPresentationCatalog>(CatalogPath);
                var source = definition == null ? null : catalog?.profiles?.Find(p => p != null && !p.isTool && p.definitionId == definition.id);
                draft = source == null ? ScriptableObject.CreateInstance<ItemPresentationProfile>() : UnityEngine.Object.Instantiate(source);
                draft.hideFlags = HideFlags.HideAndDontSave;
                draft.presentationKey = string.Empty;
                draft.name = label;
            }
            using (var edit = new IngredientAssetEdit())
            {
                draft.visualPrefab = edit.CenterImportedModel(prefab);
                edit.Commit();
            }
            AttachmentStudioWindow.OpenFor(draft);
        }

        private void DrawPizza()
        {
            pizzaModel = ModelField("Modelo sobre a pizza", pizzaModel);
            placement = (PizzaPlacementMode)EditorGUILayout.EnumPopup("Distribuição", placement);
            EditorGUILayout.HelpBox("Sliced distribui unidades, como uma rodela. Total usa cobertura contínua. Se deixar o modelo vazio, será usado o modelo preparado (ou o inicial para ingredientes prontos).", MessageType.None);
            if (ingredient != null && GUILayout.Button("Abrir ajuste visual da pizza"))
                IngredientAdvancedWindow.Open(needsPrep && output != null ? output : ingredient);
        }

        private List<(string label, GameObject model)> MaterialModels()
        {
            var models = new List<(string, GameObject)>();
            if (model != null) models.Add((needsPrep ? "Cru / mão e bancada" : "Mão e bancada", model));
            if (needsPrep && preparedModel != null) models.Add(("Preparado / mão e bancada", preparedModel));
            var topping = pizzaModel != null ? pizzaModel : (needsPrep ? preparedModel : model);
            if (topping != null) models.Add(("Na pizza", topping));
            return models;
        }

        private Dictionary<Material, List<string>> MaterialUsages()
        {
            var usage = new Dictionary<Material, List<string>>();
            foreach (var entry in MaterialModels())
                foreach (var renderer in entry.model.GetComponentsInChildren<Renderer>(true))
                    foreach (var mat in renderer.sharedMaterials)
                    {
                        if (mat == null) continue;
                        if (!usage.TryGetValue(mat, out var labels)) usage.Add(mat, labels = new List<string>());
                        if (!labels.Contains(entry.label)) labels.Add(entry.label);
                    }
            return usage;
        }

        private void DrawMaterials()
        {
            var profile = IngredientMaterialStudio.ActiveProfile;
            EditorGUILayout.LabelField("Preset ativo", profile != null ? profile.displayName : "Não configurado");
            EditorGUILayout.HelpBox("A lista acompanha os modelos selecionados neste cadastro, mesmo antes de salvar. Alterar uma cor prepara uma cópia editável para este ingrediente; o FBX e materiais de outros ingredientes ficam intactos. Salvar e conectar tudo grava e sincroniza o preset.", MessageType.Info);
            var usage = MaterialUsages();
            if (usage.Count == 0)
                EditorGUILayout.HelpBox("Selecione os modelos nos passos Ingrediente, Preparo e Visual na pizza.", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                foreach (var entry in usage)
                {
                    Material source = entry.Key;
                    string property = IngredientMaterialStudio.ColorProperty(source);
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        EditorGUILayout.LabelField(source.name, EditorStyles.boldLabel);
                        EditorGUILayout.LabelField(string.Join(" | ", entry.Value), EditorStyles.wordWrappedMiniLabel);
                        EditorGUILayout.ObjectField("Material fonte", source, typeof(Material), false);
                        var mapped = IngredientMaterialStudio.MappedMaterial(profile, source);
                        EditorGUILayout.ObjectField("Material atual do preset", mapped, typeof(Material), false);
                        if (property == null)
                        {
                            EditorGUILayout.HelpBox("Este shader não tem uma propriedade de cor base reconhecida.", MessageType.None);
                            continue;
                        }
                        Color original = source.GetColor(property);
                        bool changed = DraftColors.TryGetValue(source, out Color draft);
                        EditorGUI.BeginChangeCheck();
                        Color value = EditorGUILayout.ColorField("Cor para este ingrediente", changed ? draft : original);
                        if (EditorGUI.EndChangeCheck())
                        {
                            if (value == original) DraftColors.Remove(source);
                            else DraftColors[source] = value;
                        }
                        if (changed && GUILayout.Button("Restaurar cor original")) DraftColors.Remove(source);
                        if (mapped != null)
                            using (new EditorGUI.DisabledScope(true))
                                EditorGUILayout.ColorField("Cor convertida salva", ScaryParty.VisualStyles.VisualStyleShaderUtility.ExtractBaseColor(mapped, Color.white));
                    }
                }
                if (DraftColors.Count > 0 && GUILayout.Button("Descartar alterações de cores")) DraftColors.Clear();
                if (GUILayout.Button("Prévia 3D Original / Preset dos modelos selecionados"))
                    IngredientMaterialPreviewWindow.OpenDraft(ingredientName, MaterialModels(), DraftColors);
                if (GUILayout.Button("Ir para revisar e salvar")) step = Steps.Length - 1;
                if (ingredient != null && GUILayout.Button("Sincronizar materiais já salvos (sem aplicar rascunho)"))
                    status = IngredientMaterialStudio.Sync(ingredient);
                if (GUILayout.Button("Sincronizar todos os ingredientes já salvos"))
                    status = IngredientMaterialStudio.Sync();
            }
        }

        private void DrawStock()
        {
            stockEnabled = EditorGUILayout.Toggle("Disponível ao iniciar", stockEnabled);
            if (!stockEnabled) return;
            var storages = StorageOptions();
            int selected = storages.FindIndex(s => s.instanceId == storageId);
            int next = EditorGUILayout.Popup("Onde guardar", selected + 1,
                new[] { "Selecione um armazenamento" }.Concat(storages.Select(s => s.displayName + " (#" + s.instanceId + ")")).ToArray()) - 1;
            storageId = next >= 0 ? storages[next].instanceId : 0;
            stock = EditorGUILayout.IntField("Quantidade inicial", stock);
            capacity = EditorGUILayout.IntField("Capacidade por ingrediente", capacity);
            EditorGUILayout.HelpBox("O estoque deste ingrediente será atualizado apenas no armazenamento selecionado. Outros locais permanecem disponíveis para configuração avançada.", MessageType.None);
        }

        private void DrawReview()
        {
            EditorGUILayout.LabelField(needsPrep ? ingredientName + " → " + actionName + " → " + outputName : ingredientName + " pronto para uso", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Perfis", "Mão/bancada e pizza registrados automaticamente");
            var materialUsages = MaterialUsages();
            EditorGUILayout.LabelField("Materiais", DraftColors.Keys.Count(m => materialUsages.ContainsKey(m)) + " alterações; sincronização do preset ao salvar");
            if (needsPrep) EditorGUILayout.LabelField("Bancadas", string.Join(", ", stations.Where(s => s != null).Select(s => s.stationName)));
            EditorGUILayout.LabelField("Estoque", stockEnabled ? stock + " / " + capacity + " no armazenamento #" + storageId : "Sem estoque inicial");
            var errors = Validate();
            foreach (var error in errors) EditorGUILayout.HelpBox(error, MessageType.Error);
            using (new EditorGUI.DisabledScope(errors.Count > 0 || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Salvar e conectar tudo", GUILayout.Height(36))) Save();
        }

        private static GameObject ModelField(string label, GameObject value)
        {
            var result = (GameObject)EditorGUILayout.ObjectField(label, value, typeof(GameObject), false);
            if (result != null)
            {
                var preview = AssetPreview.GetAssetPreview(result);
                if (preview != null) GUILayout.Label(preview, GUILayout.Width(100), GUILayout.Height(100));
            }
            return result;
        }

        private List<StationDef> ConfigStations()
        {
            if (config == null) return new List<StationDef>();
            return (config.stations ?? new List<StationDef>())
                .Concat((config.stationInstances ?? new List<StationInstanceConfig>()).Where(s => s != null).Select(s => s.definition))
                .Where(s => s != null).Distinct().OrderBy(s => s.stationName).ToList();
        }

        private string StationLabel(StationDef station)
        {
            var occurrences = config.stationInstances?.Where(s => s != null && s.definition == station).Select(s => s.displayName).ToArray();
            return station.stationName + (occurrences != null && occurrences.Length > 0 ? " — " + string.Join(", ", occurrences) : " (definição)");
        }

        private List<StationInstanceConfig> StorageOptions()
        {
            if (config == null) return new List<StationInstanceConfig>();
            var result = (config.stationInstances ?? new List<StationInstanceConfig>()).Where(s => s != null && s.definition != null &&
                (s.definition.defaultStationKind == PizzeriaStationKind.Fridge || s.definition.defaultStationKind == PizzeriaStationKind.Pantry)).ToList();
            foreach (var station in ConfigStations().Where(s => s.defaultStationKind == PizzeriaStationKind.Fridge || s.defaultStationKind == PizzeriaStationKind.Pantry))
                if (!result.Any(s => s.definition == station || s.instanceId == station.id))
                    result.Add(new StationInstanceConfig { instanceId = station.id, definition = station, displayName = station.stationName });
            var manualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PizzeriaPhase1Repair.ManualPrefabPath);
            if (manualPrefab != null)
            {
                foreach (var st in manualPrefab.GetComponentsInChildren<ScaryParty.Pizzeria.Stations.StorageStation>(true).OrderBy(s => s.stationId))
                {
                    if (st == null || result.Any(s => s.instanceId == st.stationId)) continue;
                    string dispName = !string.IsNullOrEmpty(st.stationName) ? st.stationName : st.name;
                    result.Add(new StationInstanceConfig { instanceId = st.stationId, displayName = dispName });
                }
            }
            return result;
        }

        private void SuggestStorage()
        {
            var options = StorageOptions();
            var preferred = options.FirstOrDefault(s => s.definition != null && s.definition.defaultStationKind == PizzeriaStationKind.Fridge) ?? options.FirstOrDefault();
            storageId = preferred != null ? preferred.instanceId : 0;
        }

        private void SuggestStations()
        {
            var allProcesses = Assets<ProcessDef>();
            stations = ConfigStations().Where(s => s.GetEffectiveProcessIds().Any(id =>
                allProcesses.Any(p => p.id == id && p.requiredToolCapability == capability))).ToList();
        }

        private List<string> Validate()
        {
            var errors = new List<string>();
            if (config == null) errors.Add("Selecione a configuração da pizzaria.");
            if (string.IsNullOrWhiteSpace(ingredientName)) errors.Add("Informe o nome do ingrediente.");
            if (model == null) errors.Add("Atribua o modelo da mão e bancada.");
            if (category != ItemCategory.Dough && category != ItemCategory.Sauce && category != ItemCategory.Cheese && category != ItemCategory.Topping && category != ItemCategory.Ingredient)
                errors.Add("Escolha uma categoria de ingrediente.");
            if (ingredient != null && (ingredient.id <= 0 || Assets<IngredientDef>().Any(i => i != ingredient && i.id == ingredient.id)))
                errors.Add("O ID deste ingrediente está inválido ou duplicado. Corrija o cadastro antes de salvar.");
            if (!needsPrep && ProcessesForIngredient().Any(p => p.inputStage == ProcessingStage.Raw && (config?.processes?.Contains(p) ?? false)))
                errors.Add("Este ingrediente já possui preparo registrado. Mantenha o preparo ou revise o processo existente nas opções avançadas.");
            if (needsPrep)
            {
                if (output == ingredient && ingredient != null) errors.Add("Processos com saída no mesmo ingrediente precisam ser editados nas opções avançadas.");
                if (output != null && Assets<IngredientDef>().Any(i => i != output && i.id == output.id)) errors.Add("O ID do ingrediente preparado está duplicado.");
                if (process != null && Assets<ProcessDef>().Any(p => p != process && p.id == process.id)) errors.Add("O ID do processo está duplicado.");
                if (preparedModel == null) errors.Add("Atribua o modelo preparado.");
                if (string.IsNullOrWhiteSpace(outputName) || string.IsNullOrWhiteSpace(actionName)) errors.Add("Informe a ação e o nome do resultado.");
                if (float.IsNaN(duration) || float.IsInfinity(duration) || duration <= 0) errors.Add("A duração deve ser maior que zero.");
                if (stations.Any(s => s == null || !ConfigStations().Contains(s))) errors.Add("Uma bancada selecionada saiu da configuração. Revise a seleção.");
                if (stations.Count == 0) errors.Add("Selecione pelo menos uma bancada de preparo.");
                if (ProcessesForIngredient().Count > 1 && process == null) errors.Add("Escolha qual processo existente será editado.");
                if (capability != ToolCapability.None && !(config?.tools?.Any(t => t != null && (t.capabilities & capability) == capability && t.initialSharedCount > 0) ?? false))
                    errors.Add("Cadastre e disponibilize um utensílio compatível na pizzaria (faca ou ralador).");
            }
            if (stockEnabled && config?.initialStorageSlots?.Count(s => s != null && s.storageId == storageId && ingredient != null && s.EffectiveIngredientId == ingredient.id) > 1)
                errors.Add("Há entradas duplicadas de estoque para este ingrediente e armazenamento. Revise a configuração avançada.");
            if (stockEnabled && (!StorageOptions().Any(s => s.instanceId == storageId) || stock < 0 || capacity < 1 || stock > capacity))
                errors.Add("Escolha um armazenamento válido e uma quantidade entre zero e a capacidade.");
            return errors;
        }

        internal static List<T> Assets<T>() where T : UnityEngine.Object => AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<T>).Where(a => a != null).ToList();

        private void Save()
        {
            if (Validate().Count > 0) return;
            var oldIngredient = ingredient;
            var oldOutput = output;
            var oldProcess = process;
            var copies = new Dictionary<Material, Material>();
            var variants = new Dictionary<GameObject, GameObject>();
            bool saved = false;
            using (var edit = new IngredientAssetEdit())
            {
                try
                {
                    edit.Touch(config);
                    if (ingredient == null) ingredient = edit.Create<IngredientDef>(Folder, "Ingredient");
                    edit.Touch(ingredient);
                    if (ingredient.id == 0) ingredient.id = Assets<IngredientDef>().Max(i => i.id) + 1;
                    ingredient.ingredientName = ingredientName.Trim();
                    ingredient.category = category;
                    var handModel = edit.ApplyMaterialColors(edit.CenterImportedModel(model), DraftColors, copies, variants);
                    bool replaceHandModel = ingredient.placeholderPrefab != handModel;
                    ingredient.placeholderPrefab = handModel;
                    ingredient.requiresPrep = needsPrep;
                    if (config.ingredients == null) config.ingredients = new List<IngredientDef>();
                    if (!config.ingredients.Contains(ingredient)) config.ingredients.Add(ingredient);
                    SaveHandProfile(edit, ingredient, handModel, replaceHandModel, initialHand);
                    GameObject preparedVisual = needsPrep
                        ? edit.ApplyMaterialColors(edit.CenterImportedModel(preparedModel), DraftColors, copies, variants)
                        : null;
                    if (needsPrep) SaveProcess(edit, preparedVisual);
                    var final = needsPrep ? output : ingredient;
                    var pizzaVisual = pizzaModel != null
                        ? edit.ApplyMaterialColors(edit.CenterImportedModel(pizzaModel), DraftColors, copies, variants)
                        : final.placeholderPrefab;
                    SavePizzaProfile(edit, final, pizzaVisual);
                    SaveStock();
                    edit.Commit();
                    preparedHandOwner = output;
                    status = "Salvo. Ingrediente, perfis, processo e estoque conectados. Teste retirar, preparar e montar no Play Mode.";
                    model = handModel;
                    if (needsPrep) preparedModel = preparedVisual;
                    if (pizzaModel != null) pizzaModel = pizzaVisual;
                    DraftColors.Clear();
                    saved = true;
                }
                catch (Exception exception)
                {
                    ingredient = oldIngredient;
                    output = oldOutput;
                    process = oldProcess;
                    status = "Falha ao salvar. As alterações desta operação foram revertidas. " + exception.Message;
                    Debug.LogException(exception);
                }
            }
            if (saved) status += "\n" + IngredientMaterialStudio.Sync(ingredient);
        }

        private void SaveProcess(IngredientAssetEdit edit, GameObject preparedVisual)
        {
            var oldOutputForHand = output;
            if (output == null) output = edit.Create<IngredientDef>(Folder, "PreparedIngredient");
            edit.Touch(output);
            if (output.id == 0) output.id = Assets<IngredientDef>().Max(i => i.id) + 1;
            output.ingredientName = outputName.Trim();
            output.category = category;
            bool replacePreparedModel = output.placeholderPrefab != preparedVisual;
            output.placeholderPrefab = preparedVisual;
            ingredient.preparedIngredient = output;
            ingredient.preparedIngredientId = output.id;
            if (!config.ingredients.Contains(output)) config.ingredients.Add(output);
            SaveHandProfile(edit, output, preparedVisual, replacePreparedModel, preparedHandOwner == oldOutputForHand ? preparedHand : null);
            if (process == null) process = edit.Create<ProcessDef>(Folder, "Process");
            edit.Touch(process);
            if (process.id == 0) process.id = Assets<ProcessDef>().Max(p => p.id) + 1;
            process.processName = actionName.Trim();
            process.inputIngredient = ingredient;
            process.inputIngredientId = ingredient.id;
            process.inputStage = inputStage;
            process.outputIngredient = output;
            process.outputIngredientId = output.id;
            process.outputStage = outputStage;
            process.requiredToolCapability = capability;
            process.baseDuration = duration;
            if (config.processes == null) config.processes = new List<ProcessDef>();
            if (!config.processes.Contains(process)) config.processes.Add(process);
            foreach (var station in ConfigStations())
            {
                edit.Touch(station);
                if (station.acceptedProcesses == null) station.acceptedProcesses = new List<ProcessDef>();
                if (station.acceptedProcessIds == null) station.acceptedProcessIds = new List<int>();
                station.acceptedProcesses.RemoveAll(p => p != null && p.id == process.id);
                station.acceptedProcessIds.RemoveAll(id => id == process.id);
                if (stations.Contains(station)) station.acceptedProcesses.Add(process);
            }
        }

        private void SaveStock()
        {
            if (config.initialStorageSlots == null) config.initialStorageSlots = new List<StorageSlotConfig>();
            if (!stockEnabled)
            {
                config.initialStorageSlots.RemoveAll(s => s != null && s.EffectiveIngredientId == ingredient.id);
                return;
            }
            var slot = config.initialStorageSlots.FirstOrDefault(s => s != null && s.storageId == storageId && s.EffectiveIngredientId == ingredient.id);
            if (slot == null) { slot = new StorageSlotConfig(); config.initialStorageSlots.Add(slot); }
            slot.storageId = storageId;
            slot.ingredient = ingredient;
            slot.ingredientId = ingredient.id;
            slot.initialStock = stock;
            slot.capacity = capacity;
        }

        private static void SaveHandProfile(IngredientAssetEdit edit, IngredientDef definition, GameObject prefab, bool replaceModel, ItemPresentationProfile draft)
        {
            var catalogs = Assets<ItemPresentationCatalog>();
            var primary = catalogs.FirstOrDefault(c => AssetDatabase.GetAssetPath(c) == CatalogPath);
            if (primary == null) { primary = edit.CreateAt<ItemPresentationCatalog>(CatalogPath); catalogs.Add(primary); }
            foreach (var catalog in catalogs)
            {
                edit.Touch(catalog);
                if (catalog.profiles == null) catalog.profiles = new List<ItemPresentationProfile>();
                var matches = catalog.profiles.Where(p => p != null && !p.isTool && p.definitionId == definition.id).Distinct().ToList();
                if (matches.Count > 1) throw new InvalidOperationException("Perfis duplicados para " + definition.ingredientName + " em " + catalog.name);
                var profile = matches.FirstOrDefault();
                if (profile == null)
                {
                    profile = primary.profiles.FirstOrDefault(p => p != null && !p.isTool && p.definitionId == definition.id);
                    if (profile == null) profile = edit.Create<ItemPresentationProfile>(Folder, "Hand_" + definition.id);
                    catalog.profiles.Add(profile);
                }
                edit.Touch(profile);
                profile.definitionId = definition.id;
                profile.presentationKey = "Ingredient_" + definition.id;
                profile.category = definition.category;
                if (draft != null)
                {
                    profile.fpLeftHandPose = draft.fpLeftHandPose;
                    profile.fpRightHandPose = draft.fpRightHandPose;
                    profile.remoteLeftHandPose = draft.remoteLeftHandPose;
                    profile.remoteRightHandPose = draft.remoteRightHandPose;
                    profile.remoteLeftAttachment = draft.remoteLeftAttachment;
                    profile.remoteRightAttachment = draft.remoteRightAttachment;
                }
                if (replaceModel || profile.visualPrefab == null) profile.visualPrefab = prefab;
            }
        }

        private void SavePizzaProfile(IngredientAssetEdit edit, IngredientDef definition, GameObject pizzaVisual)
        {
            edit.Touch(definition);
            definition.pizzaVisualPrefab = pizzaVisual;
            var catalogs = Assets<PizzaVisualCatalog>();
            if (catalogs.Count == 0) catalogs.Add(edit.CreateAt<PizzaVisualCatalog>(PizzaCatalogPath));
            foreach (var catalog in catalogs)
            {
                edit.Touch(catalog);
                if (catalog.profiles == null) catalog.profiles = new List<PizzaIngredientVisualProfile>();
                var matches = catalog.profiles.Where(p => p != null && p.ingredientId == definition.id && p.stage == ProcessingStage.Prepared).Distinct().ToList();
                if (matches.Count > 1) throw new InvalidOperationException("Perfis de pizza duplicados para " + definition.ingredientName);
                var profile = matches.FirstOrDefault() ?? edit.Create<PizzaIngredientVisualProfile>(Folder, "Pizza_" + definition.id);
                edit.Touch(profile);
                profile.ingredientId = definition.id;
                profile.displayName = definition.ingredientName;
                profile.stage = ProcessingStage.Prepared;
                profile.placementMode = placement;
                profile.unitPrefab = pizzaVisual;
                if (!catalog.profiles.Contains(profile)) catalog.profiles.Add(profile);
            }
        }
    }
}
