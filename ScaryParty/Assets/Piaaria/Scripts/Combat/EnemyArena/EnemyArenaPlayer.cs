using System;
using StarterAssets;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;
namespace ScaryParty.Combat.Monsters
{
    /// <summary>Local arena equipment. Uses the production movement controller and damage contract,
    /// with diagnostic hitscan weapons so no pizza/run services are required.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class EnemyArenaPlayer : MonoBehaviour, IDamageable
    {
        public int CurrentHealth { get; private set; } = 100;
        public bool IsAlive => CurrentHealth > 0;
        private NetworkObject _networkObject;
        private ThirdPersonController _movement;
        private StarterAssetsInputs _inputs;
        private Camera _camera;
        private Label _hud;
        private PanelSettings _panel;
        private GameObject _hudObject;
        private float _nextShot;
        private bool _shotgun;
        private int _ammo = 12;
        private string _feedback = "";
        private LineRenderer _tracer;
        private Material _tracerMaterial;
        private float _tracerUntil;
        private bool Owner => _networkObject != null && _networkObject.IsOwner;
        private void Start()
        {
            _networkObject = GetComponent<NetworkObject>(); _movement = GetComponent<ThirdPersonController>(); _inputs = GetComponent<StarterAssetsInputs>();
            _camera = Camera.main;
            if (GetComponent<ScaryParty.Audio.AnimationAudioPlayer>() == null) gameObject.AddComponent<ScaryParty.Audio.AnimationAudioPlayer>();
            if (!Owner) return;
            SetCursor(true);
            _hudObject = new GameObject("Arena HUD");
            _panel = ScriptableObject.CreateInstance<PanelSettings>(); _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; _panel.referenceResolution = new Vector2Int(1920, 1080);
            var doc = _hudObject.AddComponent<UIDocument>(); doc.panelSettings = _panel;
            var root = doc.rootVisualElement; root.pickingMode = PickingMode.Ignore;
            _hud = new Label(); _hud.style.color = Color.white; _hud.style.fontSize = 18; _hud.style.marginLeft = 20; _hud.style.marginTop = 20;
            _hud.style.whiteSpace = WhiteSpace.Normal; root.Add(_hud);
            var crosshair = new Label("+"); crosshair.style.position = Position.Absolute; crosshair.style.left = Length.Percent(50); crosshair.style.top = Length.Percent(50); crosshair.style.color = Color.white; crosshair.style.fontSize = 24; root.Add(crosshair);
            _tracer = new GameObject("Arena tracer").AddComponent<LineRenderer>(); _tracer.useWorldSpace = true; _tracer.positionCount = 2; _tracer.startWidth = .025f; _tracer.endWidth = .008f;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _tracerMaterial = new Material(shader); _tracerMaterial.color = new Color(1f, .7f, .2f); _tracer.sharedMaterial = _tracerMaterial; _tracer.enabled = false;
        }
        private void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !locked;
            if (_inputs != null) { _inputs.cursorLocked = locked; _inputs.cursorInputForLook = locked; if (!locked) { _inputs.move = Vector2.zero; _inputs.look = Vector2.zero; _inputs.fire = false; } }
        }
        private void Update()
        {
            if (!Owner) return;
            var kb = Keyboard.current; var mouse = Mouse.current; var arena = EnemyArenaController.Instance;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetCursor(Cursor.lockState != CursorLockMode.Locked);
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) { SetCursor(true); return; }
            if (kb != null && Cursor.lockState == CursorLockMode.Locked)
            {
                if (kb.digit1Key.wasPressedThisFrame) { _shotgun = false; _ammo = 12; }
                if (kb.digit2Key.wasPressedThisFrame) { _shotgun = true; _ammo = 6; }
                if (kb.rKey.wasPressedThisFrame) { _ammo = _shotgun ? 6 : 12; ScaryParty.Audio.GameplaySoundLibrary.PlayReload(transform.position + Vector3.up, _shotgun); }
            }
            if (IsAlive && mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked && Time.time >= _nextShot)
            {
                if (_ammo > 0 || (arena != null && arena.infiniteAmmo)) Fire(); else _feedback = "Sem munição — R recarrega";
            }
            if (_tracer != null && Time.time > _tracerUntil) _tracer.enabled = false;
            if (_hud != null) _hud.text = $"Vida {CurrentHealth}/100   {(_shotgun ? "Escopeta" : "Pistola")}   Munição {_ammo}\n{_feedback}" + (arena != null ? $"\n{arena.SelectedState}" : "");
            if (transform.position.y < -8f && arena != null) arena.ResetPlayer();
        }
        private void LateUpdate()
        {
            if (!Owner || _camera == null || _movement == null || _movement.CinemachineCameraTarget == null) return;
            var target = _movement.CinemachineCameraTarget.transform;
            bool aiming = Mouse.current != null && Mouse.current.rightButton.isPressed && Cursor.lockState == CursorLockMode.Locked;
            Vector3 pivot = transform.position + Vector3.up * 1.55f;
            Quaternion rot = target.rotation;
            Vector3 back = rot * new Vector3(.45f, .15f, aiming ? -2.0f : -4f);
            float distance = back.magnitude;
            if (Physics.SphereCast(pivot, .18f, back.normalized, out var hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform)) distance = Mathf.Max(.4f, hit.distance - .1f);
            _camera.transform.SetPositionAndRotation(pivot + back.normalized * distance, rot);
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, aiming ? 45f : 65f, Time.deltaTime * 12f);
        }
        private void Fire()
        {
            if (_camera == null) return;
            _nextShot = Time.time + (_shotgun ? .8f : .25f);
            ScaryParty.Audio.GameplaySoundLibrary.PlayArenaShot(transform.position + Vector3.up * 1.2f, _shotgun);
            if (EnemyArenaController.Instance == null || !EnemyArenaController.Instance.infiniteAmmo) _ammo--;
            int pellets = _shotgun ? 6 : 1;
            for (int i = 0; i < pellets; i++)
            {
                Vector3 dir = _camera.transform.forward;
                if (_shotgun) { Vector2 spread = UnityEngine.Random.insideUnitCircle * .035f; dir = (dir + _camera.transform.right * spread.x + _camera.transform.up * spread.y).normalized; }
                var hits = Physics.RaycastAll(_camera.transform.position, dir, 70f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                Vector3 end = _camera.transform.position + dir * 70f;
                foreach (var hit in hits)
                {
                    if (hit.transform.IsChildOf(transform)) continue;
                    end = hit.point;
                    var damageable = hit.collider.GetComponentInParent<IDamageable>();
                    if (damageable != null && damageable.IsAlive)
                    {
                        damageable.ApplyDamageServer(new DamageEvent { Amount = _shotgun ? 12 : 25, Source = DamageSourceType.Firearm, InstigatorClientId = _networkObject.OwnerClientId, HitPoint = hit.point, HitNormal = hit.normal });
                        var monster = hit.collider.GetComponentInParent<MonsterNpcController>();
                        if (monster != null && EnemyArenaController.Instance != null) EnemyArenaController.Instance.selected = monster;
                        _feedback = $"Acertou {hit.transform.name}";
                    }
                    break;
                }
                if (_tracer != null) { _tracer.SetPosition(0, transform.position + Vector3.up * 1.2f); _tracer.SetPosition(1, end); _tracer.enabled = true; _tracerUntil = Time.time + .05f; }
            }
        }
        public void ApplyDamageServer(DamageEvent evt)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || !IsAlive) return;
            var arena = EnemyArenaController.Instance;
            if (arena != null && !arena.enemyDamage) return;
            _feedback = $"Recebeu {evt.Amount} de dano";
            if (arena != null && arena.invulnerable) { ScaryParty.Audio.GameplaySoundLibrary.PlayPain(transform.position + Vector3.up); return; }
            CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.Max(0, evt.Amount));
            if (IsAlive) ScaryParty.Audio.GameplaySoundLibrary.PlayPain(transform.position + Vector3.up);
            else ScaryParty.Audio.GameplaySoundLibrary.PlayDeath(transform.position + Vector3.up);
            if (!IsAlive) { _movement.enabled = false; _feedback = "Nocauteado — use Restaurar jogador no Inspector"; SetCursor(false); }
        }
        public void Restore(Vector3 position)
        {
            var cc = GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
            transform.position = position; if (cc != null) cc.enabled = true;
            CurrentHealth = 100; _ammo = _shotgun ? 6 : 12;
            if (_movement == null) _movement = GetComponent<ThirdPersonController>();
            if (_movement != null) _movement.enabled = true;
        }
        private void OnDestroy()
        {
            if (_hudObject != null) Destroy(_hudObject); if (_panel != null) Destroy(_panel);
            if (_tracer != null) Destroy(_tracer.gameObject); if (_tracerMaterial != null) Destroy(_tracerMaterial);
        }
    }
}
