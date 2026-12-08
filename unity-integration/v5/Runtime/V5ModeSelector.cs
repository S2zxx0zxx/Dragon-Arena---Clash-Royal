using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Explicit presentation adapter; actual mode IDs, navigation, transactions,
    // purchase validation and scene dispatch remain with the existing owner.
    [DisallowMultipleComponent]
    public sealed class V5ModeSelector : MonoBehaviour
    {
        [Serializable]
        public sealed class CardBinding
        {
            public ModeCard mode;
            public RectTransform region;
            public Text title, price, buyLabel;
            public GameObject lockedOverlay;
            public Button play, buy;
        }

        [SerializeField] private RectTransform contentRoot, backRegion, titleRegion, coinsRegion, scrollbarRegion;
        [SerializeField] private CardBinding[] cards;
        [SerializeField] private Text coinsLabel, statusLabel;
        [SerializeField] private Button backButton, shopButton;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private V5ModeScrollGuard scrollGuard;

        private readonly ModeSelectionState state = new ModeSelectionState();
        private readonly Dictionary<ModeCard,CardBinding> map = new Dictionary<ModeCard,CardBinding>();
        private readonly Dictionary<Button,UnityEngine.Events.UnityAction> listeners =
            new Dictionary<Button,UnityEngine.Events.UnityAction>();
        private Func<ModeSelectionRequest,bool> owner;
        private bool bound,attached;
        private string message=string.Empty;

        public bool BindOwner(Func<ModeSelectionRequest,bool> requestOwner)
        {
            if(bound || requestOwner==null || cards==null || cards.Length!=ModeSelectionCatalog.Count ||
                !contentRoot || !backRegion || !titleRegion || !coinsRegion || !scrollbarRegion ||
                !coinsLabel || !statusLabel || coinsLabel==statusLabel || !backButton || !shopButton ||
                (scroll && (!scrollGuard || scrollGuard.gameObject!=scroll.gameObject)))
                return false;
            var regions=new HashSet<RectTransform>{backRegion,titleRegion,coinsRegion,scrollbarRegion};
            if(regions.Count!=4)return false;
            var buttons=new HashSet<Button>();
            var labels=new HashSet<Text>{coinsLabel,statusLabel};
            var overlays=new HashSet<GameObject>();
            var candidates=new Dictionary<ModeCard,CardBinding>();
            if(!UniqueButton(backButton,buttons)||!UniqueButton(shopButton,buttons))return false;
            foreach(var card in cards)
            {
                if(card==null || !ModeSelectionCatalog.Valid(card.mode) || candidates.ContainsKey(card.mode) ||
                    !card.region || !regions.Add(card.region) || !card.title || !card.price ||
                    !labels.Add(card.title) || !labels.Add(card.price) ||
                    !card.lockedOverlay || !overlays.Add(card.lockedOverlay) ||
                    !UniqueButton(card.play,buttons)||!UniqueButton(card.buy,buttons))
                    return false;
                if(!card.play.transform.IsChildOf(card.region) || !card.buy.transform.IsChildOf(card.region) ||
                    !card.lockedOverlay.transform.IsChildOf(card.region) ||
                    card.lockedOverlay.transform==card.region ||
                    card.buy.transform.IsChildOf(card.lockedOverlay.transform) ||
                    card.play.transform.IsChildOf(card.lockedOverlay.transform))
                    return false;
                candidates.Add(card.mode,card);
            }
            // All controlled rectangles must be explicitly mapped direct children.
            // No automatic scene reparenting or override of driven anchors.
            foreach(var region in regions)
            {
                if(region==contentRoot || region.parent!=contentRoot || region.drivenByObject ||
                    region.GetComponent<ContentSizeFitter>() || region.GetComponent<AspectRatioFitter>())
                    return false;
            }
            if(contentRoot.GetComponent<LayoutGroup>())return false;
            foreach(var overlay in overlays)
            {
                foreach(var button in buttons)
                    if(button.transform==overlay.transform || button.transform.IsChildOf(overlay.transform))
                        return false;
                if(transform==overlay.transform || transform.IsChildOf(overlay.transform))return false;
            }
            foreach(var pair in candidates)map.Add(pair.Key,pair.Value);
            owner=requestOwner; bound=true;
            if(isActiveAndEnabled)Attach();
            Render();
            return true;
        }

        private static bool UniqueButton(Button button,HashSet<Button> buttons) =>
            button && button.onClick.GetPersistentEventCount()==0 && buttons.Add(button);

        // Explicit application for a fit-to-viewport content root.
        // Private owner must verify safe area and optional overflow/scroll hierarchy.
        public bool TryApplyLayout()
        {
            if(!bound)return false;
            var targets=new Dictionary<RectTransform,HomeBounds>
            {
                {backRegion,ModeSelectionLayout.Back},{titleRegion,ModeSelectionLayout.Title},
                {coinsRegion,ModeSelectionLayout.Coins},{scrollbarRegion,ModeSelectionLayout.Scrollbar}
            };
            foreach(var pair in map)targets.Add(pair.Value.region,ModeSelectionLayout.Card(pair.Key));
            foreach(var pair in targets)
                if(!pair.Key || pair.Key.parent!=contentRoot || pair.Key.drivenByObject || !pair.Value.IsValid)
                    return false;
            foreach(var pair in targets)
            {
                var r=pair.Key; var b=pair.Value;
                r.anchorMin=new Vector2(b.XMin,b.YMin);
                r.anchorMax=new Vector2(b.XMax,b.YMax);
                r.offsetMin=Vector2.zero; r.offsetMax=Vector2.zero;
            }
            return true;
        }

        public bool SwitchContext(long context)
        {
            if(!bound||!state.SwitchContext(context))return false;
            message=string.Empty; Render(); return true;
        }
        public bool RenderSnapshot(ModeAccessSnapshot snapshot)
        {
            if(!bound||!state.Refresh(snapshot))return false;
            Render(); return true;
        }
        // verifiedEconomy must stay false until V5-26 has been integrated and verified.
        public void SetAvailability(bool navigation,bool verifiedEconomy,bool shop)
        {
            if(!bound)return;
            state.SetAvailability(navigation,verifiedEconomy,shop); Render();
        }
        public bool CompleteUnlock(long token,long context,ModeAccessSnapshot committed)
        {
            if(!state.CompleteUnlock(token,context,committed))return false;
            message="Mode unlocked."; Render(); return true;
        }
        public bool CompleteRoute(long token,long context)
        {
            if(!state.CompleteRoute(token,context))return false;
            message=string.Empty; Render(); return true;
        }
        public bool CompleteRejected(long token,long context)
        {
            if(!state.CompleteRejected(token,context))return false;
            message="Request not completed."; Render(); return true;
        }

        private bool CanClick() => bound && isActiveAndEnabled;
        private bool CanCardClick() => CanClick() && (!scroll || !scroll.isActiveAndEnabled ||
            (scrollGuard && scrollGuard.AllowsCardTap));
        private void Submit(ModeSelectionRequest request)
        {
            if(request==null)return;
            message=request.Route==ModeRoute.Unlock?"Unlocking mode...":string.Empty;
            Render();
            bool accepted=false;
            try{accepted=owner!=null&&owner(request);}
            catch(Exception){Debug.LogWarning("Dragon Arena mode selection request failed.");}
            if(!accepted)CompleteRejected(request.Token,request.Context);
        }
        private void Bind(Button button,UnityEngine.Events.UnityAction callback)
        {
            if(!button)return;
            listeners.Add(button,callback); button.onClick.AddListener(callback);
        }
        private void Attach()
        {
            if(!bound||attached)return;
            Bind(backButton,()=>{if(CanClick())Submit(state.BeginBack());});
            Bind(shopButton,()=>{if(CanClick())Submit(state.BeginShop());});
            foreach(var pair in map)
            {
                ModeCard mode=pair.Key;
                Bind(pair.Value.play,()=>{if(CanCardClick())Submit(state.BeginPlay(mode));});
                Bind(pair.Value.buy,()=>{if(CanCardClick())Submit(state.BeginBuy(mode));});
            }
            attached=true;
        }
        private void Detach()
        {
            if(!attached)return;
            foreach(var pair in listeners)
                if(pair.Key)pair.Key.onClick.RemoveListener(pair.Value);
            listeners.Clear(); attached=false;
        }
        private void Render()
        {
            if(!bound)return;
            var current=state.Current;
            coinsLabel.text=current==null?"â€”":current.Coins.ToString("N0");
            statusLabel.text=message;
            bool active=isActiveAndEnabled;
            backButton.interactable=active&&state.CanBack;
            shopButton.interactable=active&&state.CanShop;
            foreach(var pair in map)
            {
                var card=pair.Value; var mode=pair.Key;
                bool known=current!=null;
                bool owned=known&&current.CanPlay(mode);
                card.title.text=ModeSelectionCatalog.Title(mode);
                card.price.text=known&&!owned?ModeSelectionCatalog.Price(mode).ToString("N0")+" coins":string.Empty;
                if (card.buyLabel) card.buyLabel.text = known && !owned
                    ? "BUY FOR " + ModeSelectionCatalog.Price(mode).ToString("N0") + " COINS"
                    : "BUY";
                card.lockedOverlay.SetActive(known&&!owned);
                card.play.gameObject.SetActive(owned);
                card.buy.gameObject.SetActive(known&&!owned);
                card.play.interactable=active&&state.CanPlay(mode);
                card.buy.interactable=active&&state.CanBuy(mode);
            }
        }
        private void OnEnable(){Attach();Render();}
        private void OnDisable(){Detach();Render();}
        private void OnDestroy(){Detach();owner=null;}
    }
}
