using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using ScaryParty.Pizzeria.Presentation;
using ScaryParty.Pizzeria.Editor.Authoring;
using ScaryParty.Combat;

namespace ScaryParty.Combat.Editor
{
    public sealed class CombatAssetInstaller : EditorWindow
    {
        public const string Source = "Assets/Piaaria/Art/Combat/Imported";
        public const string Output = "Assets/Piaaria/Resources/CombatAssets";
        private const string Character = "Assets/Piaaria/Prefabs/Characters/CharacterVisual.prefab";
        private const string Menu = "Tools/Scary Party/Armas/";
        private static readonly string[] Keys = { "Pistol", "Shotgun", "Club" };
        private static readonly float[] Lengths = { .32f, .88f, .65f };
        private static readonly string[] ControllerPaths = {
            "Assets/Piaaria/Animations/Characters/CharacterAnimator.controller",
            "Assets/Piaaria/Resources/CharacterAnimator.controller"
        };
        private static readonly HashSet<string> UpperBones = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "chest", "neck", "head", "shoulder.l", "shoulder.r", "arm1.l", "arm1.r", "arm2.l", "arm2.r"
        };
        private Vector2 scroll;

        [MenuItem(Menu + "Armory Studio", false, 100)]
        public static void Open() => GetWindow<CombatAssetInstaller>("Armory Studio");

        [MenuItem(Menu + "Importar modelos e animações", false, 101)]
        public static void InstallMenu()
        {
            if (Application.isPlaying) { Debug.LogError("Saia do Play Mode para importar."); return; }
            try { Install(); }
            catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Armory", e.Message, "OK"); }
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Armory / Combat Studio", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Importe os FBX exportados pelo pacote, depois clique em Instalar. Os perfis existentes e encaixes manuais são preservados. Ajuste o modelo e os slots no prefab Armory.", MessageType.Info);
            foreach (var key in new[] {"Armory", "Pistol", "Shotgun", "Club", "Pistol_Fire", "Shotgun_Fire", "Club_Attack"})
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/" + key + ".fbx");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(key, GUILayout.Width(115));
                EditorGUILayout.ObjectField(model, typeof(GameObject), false);
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Instalar / atualizar animações")) InstallMenu();
            var rack = AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/Armory.prefab");
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Selecionar prefab da Armory (Slot_1 a Slot_4)")) { Selection.activeObject = rack; if (rack != null) EditorGUIUtility.PingObject(rack); }
            if (GUILayout.Button("Editar slots da Armory (com armas)")) ArmoryRackSlotPreview.OpenAndPopulate();
            EditorGUILayout.EndHorizontal();
            if (ArmoryRackSlotPreview.IsArmoryPrefabOpen(out _))
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = 0; i < ArmoryRackSlotPreview.SlotCount; i++)
                    if (GUILayout.Button(ArmoryRackSlotPreview.GetSlotLabel(i))) ArmoryRackSlotPreview.SelectSlot(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Atualizar prévias dos slots")) ArmoryRackSlotPreview.RefreshIfOpen();
                if (GUILayout.Button("Limpar prévias")) ArmoryRackSlotPreview.ClearCurrent();
                EditorGUILayout.EndHorizontal();
            }
            foreach (var key in Keys)
            {
                var p = AssetDatabase.LoadAssetAtPath<ItemPresentationProfile>(Output + "/Profile_" + key + ".asset");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(key, GUILayout.Width(100));
                if (GUILayout.Button("Encaixe / rig")) { if (p != null) AttachmentStudioWindow.OpenFor(p); else Debug.LogWarning("Instale os assets primeiro."); }
                if (GUILayout.Button("Pose no rack")) { Selection.activeObject = p; if (p != null) EditorGUIUtility.PingObject(p); }
                if (GUILayout.Button("Nas costas")) AttachmentStudioWindow.OpenBack(p);
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Mochila de entregas — ajustar nas costas")) AttachmentStudioWindow.OpenBackpack();
            if (GUILayout.Button("Pizza — ajustar na mão esquerda ou direita"))
                AttachmentStudioWindow.OpenFor(AssetDatabase.LoadAssetAtPath<ItemPresentationProfile>("Assets/Piaaria/ScriptableObjects/Pizzeria/Profiles/Profile_Pizza.asset"));
            EditorGUILayout.HelpBox("No Attachment Studio selecione o contexto Remote Right/Left ou First Person, escolha o bone Head/Tail/Socket, selecione o clip e arraste os gizmos. Salve o perfil. O jogo usa os mesmos offsets. Para o rack edite stationSlotPose e os filhos Slot_1…Slot_4 no prefab.", MessageType.None);
            EditorGUILayout.HelpBox("Nas costas: ajuste o bone, posição, rotação e escala e salve o perfil. A escopeta usa esse encaixe ao guardar com G. A mochila usa a malha da mochila equipada. O ajuste não libera bandoleira para pistola/porrete.", MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }

        public static void Install()
        {
            Folder(Output); Folder(Output + "/Materials"); Folder(Output + "/Clips");
            var required = new[] {"Armory", "Pistol", "Shotgun", "Club", "Pistol_Fire", "Shotgun_Fire", "Club_Attack"};
            var missing = required.Where(k => AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/" + k + ".fbx") == null).ToArray();
            if (missing.Length > 0) throw new InvalidOperationException("FBX ausentes: " + string.Join(", ", missing) + ". Rode o exportador antes.");
            foreach (var key in required)
            {
                string path = Source + "/" + key + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                bool anim = key.EndsWith("_Fire") || key.EndsWith("_Attack");
                importer.animationType = anim ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
                importer.importAnimation = anim;
                importer.optimizeGameObjects = false;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.SaveAndReimport();
            }

            var character = AssetDatabase.LoadAssetAtPath<GameObject>(Character);
            if (character == null) throw new InvalidOperationException("CharacterVisual.prefab não encontrado.");
            var targets = character.GetComponentsInChildren<Transform>(true)
                .GroupBy(t => t.name, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() == 1)
                .ToDictionary(g => g.Key, g => AnimationUtility.CalculateTransformPath(g.First(), character.transform), StringComparer.OrdinalIgnoreCase);
            var attacks = new AnimationClip[3];
            var ready = new AnimationClip[3];
            // Prepare and validate animation clips before mutating either Animator.
            for (int i = 0; i < Keys.Length; i++)
            {
                string key = Keys[i];
                var sourceClip = AssetDatabase.LoadAllAssetsAtPath(Source + "/" + key + (i == 2 ? "_Attack" : "_Fire") + ".fbx")
                    .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).OrderByDescending(c => c.length).FirstOrDefault();
                if (sourceClip == null || sourceClip.length <= 0) throw new InvalidOperationException("Animação não importada: " + key);
                attacks[i] = Retarget(sourceClip, targets, key + (i == 2 ? "_Attack" : "_Fire"), false);
                ready[i] = Retarget(sourceClip, targets, key + "_Ready", true);
            }
            BuildVisual("Armory", 1.75f, true);
            for (int i = 0; i < Keys.Length; i++)
            {
                string key = Keys[i];
                var model = BuildVisual(key, Lengths[i], false);
                string profilePath = Output + "/Profile_" + key + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<ItemPresentationProfile>(profilePath);
                if (profile == null)
                {
                    profile = CreateInstance<ItemPresentationProfile>();
                    profile.presentationKey = "Combat_" + key;
                    profile.fpRightHandPose = ItemPoseOffset.Identity;
                    profile.remoteRightHandPose = ItemPoseOffset.Identity;
                    profile.stationSlotPose = ItemPoseOffset.Identity;
                    profile.notes = "Ajuste no Attachment Studio; sem lógica de rede no visual.";
                    AssetDatabase.CreateAsset(profile, profilePath);
                }
                profile.visualPrefab = model;
                EditorUtility.SetDirty(profile);
            }

            // Preserve non-combat layers, including locomotion, seated and bike state machines.
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(Output + "/CombatUpperBody.mask");
            if (mask == null)
            {
                mask = new AvatarMask();
                mask.AddTransformPath(character.transform, true);
                for (int i = 0; i < mask.transformCount; i++)
                {
                    var path = mask.GetTransformPath(i);
                    var leaf = path.Split('/').Last();
                    mask.SetTransformActive(i, string.IsNullOrEmpty(path) || UpperBones.Contains(leaf) || leaf == "Armature" || leaf == "central");
                }
                AssetDatabase.CreateAsset(mask, Output + "/CombatUpperBody.mask");
            }
            foreach (var path in ControllerPaths)
            {
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (controller == null) throw new InvalidOperationException("Animator ausente: " + path);
                InstallLayer(controller, mask, ready, attacks);
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            StudioAssetPicker.Clear();
            Debug.Log("[Armory] Modelos, perfis e camada superior instalados. Valide poses no Attachment Studio e faça teste host + cliente.");
        }

        private static AnimationClip Retarget(AnimationClip source, Dictionary<string,string> targets, string key, bool pose)
        {
            var clip = new AnimationClip { name = key, frameRate = source.frameRate > 0 ? source.frameRate : 24f };
            int count = 0;
            foreach (var binding in AnimationUtility.GetCurveBindings(source))
            {
                string bone = binding.path.Split('/').Last();
                if (!UpperBones.Contains(bone) || !targets.TryGetValue(bone, out var target)) continue;
                if (binding.type != typeof(Transform) || !(binding.propertyName.Contains("Rotation") || binding.propertyName.Contains("Euler"))) continue;
                var curve = AnimationUtility.GetEditorCurve(source, binding);
                if (curve == null || curve.length == 0) continue;
                var dst = EditorCurveBinding.FloatCurve(target, typeof(Transform), binding.propertyName);
                if (pose) curve = AnimationCurve.Constant(0f, .25f, curve.Evaluate(0f));
                AnimationUtility.SetEditorCurve(clip, dst, curve);
                count++;
            }
            if (count == 0) { DestroyImmediate(clip); throw new InvalidOperationException("Sem curvas compatíveis no rig: " + key); }
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = pose; AnimationUtility.SetAnimationClipSettings(clip, settings);
            string path = Output + "/Clips/" + key + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null) { EditorUtility.CopySerialized(clip, existing); DestroyImmediate(clip); EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(clip, path); return clip;
        }

        private static void InstallLayer(AnimatorController controller, AvatarMask mask, AnimationClip[] ready, AnimationClip[] attacks)
        {
            foreach (var name in new[] {"WeaponMode", "IsAiming", "Fire"})
            {
                var type = name == "WeaponMode" ? AnimatorControllerParameterType.Int : name == "Fire" ? AnimatorControllerParameterType.Trigger : AnimatorControllerParameterType.Bool;
                if (!controller.parameters.Any(p => p.name == name)) controller.AddParameter(name, type);
            }
            var layers = controller.layers;
            for (int i = layers.Length - 1; i >= 0; i--)
                if (layers[i].name == "WeaponUpperBody" || layers[i].name == "Weapon Upper Body") controller.RemoveLayer(i);
            var sm = new AnimatorStateMachine { name = "WeaponUpperBody" };
            AssetDatabase.AddObjectToAsset(sm, controller);
            controller.AddLayer(new AnimatorControllerLayer {
                name = "WeaponUpperBody", defaultWeight = 1f, avatarMask = mask,
                blendingMode = AnimatorLayerBlendingMode.Override, stateMachine = sm
            });
            var unarmed = sm.AddState("Unarmed", new Vector3(50, 0)); unarmed.writeDefaultValues = false; sm.defaultState = unarmed;
            var rests = new AnimatorState[3];
            var aims = new AnimatorState[2];
            var fires = new AnimatorState[3];
            var aimFires = new AnimatorState[2];
            for (int i = 0; i < 3; i++)
            {
                int mode = i + 1;
                rests[i] = sm.AddState(Keys[i] + "Ready", new Vector3(280, 90 * i)); rests[i].motion = ready[i]; rests[i].writeDefaultValues = false;
                fires[i] = sm.AddState(Keys[i] + (i == 2 ? "Attack" : "Fire"), new Vector3(550, 90 * i)); fires[i].motion = attacks[i]; fires[i].writeDefaultValues = false;
                var entry = unarmed.AddTransition(rests[i]); Configure(entry); entry.AddCondition(AnimatorConditionMode.Equals, mode, "WeaponMode");
                var shot = sm.AddAnyStateTransition(fires[i]); Configure(shot); shot.canTransitionToSelf = true;
                shot.AddCondition(AnimatorConditionMode.Equals, mode, "WeaponMode"); shot.AddCondition(AnimatorConditionMode.If, 0, "Fire");
                if (i < 2) shot.AddCondition(AnimatorConditionMode.IfNot, 0, "IsAiming");
                var back = fires[i].AddTransition(rests[i]); Configure(back, true);
                if (i < 2)
                {
                    aims[i] = sm.AddState(Keys[i] + "Aim", new Vector3(280, 380 + 90 * i)); aims[i].motion = ready[i]; aims[i].writeDefaultValues = false;
                    aimFires[i] = sm.AddState(Keys[i] + "AimFire", new Vector3(550, 380 + 90 * i)); aimFires[i].motion = attacks[i]; aimFires[i].writeDefaultValues = false;
                    var toAim = rests[i].AddTransition(aims[i]); Configure(toAim); toAim.AddCondition(AnimatorConditionMode.If, 0, "IsAiming");
                    var fromAim = aims[i].AddTransition(rests[i]); Configure(fromAim); fromAim.AddCondition(AnimatorConditionMode.IfNot, 0, "IsAiming");
                    var aimShot = sm.AddAnyStateTransition(aimFires[i]); Configure(aimShot); aimShot.canTransitionToSelf = true;
                    aimShot.AddCondition(AnimatorConditionMode.Equals, mode, "WeaponMode"); aimShot.AddCondition(AnimatorConditionMode.If, 0, "Fire"); aimShot.AddCondition(AnimatorConditionMode.If, 0, "IsAiming");
                    Configure(aimFires[i].AddTransition(aims[i]), true);
                }
            }
            // Equipment changes interrupt any combat state without trapping the layer.
            for (int i = 0; i < 3; i++)
            {
                var states = i < 2 ? new[] { rests[i], fires[i], aims[i], aimFires[i] } : new[] { rests[i], fires[i] };
                foreach (var state in states)
                {
                    var clear = state.AddTransition(unarmed); Configure(clear); clear.AddCondition(AnimatorConditionMode.NotEqual, i + 1, "WeaponMode");
                }
            }
            EditorUtility.SetDirty(controller);
        }

        private static void Configure(AnimatorStateTransition t, bool exit = false)
        { t.hasExitTime = exit; t.exitTime = .90f; t.hasFixedDuration = true; t.duration = .04f; t.offset = 0f; }

        private static GameObject BuildVisual(string key, float size, bool rack)
        {
            string path = Output + "/" + (rack ? "Armory" : "Visual_" + key) + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing; // never destroy calibrated anchors on rerun
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/" + key + ".fbx");
            var root = new GameObject(key);
            try
            {
                var mesh = Instantiate(source, root.transform, false); mesh.name = "Model";
                foreach (var collider in mesh.GetComponentsInChildren<Collider>(true)) DestroyImmediate(collider);
                var renders = mesh.GetComponentsInChildren<Renderer>(true);
                if (renders.Length == 0) throw new InvalidOperationException("Modelo sem renderers: " + key);
                Bounds bounds = renders[0].bounds;
                foreach (var r in renders) bounds.Encapsulate(r.bounds);
                float denominator = rack ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (denominator < .0001f) throw new InvalidOperationException("Modelo com tamanho inválido: " + key);
                float scale = size / denominator;
                mesh.transform.localScale *= scale;
                bounds = renders[0].bounds; foreach (var r in renders) bounds.Encapsulate(r.bounds);
                mesh.transform.localPosition -= rack ? new Vector3(bounds.center.x,bounds.min.y,bounds.center.z) : bounds.center;
                ConvertMaterials(key, renders);
                if (rack)
                {
                    Anchor(root.transform,"Slot_1",new Vector3(-.37f,1.42f,.23f));
                    Anchor(root.transform,"Slot_2",new Vector3(.37f,1.42f,.23f));
                    Anchor(root.transform,"Slot_3",new Vector3(0,.96f,.23f));
                    Anchor(root.transform,"Slot_4",new Vector3(0,.50f,.23f));
                }
                else
                {
                    Anchor(root.transform,"GripPoint",Vector3.zero);
                    Anchor(root.transform,"MuzzleAnchor",new Vector3(0,0,size*.5f));
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { DestroyImmediate(root); }
        }

        private static void Anchor(Transform parent, string name, Vector3 position)
        { var t = new GameObject(name).transform; t.SetParent(parent,false); t.localPosition = position; }

        private static void ConvertMaterials(string key, Renderer[] renderers)
        {
            var shader = Shader.Find("ScaryParty/Illustrate Stylized/Opaque") ?? Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            var converted = new Dictionary<Material,Material>();
            foreach (var renderer in renderers)
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var old = mats[i]; if (old == null) continue;
                    if (!converted.TryGetValue(old, out var material))
                    {
                        string path = Output + "/Materials/" + key + "_" + converted.Count + ".mat";
                        material = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (material == null)
                        {
                            material = new Material(shader);
                            var color = old.HasProperty("_MainColor") ? old.GetColor("_MainColor") : old.HasProperty("_BaseColor") ? old.GetColor("_BaseColor") : old.HasProperty("_Color") ? old.GetColor("_Color") : Color.white;
                            if (material.HasProperty("_MainColor")) material.SetColor("_MainColor", color); else if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color);
                            AssetDatabase.CreateAsset(material,path);
                        }
                        converted.Add(old,material);
                    }
                    mats[i]=material;
                }
                renderer.sharedMaterials=mats;
            }
        }
    }
}
