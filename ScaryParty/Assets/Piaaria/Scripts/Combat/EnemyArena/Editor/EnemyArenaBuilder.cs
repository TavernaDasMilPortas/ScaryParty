using System;
using System.Collections.Generic;
using System.Linq;
using StarterAssets;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using ScaryParty.Pizzeria.Domain.Services;

namespace ScaryParty.Combat.Monsters.Editor
{
    public static class EnemyArenaBuilder
    {
        public const string Root = "Assets/Piaaria/EnemyArena";
        public const string ScenePath = Root + "/EnemyArena.unity";
        private static readonly string[] Variants = { "WerewolfMale", "WerewolfFemale", "VampireMale", "VampireFemale", "Ghost", "ZombieMale", "ZombieFemale" };
        private static readonly string[] Clips = { "Idle", "Walk", "Run", "Attack", "Hit", "Death", "LungePrep", "Lunge", "Recover", "BlinkOut", "BlinkIn", "RoofPrep", "Land", "SitIdle", "SitDown", "StandUp" };

        [MenuItem("Tools/Scary Party/Inimigos/Preparar e abrir Arena de Combate")]
        public static void BuildAndOpen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Saia do Play antes de preparar a arena."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder(Root + "/Generated");
            // The arena and campaign share the authored catalog.
            var entries = new List<EnemyArenaCatalog.Entry>();
            foreach (string id in Variants)
            {
                string path = Root + "/Models/" + id + ".fbx";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) throw new InvalidOperationException("Modelo ausente: " + path);
                var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
                foreach (string clip in Clips) if (!clips.Any(c => c.name == clip) && LoadSharedCharacterClip(clip) == null) throw new InvalidOperationException($"{id}: clipe {clip} não importado. Reimporte a pasta Models e veja o Console.");
                var controller = CreateController(id, clips);
                var visual = BuildVisual(id, model, controller);
                entries.Add(new EnemyArenaCatalog.Entry { id = id, model = visual, controller = controller, species = id.StartsWith("Werewolf") ? NpcSpecies.Werewolf : id.StartsWith("Vampire") ? NpcSpecies.Vampire : id.StartsWith("Zombie") ? NpcSpecies.Zombie : NpcSpecies.Ghost });
            }
            string catalogPath = Root + "/Generated/ArenaCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<EnemyArenaCatalog>(catalogPath);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<EnemyArenaCatalog>(); AssetDatabase.CreateAsset(catalog, catalogPath); }
            catalog.entries = entries.ToArray(); EditorUtility.SetDirty(catalog);
            var shared = EnemyArenaCatalog.LoadShared();
            if (shared != null) { shared.entries = entries.ToArray(); EditorUtility.SetDirty(shared); }
            EnemySeatRetargeter.Rebuild();
            var player = BuildPlayerPrefab();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var arena = new GameObject("Arena — controles no Inspector").AddComponent<EnemyArenaController>(); arena.catalog = catalog;
            var geometry = new GameObject("Arena Geometry");
            var floorMat = MaterialAsset("Floor", new Color(.16f, .20f, .23f)); var wallMat = MaterialAsset("Walls", new Color(.38f, .44f, .48f));
            Cube("Chão", new Vector3(0,-.25f,0), new Vector3(48,.5f,48), geometry.transform, floorMat);
            Cube("Parede — contorno", new Vector3(0,1.5f,7), new Vector3(7,3,.6f), geometry.transform, wallMat);
            Cube("Obstáculo — blink", new Vector3(9,1.2f,-1), new Vector3(.6f,2.4f,7), geometry.transform, wallMat);
            Cube("Plataforma — vampiros", new Vector3(-12,2,-5), new Vector3(7,4,6), geometry.transform, wallMat);
            Cube("Limite norte", new Vector3(0,1,24), new Vector3(48,2,.5f), geometry.transform, wallMat);
            Cube("Limite sul", new Vector3(0,1,-24), new Vector3(48,2,.5f), geometry.transform, wallMat);
            Cube("Limite leste", new Vector3(24,1,0), new Vector3(.5f,2,48), geometry.transform, wallMat);
            Cube("Limite oeste", new Vector3(-24,1,0), new Vector3(.5f,2,48), geometry.transform, wallMat);
            arena.surface = geometry.AddComponent<NavMeshSurface>(); arena.surface.collectObjects = CollectObjects.Children;
            arena.surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            arena.playerStart = Anchor("PlayerStart", new Vector3(0,.1f,-10));
            arena.rooftop = Anchor("Rooftop", new Vector3(-12,4.05f,-5));
            var sun = new GameObject("Directional Light").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.transform.rotation = Quaternion.Euler(45,-30,0); sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f,.6f,.7f);
            var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera"; camera.transform.position = new Vector3(0,4,-15); camera.transform.rotation = Quaternion.Euler(15,0,0); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f,.11f,.14f); camera.gameObject.AddComponent<AudioListener>();
            var networkGo = new GameObject("Arena Network — Host local");
            var transport = networkGo.AddComponent<UnityTransport>(); transport.SetConnectionData("127.0.0.1", 7798, "127.0.0.1");
            arena.network = networkGo.AddComponent<NetworkManager>();
            arena.network.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = player, EnableSceneManagement = false, ConnectionApproval = false };
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = arena.gameObject;
            Debug.Log("Arena pronta. Pressione Play e use Spawnar selecionado no Inspector. WASD, mouse, Shift e Espaço; 1/2 armas, botão direito mira, esquerdo dispara, R recarrega, ESC libera o cursor.");
        }
        [MenuItem("Tools/Scary Party/Inimigos/Abrir Arena existente")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) { BuildAndOpen(); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            var arena = UnityEngine.Object.FindFirstObjectByType<EnemyArenaController>(); if (arena != null) Selection.activeGameObject = arena.gameObject;
        }
        private static AnimatorController CreateController(string id, AnimationClip[] clips)
        {
            string path = Root + "/Generated/" + id + ".controller";
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = c.layers[0].stateMachine;
            foreach (var state in machine.states) machine.RemoveState(state.state);
            c.parameters = new AnimatorControllerParameter[0];
            c.AddParameter("Speed", AnimatorControllerParameterType.Float); c.AddParameter("MotionSpeed", AnimatorControllerParameterType.Float);
            c.AddParameter("Grounded", AnimatorControllerParameterType.Bool); c.AddParameter("IsMoving", AnimatorControllerParameterType.Bool); c.AddParameter("IsSitting", AnimatorControllerParameterType.Bool);
            foreach (string name in Clips)
            {
                var clip = clips.FirstOrDefault(a => a.name == name) ?? LoadSharedCharacterClip(name);
                if (clip == null) continue;
                var state = machine.AddState(name); state.motion = clip; state.writeDefaultValues = true;
                if (name == "Idle") machine.defaultState = state;
                // Zumbis não receberam corrida: mantém a marcha original acelerada, explicitamente registrada no relatório.
                if (id.StartsWith("Zombie") && name == "Run") state.speed = 1.35f;
            }
            EditorUtility.SetDirty(c); return c;
        }
        private static AnimationClip LoadSharedCharacterClip(string name)
        {
            string fbxPath = $"Assets/Piaaria/Art/Characters/Generated/Character_{name}.fbx";
            return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(a => !a.name.StartsWith("__preview__"));
        }
        private static GameObject BuildVisual(string id, GameObject source, RuntimeAnimatorController controller)
        {
            var wrapper = new GameObject("Visual_" + id);
            try
            {
                var model = UnityEngine.Object.Instantiate(source, wrapper.transform); model.name = "Model";
                foreach (var col in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidOperationException(id + ": nenhum Renderer importado.");
                Bounds bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                float scale = 1.8f / Mathf.Max(.01f, bounds.size.y);
                model.transform.localScale *= scale;
                model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
                foreach (var r in renderers)
                {
                    r.sharedMaterials = r.sharedMaterials.Select((m,i) => MaterialAsset(id + "_" + (m != null ? m.name : "Material" + i), m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m != null && m.HasProperty("_Color") ? m.color : Color.gray)).ToArray();
                    if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                }
                var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>(); animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
                return PrefabUtility.SaveAsPrefabAsset(wrapper, Root + "/Generated/Visual_" + id + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(wrapper); }
        }
        private static GameObject BuildPlayerPrefab()
        {
            const string sourcePath = "Assets/ThirdParty/StarterAssets/ThirdPersonController/Prefabs/PlayerArmature.prefab";
            const string visualPath = "Assets/Piaaria/Prefabs/Characters/CharacterVisual.prefab";
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            var visualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(visualPath)
                ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Piaaria/Resources/CharacterVisual.prefab");
            if (original == null || visualAsset == null)
                throw new InvalidOperationException($"Prefab canônico do jogador não encontrado (original={original != null} em '{sourcePath}', visual={visualAsset != null} em '{visualPath}').");
            var go = new GameObject("EnemyArenaPlayer");
            try
            {
                int playerLayer = LayerMask.NameToLayer("Player"); if (playerLayer >= 0) go.layer = playerLayer;
                go.AddComponent<NetworkObject>();
                var cc = go.AddComponent<CharacterController>(); cc.center = Vector3.up * .9f; cc.height = 1.8f; cc.radius = .3f;
                go.AddComponent<StarterAssetsInputs>();
                var input = go.AddComponent<PlayerInput>(); var sourceInput = original.GetComponent<PlayerInput>();
                if (sourceInput != null) EditorUtility.CopySerialized(sourceInput, input);
                var visual = UnityEngine.Object.Instantiate(visualAsset, go.transform); visual.name = "CharacterVisual";
                foreach (var col in visual.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                var movement = go.AddComponent<ThirdPersonController>();
                var sourceMovement = original.GetComponent<ThirdPersonController>(); if (sourceMovement != null) EditorUtility.CopySerialized(sourceMovement, movement);
                var target = new GameObject("CameraTarget"); target.transform.SetParent(go.transform, false); target.transform.localPosition = Vector3.up * 1.55f;
                movement.CinemachineCameraTarget = target; movement.GroundLayers = 1; movement.SetExplicitAnimator(visual.GetComponentInChildren<Animator>(true), visual.GetComponent<ScaryParty.Player.CharacterVisualController>());
                go.AddComponent<EnemyArenaPlayer>();
                return PrefabUtility.SaveAsPrefabAsset(go, Root + "/Generated/EnemyArenaPlayer.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
        private static Material MaterialAsset(string name, Color color)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace('/', '_').Replace('\\', '_');
            string path = Root + "/Generated/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.SetColor("_BaseColor", color); EditorUtility.SetDirty(material); return material;
        }
        private static void Cube(string name, Vector3 pos, Vector3 size, Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent); go.transform.position = pos; go.transform.localScale = size; go.GetComponent<Renderer>().sharedMaterial = mat;
        }
        private static Transform Anchor(string name, Vector3 position) { var go = new GameObject(name); go.transform.position = position; return go.transform; }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/'); string parent = path.Substring(0,slash); EnsureFolder(parent); AssetDatabase.CreateFolder(parent, path.Substring(slash+1));
        }
    }
}
