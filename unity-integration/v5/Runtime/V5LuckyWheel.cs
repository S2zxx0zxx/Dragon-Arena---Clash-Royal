using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Existing WofController owns actual wheel animation, RNG and persistence.
    // Bind dedicated controls only after verifying original hierarchy/listeners.
    [DisallowMultipleComponent]
    public sealed class V5LuckyWheel : MonoBehaviour
    {
        [Serializable] public sealed class SlotBinding
        {
            public int index;
            public WheelPrize prize;
            public Image image;
            public Sprite ownedIcon;
        }
        [SerializeField] private SlotBinding[] slots;
        [SerializeField] private Text cooldownLabel,coinsLabel,extraLabel,statusLabel,resultLabel;
        [SerializeField] private Button freeButton,extraButton,watchButton,backButton,dismissButton;
        [SerializeField] private GameObject resultPanel;
        private WheelViewState state;
        private Func<WheelRequest,bool> owner;
        private Func<WheelCommit,bool> animationOwner;
        private bool bound,attached;
        private string message=string.Empty;
        private readonly Dictionary<Button,UnityEngine.Events.UnityAction> listeners=
            new Dictionary<Button,UnityEngine.Events.UnityAction>();

        public bool BindOwner(WheelCatalog catalog,Func<WheelRequest,bool> requestOwner,
            Func<WheelCommit,bool> presentCommittedSpin)
        {
            if(bound||catalog==null||requestOwner==null||presentCommittedSpin==null||
                slots==null||slots.Length!=WheelCatalog.Slots||!cooldownLabel||!coinsLabel||
                !extraLabel||!statusLabel||!resultLabel||!resultPanel)return false;
            var labels=new HashSet<Text>{cooldownLabel,coinsLabel,extraLabel,statusLabel,resultLabel};
            if(labels.Count!=5||transform.IsChildOf(resultPanel.transform)||
                !resultLabel.transform.IsChildOf(resultPanel.transform))return false;
            var buttons=new HashSet<Button>();
            foreach(var b in new[]{freeButton,extraButton,watchButton,backButton,dismissButton})
                if(!b||b.onClick.GetPersistentEventCount()!=0||!buttons.Add(b))return false;
            if(!dismissButton.transform.IsChildOf(resultPanel.transform))return false;
            foreach(var b in new[]{freeButton,extraButton,watchButton,backButton})
                if(b.transform.IsChildOf(resultPanel.transform))return false;
            foreach(var label in new[]{cooldownLabel,coinsLabel,extraLabel,statusLabel})
                if(label.transform.IsChildOf(resultPanel.transform))return false;
            var images=new HashSet<Image>();
            for(int i=0;i<slots.Length;i++)
            {
                var item=slots[i];
                if(item==null||item.index!=i||item.prize!=catalog.At(i)||
                    !item.image||!images.Add(item.image)||!item.ownedIcon||
                    item.image.transform.IsChildOf(resultPanel.transform))return false;
            }
            state=new WheelViewState(catalog);owner=requestOwner;animationOwner=presentCommittedSpin;
            bound=true;
            if(isActiveAndEnabled)Attach();
            Render();return true;
        }
        public bool SwitchContext(long context)
        {
            if(!bound||!state.SwitchContext(context))return false;
            message=string.Empty;Render();return true;
        }
        public bool RenderSnapshot(WheelSnapshot snapshot)
        {
            if(!bound||!state.Refresh(snapshot))return false;
            Render();return true;
        }
        // Both grant paths gated by V5-26; video additionally V5-27/28.
        public void SetAvailability(bool economy,bool video,bool navigation)
        {if(bound){state.SetAvailability(economy,video,navigation);Render();}}
        public bool CompleteCommitted(WheelCommit receipt)
        {
            if(!bound||!state.CompleteCommitted(receipt))return false;
            message=receipt.Action==WheelAction.Watch?"Extra spin acquired.":string.Empty;
            Render();TryPresent();return true;
        }
        public bool CompleteBack(long token,long context)
        {
            if(!bound||!state.CompleteBack(token,context))return false;
            Render();return true;
        }
        public bool CompleteRejected(long token,long context)
        {
            if(!bound||!state.CompleteRejected(token,context))return false;
            message="Request not completed.";Render();return true;
        }
        // Called by existing animation owner when actual visual completes.
        // Recovery may show the committed result without rerunning animation.
        public bool CompletePresentation(long token,long context)
        {
            if(!bound||!state.CompletePresentation(token,context))return false;
            Render();return true;
        }
        private void TryPresent()
        {
            if(!bound||!isActiveAndEnabled||!state.TryTakeAnimation(state.Context,out var receipt))return;
            bool accepted=false;
            try{accepted=animationOwner!=null&&animationOwner(receipt);}
            catch(Exception){Debug.LogWarning("Dragon Arena wheel presentation unavailable.");}
            // Recover to already committed result; never retry a reward write.
            if(!accepted)CompletePresentation(receipt.Token,receipt.Context);
        }
        private void Submit(WheelAction action)
        {
            if(!bound||!isActiveAndEnabled)return;
            var request=state.Begin(action);if(request==null)return;
            message=string.Empty;Render();
            bool accepted=false;
            try{accepted=owner!=null&&owner(request);}
            catch(Exception){Debug.LogWarning("Dragon Arena wheel request failed.");}
            if(!accepted)CompleteRejected(request.Token,request.Context);
        }
        private void Dismiss()
        {
            if(!bound||!isActiveAndEnabled||state.Result==null)return;
            if(state.DismissResult(state.Result.Token,state.Context))Render();
        }
        private void Add(Button b,UnityEngine.Events.UnityAction a)
        {if(b){listeners.Add(b,a);b.onClick.AddListener(a);}}
        private void Attach()
        {
            if(!bound||attached)return;
            Add(freeButton,()=>Submit(WheelAction.FreeSpin));
            Add(extraButton,()=>Submit(WheelAction.ExtraSpin));
            Add(watchButton,()=>Submit(WheelAction.Watch));
            Add(backButton,()=>Submit(WheelAction.Back));
            Add(dismissButton,Dismiss);attached=true;
        }
        private void Detach()
        {
            if(!attached)return;
            foreach(var pair in listeners)if(pair.Key)pair.Key.onClick.RemoveListener(pair.Value);
            listeners.Clear();attached=false;
        }
        private static void Put(Text label,string value)
        {if(label){label.supportRichText=false;label.text=value;}}
        private static string PrizeText(WheelCommit result)
        {
            switch(result.Prize)
            {
                case WheelPrize.ZoomOut:return "Zoom Out x1";
                case WheelPrize.Magnet:return "Magnet x1";
                case WheelPrize.ScoreDouble:return "Score x2 booster x1";
                case WheelPrize.Speed:return "Extra Speed x1";
                case WheelPrize.NoPrize:return "No prize";
                default:return result.PrizeAmount+" coins";
            }
        }
        private void Render()
        {
            if(!bound)return;
            bool active=isActiveAndEnabled;
            var s=state.Current;
            Put(coinsLabel,s==null?"—":s.Inventory.Coins.ToString("N0"));
            Put(extraLabel,s==null?"—":s.ExtraSpins.ToString("N0"));
            Put(cooldownLabel,s==null||!s.RemainingSeconds.HasValue?"Unavailable":
                s.FreeEligible?"Ready":s.RemainingSeconds.Value==0?"Unavailable":
                HudSnapshot.FormatClock(s.RemainingSeconds.Value));
            Put(statusLabel,message);
            if(freeButton)freeButton.interactable=active&&state.CanFreeSpin;
            if(extraButton)extraButton.interactable=active&&state.CanExtraSpin;
            if(watchButton)watchButton.interactable=active&&state.CanWatch;
            if(backButton)backButton.interactable=active&&state.CanBack;
            if(resultPanel)resultPanel.SetActive(state.ResultVisible);
            Put(resultLabel,state.ResultVisible?PrizeText(state.Result):string.Empty);
            if(dismissButton)dismissButton.interactable=active&&state.ResultVisible;
            foreach(var slot in slots)
                if(slot.image){slot.image.sprite=slot.ownedIcon;slot.image.preserveAspect=true;}
        }
        private void OnEnable(){Attach();Render();TryPresent();}
        private void OnDisable(){Detach();Render();}
        private void OnDestroy(){Detach();owner=null;animationOwner=null;}
    }
}
