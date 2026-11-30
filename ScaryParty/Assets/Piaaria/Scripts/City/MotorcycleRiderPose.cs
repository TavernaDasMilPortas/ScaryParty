using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ScaryParty.City
{
    // Visual only; never changes player ownership, root motion or network state.
    public sealed class MotorcycleRiderPose : MonoBehaviour
    {
        public AnimationClip mountedPose;
        public Transform leftFoot, rightFoot;
        public bool rightHandOnBar;
        Animator animator;
        PlayableGraph graph;
        AnimationClipPlayable clipPlayable;
        bool oldRootMotion;
        public void Mount(Transform rider)
        {
            if (animator && animator.transform.IsChildOf(rider)) return;
            Release();
            if (!mountedPose || !rider) return;
            animator = rider.GetComponentInChildren<Animator>();
            if (!animator || !animator.isHuman) { animator = null; return; }
            oldRootMotion = animator.applyRootMotion;
            animator.applyRootMotion = false;
            graph = PlayableGraph.Create("MotorcycleRiderPose");
            var output = AnimationPlayableOutput.Create(graph, "Mounted pose", animator);
            clipPlayable = AnimationClipPlayable.Create(graph, mountedPose);
            clipPlayable.SetApplyFootIK(false);
            clipPlayable.SetSpeed(0);
            output.SetSourcePlayable(clipPlayable);
            graph.Play();
        }
        public void Release()
        {
            if (graph.IsValid()) graph.Destroy();
            if (animator) animator.applyRootMotion = oldRootMotion;
            animator = null;
        }
        void OnDisable() => Release();
        void OnDestroy() => Release();
    }
}
