using UnityEngine;

namespace ScaryParty.City
{
    [DefaultExecutionOrder(500)]
    public sealed class MotorcycleRiderPose : MonoBehaviour
    {
        [System.Serializable] public struct BonePose
        {
            public HumanBodyBones bone;
            public Quaternion rotation;
        }
        public BonePose[] pose;
        public Transform leftHand, rightHand, leftFoot, rightFoot;
        public bool rightHandOnBar;
        Animator animator;
        Transform rider;
        Transform[] bones;
        Quaternion[] before;
        bool applied;

        public void Mount(Transform target)
        {
            if (rider == target && animator) return;
            Release();
            if (!target) return;
            var animators = target.GetComponentsInChildren<Animator>(true);
            foreach (var a in animators) if (a.isHuman && a.avatar && a.avatar.isValid) { animator = a; break; }
            if (!animator) return;
            rider = target;
            int count = (int)HumanBodyBones.LastBone;
            bones = new Transform[count];
            before = new Quaternion[count];
            for (int i = 0; i < count; i++) bones[i] = animator.GetBoneTransform((HumanBodyBones)i);
        }
        void Update() => Restore();
        void LateUpdate()
        {
            if (!animator || bones == null || pose == null || pose.Length == 0) return;
            for (int i = 0; i < bones.Length; i++) if (bones[i]) before[i] = bones[i].localRotation;
            applied = true;
            foreach (var entry in pose)
            {
                int i = (int)entry.bone;
                if (i < 0 || i >= bones.Length || !bones[i]) continue;
                if (IsRightArm(entry.bone)) continue; // right hand belongs to gameplay/weapon system
                bones[i].localRotation = entry.rotation;
            }
            Align(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, leftHand);
            Align(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, leftFoot);
            Align(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, rightFoot);
            // Right hand is deliberately not constrained while riding; it can hold items or a pistol.
        }
        static bool IsRightArm(HumanBodyBones b) => b == HumanBodyBones.RightShoulder || b.ToString().StartsWith("Right") && (b.ToString().Contains("Arm") || b.ToString().Contains("Hand") || b.ToString().Contains("Thumb") || b.ToString().Contains("Index") || b.ToString().Contains("Middle") || b.ToString().Contains("Ring") || b.ToString().Contains("Little"));
        void Align(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, Transform target)
        {
            if (!target) return;
            var a = bones[(int)upper]; var b = bones[(int)lower]; var c = bones[(int)end];
            if (!a || !b || !c) return;
            // Short CCD solve; keeps bone lengths and authored bend as initial condition.
            for (int i = 0; i < 6; i++)
            {
                Aim(b, c, target.position);
                Aim(a, c, target.position);
            }
        }
        static void Aim(Transform joint, Transform end, Vector3 target)
        {
            var from = end.position - joint.position; var to = target - joint.position;
            if (from.sqrMagnitude > .000001f && to.sqrMagnitude > .000001f)
                joint.rotation = Quaternion.FromToRotation(from, to) * joint.rotation;
        }
        void Restore()
        {
            if (!applied || bones == null) return;
            for (int i = 0; i < bones.Length; i++) if (bones[i]) bones[i].localRotation = before[i];
            applied = false;
        }
        public void Release()
        {
            Restore(); animator = null; rider = null; bones = null; before = null;
        }
        void OnDisable() => Release();
        void OnDestroy() => Release();
    }
}
