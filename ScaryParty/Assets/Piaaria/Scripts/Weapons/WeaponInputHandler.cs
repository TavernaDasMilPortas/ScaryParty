using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using StarterAssets;

[RequireComponent(typeof(WeaponController))]
public class WeaponInputHandler : MonoBehaviour
{
    [Header("Settings (Temporariamente Desativados)")]
    [Tooltip("Habilita ou desabilita os controles de arma por hora.")]
    public bool enableWeaponControls = false;

    [Tooltip("Habilita ou desabilita a troca de arma via scroll do mouse por hora.")]
    public bool enableWeaponScroll = false;

    private WeaponController weaponController;
    private StarterAssetsInputs starterAssetsInputs;
    private Unity.Netcode.NetworkObject netObj;
    private bool _wasFirePressed = false;
    private bool _requireFireRelease = false;
    private float _queuedUntil = -1f;
#if ENABLE_INPUT_SYSTEM
    private PlayerInput _playerInput;
#endif

    private void Start()
    {
        weaponController = GetComponent<WeaponController>();
        starterAssetsInputs = GetComponent<StarterAssetsInputs>();
        netObj = GetComponent<Unity.Netcode.NetworkObject>();
#if ENABLE_INPUT_SYSTEM
        _playerInput = GetComponent<PlayerInput>();
#endif
    }

    private void Update()
    {
        if (netObj != null && !netObj.IsOwner) return;
        if (starterAssetsInputs == null) return;

        // Se os controles de armas estiverem desativados por hora:
        if (!enableWeaponControls)
        {
            starterAssetsInputs.scrollWeapon = 0f;
            starterAssetsInputs.aim = false;
            starterAssetsInputs.fire = false;
            _wasFirePressed = false;
            _requireFireRelease = true;
            _queuedUntil = -1f;
            return;
        }

        if (starterAssetsInputs.IsInputBlockedByMenu || IsUiBlockingWeaponInput())
        {
            starterAssetsInputs.scrollWeapon = 0f;
            starterAssetsInputs.aim = false;
            starterAssetsInputs.fire = false;
            _wasFirePressed = false;
            _requireFireRelease = true;
            _queuedUntil = -1f;
            weaponController?.StopAim();
            return;
        }

        // Scroll (Troca de arma)
        if (enableWeaponScroll)
        {
            if (starterAssetsInputs.scrollWeapon > 0)
            {
                weaponController.CycleWeapon(1);
                starterAssetsInputs.scrollWeapon = 0; // reset
            }
            else if (starterAssetsInputs.scrollWeapon < 0)
            {
                weaponController.CycleWeapon(-1);
                starterAssetsInputs.scrollWeapon = 0; // reset
            }
        }
        else
        {
            starterAssetsInputs.scrollWeapon = 0; // reset para não acumular
        }

        // Read the real action state, not the booleans cleared by UI gates.
        bool aimPressed = starterAssetsInputs.aim;
        bool firePressed = starterAssetsInputs.fire;
#if ENABLE_INPUT_SYSTEM
        var fireAction = _playerInput != null && _playerInput.actions != null ? _playerInput.actions.FindAction("Fire", false) : null;
        var aimAction = _playerInput != null && _playerInput.actions != null ? _playerInput.actions.FindAction("Aim", false) : null;
        if (fireAction != null) firePressed = fireAction.IsPressed();
        if (aimAction != null) aimPressed = aimAction.IsPressed();
#endif
        if (aimPressed)
        {
            weaponController.StartAim();
        }
        else
        {
            weaponController.StopAim();
        }

        // Fire: semiautomático por borda de pressionamento; automático apenas se configurado na arma
        if (_requireFireRelease)
        {
            if (!firePressed)
            {
                _requireFireRelease = false;
            }
            _wasFirePressed = firePressed;
            return;
        }

        bool shouldFire = weaponController != null && weaponController.IsCurrentWeaponAutomatic
            ? firePressed
            : (firePressed && !_wasFirePressed);

        if (shouldFire) _queuedUntil = Time.unscaledTime + .18f;
        if (_queuedUntil >= Time.unscaledTime && weaponController != null && weaponController.TryTriggerFire()) _queuedUntil = -1f;

        _wasFirePressed = firePressed;
    }

    public void SetWeaponControlsEnabled(bool enabled)
    {
        enableWeaponControls = enabled;
        if (!enabled && starterAssetsInputs != null)
        {
            starterAssetsInputs.scrollWeapon = 0f;
            starterAssetsInputs.aim = false;
            starterAssetsInputs.fire = false;
            if (weaponController != null)
            {
                weaponController.StopAim();
                _requireFireRelease = true;
                _queuedUntil = -1f;
            }
        }
    }

    public void SetWeaponScrollEnabled(bool enabled)
    {
        enableWeaponScroll = enabled;
        if (!enabled && starterAssetsInputs != null)
        {
            starterAssetsInputs.scrollWeapon = 0f;
        }
    }

    private static bool IsUiBlockingWeaponInput()
    {
        if (ScaryParty.Pizzeria.Presentation.GameplayInputGate.IsLocked ||
            Cursor.lockState != CursorLockMode.Locked ||
            Cursor.visible)
            return true;

        if ((Time.unscaledTime - ScaryParty.Pizzeria.Presentation.GameplayInputGate.LastUnlockUnscaledTime) < 0.12f)
            return true;

        return false;
    }
}
