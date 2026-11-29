using UnityEngine;
using ScaryParty.Pizzeria.Domain.Types;
using ScaryParty.Pizzeria.Network;
using ScaryParty.Pizzeria.Presentation;
using ScaryParty.UI.Piaria.Presenters;

namespace ScaryParty.Pizzeria.Stations
{
    /// <summary>
    /// Quadro físico de operações/gestão na pizzaria (P5): abre o OperationsHub em Pedidos/Loja/Equipe.
    /// Durante PreparingNextNight, permite reabrir a tela de preparação/prontidão caso não esteja visível.
    /// Implementa IInteractable de forma independente para não duplicar IDs de StationView.
    /// </summary>
    public class ManagementBoardStation : MonoBehaviour, IInteractable
    {
        public string defaultTab = "orders";

        private static bool IsPreparingNextNight()
        {
            var net = PizzeriaNetworkState.Instance;
            return net != null && net.NightState.Value.Phase == (byte)NightPhase.PreparingNextNight;
        }

        public string InteractPrompt => IsPreparingNextNight()
            ? "[E] Preparar e Iniciar Noite"
            : "[E] Abrir Central de Gestão / Operações [J]";

        public void OnInteract(GameObject interactor)
        {
            if (IsPreparingNextNight())
            {
                var intermission = NightIntermissionPresenter.EnsureInstance();
                if (intermission != null && intermission.CanRenderIntermission)
                {
                    intermission.ShowIntermission();
                    return;
                }

                RunPreparationPresenter.EnsureInstance();
                return;
            }

            OperationsHubPresenter.EnsureInstance().Open(string.IsNullOrEmpty(defaultTab) ? "orders" : defaultTab);
        }

        public void OnFocus() { }
        public void OnLoseFocus() { }
    }
}
