using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Existing inventory, transaction and rewarded-video owners remain authoritative.
    [DisallowMultipleComponent]
    public sealed class V5BoosterShop : MonoBehaviour
    {
        [Serializable] public sealed class InventoryBinding
        { public HudBooster kind; public Text count; }
        [Serializable] public sealed class CardBinding
        {
            public HudBooster kind; public BoosterOffer offer;
            public RectTransform region;
            public Image artwork; public Sprite ownedIcon;
            public Text title, quantity, price, actionLabel;
            public Button action;
        }

        [SerializeField] private RectTransform root, backRegion, titleRegion, coinsRegion, inventoryRegion, scrollbarRegion;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private InventoryBinding[] inventory;
        [SerializeField] private CardBinding[] cards;
        [SerializeField] private Text coinsLabel, statusLabel;
        [SerializeField] private Button backButton, shopButton;

        private readonly BoosterShopState state=new BoosterShopState();
        private readonly Dictionary<Button,UnityEngine.Events.UnityAction> listeners=
            new Dictionary<Button,UnityEngine.Events.UnityAction>();
        private Func<BoosterShopRequest,bool> owner;
        private Func<bool> tapAllowed;
        private bool bound,attached;
        private string message=string.Empty;

        // Require actual owner to verify original icon IDs and exclusive listeners.
        public bool BindOwner(Func<BoosterShopRequest,bool> requestOwner,Func<bool> verifiedTapGuard)
        {
            if(bound||requestOwner==null||verifiedTapGuard==null||
                !root||!backRegion||!titleRegion||!coinsRegion||!inventoryRegion||!scrollbarRegion||
                !scroll||!scroll.content||!scroll.horizontal||scroll.vertical||
                !coinsLabel||!statusLabel||coinsLabel==statusLabel||
                !backButton||!shopButton||inventory==null||inventory.Length!=4||
                cards==null||cards.Length!=8)return false;
            var fixedRegions=new HashSet<RectTransform>{backRegion,titleRegion,coinsRegion,inventoryRegion,scrollbarRegion};
            if(fixedRegions.Count!=5)return false;
            foreach(var region in fixedRegions)
                if(region==root||region.parent!=root||region.IsChildOf(scroll.content))return false;
            var labels=new HashSet<Text>{coinsLabel,statusLabel};
            var buttons=new HashSet<Button>();
            var kinds=new HashSet<HudBooster>();
            var regions=new HashSet<RectTransform>();
            var images=new HashSet<Image>();
            if(!Unique(backButton,buttons)||!Unique(shopButton,buttons)||
                backButton.transform.IsChildOf(scroll.content)||shopButton.transform.IsChildOf(scroll.content))
                return false;
            foreach(var entry in inventory)
                if(entry==null||!BoosterShopCatalog.Valid(entry.kind)||!kinds.Add(entry.kind)||
                    !entry.count||!labels.Add(entry.count)||!entry.count.transform.IsChildOf(inventoryRegion))return false;
            // Owner maps cards in actual sibling order. Eight offer cards only;
            // any non-card OR separator is separately owned by layout.
            int lastSibling=-1;
            for(int i=0;i<cards.Length;i++)
            {
                var card=cards[i];
                if(card==null||card.kind!=BoosterShopCatalog.KindAt(i)||card.offer!=BoosterShopCatalog.OfferAt(i)||
                    !card.region||card.region.parent!=scroll.content||!regions.Add(card.region)||
                    card.region.GetSiblingIndex()<=lastSibling||
                    !card.artwork||!images.Add(card.artwork)||!card.ownedIcon||
                    !card.artwork.transform.IsChildOf(card.region)||
                    !Unique(card.action,buttons)||!card.action.transform.IsChildOf(card.region))return false;
                foreach(var label in new[]{card.title,card.quantity,card.price,card.actionLabel})
                    if(!label||!labels.Add(label)||!label.transform.IsChildOf(card.region))return false;
                lastSibling=card.region.GetSiblingIndex();
            }
            owner=requestOwner;tapAllowed=verifiedTapGuard;bound=true;
            if(isActiveAndEnabled)Attach();
            Render();return true;
        }
        private static bool Unique(Button b,HashSet<Button> seen)=>
            b&&b.onClick.GetPersistentEventCount()==0&&seen.Add(b);
        // Fixed regions only; preserve actual preferred-size scroll layout.
        public bool TryApplyFixedLayout()
        {
            if(!bound||!root||root.GetComponent<LayoutGroup>())return false;
            var targets=new Dictionary<RectTransform,HomeBounds>
            {
                {backRegion,BoosterShopLayout.Back},{titleRegion,BoosterShopLayout.Title},
                {coinsRegion,BoosterShopLayout.Coins},{inventoryRegion,BoosterShopLayout.Inventory},
                {scrollbarRegion,BoosterShopLayout.Scrollbar}
            };
            foreach(var pair in targets)
                if(!pair.Key||pair.Key.parent!=root||pair.Key.drivenByObject||
                    pair.Key.GetComponent<ContentSizeFitter>()||pair.Key.GetComponent<AspectRatioFitter>()||
                    !pair.Value.IsValid)return false;
            foreach(var pair in targets)
            {
                var r=pair.Key;var b=pair.Value;
                r.anchorMin=new Vector2(b.XMin,b.YMin);r.anchorMax=new Vector2(b.XMax,b.YMax);
                r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
            }
            return true;
        }
        public bool SwitchContext(long context)
        {
            if(!bound||!state.SwitchContext(context))return false;
            message=string.Empty;Render();return true;
        }
        public bool RenderSnapshot(BoosterInventorySnapshot snapshot)
        {
            if(!bound||!state.Refresh(snapshot))return false;
            Render();return true;
        }
        // V5-26 must be verified before either acquisition path; V5-27/28
        // must additionally be verified before rewarded-video offers.
        public void SetAvailability(bool navigation,bool economy,bool video,bool shop)
        {if(bound){state.SetAvailability(navigation,economy,video,shop);Render();}}
        public bool CompleteCommitted(BoosterCommit commit)
        {
            if(!bound||!state.CompleteCommitted(commit))return false;
            message="Booster acquired.";Render();return true;
        }
        public bool CompleteRoute(long token,long context)
        {
            if(!bound||!state.CompleteRoute(token,context))return false;
            message=string.Empty;Render();return true;
        }
        public bool CompleteRejected(long token,long context)
        {
            if(!bound||!state.CompleteRejected(token,context))return false;
            message="Request not completed.";Render();return true;
        }
        private bool CanClick()=>bound&&isActiveAndEnabled;
        private void CardClicked(CardBinding card)
        {
            if(!CanClick()||!scroll||!scroll.isActiveAndEnabled)return;
            bool allowed=false;
            try{allowed=tapAllowed!=null&&tapAllowed();}
            catch(Exception){Debug.LogWarning("Dragon Arena booster tap guard unavailable.");}
            if(!allowed)return;
            Submit(card.offer==BoosterOffer.Coin?state.BeginBuy(card.kind):state.BeginWatch(card.kind));
        }
        private void Submit(BoosterShopRequest request)
        {
            if(request==null)return;
            message=string.Empty;Render();
            bool accepted=false;
            try{accepted=owner!=null&&owner(request);}
            catch(Exception){Debug.LogWarning("Dragon Arena booster request failed.");}
            if(!accepted)CompleteRejected(request.Token,request.Context);
        }
        private void Add(Button b,UnityEngine.Events.UnityAction a)
        {if(b){listeners.Add(b,a);b.onClick.AddListener(a);}}
        private void Attach()
        {
            if(!bound||attached)return;
            Add(backButton,()=>{if(CanClick())Submit(state.BeginBack());});
            Add(shopButton,()=>{if(CanClick())Submit(state.BeginShop());});
            foreach(var card in cards){var item=card;Add(item.action,()=>CardClicked(item));}
            attached=true;
        }
        private void Detach()
        {
            if(!attached)return;
            foreach(var pair in listeners)if(pair.Key)pair.Key.onClick.RemoveListener(pair.Value);
            listeners.Clear();attached=false;
        }
        private static void Put(Text label,string value)
        {if(label){label.supportRichText=false;label.text=value;}}
        private static string Format(long v)=>v.ToString("N0",CultureInfo.InvariantCulture);
        private void Render()
        {
            if(!bound)return;
            bool active=isActiveAndEnabled;
            Put(coinsLabel,state.Current==null?"â€”":Format(state.Current.Coins));
            Put(statusLabel,message);
            foreach(var item in inventory)
                Put(item.count,state.Current==null?"â€”":"x"+Format(state.Current.Count(item.kind)));
            if(backButton)backButton.interactable=active&&state.CanBack;
            if(shopButton)shopButton.interactable=active&&state.CanShop;
            foreach(var card in cards)
            {
                var price=BoosterShopCatalog.Price(card.kind);
                bool coin=card.offer==BoosterOffer.Coin;
                if(card.artwork){card.artwork.sprite=card.ownedIcon;card.artwork.preserveAspect=true;}
                Put(card.title,BoosterShopCatalog.Title(card.kind));
                Put(card.quantity, coin
                    ? "INVENTORY: " + (state.Current == null ? "-" : "x" + Format(state.Current.Count(card.kind)))
                    : "REWARD: x1");
                Put(card.price,coin?(price.HasValue?"PRICE: "+Format(price.Value)+" coins":"Price unavailable"):"VIDEO AD: x1");
                Put(card.actionLabel,coin?(price.HasValue?"BUY MORE":"UNAVAILABLE"):"WATCH NOW");
                if(card.action)card.action.interactable=active&&(coin?state.CanBuy(card.kind):state.CanWatch(card.kind));
            }
        }
        private void OnEnable(){Attach();Render();}
        private void OnDisable(){Detach();Render();}
        private void OnDestroy(){Detach();owner=null;tapAllowed=null;}
    }
}
