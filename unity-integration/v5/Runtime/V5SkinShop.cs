using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Existing ShopController/SkinManager/DemoSnake are authoritative.
    // Do not install competing ScrollRect/drag handlers or vendor listeners.
    [DisallowMultipleComponent]
    public sealed class V5SkinShop : MonoBehaviour
    {
        [Serializable]
        public sealed class CardBinding
        {
            public string id;
            public RectTransform region;
            public Image background, artwork;
            public Sprite head, body;
            public Text ownership, actionLabel;
            public Button action;
        }
        [SerializeField] private RectTransform root, backRegion, titleRegion, coinsRegion, scrollbarRegion, previewRegion;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private CardBinding[] cards;
        [SerializeField] private Button backButton, shopButton;
        [SerializeField] private Text coinsLabel, statusLabel;
        // Original presentation colors for the R2 requested state categories.
        [SerializeField] private Color equippedColor=new Color32(53,104,172,255);
        [SerializeField] private Color ownedColor=new Color32(56,124,77,255);
        [SerializeField] private Color lockedColor=new Color32(119,81,161,255);
        [SerializeField] private Color unknownColor=new Color32(90,90,90,255);

        private SkinCatalog catalog;
        private SkinShopState state;
        private Func<SkinRequest,bool> owner;
        private Func<bool> existingTapAllowed;
        private readonly Dictionary<string,CardBinding> map=new Dictionary<string,CardBinding>(StringComparer.Ordinal);
        private readonly Dictionary<Button,UnityEngine.Events.UnityAction> listeners=
            new Dictionary<Button,UnityEngine.Events.UnityAction>();
        private bool bound,attached;
        private string message=string.Empty;

        // Caller verifies actual ID/asset/price mapping, existing P13 tap
        // suppression, exclusive runtime listeners and scene ownership.
        public bool BindOwner(SkinCatalog actualCatalog,Func<SkinRequest,bool> requestOwner,
            Func<bool> verifiedExistingTapGuard)
        {
            if(bound||actualCatalog==null||requestOwner==null||verifiedExistingTapGuard==null||
                !root||!backRegion||!titleRegion||!coinsRegion||!scrollbarRegion||!previewRegion||
                !scroll||!scroll.content||!scroll.horizontal||scroll.vertical||
                !backButton||!shopButton||!coinsLabel||!statusLabel||coinsLabel==statusLabel||
                cards==null||cards.Length!=SkinCatalog.Count)return false;
            var fixedRegions=new HashSet<RectTransform>{backRegion,titleRegion,coinsRegion,scrollbarRegion,previewRegion};
            if(fixedRegions.Count!=5)return false;
            foreach(var r in fixedRegions)
                if(r==root||r.parent!=root||r.IsChildOf(scroll.content))return false;
            var buttons=new HashSet<Button>();
            var labels=new HashSet<Text>{coinsLabel,statusLabel};
            var images=new HashSet<Image>();
            var regions=new HashSet<RectTransform>();
            var heads=new HashSet<Sprite>();
            var bodies=new HashSet<Sprite>();
            var candidates=new Dictionary<string,CardBinding>(StringComparer.Ordinal);
            if(!Unique(backButton,buttons)||!Unique(shopButton,buttons))return false;
            if(backButton.transform.IsChildOf(scroll.content)||shopButton.transform.IsChildOf(scroll.content))return false;
            foreach(var card in cards)
            {
                if(card==null||!actualCatalog.TryGet(card.id,out _)||candidates.ContainsKey(card.id)||
                    !card.region||card.region.parent!=scroll.content||!regions.Add(card.region)||
                    !card.background||!card.artwork||!images.Add(card.background)||!images.Add(card.artwork)||
                    !card.head||!card.body||!heads.Add(card.head)||!bodies.Add(card.body)||
                    !card.ownership||!card.actionLabel||!labels.Add(card.ownership)||!labels.Add(card.actionLabel)||
                    !Unique(card.action,buttons))return false;
                if(!card.background.transform.IsChildOf(card.region)||!card.artwork.transform.IsChildOf(card.region)||
                    !card.ownership.transform.IsChildOf(card.region)||!card.actionLabel.transform.IsChildOf(card.region)||
                    !card.action.transform.IsChildOf(card.region))return false;
                candidates.Add(card.id,card);
            }
            foreach(var pair in candidates)map.Add(pair.Key,pair.Value);
            catalog=actualCatalog;state=new SkinShopState(catalog);
            owner=requestOwner;existingTapAllowed=verifiedExistingTapGuard;bound=true;
            if(isActiveAndEnabled)Attach();
            Render();return true;
        }
        private static bool Unique(Button b,HashSet<Button> seen)=>
            b&&b.onClick.GetPersistentEventCount()==0&&seen.Add(b);

        // Explicit fixed-root layout only. Do not alter the existing P13
        // scroll content layout, card widths, padding, mask or swipe tuning.
        public bool TryApplyFixedLayout()
        {
            if(!bound||root.GetComponent<LayoutGroup>())return false;
            var targets=new Dictionary<RectTransform,HomeBounds>
            {
                {backRegion,SkinShopLayout.Back},{titleRegion,SkinShopLayout.Title},
                {coinsRegion,SkinShopLayout.Coins},{scrollbarRegion,SkinShopLayout.Scrollbar},
                {previewRegion,SkinShopLayout.Preview}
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
        public bool RenderSnapshot(SkinSnapshot snapshot)
        {
            if(!bound||!state.Refresh(snapshot))return false;
            Render();return true;
        }
        // Economy stays disabled before V5-26 binding and verification.
        // Equip requires its own verified durable selection owner.
        public void SetAvailability(bool navigation,bool equip,bool verifiedEconomy,bool shop)
        {if(bound){state.SetAvailability(navigation,equip,verifiedEconomy,shop);Render();}}
        public bool CompleteCommitted(long token,long context,SkinSnapshot committed)
        {
            if(!bound||!state.CompleteCommitted(token,context,committed))return false;
            message=string.Empty;Render();return true;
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
        // Existing DemoSnake owner reads the confirmed pair and validates scope
        // before rendering. On context change the owner clears old preview.
        // This view does not create another snake or animation controller.
        public bool TryGetEquippedArt(out long context,out long revision,out string id,out Sprite head,out Sprite body)
        {
            context=0;revision=-1;id=null;head=null;body=null;
            if(!bound||!state.TryGetEquipped(out var skin)||!map.TryGetValue(skin.Id,out var card)||
                !card.head||!card.body)return false;
            context=state.Context;revision=state.Current.Revision;id=skin.Id;head=card.head;body=card.body;
            return true;
        }
        private bool CanClick()=>bound&&isActiveAndEnabled;
        private void CardClicked(string id)
        {
            if(!CanClick()||!scroll||!scroll.isActiveAndEnabled)return;
            bool allowed=false;
            try{allowed=existingTapAllowed!=null&&existingTapAllowed();}
            catch(Exception){Debug.LogWarning("Dragon Arena skin tap guard unavailable.");}
            if(!allowed)return;
            var status=state.Status(id);
            Submit(status==SkinCardStatus.Owned?state.BeginEquip(id):
                status==SkinCardStatus.Locked?state.BeginBuy(id):null);
        }
        private void Submit(SkinRequest request)
        {
            if(request==null)return;
            message=string.Empty;Render();
            bool accepted=false;
            try{accepted=owner!=null&&owner(request);}
            catch(Exception){Debug.LogWarning("Dragon Arena skin request failed.");}
            if(!accepted)CompleteRejected(request.Token,request.Context);
        }
        private void Add(Button b,UnityEngine.Events.UnityAction a)
        {if(b){listeners.Add(b,a);b.onClick.AddListener(a);}}
        private void Attach()
        {
            if(!bound||attached)return;
            Add(backButton,()=>{if(CanClick())Submit(state.BeginBack());});
            Add(shopButton,()=>{if(CanClick())Submit(state.BeginShop());});
            foreach(var pair in map){string id=pair.Key;Add(pair.Value.action,()=>CardClicked(id));}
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
        private void Render()
        {
            if(!bound)return;
            bool active=isActiveAndEnabled;
            Put(coinsLabel,state.Current==null?"—":state.Current.Coins.ToString("N0",CultureInfo.InvariantCulture));
            Put(statusLabel,message);
            if(backButton)backButton.interactable=active&&state.CanBack;
            if(shopButton)shopButton.interactable=active&&state.CanShop;
            foreach(var pair in map)
            {
                string id=pair.Key;var card=pair.Value;
                catalog.TryGet(id,out var skin);
                var status=state.Status(id);
                if(card.artwork){card.artwork.sprite=card.head;card.artwork.preserveAspect=true;}
                if(card.background)card.background.color=status==SkinCardStatus.Equipped?equippedColor:
                    status==SkinCardStatus.Owned?ownedColor:status==SkinCardStatus.Locked?lockedColor:unknownColor;
                Put(card.ownership,status==SkinCardStatus.Equipped||status==SkinCardStatus.Owned?"Purchased":
                    status==SkinCardStatus.Locked&&skin.Price.HasValue?
                    skin.Price.Value.ToString("N0",CultureInfo.InvariantCulture):"—");
                Put(card.actionLabel,status==SkinCardStatus.Equipped?"In Use":status==SkinCardStatus.Owned?"Use":
                    status==SkinCardStatus.Locked&&skin.Price.HasValue?"Buy":"Unavailable");
                if(card.action)card.action.interactable=active&&(state.CanEquip(id)||state.CanBuy(id));
            }
        }
        private void OnEnable(){Attach();Render();}
        private void OnDisable(){Detach();Render();}
        private void OnDestroy(){Detach();owner=null;existingTapAllowed=null;}
    }
}
