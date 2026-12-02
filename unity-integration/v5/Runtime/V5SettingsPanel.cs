using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Presentation only: this component cannot write saves, grant ownership,
    // change consent, delete data, open arbitrary URLs or force login.
    [DisallowMultipleComponent]
    public sealed class V5SettingsPanel : MonoBehaviour
    {
        [Serializable]
        public sealed class ChoiceBinding
        {
            public string id;
            public Button button;
            public Sprite preview;
            public GameObject selectedMarker;
        }

        [Serializable]
        public sealed class RouteBinding
        {
            public SettingsAction action;
            public Button button;
        }

        [SerializeField] private ChoiceBinding[] foodChoices, pitChoices;
        [SerializeField] private RouteBinding[] privacyAndHelpRoutes;
        [SerializeField] private Button audioButton;
        [SerializeField] private GameObject audioOnIcon, audioOffIcon;
        [SerializeField] private Image foodPreview, pitPreview;
        [SerializeField] private Text statusLabel;

        private SettingsViewState state;
        private Func<SettingsRequest, bool> owner;
        private bool attached;
        private string message = string.Empty;
        private readonly Dictionary<Button, UnityEngine.Events.UnityAction> listeners =
            new Dictionary<Button, UnityEngine.Events.UnityAction>();

        // Bind only after actual catalog IDs and exclusive button ownership
        // have been reconciled. Persistent listeners are rejected; the private
        // integrator must also reconcile pre-existing runtime listeners.
        public bool BindOwner(SettingsCatalog actualCatalog, Func<SettingsRequest, bool> requestOwner)
        {
            if (state != null || actualCatalog == null || requestOwner == null ||
                !audioButton || audioButton.onClick.GetPersistentEventCount() != 0 ||
                foodChoices == null || pitChoices == null ||
                foodChoices.Length != SettingsCatalog.FoodCount ||
                pitChoices.Length != SettingsCatalog.PitCount)
                return false;
            var buttons = new HashSet<Button> { audioButton };
            var markers = new HashSet<GameObject>();
            if (!ValidateChoices(foodChoices, SettingsAction.SelectFood, actualCatalog, buttons, markers) ||
                !ValidateChoices(pitChoices, SettingsAction.SelectPit, actualCatalog, buttons, markers))
                return false;
            var routeActions = new HashSet<SettingsAction>();
            if (privacyAndHelpRoutes != null)
            {
                foreach (var route in privacyAndHelpRoutes)
                {
                    if (route == null || !route.button || !IsRoute(route.action) ||
                        route.button.onClick.GetPersistentEventCount() != 0 ||
                        !buttons.Add(route.button) || !routeActions.Add(route.action))
                        return false;
                }
            }
            // Never let a selected marker disable an actual input, or alias an
            // audio indicator. All marker objects are dedicated visual children.
            foreach (var marker in markers)
            {
                if (marker == audioOnIcon || marker == audioOffIcon) return false;
                foreach (var button in buttons)
                    if (button.transform == marker.transform ||
                        button.transform.IsChildOf(marker.transform)) return false;
                if (transform == marker.transform || transform.IsChildOf(marker.transform))
                    return false;
            }
            if (audioOnIcon && audioOffIcon && audioOnIcon == audioOffIcon) return false;
            foreach (var icon in new[] { audioOnIcon, audioOffIcon })
            {
                if (!icon) continue;
                if (transform == icon.transform || transform.IsChildOf(icon.transform)) return false;
                foreach (var button in buttons)
                    if (button.transform == icon.transform ||
                        button.transform.IsChildOf(icon.transform)) return false;
            }
            state = new SettingsViewState(actualCatalog);
            owner = requestOwner;
            if (isActiveAndEnabled) Attach();
            Render();
            return true;
        }

        private static bool ValidateChoices(ChoiceBinding[] choices, SettingsAction action,
            SettingsCatalog catalog, HashSet<Button> buttons, HashSet<GameObject> markers)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var choice in choices)
            {
                if (choice == null || !choice.button || !choice.preview ||
                    !catalog.Contains(action, choice.id) || !ids.Add(choice.id) ||
                    choice.button.onClick.GetPersistentEventCount() != 0 ||
                    !buttons.Add(choice.button) ||
                    (choice.selectedMarker && !markers.Add(choice.selectedMarker)))
                    return false;
            }
            return true;
        }

        private static bool IsRoute(SettingsAction action) =>
            action == SettingsAction.PrivacyPolicy || action == SettingsAction.CloudBackup ||
            action == SettingsAction.DeleteProgress || action == SettingsAction.Help;

        public bool SwitchContext(long context)
        {
            if (state == null || !state.SwitchContext(context)) return false;
            message = string.Empty;
            Render();
            return true;
        }

        public bool RenderSnapshot(SettingsSnapshot snapshot)
        {
            if (state == null || !state.Refresh(snapshot)) return false;
            Render();
            return true;
        }

        public void SetAvailable(SettingsAction action, bool available)
        {
            if (state == null) return;
            state.SetAvailable(action, available);
            Render();
        }

        // Success only after the existing owner confirms the durable local write.
        public bool CompleteCommitted(long token, long context, SettingsSnapshot snapshot)
        {
            if (state == null || !state.CompleteCommitted(token, context, snapshot)) return false;
            message = "Settings saved.";
            Render();
            return true;
        }

        // Route completion means navigation finished; it is NOT confirmation
        // of deletion, cloud sync, consent or any other downstream operation.
        public bool CompleteRoute(long token, long context)
        {
            if (state == null || !state.CompleteRoute(token, context)) return false;
            message = string.Empty;
            Render();
            return true;
        }

        public bool CompleteRejected(long token, long context)
        {
            if (state == null || !state.CompleteRejected(token, context)) return false;
            message = "Request not completed.";
            Render();
            return true;
        }

        public bool TryGetSelectedPreviews(out Sprite food, out Sprite pit)
        {
            food = null; pit = null;
            if (state == null || state.Current == null) return false;
            food = FindPreview(foodChoices, state.Current.FoodId);
            pit = FindPreview(pitChoices, state.Current.PitId);
            return food && pit;
        }

        private static Sprite FindPreview(ChoiceBinding[] choices, string id)
        {
            if (choices != null && id != null)
                foreach (var choice in choices)
                    if (choice != null && choice.id == id) return choice.preview;
            return null;
        }

        private void Submit(SettingsRequest request)
        {
            if (request == null) return;
            message = request.IsMutation ? "Saving settings..." : string.Empty;
            Render();
            bool accepted = false;
            try { accepted = owner != null && owner(request); }
            catch (Exception) { Debug.LogWarning("Dragon Arena settings request failed."); }
            if (!accepted) CompleteRejected(request.Token, request.Context);
        }

        private void AudioClicked()
        {
            if (isActiveAndEnabled && state != null && state.Current != null)
                Submit(state.BeginAudio(!state.Current.AudioEnabled));
        }

        private void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            if (!button) return;
            listeners.Add(button, action);
            button.onClick.AddListener(action);
        }

        private void Attach()
        {
            if (state == null || attached) return;
            Bind(audioButton, AudioClicked);
            AttachChoices(foodChoices, SettingsAction.SelectFood);
            AttachChoices(pitChoices, SettingsAction.SelectPit);
            if (privacyAndHelpRoutes != null)
                foreach (var route in privacyAndHelpRoutes)
                {
                    SettingsAction action = route.action;
                    Bind(route.button, () => { if (isActiveAndEnabled) Submit(state.BeginRoute(action)); });
                }
            attached = true;
        }

        private void AttachChoices(ChoiceBinding[] choices, SettingsAction action)
        {
            foreach (var choice in choices)
            {
                string id = choice.id;
                Bind(choice.button, () => { if (isActiveAndEnabled) Submit(state.BeginSelection(action, id)); });
            }
        }

        private void Detach()
        {
            if (!attached) return;
            foreach (var pair in listeners)
                if (pair.Key) pair.Key.onClick.RemoveListener(pair.Value);
            listeners.Clear();
            attached = false;
        }

        private void RenderChoices(ChoiceBinding[] choices, SettingsAction action, string selected)
        {
            if (choices == null) return;
            foreach (var choice in choices)
            {
                if (choice == null) continue;
                if (choice.selectedMarker)
                    choice.selectedMarker.SetActive(selected != null && choice.id == selected);
                if (choice.button)
                    choice.button.interactable = isActiveAndEnabled && state != null &&
                        state.CanSelect(action, choice.id);
            }
        }

        private static void RenderPreview(Image view, Sprite sprite)
        {
            if (!view) return;
            view.sprite = sprite;
            view.enabled = sprite != null;
            view.preserveAspect = true;
        }

        private void Render()
        {
            // Unverified serialized references must not mutate any scene UI.
            if (state == null) return;
            var snapshot = state.Current;
            RenderChoices(foodChoices, SettingsAction.SelectFood, snapshot?.FoodId);
            RenderChoices(pitChoices, SettingsAction.SelectPit, snapshot?.PitId);
            RenderPreview(foodPreview, FindPreview(foodChoices, snapshot?.FoodId));
            RenderPreview(pitPreview, FindPreview(pitChoices, snapshot?.PitId));
            if (audioOnIcon) audioOnIcon.SetActive(snapshot != null && snapshot.AudioEnabled);
            if (audioOffIcon) audioOffIcon.SetActive(snapshot != null && !snapshot.AudioEnabled);
            if (audioButton)
                audioButton.interactable = isActiveAndEnabled && state != null &&
                    state.CanRequest(SettingsAction.SetAudio);
            if (privacyAndHelpRoutes != null)
                foreach (var route in privacyAndHelpRoutes)
                    if (route != null && route.button)
                        route.button.interactable = isActiveAndEnabled && state != null &&
                            state.CanRequest(route.action);
            if (statusLabel) statusLabel.text = message;
        }

        private void OnEnable() { Attach(); Render(); }
        private void OnDisable() { Detach(); Render(); }
        private void OnDestroy() { Detach(); owner = null; }
    }
}
