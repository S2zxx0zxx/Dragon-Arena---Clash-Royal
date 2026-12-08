using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Presentation adapter for the actual existing HelpPanel/first-run owner.
    // It does not change save keys, grant rewards, start gameplay, or open scenes.
    [DisallowMultipleComponent]
    public sealed class V5HelpTutorial : MonoBehaviour
    {
        [Serializable]
        public sealed class DiagramBinding
        {
            public HelpTopic topic;
            public Sprite ownedDiagram;
        }

        [SerializeField] private DiagramBinding[] diagrams;
        [SerializeField] private Image diagramView;
        [SerializeField] private Text titleLabel, instructionsLabel, pageLabel, statusLabel;
        [SerializeField] private Button previousButton, nextButton, finishButton, backButton;

        private readonly HelpViewState state = new HelpViewState();
        private readonly Dictionary<HelpTopic, Sprite> sprites = new Dictionary<HelpTopic, Sprite>();
        private Func<HelpExitRequest, bool> owner;
        private bool bound, attached;
        private string message = string.Empty;

        // The private integrator must verify exclusive runtime listener ownership,
        // original art provenance, and actual hierarchy before binding.
        public bool BindOwner(Func<HelpExitRequest, bool> requestOwner)
        {
            if (bound || requestOwner == null || !diagramView || !titleLabel ||
                !instructionsLabel || !pageLabel || !statusLabel ||
                diagrams == null || diagrams.Length != HelpContent.Count)
                return false;
            var labels = new HashSet<Text> { titleLabel, instructionsLabel, pageLabel, statusLabel };
            if (labels.Count != 4) return false;
            var buttons = new HashSet<Button>();
            foreach (var button in new[] { previousButton, nextButton, finishButton, backButton })
                if (!button || !buttons.Add(button) || button.onClick.GetPersistentEventCount() != 0)
                    return false;
            var validated = new Dictionary<HelpTopic, Sprite>();
            foreach (var item in diagrams)
            {
                if (item == null || !item.ownedDiagram ||
                    !Enum.IsDefined(typeof(HelpTopic), item.topic) || validated.ContainsKey(item.topic))
                    return false;
                validated.Add(item.topic, item.ownedDiagram);
            }
            foreach (var item in validated) sprites.Add(item.Key, item.Value);
            owner = requestOwner;
            bound = true;
            if (isActiveAndEnabled) Attach();
            Render();
            return true;
        }

        public bool SwitchContext(long context)
        {
            if (!bound || !state.SwitchContext(context)) return false;
            message = string.Empty;
            Render();
            return true;
        }

        // Only existing menu/boot authority may decide whether tutorial is due
        // or optional. Back availability comes from that same authority.
        public bool Open(HelpEntry entry, bool allowBack)
        {
            if (!bound || !state.Open(entry, allowBack)) return false;
            message = string.Empty;
            Render();
            return true;
        }

        public bool CompleteExit(long token, long context, long session,
            bool firstRunCompletionCommitted)
        {
            if (!bound || !state.CompleteExit(token, context, session,
                firstRunCompletionCommitted)) return false;
            message = string.Empty;
            Render();
            return true;
        }

        public bool CompleteRejected(long token, long context, long session)
        {
            if (!bound || !state.CompleteRejected(token, context, session)) return false;
            message = "Unable to finish this request. Try again.";
            Render();
            return true;
        }

        private void Previous()
        {
            if (!isActiveAndEnabled || !state.Previous()) return;
            message = string.Empty;
            Render();
        }

        private void Next()
        {
            if (!isActiveAndEnabled || !state.Next()) return;
            message = string.Empty;
            Render();
        }

        private void Finish() { Submit(HelpExit.Finish); }
        private void Back() { Submit(HelpExit.Back); }

        private void Submit(HelpExit exit)
        {
            if (!bound || !isActiveAndEnabled) return;
            var request = state.BeginExit(exit);
            if (request == null) return;
            message = request.RequestsFirstRunCompletion ? "Saving tutorial progress..." : string.Empty;
            Render();
            bool accepted = false;
            try { accepted = owner != null && owner(request); }
            catch (Exception) { Debug.LogWarning("Dragon Arena help exit request failed."); }
            if (!accepted) CompleteRejected(request.Token, request.Context, request.Session);
        }

        private void Attach()
        {
            if (!bound || attached) return;
            if (previousButton) previousButton.onClick.AddListener(Previous);
            if (nextButton) nextButton.onClick.AddListener(Next);
            if (finishButton) finishButton.onClick.AddListener(Finish);
            if (backButton) backButton.onClick.AddListener(Back);
            attached = true;
        }

        private void Detach()
        {
            if (!attached) return;
            if (previousButton) previousButton.onClick.RemoveListener(Previous);
            if (nextButton) nextButton.onClick.RemoveListener(Next);
            if (finishButton) finishButton.onClick.RemoveListener(Finish);
            if (backButton) backButton.onClick.RemoveListener(Back);
            attached = false;
        }

        private static void Put(Text label, string text)
        {
            if (label) label.text = text;
        }

        private void Render()
        {
            // Unbound components must not modify original UI.
            if (!bound) return;
            var page = state.IsOpen ? HelpContent.Get(state.Index) : null;
            Put(titleLabel, page?.Title ?? string.Empty);
            Put(instructionsLabel, page?.Instructions ?? string.Empty);
            Put(pageLabel, page != null ? (state.Index + 1) + " / " + HelpContent.Count : string.Empty);
            Put(statusLabel, message);
            if (diagramView)
            {
                diagramView.sprite = page != null ? sprites[page.Topic] : null;
                diagramView.enabled = diagramView.sprite != null;
                diagramView.preserveAspect = true;
            }
            bool active = isActiveAndEnabled;
            if (previousButton) previousButton.interactable = active && state.CanPrevious;
            if (nextButton) nextButton.interactable = active && state.CanNext;
            if (finishButton) finishButton.interactable = active && state.CanFinish;
            if (backButton) backButton.interactable = active && state.CanBack;
            // Actual HelpPanel owner controls root visibility and navigation.
        }

        private void OnEnable() { Attach(); Render(); }
        private void OnDisable() { Detach(); Render(); }
        private void OnDestroy() { Detach(); owner = null; }
    }
}
