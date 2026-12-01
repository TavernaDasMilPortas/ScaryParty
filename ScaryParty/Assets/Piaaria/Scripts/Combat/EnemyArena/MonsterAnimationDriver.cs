using UnityEngine;
using ScaryParty.Pizzeria.Domain.Services;
namespace ScaryParty.Combat.Monsters
{
    /// <summary>Animation presentation for the authored rigs. AI and damage remain in MonsterNpcController.</summary>
    public sealed class MonsterAnimationDriver : MonoBehaviour
    {
        public Animator animator;
        public string CurrentClip { get; private set; }
        public bool Previewing { get; private set; }
        private MonsterNpcController _monster;
        private Vector3 _lastPosition;
        private float _oneShotUntil;
        private float _speed;
        private bool _wasSeated;
        private void Start()
        {
            _monster = GetComponent<MonsterNpcController>();
            if (_monster == null) { enabled = false; return; }
            _monster.UseAuthoredAnimations = true;
            _monster.AnimationCue += Cue;
            _lastPosition = transform.position;
            if (animator != null) { animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        }
        private void OnDestroy() { if (_monster != null) _monster.AnimationCue -= Cue; }
        public void Preview(string clip)
        {
            Previewing = true;
            if (_monster != null) _monster.SimulationPaused = true;
            Play(clip, true);
        }
        public void Resume()
        {
            Previewing = false;
            _oneShotUntil = 0f;
            CurrentClip = null;
            if (_monster != null) _monster.SimulationPaused = false;
        }
        private void Cue(string clip)
        {
            if (Previewing || animator == null) return;
            // Death/committed skills must not be interrupted by a cosmetic hit reaction.
            if (clip == "Hit" && (!_monster.IsAlive || _monster.CurrentBehaviorState == NpcBehaviorState.Attacking)) return;
            Play(clip, true);
            _oneShotUntil = Time.time + Duration(clip);
        }
        private static float Duration(string clip)
        {
            switch (clip) { case "Attack": return .75f; case "Hit": return .25f; case "BlinkIn": return .33f; case "Land": return .46f; case "SitDown": case "StandUp": return .79f; default: return .5f; }
        }
        private void Update()
        {
            if (_monster == null || animator == null || Previewing) return;
            animator.speed = _monster.SimulationPaused ? 0f : 1f;
            float distance = Vector3.Distance(transform.position, _lastPosition);
            _lastPosition = transform.position;
            float measured = Time.deltaTime > .0001f && distance < 2f ? distance / Time.deltaTime : 0f;
            _speed = Mathf.Lerp(_speed, measured, Time.deltaTime * 12f);
            if (!_monster.IsAlive) { Play("Death"); return; }
            if (_monster.SimulationPaused) return;
            byte telegraph = _monster.CurrentTelegraphKind;
            bool seated = telegraph == 4;
            if (seated != _wasSeated)
            {
                _wasSeated = seated;
                var transition = seated ? "SitDown" : "StandUp";
                Play(transition, true);
                if (CurrentClip == transition) _oneShotUntil = Time.time + Duration(transition);
            }
            if (Time.time < _oneShotUntil) return;
            string clip = seated ? "SitIdle" : telegraph == 1 ? "RoofPrep" : telegraph == 2 ? "LungePrep" : telegraph == 3 ? "BlinkOut" :
                _monster.CurrentBehaviorState == NpcBehaviorState.Attacking ? "Lunge" :
                _monster.CurrentBehaviorState == NpcBehaviorState.Recovering ? "Recover" :
                _speed > 3f ? "Run" : _speed > .12f ? "Walk" : "Idle";
            Play(clip);
        }
        private void Play(string clip, bool restart = false)
        {
            if (animator == null || (!restart && CurrentClip == clip)) return;
            int state = Animator.StringToHash("Base Layer." + clip);
            if (!animator.HasState(0, state)) return;
            animator.speed = 1f;
            animator.CrossFadeInFixedTime(state, .08f, 0, 0f);
            CurrentClip = clip;
        }
    }
}
