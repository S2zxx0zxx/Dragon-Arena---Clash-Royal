using System;
using System.Collections.Generic;
using SnakeWarzIO;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    [DisallowMultipleComponent]
    public sealed class V5MenuHost : MonoBehaviour
    {
        [Header("V5 View Adapters")]
        public V5ModeSelector modeSelector;
        public V5BoosterShop boosterShop;
        public V5CoinShop coinShop;
        public V5CloudStatus cloudStatus;
        public V5ScrollTapGuard boosterScrollGuard;
        public V5ScrollTapGuard coinShopScrollGuard;

        [Header("Optional Status / Extra UI")]
        public Text cloudPanelStatusText;
        public Text settingsPrivacyStatusText;
        public Button cloudCloseButton;
        public Button settingsCloudBackupButton;
        public GameObject settingsPanelRoot;
        public Button settingsPrivacyPolicyButton;
        public Button settingsDeleteProgressButton;

        private bool bound;
        private bool returnToSettings;

        private void LateUpdate()
        {
            if (!returnToSettings || !cloudStatus || cloudStatus.gameObject.activeSelf) return;
            returnToSettings = false;
            if (settingsPanelRoot) settingsPanelRoot.SetActive(true);
        }

        private void OpenCloudFromSettings()
        {
            var manager = MenuManager.instance;
            if (!manager || !cloudStatus || !settingsPanelRoot || !settingsPanelRoot.activeInHierarchy ||
                cloudStatus.gameObject.activeSelf || returnToSettings) return;

            // The manager deliberately rejects overlapping top-level panels.
            // Keep the same Settings tab selected and return to it when Cloud closes.
            settingsPanelRoot.SetActive(false);
            returnToSettings = true;
            manager.OpenCloudStatusPanel();
        }

        private void Start()
        {
            V5Services.EnsureInitialized();
            BindAll();
            RefreshAll();
        }

        private void OnEnable()
        {
            if (bound) RefreshAll();
        }

        private void BindAll()
        {
            if (bound) return;
            bound = true;

            if (modeSelector)
            {
                modeSelector.BindOwner(HandleModeRequest);
                modeSelector.SwitchContext(V5Services.ProfileContext);
                modeSelector.SetAvailability(true, true, MenuManager.instance && MenuManager.instance.coinShopPanel != null);
            }

            if (boosterShop)
            {
                Func<bool> tapGuard = () => !boosterScrollGuard || boosterScrollGuard.AllowsTap;
                boosterShop.BindOwner(HandleBoosterRequest, tapGuard);
                boosterShop.SwitchContext(V5Services.ProfileContext);
                boosterShop.SetAvailability(true, true, V5Services.AdsConfigured, MenuManager.instance && MenuManager.instance.coinShopPanel != null);
            }

            if (coinShop)
            {
                Func<bool> tapGuard = () => !coinShopScrollGuard || coinShopScrollGuard.AllowsTap;
                coinShop.BindOwner(V5Services.Billing, HandleCoinShopRequest, tapGuard);
                coinShop.SwitchContext(V5Services.ProfileContext);
                coinShop.SetAvailability(V5Services.BillingConfigured, V5Services.AdsConfigured, true, V5Services.BillingConfigured);
            }

            if (cloudStatus)
            {
                cloudStatus.BindOwner(V5Services.Cloud, HandleCloudTicket);
            }

            if (cloudCloseButton)
                cloudCloseButton.onClick.AddListener(() => { if (MenuManager.instance) MenuManager.instance.CloseCloudStatusPanel(); });

            if (settingsCloudBackupButton)
                settingsCloudBackupButton.onClick.AddListener(OpenCloudFromSettings);

            if (settingsPrivacyPolicyButton)
                settingsPrivacyPolicyButton.onClick.AddListener(() =>
                {
                    if (settingsPrivacyStatusText)
                        settingsPrivacyStatusText.text = "Privacy policy is not published yet.";
                });

            if (settingsDeleteProgressButton)
                settingsDeleteProgressButton.onClick.AddListener(() =>
                {
                    if (settingsPrivacyStatusText)
                        settingsPrivacyStatusText.text = "Progress deletion is unavailable in this build.";
                });
        }

        public void RefreshAll()
        {
            V5Services.EnsureInitialized();
            if (modeSelector) modeSelector.RenderSnapshot(V5Services.GetModeSnapshot());
            if (boosterShop) boosterShop.RenderSnapshot(V5Services.GetBoosterSnapshot());
            if (coinShop) coinShop.RenderSnapshot(V5Services.GetBoosterSnapshot(), Array.Empty<LogicalPaidOffer>(), Array.Empty<LogicalPaidOffer>());
            if (cloudStatus) cloudStatus.Render();
            if (MenuManager.instance) MenuManager.instance.RefreshHomeUi();
        }

        private bool HandleModeRequest(ModeSelectionRequest req)
        {
            if (req == null) return false;
            if (req.Route == ModeRoute.Back)
            {
                modeSelector.CompleteRoute(req.Token, req.Context);
                if (MenuManager.instance) MenuManager.instance.CloseModeSelectionPanel();
                return true;
            }
            if (req.Route == ModeRoute.Shop)
            {
                modeSelector.CompleteRoute(req.Token, req.Context);
                if (MenuManager.instance)
                {
                    MenuManager.instance.CloseModeSelectionPanelDelayed();
                    MenuManager.instance.OpenCoinShopPanel();
                }
                return true;
            }
            if (req.Route == ModeRoute.Play && req.Mode.HasValue)
            {
                int modeId = V5EconomyStore.ModeToInt(req.Mode.Value);
                modeSelector.CompleteRoute(req.Token, req.Context);
                if (MenuManager.instance) MenuManager.instance.LoadGame(modeId);
                return true;
            }
            if (req.Route == ModeRoute.Unlock && req.Mode.HasValue)
            {
                var res = V5Services.ExecuteUnlockMode(req.Mode.Value);
                if (res.Status == EconomyStatus.Committed || res.Status == EconomyStatus.Duplicate)
                {
                    if (SfxPlayer.instance) SfxPlayer.instance.PlaySfx(11);
                    modeSelector.CompleteUnlock(req.Token, req.Context, V5Services.GetModeSnapshot());
                    RefreshAll();
                    return true;
                }
                if (SfxPlayer.instance) SfxPlayer.instance.PlaySfx(12);
                modeSelector.CompleteRejected(req.Token, req.Context);
                return false;
            }
            return false;
        }

        private bool HandleBoosterRequest(BoosterShopRequest req)
        {
            if (req == null) return false;
            if (req.Action == BoosterShopAction.Back)
            {
                boosterShop.CompleteRoute(req.Token, req.Context);
                if (MenuManager.instance) MenuManager.instance.CloseBoosterShopPanel();
                return true;
            }
            if (req.Action == BoosterShopAction.Shop)
            {
                boosterShop.CompleteRoute(req.Token, req.Context);
                if (MenuManager.instance)
                {
                    MenuManager.instance.CloseBoosterShopPanel();
                    MenuManager.instance.OpenCoinShopPanel();
                }
                return true;
            }
            if (req.Action == BoosterShopAction.Buy && req.Kind.HasValue)
            {
                var sBefore = V5Services.ReadState();
                var res = V5Services.ExecuteBuyBooster(req.Kind.Value);
                if (res.Status == EconomyStatus.Committed && res.Receipt != null)
                {
                    if (SfxPlayer.instance) SfxPlayer.instance.PlaySfx(11);
                    var snap = V5Services.GetBoosterSnapshot();
                    var commit = new BoosterCommit(
                        res.Receipt.Command.Id, req.Context, req.Token, req.BaseRevision,
                        BoosterShopAction.Buy, req.Kind.Value, res.Receipt.CoinDebit, 1, false, snap);
                    boosterShop.CompleteCommitted(commit);
                    RefreshAll();
                    return true;
                }
                if (SfxPlayer.instance) SfxPlayer.instance.PlaySfx(12);
                boosterShop.CompleteRejected(req.Token, req.Context);
                return false;
            }
            boosterShop.CompleteRejected(req.Token, req.Context);
            return false;
        }

        private bool HandleCoinShopRequest(CoinShopRequest req)
        {
            if (req == null) return false;
            if (req.Action == CoinShopAction.Back)
            {
                coinShop.Complete(req.Token, req.Context);
                if (MenuManager.instance) MenuManager.instance.CloseCoinShopPanel();
                return true;
            }
            coinShop.Complete(req.Token, req.Context);
            return true;
        }

        private void HandleCloudTicket(CloudTicket ticket)
        {
            if (cloudPanelStatusText)
                cloudPanelStatusText.text = "Play Games v2 SDK not configured; offline guest save active.";
        }
    }
}
