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
        // Assign only the reviewed, published HTTPS policy in the private scene.
        public string privacyPolicyUrl = string.Empty;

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
                modeSelector.SetAvailability(true, true, false);
            }

            if (boosterShop)
            {
                Func<bool> tapGuard = () => !boosterScrollGuard || boosterScrollGuard.AllowsTap;
                boosterShop.BindOwner(HandleBoosterRequest, tapGuard);
                boosterShop.SwitchContext(V5Services.ProfileContext);
                boosterShop.SetAvailability(true, false, false, false);
            }

            if (coinShop)
            {
                Func<bool> tapGuard = () => !coinShopScrollGuard || coinShopScrollGuard.AllowsTap;
                coinShop.BindOwner(V5Services.Billing, HandleCoinShopRequest, tapGuard);
                coinShop.SwitchContext(V5Services.ProfileContext);
                coinShop.SetAvailability(false, false, true, false);
            }

            if (cloudStatus)
            {
                cloudStatus.BindOwner(V5Services.Cloud, HandleCloudTicket);
            }

            if (cloudCloseButton)
                cloudCloseButton.onClick.AddListener(() => { if (MenuManager.instance) MenuManager.instance.CloseCloudStatusPanel(); });

            if (settingsCloudBackupButton)
                settingsCloudBackupButton.interactable = false;

            if (settingsPrivacyPolicyButton)
                settingsPrivacyPolicyButton.onClick.AddListener(() =>
                {
                    if (Uri.TryCreate(privacyPolicyUrl, UriKind.Absolute, out var policy) &&
                        policy.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(policy.Host) &&
                        string.IsNullOrEmpty(policy.UserInfo))
                        Application.OpenURL(policy.AbsoluteUri);
                    else if (settingsPrivacyStatusText)
                        settingsPrivacyStatusText.text = "Privacy policy is unavailable. This build is not ready for release.";
                });

            if (settingsDeleteProgressButton)
                settingsDeleteProgressButton.interactable = false;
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
            if (req.Route == ModeRoute.Shop) return false;
            if (req.Route == ModeRoute.Play && req.Mode.HasValue)
            {
                int modeId = V5EconomyStore.ModeToInt(req.Mode.Value);
                if (!V5Services.CanPlayMode(modeId) || !MenuManager.instance ||
                    !modeSelector.CompleteRoute(req.Token, req.Context)) return false;
                MenuManager.instance.LoadGame(modeId);
                return true;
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
            // No store, purchase or reward transactions in this release scope.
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
            return false;
        }

        private void HandleCloudTicket(CloudTicket ticket)
        {
            if (cloudPanelStatusText)
                cloudPanelStatusText.text = "Play Games v2 SDK not configured; offline guest save active.";
        }
    }
}
