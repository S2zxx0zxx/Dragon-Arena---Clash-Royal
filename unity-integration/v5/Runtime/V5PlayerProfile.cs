using System;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    /// <summary>
    /// Explicitly bound profile UI. Existing MenuManager, NicknameController,
    /// XpManager and durable save owner remain authoritative.
    /// No login, XP grant, preference writes or new account identifiers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class V5PlayerProfile : MonoBehaviour
    {
        [SerializeField] private Text nicknameLabel, levelLabel, bestScoreLabel;
        [SerializeField] private Text gamesPlayedLabel, playTimeLabel, killsLabel, collectedFoodLabel;
        [SerializeField] private Text statusLabel;
        [SerializeField] private Image xpFill;
        [SerializeField] private InputField nicknameInput;
        [SerializeField] private Button editButton, saveButton, cancelButton;

        private readonly ProfileViewState state = new ProfileViewState();
        private Func<string, string> validateNickname;
        private Func<RenameRequest, bool> requestOwner;
        private bool bound, attached, editing;
        private string editBaseName;
        private string message = string.Empty;

        // Validator returns the canonical candidate approved by the actual
        // nickname policy, or null for rejection. No arbitrary new limits.
        public bool BindOwner(Func<string, string> validator, Func<RenameRequest, bool> owner)
        {
            if (bound || validator == null || owner == null ||
                !nicknameInput || !editButton || !saveButton || !cancelButton ||
                editButton == saveButton || editButton == cancelButton || saveButton == cancelButton ||
                editButton.onClick.GetPersistentEventCount() != 0 ||
                saveButton.onClick.GetPersistentEventCount() != 0 ||
                cancelButton.onClick.GetPersistentEventCount() != 0)
                return false;
            validateNickname = validator;
            requestOwner = owner;
            bound = true;
            if (isActiveAndEnabled) Attach();
            Render();
            return true;
        }

        // Owner must switch the context BEFORE enabling a different profile.
        // Pending old requests are retired only in this UI; owner must also
        // prevent their actual writes from crossing profile boundaries.
        public bool SwitchProfileContext(long context)
        {
            if (!state.SwitchContext(context)) return false;
            editing = false;
            editBaseName = null;
            message = string.Empty;
            if (nicknameInput) nicknameInput.SetTextWithoutNotify(string.Empty);
            Render();
            return true;
        }

        public bool RenderSnapshot(ProfileSnapshot snapshot)
        {
            if (!state.Refresh(snapshot)) return false;
            if (editing && state.Pending == null &&
                !string.Equals(editBaseName, snapshot.Nickname, StringComparison.Ordinal))
            {
                editing = false;
                editBaseName = null;
                message = "Profile changed. Reopen nickname editing.";
                if (nicknameInput) nicknameInput.SetTextWithoutNotify(string.Empty);
            }
            Render();
            return true;
        }

        public bool BeginEdit()
        {
            if (!bound || !isActiveAndEnabled || state.Current == null ||
                state.Pending != null || editing || !nicknameInput)
                return false;
            editing = true;
            editBaseName = state.Current.Nickname;
            message = string.Empty;
            nicknameInput.SetTextWithoutNotify(editBaseName);
            Render();
            return true;
        }

        public bool CancelEdit()
        {
            if (!editing || state.Pending != null) return false;
            editing = false;
            editBaseName = null;
            message = string.Empty;
            if (nicknameInput) nicknameInput.SetTextWithoutNotify(string.Empty);
            Render();
            return true;
        }

        private void EditClicked() { BeginEdit(); }
        private void CancelClicked() { CancelEdit(); }

        private void Submit()
        {
            if (!bound || !isActiveAndEnabled || !editing || state.Pending != null ||
                state.Current == null || !nicknameInput || validateNickname == null)
                return;
            long context = state.Context;
            if (!string.Equals(editBaseName, state.Current.Nickname, StringComparison.Ordinal))
            {
                CancelEdit();
                message = "Profile changed. Reopen nickname editing.";
                Render();
                return;
            }
            string validated = null;
            try { validated = validateNickname(nicknameInput.text); }
            catch (Exception) { Debug.LogWarning("Dragon Arena nickname validation failed."); }
            // Validation must be side-effect free; nevertheless reject reentrant
            // context or edit changes before passing anything to the owner.
            if (context != state.Context || !editing || state.Current == null ||
                !string.Equals(editBaseName, state.Current.Nickname, StringComparison.Ordinal))
                return;
            if (string.IsNullOrWhiteSpace(validated))
            {
                message = "Nickname not accepted.";
                Render();
                return;
            }
            if (string.Equals(validated, state.Current.Nickname, StringComparison.Ordinal))
            {
                CancelEdit();
                return;
            }
            var request = state.BeginRename(validated);
            if (request == null) return;
            message = "Saving nickname...";
            Render();
            bool accepted = false;
            try { accepted = requestOwner != null && requestOwner(request); }
            catch (Exception) { Debug.LogWarning("Dragon Arena nickname request failed."); }
            // The owner may have completed synchronously.
            if (!accepted) CompleteRejected(request.Token, request.Context);
        }

        // Call only after confirmed durable save commit by existing authority.
        public bool CompleteCommitted(long token, long context, ProfileSnapshot committed)
        {
            if (!state.CompleteCommitted(token, context, committed)) return false;
            editing = false;
            editBaseName = null;
            if (nicknameInput) nicknameInput.SetTextWithoutNotify(string.Empty);
            message = "Nickname saved.";
            Render();
            return true;
        }

        public bool CompleteRejected(long token, long context)
        {
            if (!state.CompleteRejected(token, context)) return false;
            if (state.Current == null ||
                !string.Equals(editBaseName, state.Current.Nickname, StringComparison.Ordinal))
            {
                editing = false;
                editBaseName = null;
                if (nicknameInput) nicknameInput.SetTextWithoutNotify(string.Empty);
            }
            message = "Nickname not saved.";
            Render();
            return true;
        }

        private static void Put(Text label, string value)
        {
            if (label) label.text = value;
        }

        private static string Counter(long? value) => value.HasValue ? value.Value.ToString("N0") : "—";

        private void Render()
        {
            var s = state.Current;
            // Treat legacy and new names as literal user text, never rich markup.
            if (nicknameLabel) nicknameLabel.supportRichText = false;
            if (nicknameInput && nicknameInput.textComponent)
                nicknameInput.textComponent.supportRichText = false;
            Put(nicknameLabel, s == null ? string.Empty : s.Nickname);
            Put(levelLabel, s == null ? "—" : s.Level.ToString());
            Put(bestScoreLabel, Counter(s?.BestScore));
            Put(gamesPlayedLabel, Counter(s?.GamesPlayed));
            Put(playTimeLabel, s?.TotalPlaySeconds.HasValue == true
                ? ProfileViewState.FormatDuration(s.TotalPlaySeconds.Value) : "—");
            Put(killsLabel, Counter(s?.Kills));
            Put(collectedFoodLabel, Counter(s?.CollectedFood));
            Put(statusLabel, message);
            if (xpFill && xpFill.type == Image.Type.Filled)
            {
                xpFill.enabled = s != null;
                if (s != null) xpFill.fillAmount = s.XpFraction;
            }
            bool available = bound && isActiveAndEnabled && s != null && state.Pending == null;
            if (editButton) editButton.interactable = available && !editing;
            if (saveButton) saveButton.interactable = available && editing;
            if (cancelButton) cancelButton.interactable = available && editing;
            if (nicknameInput) nicknameInput.interactable = available && editing;
        }

        private void Attach()
        {
            if (!bound || attached) return;
            editButton.onClick.AddListener(EditClicked);
            saveButton.onClick.AddListener(Submit);
            cancelButton.onClick.AddListener(CancelClicked);
            attached = true;
        }

        private void Detach()
        {
            if (!attached) return;
            if (editButton) editButton.onClick.RemoveListener(EditClicked);
            if (saveButton) saveButton.onClick.RemoveListener(Submit);
            if (cancelButton) cancelButton.onClick.RemoveListener(CancelClicked);
            attached = false;
        }

        private void OnEnable() { Attach(); Render(); }
        private void OnDisable() { Detach(); Render(); }
        private void OnDestroy() { Detach(); requestOwner = null; validateNickname = null; }
    }
}
