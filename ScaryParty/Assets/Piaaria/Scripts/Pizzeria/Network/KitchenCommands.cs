using Unity.Netcode;
using UnityEngine;
using ScaryParty.Pizzeria.Composition;
using ScaryParty.Pizzeria.Domain.Models;
using ScaryParty.Pizzeria.Domain.Services;
using ScaryParty.Pizzeria.Domain.Types;

namespace ScaryParty.Pizzeria.Network
{
    public class KitchenCommands : NetworkBehaviour
    {
        public static KitchenCommands Instance { get; private set; }

        private void Awake()
        {
            if (Application.isPlaying && transform.root != null && transform.root.name == "__City__")
                return;
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            PizzeriaSession.Kitchen = this;
        }

        public override void OnNetworkDespawn()
        {
            if (PizzeriaSession.Kitchen == this)
                PizzeriaSession.Kitchen = null;
        }

        private static bool RejectIfCannotActServer(ulong sender)
        {
            var handler = PizzeriaCommandHandler.Instance;
            if (handler != null && !handler.CanPlayerPerformGameplayActionServer(sender, out string reason, requireOpenShift: true))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, reason, true);
                return true;
            }
            return false;
        }

        [ServerRpc(RequireOwnership = false)]
        public void DispenseIngredientServerRpc(int storageId, int ingredientDefId, HandSlotIndex hand, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            // 1. Validar jogador e posição
            Vector3 playerPos = PlayerContextResolver.GetPlayerPosition(sender);
            if (!StationRegistry.TryGetStation(storageId, out var storageTrans))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Armazenamento não registrado.", true);
                return;
            }
            if (!InteractionValidator.ValidateDistanceAndSight(sender, storageTrans.position, root.Config.interactDistance, root.Config.serverDistanceTolerance))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Você está muito longe do armazenamento.", true);
                return;
            }

            // 2. Validar mão explícita (auto-bandoleira para Escopeta ou erro se mão ocupada)
            if (PizzeriaCommandHandler.Instance != null &&
                !PizzeriaCommandHandler.Instance.TryPrepareHandForItemOrToolPickupServer(sender, hand, out string handWeaponErr))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, handWeaponErr, true);
                return;
            }
            var targetHand = LocationRef.InHand(sender, hand);
            if (TransferService.IsLocationOccupied(root.DomainState, targetHand))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "A mão selecionada já está ocupada.", true);
                return;
            }

            // 3. Executar no domínio
            var res = TransferService.DispenseFromStorage(root.DomainState, root.Catalog, storageId, ingredientDefId, sender, hand);
            if (!res.Success)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, res.Message, true);
                return;
            }

            // 4. Commit e Notificação
            CommitAndReplicate();
        }

        [ServerRpc(RequireOwnership = false)]
        public void TransferItemServerRpc(ulong itemIdVal, byte targetLocType, ulong targetHolderId, int targetSlotId, float x = 0f, float y = 0f, float z = 0f, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            var itemId = new ItemId(itemIdVal);
            if (!root.DomainState.Items.TryGetValue(itemId, out var item))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Item não encontrado.", true);
                return;
            }

            var destType = (LocationType)targetLocType;
            ulong actualHolderId = targetHolderId;

            // Se destino for mão, o solicitante só pode colocar em sua própria mão
            if (destType == LocationType.Hand)
            {
                actualHolderId = sender;
                if (PizzeriaCommandHandler.Instance != null &&
                    !PizzeriaCommandHandler.Instance.TryPrepareHandForItemOrToolPickupServer(sender, (HandSlotIndex)targetSlotId, out string handErr))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, handErr, true);
                    return;
                }
                if (PizzeriaNetworkState.Instance != null && PizzeriaNetworkState.Instance.IsHandOccupiedByWeapon(sender, targetSlotId))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Esta mão está ocupada pela arma equipada.", true);
                    return;
                }
            }

            // Não permitir retirar item da mão de outro jogador
            if (item.Location.Type == LocationType.Hand && item.Location.HolderId != sender)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Você não pode pegar um item da mão de outro jogador.", true);
                return;
            }

            // Validação de proximidade da bancada de origem
            if (item.Location.Type == LocationType.StationSlot)
            {
                if (!StationRegistry.TryGetStation((int)item.Location.HolderId, out var srcStationTrans))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Bancada de origem não registrada.", true);
                    return;
                }
                if (!InteractionValidator.ValidateDistanceAndSight(sender, srcStationTrans.position, root.Config.interactDistance, root.Config.serverDistanceTolerance))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Muito longe da bancada de origem.", true);
                    return;
                }
            }

            var destination = new LocationRef(destType, actualHolderId, targetSlotId, x, y, z);

            // Validação de proximidade se o destino for estação
            if (destination.Type == LocationType.StationSlot)
            {
                if (!StationRegistry.TryGetStation((int)destination.HolderId, out var stationTrans))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Bancada de destino não registrada.", true);
                    return;
                }
                if (!InteractionValidator.ValidateDistanceAndSight(sender, stationTrans.position, root.Config.interactDistance, root.Config.serverDistanceTolerance))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Muito longe da bancada de destino.", true);
                    return;
                }
            }

            var res = TransferService.TransferItem(root.DomainState, itemId, destination, sender);
            if (!res.Success)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, res.Message, true);
                return;
            }

            CommitAndReplicate();
        }

        public void TransferItem(ulong itemIdVal, LocationRef destination)
        {
            TransferItemServerRpc(itemIdVal, (byte)destination.Type, destination.HolderId, destination.SlotId, destination.WorldX, destination.WorldY, destination.WorldZ);
        }

        [ServerRpc(RequireOwnership = false)]
        public void TransferToolServerRpc(ulong toolIdVal, byte targetLocType, ulong targetHolderId, int targetSlotId, float x = 0f, float y = 0f, float z = 0f, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            var toolId = new ToolItemId(toolIdVal);
            if (!root.DomainState.Tools.TryGetValue(toolId, out var toolState))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Utensílio não encontrado.", true);
                return;
            }

            var destType = (LocationType)targetLocType;
            ulong actualHolderId = targetHolderId;

            // Se destino for mão, o solicitante só pode colocar em sua própria mão
            if (destType == LocationType.Hand)
            {
                actualHolderId = sender;
                if (PizzeriaCommandHandler.Instance != null &&
                    !PizzeriaCommandHandler.Instance.TryPrepareHandForItemOrToolPickupServer(sender, (HandSlotIndex)targetSlotId, out string handErr))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, handErr, true);
                    return;
                }
                if (PizzeriaNetworkState.Instance != null && PizzeriaNetworkState.Instance.IsHandOccupiedByWeapon(sender, targetSlotId))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Esta mão está ocupada pela arma equipada.", true);
                    return;
                }
            }

            // Não permitir retirar utensílio da mão de outro jogador
            if (toolState.Location.Type == LocationType.Hand && toolState.Location.HolderId != sender)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Você não pode pegar um utensílio da mão de outro jogador.", true);
                return;
            }

            // Validação de proximidade da bancada de origem
            if (toolState.Location.Type == LocationType.StationSlot)
            {
                if (!StationRegistry.TryGetStation((int)toolState.Location.HolderId, out var srcStationTrans))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Bancada de origem não registrada.", true);
                    return;
                }
                if (!InteractionValidator.ValidateDistanceAndSight(sender, srcStationTrans.position, root.Config.interactDistance, root.Config.serverDistanceTolerance))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Muito longe da bancada de origem.", true);
                    return;
                }
            }

            var destination = new LocationRef(destType, actualHolderId, targetSlotId, x, y, z);

            // Validação de proximidade se o destino for estação
            if (destination.Type == LocationType.StationSlot)
            {
                if (!StationRegistry.TryGetStation((int)destination.HolderId, out var stationTrans))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Bancada de destino não registrada.", true);
                    return;
                }
                if (!InteractionValidator.ValidateDistanceAndSight(sender, stationTrans.position, root.Config.interactDistance, root.Config.serverDistanceTolerance))
                {
                    PizzeriaSession.Notifier?.NotifyClient(sender, "Muito longe da bancada de destino.", true);
                    return;
                }
            }

            var res = TransferService.TransferTool(root.DomainState, toolId, destination, sender, root.Clock.Now);
            if (!res.Success)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, res.Message, true);
                return;
            }

            CommitAndReplicate();
        }

        public void TransferTool(ulong toolIdVal, LocationRef destination)
        {
            TransferToolServerRpc(toolIdVal, (byte)destination.Type, destination.HolderId, destination.SlotId, destination.WorldX, destination.WorldY, destination.WorldZ);
        }

        [ServerRpc(RequireOwnership = false)]
        public void AddIngredientToPizzaServerRpc(ulong pizzaIdVal, ulong ingredientIdVal, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            var pizzaId = new ItemId(pizzaIdVal);
            var ingId = new ItemId(ingredientIdVal);

            if (!root.DomainState.Items.TryGetValue(pizzaId, out var pizza) || !root.DomainState.Items.TryGetValue(ingId, out var ingredient))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Item não encontrado.", true);
                return;
            }

            if (pizza.Location.Type != LocationType.StationSlot ||
                !StationRegistry.TryGetStation((int)pizza.Location.HolderId, out var station) || station == null ||
                !InteractionValidator.ValidateDistanceAndSight(sender, station.position,
                    root.Config.interactDistance, root.Config.serverDistanceTolerance))
                return;

            float duration = root.Config.addIngredientDuration;
            if (duration <= 0f)
                duration = root.Catalog.Processes.TryGetValue(1, out var dough) ? dough.BaseDuration : 3f;
            var result = PizzaAssemblyService.Begin(root.DomainState, pizzaId, ingId, sender,
                (float)root.Clock.Now, Mathf.Max(0.1f, duration));
            if (result.Success)
                CommitAndReplicate();
            else
                PizzeriaSession.Notifier?.NotifyClient(sender, result.Message, true);
        }

        [ServerRpc(RequireOwnership = false)]
        public void BeginProcessServerRpc(int stationId, int slotIndex, int processId, ulong toolIdVal, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            if (!StationRegistry.TryGetStation(stationId, out var stTrans) || stTrans == null ||
                !InteractionValidator.ValidateDistanceAndSight(sender, stTrans.position, root.Config.interactDistance, root.Config.serverDistanceTolerance))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Muito longe da bancada.", true);
                return;
            }

            var slotId = new StationSlotId(stationId, slotIndex);
            var itemLoc = LocationRef.InStation(stationId, slotIndex);
            ItemId inputItemId = ItemId.None;
            foreach (var item in root.DomainState.Items.Values)
            {
                if (item.Location.Equals(itemLoc)) { inputItemId = item.Id; break; }
            }

            if (!inputItemId.IsValid)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Bancada vazia.", true);
                return;
            }

            var toolId = new ToolItemId(toolIdVal);
            var res = root.ProcessingService.BeginOperation(
                root.DomainState, slotId, OperationKind.Process, ResumePolicy.Resumable,
                inputItemId, toolId, processId, sender, root.Catalog, (float)root.Clock.Now, root.Config.workLeaseSeconds);

            if (res.Success && root.DomainState.ActiveOperations.TryGetValue(slotId, out var started))
            {
                started.InitiatorClientId = sender;
                started.WorkerId = OperationState.ServerWorker;
                if (root.DomainState.Items.TryGetValue(started.InputItemId, out var lockedInput))
                {
                    lockedInput.ReservedByHold = OperationState.ServerWorker;
                    lockedInput.Revision++;
                }
                started.Progress.LeaseExpiry = (float)root.Clock.Now + started.Progress.Duration + 1f;
                if (started.ToolItemId.IsValid && root.DomainState.Tools.TryGetValue(started.ToolItemId, out var workTool))
                {
                    workTool.ReleaseLease(sender);
                    workTool.TryAcquireLease(OperationState.ServerWorker, (float)root.Clock.Now, started.Progress.Duration + 1f);
                }
                started.Revision++;
                root.DomainState.IncrementRevision();
            }

            if (!res.Success)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, res.Message, true);
                return;
            }

            CommitAndReplicate();
        }

        [ServerRpc(RequireOwnership = false)]
        public void HeartbeatProcessServerRpc(int stationId, int slotIndex, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;

            var slotId = new StationSlotId(stationId, slotIndex);
            if (root.DomainState.ActiveOperations.TryGetValue(slotId, out var op) && op.WorkerId == OperationState.ServerWorker)
                return;
            root.ProcessingService.Heartbeat(root.DomainState, slotId, sender, (float)root.Clock.Now, root.Config.workLeaseSeconds);
        }

        [ServerRpc(RequireOwnership = false)]
        public void CancelProcessServerRpc(int stationId, int slotIndex, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;

            var slotId = new StationSlotId(stationId, slotIndex);
            if (root.DomainState.ActiveOperations.TryGetValue(slotId, out var op) && op.WorkerId == OperationState.ServerWorker)
                return;
            root.ProcessingService.CancelOperation(root.DomainState, slotId, sender, (float)root.Clock.Now);
            CommitAndReplicate();
        }

        private static int ResolvePrimaryOvenStationId(PizzeriaRoot root)
        {
            if (root != null)
            {
                var oven = root.GetComponentInChildren<ScaryParty.Pizzeria.Stations.OvenStation>(true);
                if (oven != null && oven.stationId > 0) return oven.stationId;
            }
            return 1;
        }

        [ServerRpc(RequireOwnership = false)]
        public void InsertOvenServerRpc(ulong pizzaIdVal, int slotIndex, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            var pizzaId = new ItemId(pizzaIdVal);
            if (!root.DomainState.Items.TryGetValue(pizzaId, out var pizza) ||
                pizza.Location.Type != LocationType.Hand ||
                pizza.Location.HolderId != sender)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Pizza não está na sua mão.", true);
                return;
            }

            if (pizza.IsBoxed || !pizza.IsPizzaLike)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Apenas pizzas não embaladas podem ir ao forno.", true);
                return;
            }

            if (pizza.CookingStage == CookingStage.Burned)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Pizza queimada não pode voltar ao forno.", true);
                return;
            }

            if (pizza.ReservedByHold != ItemState.NoHoldOwner && pizza.ReservedByHold != sender)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Pizza reservada por outro processo.", true);
                return;
            }

            int ovenStationId = ResolvePrimaryOvenStationId(root);
            var slotId = new StationSlotId(ovenStationId, slotIndex);
            float bakeDuration = pizza.CapturedCookDuration > 0.1f
                ? pizza.CapturedCookDuration
                : (root.Config != null ? root.Config.defaultBakeDuration : 15f);
            float burnGrace = root.Config != null ? root.Config.ovenBurnGraceDuration : 12f;

            var res = root.ProcessingService.InsertOven(pizzaId, slotId, root.DomainState, bakeDuration, root.Clock, burnGrace);
            if (!res.Success)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, res.Message, true);
                return;
            }

            CommitAndReplicate();
        }

        [ServerRpc(RequireOwnership = false)]
        public void RemoveOvenServerRpc(int slotIndex, HandSlotIndex targetHand, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            if (PizzeriaCommandHandler.Instance != null &&
                !PizzeriaCommandHandler.Instance.TryPrepareHandForItemOrToolPickupServer(sender, targetHand, out string ovenHandErr))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, ovenHandErr, true);
                return;
            }

            int ovenStationId = ResolvePrimaryOvenStationId(root);
            var slotId = new StationSlotId(ovenStationId, slotIndex);
            var handLoc = LocationRef.InHand(sender, targetHand);
            if (TransferService.IsLocationOccupied(root.DomainState, handLoc))
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, "Sua mão está ocupada.", true);
                return;
            }

            float burnGrace = root.Config != null ? root.Config.ovenBurnGraceDuration : 12f;
            var res = root.ProcessingService.RemoveOven(slotId, handLoc, root.DomainState, root.Clock, burnGrace);
            if (!res.Success)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, res.Message, true);
                return;
            }

            CommitAndReplicate();
        }

        [ServerRpc(RequireOwnership = false)]
        public void BeginPackageServerRpc(ulong pizzaIdVal, int stationId, int slotIndex, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            var slotId = new StationSlotId(stationId, slotIndex);
            var pizzaId = new ItemId(pizzaIdVal);

            var res = root.ProcessingService.BeginOperation(
                root.DomainState, slotId, OperationKind.Package, ResumePolicy.ResetOnCancel,
                pizzaId, ToolItemId.None, 0, sender, root.Catalog, (float)root.Clock.Now, root.Config.workLeaseSeconds, root.Config.packagingDuration);

            if (!res.Success)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, res.Message, true);
                return;
            }

            CommitAndReplicate();
        }

        [ServerRpc(RequireOwnership = false)]
        public void BeginDiscardHoldServerRpc(ulong itemIdVal, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;
            if (RejectIfCannotActServer(sender)) return;

            var res = root.PlayerHoldService.BeginDiscard(
                root.DomainState, sender, new ItemId(itemIdVal), root.Config.discardDuration, (float)root.Clock.Now, root.Config.workLeaseSeconds);

            if (!res.Success)
            {
                PizzeriaSession.Notifier?.NotifyClient(sender, res.Message, true);
                return;
            }

            CommitAndReplicate();
        }

        [ServerRpc(RequireOwnership = false)]
        public void HeartbeatDiscardHoldServerRpc(ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;

            root.PlayerHoldService.Heartbeat(root.DomainState, sender, (float)root.Clock.Now, root.Config.workLeaseSeconds);
        }

        [ServerRpc(RequireOwnership = false)]
        public void CancelDiscardHoldServerRpc(ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var root = PizzeriaRoot.Instance;
            if (root == null || !root.IsServer || root.DomainState == null) return;

            root.PlayerHoldService.Cancel(root.DomainState, sender);
            CommitAndReplicate();
        }

        private void CommitAndReplicate()
        {
            PizzeriaCommandHandler.Instance?.CommitAndReplicate();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }
    }
}
