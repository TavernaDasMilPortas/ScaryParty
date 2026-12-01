using UnityEditor;
using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using ScaryParty.City;
using ScaryParty.Pizzeria.Presentation;

namespace ScaryParty.EditorTools
{
    public sealed class MotorcycleFinalSetupWindow : EditorWindow
    {
        const string Path = "Assets/Piaaria/Playtest/Prefabs/Visual_DeliveryMotorcycle.prefab";
        GameObject poseModel;
        AnimationClip clip;
        Material toonMaterial;
        string front = "", rear = "", steer = "";
        Vector3 frontAxis = Vector3.right, rearAxis = Vector3.right, steerAxis = Vector3.up;
        float frontRadius = .32f, rearRadius = .32f, time;
        Vector3 seat = new Vector3(0,.78f,-.1f), left = new Vector3(-.32f,1.02f,.52f), right = new Vector3(.32f,1.02f,.52f);
        Vector3 footL = new Vector3(-.22f,.32f,-.05f), footR = new Vector3(.22f,.32f,-.05f);
        bool replaceMaterials;
        [MenuItem("P.I.A.R.I.A./Vehicles/Configure Final Motorcycle")]
        static void Open() => GetWindow<MotorcycleFinalSetupWindow>("Final Motorcycle");
        void OnGUI()
        {
            EditorGUILayout.HelpBox("Apply the final motorcycle model first. Use exact relative paths from FinalMotorcycleModel for movable parts. Import the posed character as Humanoid. Assign an existing toon material only if you want to override all material slots.", MessageType.Info);
            front = EditorGUILayout.TextField("Front wheel path",front);
            rear = EditorGUILayout.TextField("Rear wheel path",rear);
            steer = EditorGUILayout.TextField("Steering path",steer);
            frontAxis = EditorGUILayout.Vector3Field("Front axle",frontAxis);
            rearAxis = EditorGUILayout.Vector3Field("Rear axle",rearAxis);
            steerAxis = EditorGUILayout.Vector3Field("Steering axis",steerAxis);
            frontRadius = EditorGUILayout.FloatField("Front radius (m)",frontRadius);
            rearRadius = EditorGUILayout.FloatField("Rear radius (m)",rearRadius);
            poseModel = (GameObject)EditorGUILayout.ObjectField("Posed humanoid model",poseModel,typeof(GameObject),false);
            clip = (AnimationClip)EditorGUILayout.ObjectField("Pose clip (optional)",clip,typeof(AnimationClip),false);
            time = EditorGUILayout.FloatField("Clip time (seconds)",time);
            seat = EditorGUILayout.Vector3Field("Player root at seat",seat);
            left = EditorGUILayout.Vector3Field("Left hand target",left);
            right = EditorGUILayout.Vector3Field("Right hand reference",right);
            footL = EditorGUILayout.Vector3Field("Left foot target",footL);
            footR = EditorGUILayout.Vector3Field("Right foot target",footR);
            replaceMaterials = EditorGUILayout.Toggle("Override all materials",replaceMaterials);
            if (replaceMaterials) toonMaterial = (Material)EditorGUILayout.ObjectField("Existing toon material",toonMaterial,typeof(Material),false);
            if (GUILayout.Button("List model part paths")) ListPaths();
            if (GUILayout.Button("Save configuration to prefab")) Apply();
        }
        static Transform Find(Transform root,string path) => string.IsNullOrWhiteSpace(path) ? null : root.Find(path);
        static string Relative(Transform root,Transform child)
        {
            if (child == root) return "";
            return string.Join("/", Ancestors(root,child).Reverse());
        }
        static IEnumerable<string> Ancestors(Transform root,Transform child)
        {
            while (child && child != root) { yield return child.name; child = child.parent; }
        }
        void ListPaths()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            var model = prefab ? prefab.transform.Find("FinalMotorcycleModel") : null;
            if (!model) { Debug.LogError("Apply the final model first."); return; }
            Debug.Log(string.Join("\n",model.GetComponentsInChildren<Transform>(true).Select(t=>Relative(model,t))));
        }
        static Transform Anchor(Transform root,string name,Vector3 pos)
        {
            var t = root.Find(name);
            if (!t) { t = new GameObject(name).transform; t.SetParent(root,false); }
            t.localPosition = pos;
            return t;
        }
        void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (frontRadius <= 0 || rearRadius <= 0 || (replaceMaterials && !toonMaterial)) { Debug.LogError("Invalid configuration."); return; }
            var root = PrefabUtility.LoadPrefabContents(Path);
            GameObject sample = null;
            try
            {
                var model = root.transform.Find("FinalMotorcycleModel");
                if (!model) throw new System.InvalidOperationException("Apply final motorcycle model first.");
                var rig = root.GetComponent<EntityVisualAnchorRig>();
                if (!rig || !rig.seatAnchor || !rig.handlebarLeftAnchor || !rig.handlebarRightAnchor) throw new System.InvalidOperationException("Missing anchors.");
                var f = Find(model,front); var r = Find(model,rear); var s = Find(model,steer);
                if ((!string.IsNullOrWhiteSpace(front) && !f) || (!string.IsNullOrWhiteSpace(rear) && !r) || (!string.IsNullOrWhiteSpace(steer) && !s)) throw new System.InvalidOperationException("Part path not found.");
                if ((f && f == r) || (s && (s == f || s == r))) throw new System.InvalidOperationException("Use distinct wheel and steering pivots.");
                MotorcycleRiderPose.BonePose[] entries = null;
                if (poseModel)
                {
                    sample = (GameObject)PrefabUtility.InstantiatePrefab(poseModel,root.scene);
                    var animator = sample.GetComponentsInChildren<Animator>(true).FirstOrDefault(a=>a.isHuman && a.avatar && a.avatar.isValid);
                    if (!animator) throw new System.InvalidOperationException("Pose asset must have a valid Humanoid avatar.");
                    if (clip) clip.SampleAnimation(sample,Mathf.Clamp(time,0,clip.length));
                    var list = new List<MotorcycleRiderPose.BonePose>();
                    for(int i=0;i<(int)HumanBodyBones.LastBone;i++)
                    {
                        var bone=(HumanBodyBones)i;
                        var t=animator.GetBoneTransform(bone);
                        if(t) list.Add(new MotorcycleRiderPose.BonePose {bone=bone,rotation=t.localRotation});
                    }
                    entries=list.ToArray();
                    DestroyImmediate(sample); sample=null;
                }
                var motion=root.GetComponent<MotorcycleVisualMotion>() ?? root.AddComponent<MotorcycleVisualMotion>();
                motion.frontWheel=f; motion.rearWheel=r; motion.steering=s;
                motion.frontAxis=frontAxis.normalized; motion.rearAxis=rearAxis.normalized; motion.steeringAxis=steerAxis.normalized;
                motion.frontRadius=frontRadius; motion.rearRadius=rearRadius;
                rig.seatAnchor.position=root.transform.TransformPoint(seat);
                rig.handlebarLeftAnchor.position=root.transform.TransformPoint(left);
                rig.handlebarRightAnchor.position=root.transform.TransformPoint(right);
                var rider=root.GetComponent<MotorcycleRiderPose>() ?? root.AddComponent<MotorcycleRiderPose>();
                if(entries!=null) rider.pose=entries;
                rider.leftHand=rig.handlebarLeftAnchor; rider.rightHand=rig.handlebarRightAnchor;
                rider.leftFoot=Anchor(root.transform,"LeftFootTarget",footL); rider.rightFoot=Anchor(root.transform,"RightFootTarget",footR);
                if(replaceMaterials)
                    foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                        renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>toonMaterial).ToArray();
                PrefabUtility.SaveAsPrefabAsset(root,Path,out bool ok);
                if(!ok) throw new System.InvalidOperationException("Save failed.");
                Debug.Log("Motorcycle setup saved. Verify pivots, humanoid rig compatibility, grip/foot targets and materials in Play Mode.");
            }
            finally { if(sample) DestroyImmediate(sample); PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
