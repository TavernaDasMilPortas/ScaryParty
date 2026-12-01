using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using ScaryParty.City.Structures;
using ScaryParty.City.UrbanProps;
using ScaryParty.VisualStyles;
using ScaryParty.VisualStyles.Editor;
namespace ScaryParty.City.Editor
{
    public static class CityStructureAuthoring
    {
        public const string Root = "Assets/Piaaria/CityPresets";
        public static void Folder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; int split = path.LastIndexOf('/'); Folder(path.Substring(0, split)); AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1)); }
        public static T Asset<T>(string id, out bool created) where T : ScriptableObject
        { Folder(Root); string path = Root + "/" + id + ".asset"; var item = AssetDatabase.LoadAssetAtPath<T>(path); created = item == null; if (created) { item = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(item, path); } return item; }
        public static void Fit(CityPiece piece, int axis)
        {
            var draft = UnityEngine.Object.Instantiate(piece); draft.scale = 1; draft.offset = Vector3.zero; draft.available = true; if (draft.source == null) draft.artState = CityArtState.Placeholder;
            GameObject go = null;
            try { go = CityPieceAssembler.Build(draft, null, true); if (!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(go.transform, go, out var b)) throw new Exception("Sem bounds."); Undo.RecordObject(piece, "Encaixar peça"); piece.scale = CityPieceAssembler.Fit(b.size, piece.referenceSize, axis); }
            finally { if (go != null) UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(draft); }
        }
        public static void ScanSlots(CityPiece piece)
        {
            if (piece.source == null) return;
            Undo.RecordObject(piece, "Mapear materiais");
            foreach (var r in piece.source.GetComponentsInChildren<MeshRenderer>(true))
            {
                string path = CityPieceAssembler.Path(r.transform, piece.source.transform);
                if (piece.rendererPaths.Count > 0 && !piece.rendererPaths.Contains(path)) continue;
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                {
                    if (piece.materials.Exists(x => x.rendererPath == path && x.slot == i)) continue;
                    piece.materials.Add(new CityMaterialBinding { rendererPath = path, slot = i, source = r.sharedMaterials[i], material = r.sharedMaterials[i] });
                }
            }
        }
        public static string ConvertMaterials(CityPiece piece)
        {
            var profile = VisualStyleRuntimeConfig.LoadCached()?.activeProfile;
            if (profile == null) throw new Exception("Escolha um preset visual ativo primeiro.");
            ScanSlots(piece);
            var selection = new List<UnityEngine.Object>();
            foreach (var binding in piece.materials) if (binding.material != null && !selection.Contains(binding.material)) selection.Add(binding.material);
            var rules = profile.discovery.conversionRuleSet ?? VisualStylePresetSeeder.EnsureDefaultRuleSet();
            var manifest = VisualStyleMaterialFactory.LoadManifest(profile.styleId);
            var existingLibrary = VisualStyleMaterialFactory.LoadLibrary(profile.styleId);
            bool full = manifest == null || existingLibrary == null || manifest.profileContentHash != profile.ComputeContentHash() || manifest.ruleSetHash != rules.ComputeRuleSetHash();
            var scan = VisualStyleAssetDiscoveryService.Scan(profile, rules, manifest,
                full ? VisualDiscoveryScope.GameplayReachable : VisualDiscoveryScope.CurrentSelection, currentSelection: selection);
            if (full)
            {
                var selected = VisualStyleAssetDiscoveryService.Scan(profile, rules, manifest, VisualDiscoveryScope.CurrentSelection, currentSelection: selection);
                foreach (var target in selected.targets) if (!scan.targets.Exists(x => x.conversionKey == target.conversionKey)) scan.targets.Add(target);
            }
            var report = VisualStyleMaterialFactory.GenerateOrUpdateLibrary(profile, rules, scan, onlyDirtyOrNew: true);
            if (report.errorCount > 0) throw new Exception(string.Join("\n", report.errors));
            // Store concrete references so previews/builds don't rely on an Editor scan at runtime.
            var library = VisualStyleMaterialFactory.LoadLibrary(profile.styleId);
            Undo.RecordObject(piece, "Aplicar preset visual");
            foreach (var b in piece.materials)
                if (b.material != null && library != null && library.TryGetMappedMaterial(b.material, out var mapped) && mapped.targetMaterial != null) b.material = mapped.targetMaterial;
            return "Materiais convertidos para " + profile.styleId;
        }
        public static void SavePiece(CityPiece source, CityPiece draft, bool allowExceedBounds = false)
        {
            if (Application.isPlaying) throw new Exception("Salve fora do Play Mode.");
            GameObject go = null; var preview = UnityEngine.Object.Instantiate(draft); preview.available = true; if (preview.source == null) preview.artState = CityArtState.Placeholder;
            try
            {
                go = CityPieceAssembler.Build(preview, null, true);
                ValidateSharedUsage(source, go, allowExceedBounds);
                Folder(Root + "/Prefabs");
                string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
                string path = Root + "/Prefabs/p_" + guid.Substring(0, 12) + ".prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, path, out bool success);
                if (!success) throw new Exception("Falha ao salvar prefab; definição anterior preservada.");
                Undo.RecordObject(source, "Salvar peça urbana");
                string assetName = source.name;
                EditorUtility.CopySerialized(draft, source); source.name = assetName; source.hideFlags = HideFlags.None; source.bakedPrefab = prefab;
                EditorUtility.SetDirty(source); AssetDatabase.SaveAssets();
            }
            finally { if (go != null) UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(preview); }
        }
        static void ValidateSharedUsage(CityPiece source, GameObject built, bool allowExceedBounds = false)
        {
            if (!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(built.transform, built, out var bounds)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:CityStructurePreset"))
            {
                var preset = AssetDatabase.LoadAssetAtPath<CityStructurePreset>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var part in preset.parts)
                {
                    if (part == null || part.piece != source) continue;
                    var matrix = Matrix4x4.TRS(part.position, Quaternion.Euler(part.rotation), Vector3.one*part.scale);
                    for(int i=0;i<8;i++)
                    {
                        var point = matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                        if (Mathf.Abs(point.x)>preset.lotSize.x*.5f+.05f || point.z> .05f || point.z< -preset.lotSize.y-.05f)
                        {
                            string message = "A peça sai do lote em " + preset.displayName + "/" + part.id + ".";
                            if (allowExceedBounds)
                            {
                                Debug.LogWarning("[City Builder] " + message + " (salvamento permitido mesmo fora do volume).");
                                break;
                            }
                            throw new Exception(message + " Ajuste escala/offset antes de salvar.");
                        }
                    }
                }
            }
        }
        [MenuItem("Tools/Scary Party/Uso Comum/Cidade/Aplicar Reformulação das Estruturas", false, 172)]
        public static void ApplyReformulatedStructuresMenu()
        {
            var catalog = ApplyReformulatedStructures();
            Selection.activeObject = catalog;
            EditorUtility.DisplayDialog(
                "Estruturas Reformuladas",
                "Presets e props atualizados:\n" +
                "• Ativos (prédios com vitrine + toldo + props repetíveis): cinema, padaria, floricultura, mercadinho, oficina, hotel, obra\n" +
                "• Cinema: bilheteria colada em parede lisa herdando as cores do prédio\n" +
                "• Estacionamento: ativo com seus placeholders (allowOwnPlaceholders=true)\n" +
                "• Parquinho e prop 'carrinho': desativados (ainda placeholders)\n" +
                "• Props Ready no catálogo: ativados (generate=true)",
                "OK");
        }

        public static CityStructureCatalog ApplyReformulatedStructures()
        {
            var catalog = Seed();
            Undo.RecordObject(catalog, "Reformular estruturas da cidade");
            catalog.allowPlaceholders = false;

            CityPiece LoadPiece(string id) => AssetDatabase.LoadAssetAtPath<CityPiece>(Root + "/p_" + id + ".asset");
            CityStructurePreset FindPreset(string id) => catalog.presets.Find(p => p != null && p.id == id);

            static CityStructurePart Repeatable(string id, CityPiece piece, int minCount, int maxCount, float spacing, bool required = true, float yawJitter = 14f)
            {
                return new CityStructurePart
                {
                    id = id,
                    piece = piece,
                    required = required,
                    placementMode = CityStructurePartPlacementMode.FrontStripRepeatable,
                    minCount = minCount,
                    maxCount = maxCount,
                    repeatSpacing = spacing,
                    positionJitter = 0.14f,
                    yawJitter = yawJitter,
                    position = Vector3.zero,
                    rotation = Vector3.zero,
                    scale = 1f
                };
            }

            void ConfigureBuildingPreset(
                string id,
                Vector2 minLot,
                float recess,
                int defaultFloors,
                int minFloors,
                int maxFloors,
                bool requireShopfront,
                CityStructureAwningMode awningMode,
                bool reserveSolidWall,
                bool preferGarage,
                bool preferDoubleDoor,
                params CityStructurePart[] parts)
            {
                var p = FindPreset(id);
                if (p == null) return;
                Undo.RecordObject(p, "Reformular preset " + id);
                p.kind = CityStructureKind.Building;
                p.assembly = CityStructureAssembly.Hybrid;
                p.adaptToLot = true;
                p.allowOwnPlaceholders = false;
                p.lotSize = minLot;
                p.frontRecess = recess;
                p.floors = defaultFloors;
                p.minFloors = minFloors;
                p.maxFloors = maxFloors;
                p.requireShopfront = requireShopfront;
                p.awningMode = awningMode;
                p.reserveSolidWallForAttachment = reserveSolidWall;
                p.preferGarage = preferGarage;
                p.preferDoubleDoor = preferDoubleDoor;
                p.deliveries = true;
                p.parts.Clear();
                foreach (var part in parts)
                {
                    if (part != null && part.piece != null && part.piece.CanUse(false))
                        p.parts.Add(part);
                }
                p.generate = p.Validate(false, out _);
                EditorUtility.SetDirty(p);
            }

            var bilheteria = LoadPiece("bilheteria");
            var mesas = LoadPiece("mesas");
            var vaso = LoadPiece("vaso");
            var caixote = LoadPiece("caixote");
            var caixa = LoadPiece("caixa");
            var pneus = LoadPiece("pneus");
            var cone = LoadPiece("cone");

            ConfigureBuildingPreset("cinema", new Vector2(8, 8), 2.0f, 2, 1, 3, true, CityStructureAwningMode.OverShopfronts, true, false, true,
                new CityStructurePart
                {
                    id = "bilheteria",
                    piece = bilheteria,
                    required = true,
                    placementMode = CityStructurePartPlacementMode.SnapToFrontSolidWall,
                    inheritBuildingPalette = true,
                    position = Vector3.zero,
                    rotation = Vector3.zero,
                    scale = 1f
                });

            ConfigureBuildingPreset("padaria", new Vector2(6, 8), 2.2f, 2, 1, 3, true, CityStructureAwningMode.OverShopfronts, false, false, false,
                Repeatable("mesas", mesas, 1, 2, 2.3f, required: true, yawJitter: 6f),
                Repeatable("vaso", vaso, 1, 2, 1.6f, required: false, yawJitter: 18f));

            ConfigureBuildingPreset("floricultura", new Vector2(6, 8), 2.0f, 1, 1, 2, true, CityStructureAwningMode.OverShopfronts, false, false, false,
                Repeatable("vaso", vaso, 2, 4, 1.3f, required: true, yawJitter: 25f));

            ConfigureBuildingPreset("mercadinho", new Vector2(6, 8), 2.0f, 2, 1, 3, true, CityStructureAwningMode.OverShopfronts, false, false, false,
                Repeatable("caixote", caixote, 2, 3, 1.4f, required: true, yawJitter: 12f),
                Repeatable("caixa", caixa, 1, 2, 1.5f, required: false, yawJitter: 18f));

            ConfigureBuildingPreset("oficina", new Vector2(8, 8), 2.2f, 1, 1, 2, true, CityStructureAwningMode.OverShopfronts, false, true, false,
                Repeatable("pneus", pneus, 1, 3, 1.6f, required: true, yawJitter: 20f),
                Repeatable("cone", cone, 1, 2, 1.2f, required: false, yawJitter: 15f));

            ConfigureBuildingPreset("hotel", new Vector2(8, 8), 1.8f, 3, 2, 5, true, CityStructureAwningMode.OverShopfronts, false, false, true,
                Repeatable("vaso", vaso, 2, 2, 2.0f, required: true, yawJitter: 10f));

            ConfigureBuildingPreset("obra", new Vector2(6, 8), 2.2f, 2, 1, 4, false, CityStructureAwningMode.None, false, false, false,
                Repeatable("cone", cone, 2, 4, 1.1f, required: true, yawJitter: 15f),
                Repeatable("caixa", caixa, 1, 2, 1.6f, required: false, yawJitter: 20f));

            // Estacionamento: autorizado a gerar com seus placeholders
            var parking = FindPreset("estacionamento");
            if (parking != null)
            {
                Undo.RecordObject(parking, "Configurar estacionamento");
                parking.kind = CityStructureKind.Parking;
                parking.assembly = CityStructureAssembly.Composition;
                parking.adaptToLot = false;
                parking.allowOwnPlaceholders = true;
                parking.generate = true;
                if (cone != null && cone.CanUse(false) && !parking.parts.Exists(x => x != null && x.id == "cone"))
                    parking.parts.Add(Repeatable("cone", cone, 1, 2, 2.2f, required: false, yawJitter: 12f));
                EditorUtility.SetDirty(parking);
            }

            // Parquinho: desligado enquanto só tiver placeholder
            var playground = FindPreset("parquinho");
            if (playground != null)
            {
                Undo.RecordObject(playground, "Desligar parquinho placeholder");
                playground.allowOwnPlaceholders = false;
                playground.generate = false;
                EditorUtility.SetDirty(playground);
            }

            // Props de rua/praça/telhado: ativa apenas os Ready (desliga placeholders como carrinho)
            foreach (var rule in catalog.props)
            {
                if (rule == null) continue;
                bool canUse = rule.piece != null && rule.piece.CanUse(false);
                rule.generate = canUse;
                if (rule.id == "poste")
                {
                    rule.location = CityPropLocation.Sidewalk;
                    rule.spacing = 14f;
                    rule.maxCount = 36;
                    rule.connectWires = true;
                    rule.maxWireSpan = 30f;
                }
                else if (rule.id == "antena")
                {
                    rule.location = CityPropLocation.Roof;
                    rule.spacing = 18f;
                    rule.maxCount = 10;
                }
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        [MenuItem("Tools/Scary Party/Setup e Uso Único/Cidade Modular/Criar Catálogo de Estruturas", false, 278)]
        public static void SeedMenu() { Selection.activeObject = Seed(); }
        public static CityStructureCatalog Seed()
        {
            var catalog = Asset<CityStructureCatalog>("structures", out _);
            EnsureNetworkPrefab(catalog);
            string[] ids = { "obra", "padaria", "cinema", "hotel", "floricultura", "mercadinho", "oficina", "estacionamento", "parquinho" };
            foreach (string id in ids)
            {
                var preset = Asset<CityStructurePreset>(id, out bool created);
                if (created)
                {
                    preset.id = id; preset.displayName = id; preset.generate = false;
                    preset.lotSize = new Vector2(8, 8); preset.frontRecess = 4;
                    preset.entrance = new Vector3(0, 0, -4); preset.delivery = new Vector3(0, 0, -3.5f);
                    if (id == "estacionamento" || id == "parquinho")
                    { preset.kind = id == "estacionamento" ? CityStructureKind.Parking : CityStructureKind.Playground; preset.assembly = CityStructureAssembly.Composition; preset.deliveries = false; }
                    var piece = Piece(id + "_visual", id == "estacionamento" ? new Vector3(7.8f, 0.08f, 7.8f) : new Vector3(2, 2, 1), false);
                    preset.parts.Add(new CityStructurePart { id = "identidade", piece = piece, position = id == "estacionamento" ? new Vector3(0, 0.02f, -4) : new Vector3(-2.5f, 0, -2) });
                    EditorUtility.SetDirty(preset);
                }
                if (!catalog.presets.Contains(preset)) catalog.presets.Add(preset);
            }
            string[] props = { "poste", "carrinho", "cone", "caixa", "pneus", "relogio", "antena", "vaso", "caixote" };
            foreach (string id in props)
            {
                Vector3 size = id == "poste" ? new Vector3(0.3f, 6, 0.3f) : id == "cone" ? new Vector3(0.4f, 0.7f, 0.4f) : Vector3.one;
                var piece = Piece(id, size, id == "carrinho" || id == "cone" || id == "caixa");
                if (!catalog.props.Exists(x => x.id == id)) catalog.props.Add(new CityPropRule { id = id, piece = piece, footprint = new Vector2(size.x, size.z), location = id == "antena" ? CityPropLocation.Roof : id == "relogio" ? CityPropLocation.Plaza : CityPropLocation.Sidewalk, connectWires = id == "poste" });
                if (id == "poste" && piece.anchors.Count == 0) { piece.anchors.Add(new UrbanAnchorSpec { anchorName = "Wire", localPosition = Vector3.up * 5.7f }); EditorUtility.SetDirty(piece); }
            }
            SeedDetail(catalog, "padaria", "mesas", new Vector3(1.5f, .8f, 1.5f), new Vector3(2.5f,0,-2));
            SeedDetail(catalog, "cinema", "bilheteria", new Vector3(1.5f, 2.2f, 1), new Vector3(2.5f,0,-2));
            SeedDetail(catalog, "hotel", "entrada_servico", new Vector3(1.5f, 2.4f, .3f), new Vector3(2.5f,0,-3.8f));
            SeedDetail(catalog, "obra", "operario", new Vector3(.6f, 1.8f, .6f), new Vector3(1,0,-2));
            AddAccessory(catalog, "floricultura", "vaso"); AddAccessory(catalog, "mercadinho", "caixote"); AddAccessory(catalog, "oficina", "pneus"); AddAccessory(catalog, "obra", "cone");
            SeedParking(catalog.presets.Find(p => p != null && p.id == "estacionamento"));
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets(); return catalog;
        }
        static void EnsureNetworkPrefab(CityStructureCatalog catalog)
        {
            Folder(Root + "/Prefabs");
            string path = Root + "/Prefabs/physics.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                var obj = new GameObject("CityPhysics");
                try
                {
                    obj.AddComponent<CityDynamicPropNetwork>();
                    prefab = PrefabUtility.SaveAsPrefabAsset(obj,path);
                }
                finally { UnityEngine.Object.DestroyImmediate(obj); }
            }
            catalog.dynamicNetworkPrefab = prefab;
            var list = AssetDatabase.LoadAssetAtPath<Unity.Netcode.NetworkPrefabsList>("Assets/Piaaria/DefaultNetworkPrefabs.asset");
            if (list == null) { Debug.LogWarning("DefaultNetworkPrefabs ausente; registre physics.prefab na lista usada pela sessão."); return; }
            foreach(var item in list.PrefabList) if(item.Prefab==prefab)return;
            Undo.RecordObject(list,"Registrar física urbana");
            list.Add(new Unity.Netcode.NetworkPrefab { Prefab=prefab }); EditorUtility.SetDirty(list);
        }
        static void SeedDetail(CityStructureCatalog catalog, string presetId, string id, Vector3 size, Vector3 position)
        {
            var preset = catalog.presets.Find(p => p != null && p.id == presetId);
            if (preset == null || preset.parts.Exists(p => p.id == id)) return;
            preset.parts.Add(new CityStructurePart { id = id, piece = Piece(id, size, false), position = position });
            EditorUtility.SetDirty(preset);
        }
        static void AddAccessory(CityStructureCatalog catalog, string presetId, string pieceId)
        {
            var preset = catalog.presets.Find(p => p != null && p.id == presetId); var rule = catalog.props.Find(p => p.id == pieceId);
            if (preset == null || rule == null || preset.parts.Exists(p => p.id == pieceId)) return;
            preset.parts.Add(new CityStructurePart { id = pieceId, piece = rule.piece, required = false, position = new Vector3(2.5f, 0, -2) }); EditorUtility.SetDirty(preset);
        }
        static void SeedParking(CityStructurePreset preset)
        {
            if (preset == null || preset.parts.Exists(p => p.id == "vaga_0")) return;
            var stripe = Piece("parking_line", new Vector3(.08f,.02f,2.4f), false);
            stripe.colliders.Clear(); EditorUtility.SetDirty(stripe);
            for (int i=0;i<4;i++) preset.parts.Add(new CityStructurePart { id="vaga_"+i, piece=stripe, required=false, position=new Vector3(-3+i*2, .12f, -6.4f) });
            EditorUtility.SetDirty(preset);
        }
        static CityPiece Piece(string id, Vector3 size, bool dynamic)
        {
            var p = Asset<CityPiece>("p_" + id, out bool created);
            if (created)
            {
                p.id = id; p.referenceSize = size;
                Folder(Root + "/Materials");
                string materialPath = Root + "/Materials/placeholder.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    if (shader != null) { material = new Material(shader); material.color = new Color(.45f,.65f,.7f); AssetDatabase.CreateAsset(material, materialPath); }
                }
                p.placeholderMaterial = material; p.physics = dynamic ? CityPiecePhysics.Dynamic : CityPiecePhysics.Static;
                p.colliders.Add(new UrbanColliderSpec { name = "Body", kind = UrbanColliderKind.Box, localCenter = Vector3.up * size.y * .5f, localSize = size });
                EditorUtility.SetDirty(p);
            }
            return p;
        }
    }
}
