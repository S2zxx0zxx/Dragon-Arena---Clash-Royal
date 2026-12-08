using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Original presentation adapter. Existing MenuManager and save/services own state.
    [DisallowMultipleComponent]
    public sealed class V5HomeDashboard : MonoBehaviour
    {
        [Serializable]
        public sealed class RegionBinding
        {
            public HomeRegion region;
            public RectTransform rect;
        }

        [Serializable]
        public sealed class ActionBinding
        {
            public HomeAction action;
            public Button button;
        }

        [SerializeField] private RectTransform contentRoot;
        [SerializeField] private RegionBinding[] regions;
        [SerializeField] private ActionBinding[] actions;
        [SerializeField] private Text nicknameLabel, coinsLabel, bestScoreLabel, levelLabel;
        [SerializeField] private Image xpFill;
        [SerializeField] private GameObject audioOnIcon, audioOffIcon;
        [SerializeField] private Image foodPreview, pitPreview;

        private readonly HomeActionGate gate = new HomeActionGate();
        private readonly Dictionary<HomeAction, Button> buttons = new Dictionary<HomeAction, Button>();
        private readonly Dictionary<Button, UnityEngine.Events.UnityAction> listeners =
            new Dictionary<Button, UnityEngine.Events.UnityAction>();
        private Func<HomeAction, long, bool> requestOwner;
        private bool bound;
        private bool hasSnapshot;
        private bool removeAdsOwned;

        // Explicit call after private scene bindings are verified. Never auto-reparent
        // existing scene objects or modify an ancestor/safe-area controller.
        public bool TryApplyLayout()
        {
            if (!contentRoot || regions == null || regions.Length != HomeLayout.Count)
                return false;
            var map = new Dictionary<HomeRegion, RectTransform>();
            var seen = new HashSet<RectTransform>();
            foreach (var binding in regions)
            {
                if (binding == null || !binding.rect || binding.rect == contentRoot ||
                    !Enum.IsDefined(typeof(HomeRegion), binding.region) ||
                    !seen.Add(binding.rect) || map.ContainsKey(binding.region))
                    return false;
                map.Add(binding.region, binding.rect);
            }

            var bounds = new Dictionary<HomeRegion, HomeBounds>();
            foreach (var pair in map)
            {
                var rect = pair.Value;
                HomeBounds value = HomeLayout.Get(pair.Key);
                if (rect.parent != contentRoot)
                {
                    bool tile = pair.Key == HomeRegion.FoodTile || pair.Key == HomeRegion.PitTile;
                    if (!tile || rect.parent != map[HomeRegion.Settings] ||
                        !HomeLayout.TryRelative(value, HomeLayout.Get(HomeRegion.Settings), out value))
                        return false;
                }

                // LayoutGroup or ContentSizeFitter may override the anchors.
                var parentLayout = rect.parent.GetComponent<LayoutGroup>();
                var layoutElement = rect.GetComponent<LayoutElement>();
                var fitter = rect.GetComponent<ContentSizeFitter>();
                var aspectFitter = rect.GetComponent<AspectRatioFitter>();
                if ((parentLayout && parentLayout.isActiveAndEnabled &&
                     (!layoutElement || !layoutElement.ignoreLayout)) ||
                    (fitter && fitter.isActiveAndEnabled) ||
                    (aspectFitter && aspectFitter.isActiveAndEnabled))
                    return false;
                bounds.Add(pair.Key, value);
            }

            // Validate the entire mapping before touching any transform.
            foreach (var pair in map)
            {
                var b = bounds[pair.Key];
                pair.Value.anchorMin = new Vector2(b.XMin, b.YMin);
                pair.Value.anchorMax = new Vector2(b.XMax, b.YMax);
                pair.Value.offsetMin = Vector2.zero;
                pair.Value.offsetMax = Vector2.zero;
            }
            return true;
        }

        // Only use dedicated V5 buttons or buttons with their previous listeners
        // explicitly reconciled by the scene owner. No RemoveAllListeners calls.
        public bool BindOwner(Func<HomeAction, long, bool> owner)
        {
            if (bound || owner == null || actions == null) return false;
            var candidates = new Dictionary<HomeAction, Button>();
            var seen = new HashSet<Button>();
            foreach (var action in actions)
            {
                if (action == null || !action.button ||
                    !Enum.IsDefined(typeof(HomeAction), action.action) ||
                    !seen.Add(action.button) || candidates.ContainsKey(action.action) ||
                    action.button.onClick.GetPersistentEventCount() != 0)
                    return false;
                candidates.Add(action.action, action.button);
            }
            if (candidates.Count != Enum.GetValues(typeof(HomeAction)).Length) return false;
            foreach (var pair in candidates) buttons.Add(pair.Key, pair.Value);
            requestOwner = owner;
            bound = true;
            if (isActiveAndEnabled) Attach();
            RefreshButtons();
            return true;
        }

        // Set availability from actual service/navigation state. Commerce and rewards
        // default disabled; no prices or entitlement/coin grants are implemented here.
        public void SetAvailable(HomeAction action, bool available)
        {
            gate.SetAvailable(action, available);
            RefreshButtons();
        }

        public bool CompleteAction(long token)
        {
            if (!gate.Complete(token)) return false;
            RefreshButtons();
            return true;
        }

        public void RenderSnapshot(HomeSnapshot snapshot)
        {
            if (snapshot == null) return;
            hasSnapshot = true;
            removeAdsOwned = snapshot.RemoveAdsOwned;
            if (nicknameLabel) nicknameLabel.text = snapshot.Nickname;
            if (coinsLabel) coinsLabel.text = snapshot.Coins.ToString("N0");
            if (bestScoreLabel) bestScoreLabel.text = snapshot.BestScore.ToString("N0");
            if (levelLabel) levelLabel.text = snapshot.Level.ToString();
            if (xpFill && xpFill.type == Image.Type.Filled) xpFill.fillAmount = snapshot.XpFraction;
            if (audioOnIcon) audioOnIcon.SetActive(snapshot.AudioEnabled);
            if (audioOffIcon) audioOffIcon.SetActive(!snapshot.AudioEnabled);
            RefreshButtons();
        }

        // These are selected sprites supplied by the original selection authority.
        // Missing inputs leave authored previews intact, not reference replacements.
        public void RenderSelectedPreviews(Sprite food, Sprite pit)
        {
            if (foodPreview && food) { foodPreview.sprite = food; foodPreview.preserveAspect = true; }
            if (pitPreview && pit) { pitPreview.sprite = pit; pitPreview.preserveAspect = true; }
        }

        private bool Allowed(HomeAction action)
        {
            if (!bound || !isActiveAndEnabled || !gate.CanRequest(action)) return false;
            if (action == HomeAction.RemoveAds && (!hasSnapshot || removeAdsOwned)) return false;
            if (action == HomeAction.FreeCoins && !hasSnapshot) return false;
            return true;
        }

        private void RefreshButtons()
        {
            foreach (var pair in buttons)
                if (pair.Value) pair.Value.interactable = Allowed(pair.Key);
        }

        private void Request(HomeAction action)
        {
            if (!Allowed(action)) return;
            long token = gate.Begin(action);
            if (token == 0) return;
            RefreshButtons();
            bool accepted = false;
            try { accepted = requestOwner != null && requestOwner(action, token); }
            catch (Exception) { Debug.LogWarning("Dragon Arena home action failed."); }
            if (!accepted) CompleteAction(token);
        }

        private void Attach()
        {
            if (!bound || listeners.Count != 0) return;
            foreach (var pair in buttons)
            {
                HomeAction action = pair.Key;
                Button button = pair.Value;
                if (!button) continue;
                UnityEngine.Events.UnityAction listener = () => Request(action);
                listeners.Add(button, listener);
                button.onClick.AddListener(listener);
            }
        }

        private void Detach()
        {
            foreach (var pair in listeners)
                if (pair.Key) pair.Key.onClick.RemoveListener(pair.Value);
            listeners.Clear();
        }

        private void OnEnable() { Attach(); RefreshButtons(); }
        private void OnDisable() { Detach(); RefreshButtons(); }
        private void OnDestroy() { Detach(); requestOwner = null; }
    }
}
