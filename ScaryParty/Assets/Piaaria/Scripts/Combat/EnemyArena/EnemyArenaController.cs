using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sirenix.OdinInspector;
using Unity.AI.Navigation;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using ScaryParty.Pizzeria.Domain.Services;

namespace ScaryParty.Combat.Monsters
{
    public sealed class EnemyArenaController : MonoBehaviour, IMonsterSimulationContext
    {
        public static EnemyArenaController Instance { get; private set; }
        [HideInInspector] public NetworkManager network;
        [HideInInspector] public NavMeshSurface surface;
        [HideInInspector] public Transform playerStart;
        [HideInInspector] public Transform rooftop;
        [HideInInspector] public EnemyArenaCatalog catalog;
        [Title("Arena de inimigos", "Entre em Play. ESC libera o mouse para usar este Inspector.")]
        [ValueDropdown(nameof(VariantNames)), LabelText("Personagem")] public string variant = "WerewolfMale";
        [Range(1, 12), LabelText("Quantidade")] public int spawnCount = 1;
        [Range(3, 20), LabelText("Distância do jogador")] public float spawnDistance = 9f;
        [LabelText("Nascer agressivo")] public bool spawnAggressive = true;
        [LabelText("Vampiro no telhado")] public bool vampireOnRoof;
        [LabelText("Vida infinita")] public bool invulnerable = true;
        [LabelText("Munição infinita")] public bool infiniteAmmo = true;
        [LabelText("Dano dos inimigos ativo")] public bool enemyDamage = true;
        [ShowInInspector, ReadOnly, LabelText("Status")] public string Status { get; private set; } = "Aguardando Play";
        [ShowInInspector, ReadOnly, LabelText("Inimigos vivos")] public int AliveCount => _monsters.Count(m => m != null && m.IsAlive);
        [ReadOnly, LabelText("Selecionado")] public MonsterNpcController selected;
        [ShowInInspector, ReadOnly] public string SelectedState => selected == null ? "—" : $"{selected.Species}: {selected.CurrentHealth}/{selected.MaxHealth} HP | {selected.CurrentBehaviorState}";
        [ValueDropdown(nameof(ClipNames)), LabelText("Animação para visualizar")] public string previewClip = "Attack";
        private readonly List<MonsterNpcController> _monsters = new List<MonsterNpcController>();
        private readonly List<Transform> _civilians = new List<Transform>();
        private readonly SpeciesHostilityService _profiles = new SpeciesHostilityService();
        private readonly ZombieConversionService _conversion = new ZombieConversionService();
        private readonly System.Random _rng = new System.Random(9173);
        private ulong _nextId = 1;
        private bool _ownsSession;
        public IEnumerable<Transform> CivilianTargets => _civilians;
        public Transform Player => network != null && network.LocalClient != null && network.LocalClient.PlayerObject != null ? network.LocalClient.PlayerObject.transform : null;
        private IEnumerable<string> VariantNames() => catalog != null ? catalog.entries.Select(e => e.id) : new string[0];
        private static IEnumerable<string> ClipNames() => new[] { "Idle", "Walk", "Run", "Attack", "Hit", "Death", "LungePrep", "Lunge", "Recover", "BlinkOut", "BlinkIn", "RoofPrep", "Land", "SitIdle", "SitDown", "StandUp" };
        private void Awake() { Instance = this; }
        private IEnumerator Start()
        {
            if (network == null || surface == null || catalog == null) { Status = "Referências ausentes. Recrie a arena pelo menu."; yield break; }
            if (NetworkManager.Singleton != null && NetworkManager.Singleton != network)
            { Status = "Abra a arena fora de uma sessão existente e entre em Play novamente."; yield break; }
            surface.BuildNavMesh();
            if (NavMesh.CalculateTriangulation().vertices.Length == 0) { Status = "NavMesh vazio: confira o chão da arena."; yield break; }
            _ownsSession = network.StartHost();
            if (!_ownsSession) { Status = "Não foi possível iniciar o Host local."; yield break; }
            float deadline = Time.realtimeSinceStartup + 15f;
            while (Player == null && Time.realtimeSinceStartup < deadline) yield return null;
            if (Player == null) { Status = "O jogador não foi criado. Confira o Console."; yield break; }
            ResetPlayer();
            Status = "Pronto — Spawn pelo Inspector; clique no Game para controlar; ESC libera o mouse.";
        }
        private bool Ready() => Application.isPlaying && _ownsSession && network != null && network.IsServer && Player != null;
        [Button("Spawnar selecionado", ButtonSizes.Large), GUIColor(.4f, 1f, .6f)]
        public void SpawnSelected()
        {
            if (!Ready()) return;
            var entry = catalog.entries.FirstOrDefault(e => e.id == variant);
            if (entry == null) { Status = "Variante não encontrada no catálogo."; return; }
            for (int i = 0; i < Mathf.Clamp(spawnCount, 1, 12); i++)
            {
                if (_monsters.Count >= 40) { Status = "Limite da arena: limpe os inimigos antes de continuar."; break; }
                Vector3 forward = Player.forward; forward.y = 0; forward.Normalize();
                Vector3 candidate = Player.position + Quaternion.Euler(0, (i - (spawnCount - 1) * .5f) * 18f, 0) * forward * spawnDistance;
                bool perched = vampireOnRoof && entry.species == NpcSpecies.Vampire && rooftop != null;
                if (perched) candidate = rooftop.position + Vector3.right * i * 1.2f;
                else if (NavMesh.SamplePosition(candidate, out var hit, 4f, NavMesh.AllAreas)) candidate = hit.position;
                else { Status = "Ponto fora do NavMesh. Reduza a distância de spawn."; continue; }
                selected = Spawn(entry, candidate, perched);
                if (spawnAggressive) selected.TriggerAggression(Player);
            }
        }
        private MonsterNpcController Spawn(EnemyArenaCatalog.Entry entry, Vector3 position, bool perched = false)
        {
            var go = new GameObject($"Arena_{entry.id}_{_nextId}");
            go.transform.position = position;
            var col = go.AddComponent<CapsuleCollider>(); col.center = Vector3.up * .9f; col.height = 1.8f; col.radius = .36f;
            var visual = new GameObject("VisualRoot"); visual.transform.SetParent(go.transform, false);
            var model = Instantiate(entry.model, visual.transform, false);
            model.transform.localPosition = entry.modelOffset; model.transform.localScale = entry.modelScale;
            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null) animator.runtimeAnimatorController = entry.controller;
            var agent = go.AddComponent<NavMeshAgent>(); agent.height = 1.8f; agent.radius = .36f; agent.stoppingDistance = 1.25f;
            agent.speed = entry.species == NpcSpecies.Werewolf ? 4.8f : entry.species == NpcSpecies.Zombie ? 2.4f : 3.6f;
            if (perched) agent.enabled = false;
            var monster = go.AddComponent<MonsterNpcController>();
            monster.SimulationContext = this;
            monster.MeleeImpactDelay = .30f;
            monster.UseAuthoredAnimations = true;
            monster.SuppressAutomaticAggression = !spawnAggressive;
            monster.ConfigureServer(_nextId++, entry.species, _profiles.GetProfile(entry.species), perched, null);
            var driver = go.AddComponent<MonsterAnimationDriver>(); driver.animator = animator;
            _monsters.Add(monster);
            return monster;
        }
        [Button("Provocar todos")]
        public void AggroAll()
        {
            if (!Ready()) return;
            foreach (var m in _monsters) if (m != null && m.IsAlive) { m.SuppressAutomaticAggression = false; m.GetComponent<MonsterAnimationDriver>().Resume(); m.TriggerAggression(Player); }
        }
        [Button("Acalmar todos")]
        public void CalmAll()
        {
            if (!Ready()) return;
            foreach (var m in _monsters) if (m != null && m.IsAlive) { m.SuppressAutomaticAggression = true; m.CalmForSimulation(); }
        }
        [Button("Reproduzir animação selecionada")]
        public void PreviewSelected() { if (Ready() && selected != null) selected.GetComponent<MonsterAnimationDriver>().Preview(previewClip); }
        [Button("Retomar IA do selecionado")]
        public void ResumeSelected() { if (Ready() && selected != null) selected.GetComponent<MonsterAnimationDriver>().Resume(); }
        [Button("Selecionar próximo")]
        public void SelectNext()
        {
            _monsters.RemoveAll(m => m == null);
            if (_monsters.Count > 0) selected = _monsters[(_monsters.IndexOf(selected) + 1) % _monsters.Count];
        }
        [Button("Criar civil para testar infecção")]
        public void SpawnCivilian()
        {
            if (!Ready()) return;
            Vector3 p = Player.position + Player.forward * 5f + Player.right * 2f;
            if (!NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule); go.name = "Civil de teste — alvo de conversão";
            go.transform.position = hit.position; go.GetComponent<CapsuleCollider>().center = Vector3.up * .9f;
            var child = go.GetComponent<MeshFilter>(); Destroy(child); Destroy(go.GetComponent<MeshRenderer>());
            var model = Instantiate(catalog.entries.First(e => e.species == NpcSpecies.Zombie).model, go.transform, false);
            _civilians.Add(go.transform);
        }
        public bool TryConvertCivilian(Transform target)
        {
            if (!Ready() || !_civilians.Contains(target)) return false;
            int zombies = _monsters.Count(m => m != null && m.IsAlive && m.Species == NpcSpecies.Zombie);
            if (!_conversion.TryConvertTarget((ulong)target.GetInstanceID(), zombies, Time.timeAsDouble, _rng)) return false;
            var entry = catalog.entries.First(e => e.species == NpcSpecies.Zombie);
            Spawn(entry, target.position);
            target.gameObject.SetActive(false);
            Status = "Civil convertido usando a chance, cooldown e limite reais do serviço de zumbis.";
            return true;
        }
        [Button("Restaurar jogador")]
        public void ResetPlayer()
        {
            if (Player == null) return;
            Player.GetComponent<EnemyArenaPlayer>()?.Restore(playerStart != null ? playerStart.position : Vector3.up);
        }
        [Button("Limpar inimigos e civis"), GUIColor(1f, .65f, .4f)]
        public void ClearEnemies()
        {
            if (!Application.isPlaying) return;
            foreach (var m in _monsters) if (m != null) Destroy(m.gameObject);
            foreach (var c in _civilians) if (c != null) Destroy(c.gameObject);
            _monsters.Clear(); _civilians.Clear(); _conversion.Reset(); selected = null;
        }
        private void OnDestroy()
        {
            ClearEnemies();
            if (_ownsSession && network != null && network.IsListening) network.Shutdown();
            if (Instance == this) Instance = null;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        private void OnDrawGizmos()
        {
            if (selected == null) return;
            Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(selected.transform.position, selected.EffectiveAcquisitionRange);
            if (selected.CurrentTarget != null) Gizmos.DrawLine(selected.transform.position + Vector3.up, selected.CurrentTarget.position + Vector3.up);
        }
    }
}
