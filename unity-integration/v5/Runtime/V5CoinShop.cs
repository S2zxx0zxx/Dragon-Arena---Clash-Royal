using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Dedicated presentation binding; no purchase SDK or wallet mutation here.
    [DisallowMultipleComponent]
    public sealed class V5CoinShop : MonoBehaviour
    {
        [Serializable] public sealed class Card
        {
            public LogicalPaidOffer offer;
            public RectTransform region;
            public Image art;
            public Sprite ownedArt;
            public Text title,price,actionLabel;
            public Button action;
        }
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private RectTransform freeRegion;
        [SerializeField] private Button freeButton,restoreButton,backButton;
        [SerializeField] private Text coinsLabel,statusLabel;
        [SerializeField] private Text[] counts;
        [SerializeField] private Card[] cards;
        private CoinShopState state;
        private Func<CoinShopRequest,bool> owner;
        private Func<bool> tapGuard;
        private readonly Dictionary<Button,UnityEngine.Events.UnityAction> callbacks=new Dictionary<Button,UnityEngine.Events.UnityAction>();
        private bool bound,attached;
        public bool BindOwner(BillingCatalog catalog,Func<CoinShopRequest,bool> request,Func<bool> verifiedTapGuard)
        {
            if(bound||catalog==null||request==null||verifiedTapGuard==null||
                !scroll||!scroll.content||!scroll.horizontal||scroll.vertical||
                !freeRegion||freeRegion.parent!=scroll.content||!freeButton||
                !freeButton.transform.IsChildOf(freeRegion)||!restoreButton||!backButton||
                !coinsLabel||!statusLabel||coinsLabel==statusLabel||
                counts==null||counts.Length!=4||cards==null||cards.Length!=8)return false;
            var buttons=new HashSet<Button>();
            foreach(var b in new[]{freeButton,restoreButton,backButton})
                if(!b||b.onClick.GetPersistentEventCount()!=0||!buttons.Add(b))return false;
            if(restoreButton.transform.IsChildOf(scroll.content)||backButton.transform.IsChildOf(scroll.content))return false;
            var labels=new HashSet<Text>{coinsLabel,statusLabel};
            foreach(var label in counts)if(!label||!labels.Add(label))return false;
            var regions=new HashSet<RectTransform>{freeRegion};
            var images=new HashSet<Image>();
            int sibling=freeRegion.GetSiblingIndex();
            for(int i=0;i<cards.Length;i++)
            {
                var c=cards[i];
                if(c==null||c.offer!=(LogicalPaidOffer)i||!c.region||c.region.parent!=scroll.content||
                    !regions.Add(c.region)||c.region.GetSiblingIndex()<=sibling||
                    !c.art||!images.Add(c.art)||!c.ownedArt||!c.art.transform.IsChildOf(c.region)||
                    !c.action||c.action.onClick.GetPersistentEventCount()!=0||!buttons.Add(c.action)||
                    !c.action.transform.IsChildOf(c.region))return false;
                foreach(var label in new[]{c.title,c.price,c.actionLabel})
                    if(!label||!labels.Add(label)||!label.transform.IsChildOf(c.region))return false;
                sibling=c.region.GetSiblingIndex();
            }
            state=new CoinShopState(catalog);owner=request;tapGuard=verifiedTapGuard;bound=true;
            if(isActiveAndEnabled)Attach();Render();return true;
        }
        public bool SwitchContext(long c){if(!bound||!state.SwitchContext(c))return false;Render();return true;}
        public bool RenderSnapshot(BoosterInventorySnapshot snapshot,IEnumerable<LogicalPaidOffer> owned,IEnumerable<LogicalPaidOffer> pending)
        {if(!bound||!state.Refresh(snapshot,owned,pending))return false;Render();return true;}
        public void SetAvailability(bool billing,bool reward,bool navigation,bool restore)
        {if(bound){state.SetAvailability(billing,reward,navigation,restore);Render();}}
        public bool Complete(long token,long c){if(!bound||!state.Complete(token,c))return false;Render();return true;}
        private void Submit(CoinShopAction action,LogicalPaidOffer? offer=null)
        {
            if(!bound||!isActiveAndEnabled)return;
            if(action==CoinShopAction.Buy||action==CoinShopAction.FreeCoins)
            {
                bool allowed=false;try{allowed=tapGuard!=null&&tapGuard();}catch(Exception){}
                if(!allowed||!scroll||!scroll.isActiveAndEnabled)return;
            }
            var request=state.Begin(action,offer);if(request==null)return;
            Render();bool accepted=false;
            try{accepted=owner!=null&&owner(request);}catch(Exception){Debug.LogWarning("Coin shop request not completed.");}
            if(!accepted)Complete(request.Token,request.Context);
        }
        private void Add(Button b,UnityEngine.Events.UnityAction a){callbacks.Add(b,a);b.onClick.AddListener(a);}
        private void Attach()
        {
            if(!bound||attached)return;
            Add(freeButton,()=>Submit(CoinShopAction.FreeCoins));
            Add(restoreButton,()=>Submit(CoinShopAction.Restore));
            Add(backButton,()=>Submit(CoinShopAction.Back));
            foreach(var c in cards){var offer=c.offer;Add(c.action,()=>Submit(CoinShopAction.Buy,offer));}
            attached=true;
        }
        private void Detach()
        {foreach(var p in callbacks)if(p.Key)p.Key.onClick.RemoveListener(p.Value);callbacks.Clear();attached=false;}
        private static void Put(Text t,string value){if(t){t.supportRichText=false;t.text=value;}}
        private static string Title(LogicalPaidOffer o)
        {
            switch(o)
            {
                case LogicalPaidOffer.RemoveAds:return "Remove Ads";
                case LogicalPaidOffer.Coins1:return "5,000 Coins";
                case LogicalPaidOffer.Coins2:return "10,000 Coins";
                case LogicalPaidOffer.Coins3:return "15,000 Coins";
                case LogicalPaidOffer.BoosterPack:return "20 Each Booster";
                case LogicalPaidOffer.AllSkins:return "All Skins";
                case LogicalPaidOffer.AllModes:return "All Modes";
                case LogicalPaidOffer.FullUnlock:return "Full Unlock";
                default:return string.Empty;
            }
        }
        private void Render()
        {
            if(!bound)return;
            var inv=state.Inventory;bool active=isActiveAndEnabled;
            Put(coinsLabel,inv==null?"â€”":inv.Coins.ToString("N0"));
            for(int i=0;i<4;i++)Put(counts[i],inv==null?"â€”":"x"+inv.Count((HudBooster)i).ToString("N0"));
            Put(statusLabel,state.Active==null?string.Empty:"Request pending");
            if(freeButton)freeButton.interactable=active&&state.CanReward;
            if(restoreButton)restoreButton.interactable=active&&state.CanRestore;
            if(backButton)backButton.interactable=active&&state.CanBack;
            foreach(var c in cards)
            {
                var status=state.Status(c.offer);
                Put(c.title,Title(c.offer));
                Put(c.price,state.Price(c.offer)??"Unavailable");
                Put(c.actionLabel,status==OfferState.Owned?"Owned":status==OfferState.Pending?"Pending":status==OfferState.Available?(c.offer==LogicalPaidOffer.RemoveAds?"REMOVE NOW":"BUY NOW"):"UNAVAILABLE");
                if(c.action)c.action.interactable=active&&state.CanBuy(c.offer);
                if(c.art){c.art.sprite=c.ownedArt;c.art.preserveAspect=true;}
            }
        }
        private void OnEnable(){Attach();Render();}
        private void OnDisable(){Detach();Render();}
        private void OnDestroy(){Detach();owner=null;tapGuard=null;}
    }
}
