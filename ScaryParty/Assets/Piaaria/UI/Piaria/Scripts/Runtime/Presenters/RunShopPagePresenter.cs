using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;
using ScaryParty.Pizzeria.Domain.Services;
using ScaryParty.Pizzeria.Network;
using ScaryParty.UI.Piaria.Core;

namespace ScaryParty.UI.Piaria.Presenters
{
    /// <summary>
    /// Controlador das páginas Loja (3x2) e Preparar (resumo de votos + equipe + Pronto).
    /// </summary>
    public sealed class RunShopPagePresenter
    {
        private readonly VisualElement _shopSection;
        private readonly VisualElement _prepareSection;
        private readonly Label _activeUpgradesLabel;
        private readonly VisualElement _shopGrid;
        private readonly Label _votesSummaryLabel;
        private readonly VisualElement _shortcutsRow;
        private readonly VisualElement _teamCardsContainer;
        private readonly Button _readyBtn;
        private readonly Dictionary<ulong, bool> _lastReady = new Dictionary<ulong, bool>();
        private VisualElement _progressClip;
        private Label _progressText;
        private string _teamSignature;
        private readonly Action<NightIntermissionPresenter.TabPage> _navigateTab;

        // Estado pendente compartilhado fora da instância da página para sobreviver a trocas de aba
        private static string _pendingOfferId = string.Empty;
        private static string _pendingRequestId = string.Empty;
        private static float _pendingStartedAtRealtime;
        private static int _nextRequestSeq;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _pendingOfferId = string.Empty;
            _pendingRequestId = string.Empty;
            _pendingStartedAtRealtime = 0f;
            _nextRequestSeq = 0;
        }

        public static bool IsPendingExpired(string pendingOfferId, float startedAtRealtime, float nowRealtime, float timeoutSeconds = 8f)
        {
            return !string.IsNullOrEmpty(pendingOfferId) && (nowRealtime - startedAtRealtime) > timeoutSeconds;
        }
        private IVisualElementScheduledItem _pendingTimeoutCheck;
        private readonly List<Button> _shopBuyButtons = new List<Button>();
        private readonly Dictionary<string, VisualElement> _shopCardsByOfferId = new Dictionary<string, VisualElement>(StringComparer.Ordinal);

        public RunShopPagePresenter(VisualElement pageRoot, Action<NightIntermissionPresenter.TabPage> navigateTab)
        {
            _navigateTab = navigateTab;
            _shopSection = pageRoot.Q<VisualElement>("shop-section");
            _prepareSection = pageRoot.Q<VisualElement>("prepare-section");
            _activeUpgradesLabel = pageRoot.Q<Label>("shop-active-upgrades");
            _shopGrid = pageRoot.Q<VisualElement>("shop-items-grid");
            _votesSummaryLabel = pageRoot.Q<Label>("prepare-votes-summary");
            _shortcutsRow = pageRoot.Q<VisualElement>("prepare-shortcuts-row");
            _teamCardsContainer = pageRoot.Q<VisualElement>("prepare-team-cards");
            _readyBtn = pageRoot.Q<Button>("prepare-ready-btn");
            if (_readyBtn != null) UIToolkitTweenService.BindInteractiveFeedback(_readyBtn, 1.008f, 0.97f);
            if (_teamCardsContainer != null && _teamCardsContainer.parent != null)
            {
                var progress = new VisualElement { pickingMode = PickingMode.Ignore };
                progress.AddToClassList("intermission-ready-progress");
                _progressClip = new VisualElement { pickingMode = PickingMode.Ignore };
                _progressClip.AddToClassList("intermission-ready-progress-clip");
                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.AddToClassList("intermission-ready-progress-fill");
                _progressClip.Add(fill);
                progress.Add(_progressClip);
                _progressText = new Label("0/0") { pickingMode = PickingMode.Ignore };
                _progressText.AddToClassList("intermission-ready-progress-text");
                progress.Add(_progressText);
                _teamCardsContainer.parent.Add(progress);
            }
        }

        public void Bind(bool isPrepareTab, PizzeriaNetworkState net)
        {
            if (net == null) return;

            if (_shopSection != null)
                _shopSection.style.display = isPrepareTab ? DisplayStyle.None : DisplayStyle.Flex;
            if (_prepareSection != null)
                _prepareSection.style.display = isPrepareTab ? DisplayStyle.Flex : DisplayStyle.None;

            if (!isPrepareTab) BindShop(net);
            else BindPrepare(net);
        }

        private void BindShop(PizzeriaNetworkState net)
        {
            var run = net.RunState.Value;
            int budget = net.RestaurantBudget.Value;
            var icons = NightIntermissionIconCatalog.ResolveActive();

            if (_activeUpgradesLabel != null)
            {
                string oven = run.HasOvenTimer ? "Timer de Forno ✓" : "Timer de Forno (não)";
                string bag = $"Mochila +{run.ExtraBackpackCapacity}";
                _activeUpgradesLabel.text = $"Caixa: R$ {budget}  |  {oven}  |  {bag}";
            }

            if (_shopGrid == null) return;
            UIToolkitTweenService.KillTweensRecursive(_shopGrid);
            _shopGrid.Clear();
            _shopBuyButtons.Clear();
            _shopCardsByOfferId.Clear();

            // Timeout defensivo apenas para destravar UI em queda de rede, nunca reenvia compra.
            if (IsPendingExpired(_pendingOfferId, _pendingStartedAtRealtime, Time.realtimeSinceStartup))
            {
                _pendingOfferId = string.Empty;
                _pendingRequestId = string.Empty;
            }

            if (!string.IsNullOrEmpty(_pendingOfferId))
            {
                EnsurePendingTimeoutScheduled();
            }
            else
            {
                StopPendingTimeoutSchedule();
            }

            bool hasAnyPending = !string.IsNullOrEmpty(_pendingOfferId);
            bool isLocked = run.IntermissionStage >= (byte)IntermissionStage.Locked;

            for (int i = 0; i < net.RunShopOffers.Count; i++)
            {
                var offer = net.RunShopOffers[i];
                string offerId = offer.OfferId.ToString();
                bool isPending = string.Equals(_pendingOfferId, offerId, StringComparison.Ordinal);

                var card = new VisualElement();
                card.AddToClassList("modifier-card");
                card.AddToClassList("shop-modifier-card");
                card.style.width = Length.Percent(31f);
                card.style.marginBottom = 5f;
                _shopCardsByOfferId[offerId] = card;

                var top = new VisualElement();
                top.AddToClassList("modifier-card-top");
                var icon = new Label(icons != null ? icons.ResolveSymbol(offerId, RunModifierKind.PermanentUpgrade) : "🛒") { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("modifier-card-icon");
                top.Add(icon);
                top.Add(new Label($"Nv. {offer.CurrentLevel}/{offer.MaxLevel}") { pickingMode = PickingMode.Ignore });

                var title = new Label(offer.DisplayName.ToString());
                title.AddToClassList("modifier-card-title");
                string lockReason = offer.LockReason.ToString();
                string descText = offer.Description.ToString();
                if (!offer.CanPurchase && !string.IsNullOrEmpty(lockReason))
                {
                    descText = $"{descText}\n({lockReason})";
                }
                var desc = new Label(descText);
                desc.AddToClassList("modifier-card-desc");

                var footer = new VisualElement();
                footer.AddToClassList("modifier-card-footer");
                footer.Add(new Label($"R$ {offer.EffectiveCost}"));

                bool canBuy = offer.CanPurchase && !hasAnyPending && !isLocked && budget >= offer.EffectiveCost;
                string btnLabel;
                if (isPending) btnLabel = "...";
                else if (isLocked) btnLabel = "TRAVADA";
                else if (!offer.CanPurchase)
                    btnLabel = (offer.MaxLevel > 0 && offer.CurrentLevel >= offer.MaxLevel) ? "MÁX." : "BLOQ.";
                else if (budget < offer.EffectiveCost) btnLabel = "SEM CAIXA";
                else btnLabel = "COMPRAR";

                Button buyBtn = null;
                buyBtn = new Button(() =>
                {
                    if (!canBuy || !string.IsNullOrEmpty(_pendingOfferId))
                    {
                        UIToolkitTweenService.ShakeReject(card);
                        NightIntermissionFeelBridge.Play(NightUIFeedbackId.ShopItemPurchaseReject, FeedbackPriority.High);
                        return;
                    }
                    _pendingOfferId = offerId;
                    _pendingRequestId = $"req_{++_nextRequestSeq}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
                    _pendingStartedAtRealtime = Time.realtimeSinceStartup;
                    EnsurePendingTimeoutScheduled();

                    for (int b = 0; b < _shopBuyButtons.Count; b++)
                    {
                        _shopBuyButtons[b].SetEnabled(false);
                    }
                    if (buyBtn != null) buyBtn.text = "...";

                    NightIntermissionFeelBridge.Play(NightUIFeedbackId.ShopItemPurchasePending, FeedbackPriority.Normal);
                    PizzeriaCommandHandler.Instance?.PurchaseRunShopOfferCorrelatedServerRpc(
                        new FixedString64Bytes(offerId),
                        new FixedString64Bytes(_pendingRequestId));
                })
                {
                    text = btnLabel,
                    tooltip = lockReason
                };
                buyBtn.AddToClassList("modifier-card-btn");
                buyBtn.SetEnabled(canBuy);
                _shopBuyButtons.Add(buyBtn);
                UIToolkitTweenService.BindInteractiveFeedback(buyBtn, 1.008f, 0.97f);
                card.RegisterCallback<PointerEnterEvent>(_ => NightIntermissionFeelBridge.Play(NightUIFeedbackId.ShopItemHover, FeedbackPriority.Low));

                footer.Add(buyBtn);
                card.Add(top);
                card.Add(title);
                card.Add(desc);
                card.Add(footer);
                _shopGrid.Add(card);
            }
        }

        private void BindPrepare(PizzeriaNetworkState net)
        {
            ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0UL;
            bool hasH = false, hasO = false, isReady = false;
            string hId = "-", oId = "-";

            for (int i = 0; i < net.RunPlayerStates.Count; i++)
            {
                var p = net.RunPlayerStates[i];
                if (p.ClientId != localId) continue;
                hasH = p.HasVotedHindrance;
                hasO = p.HasVotedOpportunity;
                isReady = p.IsReady;
                if (hasH) hId = p.VotedHindranceId.ToString();
                if (hasO) oId = p.VotedOpportunityId.ToString();
                break;
            }

            if (_votesSummaryLabel != null)
            {
                string hName = ResolveVoteOptionDisplayName(net, hId);
                string oName = ResolveVoteOptionDisplayName(net, oId);
                _votesSummaryLabel.text = $"Seus votos: Imprevisto ({hName})  |  Oportunidade ({oName})";
            }

            var teamSignature = new System.Text.StringBuilder();
            int readyCount = 0;
            for (int i = 0; i < net.RunPlayerStates.Count; i++)
            {
                var player = net.RunPlayerStates[i];
                if (player.IsReady) readyCount++;
                teamSignature.Append(player.ClientId).Append('|').Append(player.PlayerName).Append('|').Append(player.HasVotedHindrance).Append('|').Append(player.HasVotedOpportunity).Append('|').Append(player.IsReady).Append(';');
            }
            string nextTeamSignature = teamSignature.ToString();
            bool teamChanged = _teamSignature != nextTeamSignature;
            _teamSignature = nextTeamSignature;
            int total = net.RunPlayerStates.Count;
            if (_progressClip != null) _progressClip.style.width = Length.Percent(total > 0 ? 100f * readyCount / total : 0f);
            if (_progressText != null) _progressText.text = $"{readyCount}/{total}";
            if (_shortcutsRow != null && teamChanged)
            {
                UIToolkitTweenService.KillTweensRecursive(_shortcutsRow);
                _shortcutsRow.Clear();
                if (!hasH)
                {
                    var btnH = new Button(() => _navigateTab?.Invoke(NightIntermissionPresenter.TabPage.Hindrance))
                    {
                        text = "Votar em Imprevistos →"
                    };
                    btnH.AddToClassList("modifier-card-btn");
                    btnH.AddToClassList("intermission-shortcut");
                    btnH.style.marginRight = 8f;
                    _shortcutsRow.Add(btnH);
                }
                if (!hasO)
                {
                    var btnO = new Button(() => _navigateTab?.Invoke(NightIntermissionPresenter.TabPage.Opportunity))
                    {
                        text = "Votar em Oportunidades →"
                    };
                    btnO.AddToClassList("modifier-card-btn");
                    btnO.AddToClassList("intermission-shortcut");
                    _shortcutsRow.Add(btnO);
                }
            }

            if (_teamCardsContainer != null && teamChanged)
            {
                UIToolkitTweenService.KillTweensRecursive(_teamCardsContainer);
                _teamCardsContainer.Clear();
                for (int i = 0; i < net.RunPlayerStates.Count; i++)
                {
                    var p = net.RunPlayerStates[i];
                    var card = new VisualElement();
                    card.AddToClassList("summary-kpi-card");
                    card.AddToClassList("intermission-team-card");
                    card.style.width = Length.Percent(23f);
                    var paint = new VisualElement { pickingMode = PickingMode.Ignore };
                    paint.AddToClassList("intermission-team-paint");
                    paint.AddToClassList($"intermission-team-paint-{i % 4}");
                    card.Add(paint);
                    card.Add(new Label(p.PlayerName.ToString()) { style = { unityFontStyleAndWeight = UnityEngine.FontStyle.Bold } });
                    card.Add(new Label($"Imprevisto: {(p.HasVotedHindrance ? "✓" : "...")}"));
                    card.Add(new Label($"Oportunidade: {(p.HasVotedOpportunity ? "✓" : "...")}"));
                    var state = new Label(p.IsReady ? "PRONTO ✓" : "Aguardando...");
                    state.EnableInClassList("intermission-ready-state", p.IsReady);
                    card.Add(state);
                    _teamCardsContainer.Add(card);
                    if (_lastReady.TryGetValue(p.ClientId, out bool previous) && previous != p.IsReady)
                    {
                        UIToolkitTweenService.PulseBadge(paint);
                        NightIntermissionFeelBridge.Play(p.ClientId == localId ? (p.IsReady ? NightUIFeedbackId.ReadyToggleOn : NightUIFeedbackId.ReadyToggleOff) : NightUIFeedbackId.PlayerStatusUpdate, FeedbackPriority.Normal);
                    }
                    _lastReady[p.ClientId] = p.IsReady;
                }
            }

            if (_readyBtn != null)
            {
                bool canReady = hasH && hasO;
                _readyBtn.text = isReady ? "CANCELAR PRONTO" : "MARCAR COMO PRONTO";
                _readyBtn.SetEnabled(isReady || canReady);
                _readyBtn.clicked -= OnReadyClicked;
                _readyBtn.clicked += OnReadyClicked;
            }
        }

        private void OnReadyClicked()
        {
            var net = PizzeriaNetworkState.Instance;
            if (net == null) return;

            ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0UL;
            bool currentlyReady = false;
            for (int i = 0; i < net.RunPlayerStates.Count; i++)
            {
                if (net.RunPlayerStates[i].ClientId == localId)
                {
                    currentlyReady = net.RunPlayerStates[i].IsReady;
                    break;
                }
            }

            NightIntermissionFeelBridge.Play(NightUIFeedbackId.CardPress, FeedbackPriority.Low);
            PizzeriaCommandHandler.Instance?.SetRunReadyServerRpc(!currentlyReady);
        }

        private void EnsurePendingTimeoutScheduled()
        {
            if (_shopGrid == null || _pendingTimeoutCheck != null) return;
            _pendingTimeoutCheck = _shopGrid.schedule.Execute(() =>
            {
                if (_shopGrid == null || _shopGrid.panel == null)
                {
                    StopPendingTimeoutSchedule();
                    return;
                }
                if (IsPendingExpired(_pendingOfferId, _pendingStartedAtRealtime, Time.realtimeSinceStartup))
                {
                    _pendingOfferId = string.Empty;
                    _pendingRequestId = string.Empty;
                    StopPendingTimeoutSchedule();
                    if (PizzeriaNetworkState.Instance != null)
                    {
                        BindShop(PizzeriaNetworkState.Instance);
                    }
                }
            }).Every(500);
        }

        private void StopPendingTimeoutSchedule()
        {
            _pendingTimeoutCheck?.Pause();
            _pendingTimeoutCheck = null;
        }

        public void ClearPendingPurchase()
        {
            _pendingOfferId = string.Empty;
            _pendingRequestId = string.Empty;
            StopPendingTimeoutSchedule();
        }

        public void HandleShopPurchaseResult(bool success, string offerId, string requestId, string message, PizzeriaNetworkState net)
        {
            if (string.IsNullOrEmpty(_pendingOfferId)) return;
            if (!string.IsNullOrEmpty(requestId) && !string.Equals(requestId, _pendingRequestId, StringComparison.Ordinal))
                return;

            string completedOfferId = _pendingOfferId;
            _pendingOfferId = string.Empty;
            _pendingRequestId = string.Empty;
            StopPendingTimeoutSchedule();

            if (success)
            {
                NightIntermissionFeelBridge.Play(NightUIFeedbackId.ShopItemPurchaseSuccess, FeedbackPriority.High);
                if (net != null && _shopGrid != null && _shopGrid.panel != null && _shopSection.resolvedStyle.display != DisplayStyle.None)
                {
                    BindShop(net);
                    if (_shopCardsByOfferId.TryGetValue(completedOfferId, out var purchased)) UIToolkitTweenService.SelectCardPulse(purchased, 1.035f);
                }
            }
            else
            {
                NightIntermissionFeelBridge.Play(NightUIFeedbackId.ShopItemPurchaseReject, FeedbackPriority.High);
                if (_shopCardsByOfferId.TryGetValue(completedOfferId, out var card))
                {
                    UIToolkitTweenService.ShakeReject(card);
                    // Aguarda o feedback visual de ShakeReject antes de reconstruir a grade
                    _shopGrid?.schedule.Execute(() =>
                    {
                        if (net != null) BindShop(net);
                    }).StartingIn(260);
                }
                else if (net != null)
                {
                    BindShop(net);
                }
            }
        }

        private static string ResolveVoteOptionDisplayName(PizzeriaNetworkState net, string optionId)
        {
            if (string.IsNullOrEmpty(optionId) || optionId == "-") return "-";
            if (net != null)
            {
                for (int i = 0; i < net.RunVoteOptions.Count; i++)
                {
                    var opt = net.RunVoteOptions[i];
                    if (string.Equals(opt.OptionId.ToString(), optionId, StringComparison.Ordinal))
                    {
                        string display = opt.Title.ToString();
                        if (!string.IsNullOrEmpty(display)) return display;
                    }
                }
            }
            return optionId;
        }
    }
}
