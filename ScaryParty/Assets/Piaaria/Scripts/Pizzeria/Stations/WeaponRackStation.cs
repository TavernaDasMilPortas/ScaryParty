using ScaryParty.Combat;
using ScaryParty.Pizzeria.Network;
using ScaryParty.Pizzeria.Player;
using Unity.Netcode;
using UnityEngine;

namespace ScaryParty.Pizzeria.Stations
{
    public class WeaponRackStation : MonoBehaviour, IInteractable
    {
        public static WeaponRackStation Instance { get; private set; }
        public string InteractPrompt => "[E] Interaja com um slot individual da Armory";
        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        private void Start()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                PizzeriaCommandHandler.Instance?.EnsureDefaultWeaponsInitializedServer();
        }
        public void ConfigureVisuals(GameObject pistolVisual, GameObject shotgunVisual) { } // compatibility with authored exterior
        public void OnInteract(GameObject interactor) { }
        public void RequestInteractSlot(byte requestedWeaponType, uint requestedWeaponId = 0)
        {
            if (requestedWeaponId > 0)
                PizzeriaCommandHandler.Instance?.InteractWeaponRackByIdServerRpc(requestedWeaponType, requestedWeaponId);
            else PizzeriaCommandHandler.Instance?.InteractWeaponRackServerRpc(requestedWeaponType);
        }
        public void OnFocus() { }
        public void OnLoseFocus() { }
    }

    public class WeaponRackSlotInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private WeaponRackStation parentRack;
        [SerializeField] private WeaponType weaponType;
        [SerializeField] private uint weaponId;
        [SerializeField] private GameObject visual;
        public void Configure(WeaponRackStation rack, WeaponType type) => Configure(rack, type, type == WeaponType.Shotgun ? 3u : type == WeaponType.Club ? 4u : 1u, null);
        public void Configure(WeaponRackStation rack, WeaponType type, uint id, GameObject model)
        { parentRack = rack; weaponType = type; weaponId = id; visual = model; }
        private bool TryGet(out NetWeaponStateDto w)
        {
            var net = PizzeriaNetworkState.Instance;
            if (net != null && net.Weapons != null)
                for (int i = 0; i < net.Weapons.Count; i++) if (net.Weapons[i].WeaponId == weaponId) { w = net.Weapons[i]; return true; }
            w = default; return false;
        }
        private ulong LocalId => NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;
        private string Label => weaponType == WeaponType.Club ? "Porrete" : weaponType == WeaponType.Shotgun ? "Espingarda" : "Pistola #" + weaponId;
        public string InteractPrompt
        {
            get
            {
                if (!TryGet(out var w)) return "Sincronizando Armory...";
                if (w.IsAvailableOnRack) return "[E] Pegar " + Label + (weaponType == WeaponType.Club ? "" : $" ({w.CurrentMagAmmo}/{w.RackReserveAmmo})");
                if (w.OwnerClientId == LocalId) return "[E] Devolver " + Label;
                return Label + " em uso";
            }
        }
        private void Update()
        {
            if (visual != null)
            {
                bool visible = TryGet(out var w) && w.IsAvailableOnRack;
                if (visual.activeSelf != visible) visual.SetActive(visible);
            }
        }
        public void OnInteract(GameObject interactor)
        {
            if (parentRack == null || !TryGet(out var w)) return;
            if (w.IsAvailableOnRack) parentRack.RequestInteractSlot((byte)weaponType, weaponId);
            else if (w.OwnerClientId == LocalId) parentRack.RequestInteractSlot(0, weaponId);
        }
        public void OnFocus() { }
        public void OnLoseFocus() { }
    }
}
