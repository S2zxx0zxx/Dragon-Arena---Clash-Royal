using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Dedicated presentation only; existing GameoverPanel/GameController own
    // actual timing, scene routes and the durable match disposition.
    [DisallowMultipleComponent]
    public sealed class V5MatchResult : MonoBehaviour
    {
        [SerializeField] private GameObject resultPanel,rankGroup,newBestMarker;
        [SerializeField] private Text modeLabel,scoreLabel,rankLabel,bestLabel,coinAwardLabel,
            xpAwardLabel,levelLabel,balanceLabel,statusLabel;
        [SerializeField] private Image xpFill;
        [SerializeField] private Button replayButton,homeButton;
        private readonly MatchResultState state=new MatchResultState();
        private Func<ResultRouteRequest,bool> owner;
        private bool bound,attached;
        private string message=string.Empty;
        public bool BindOwner(Func<ResultRouteRequest,bool> routeOwner)
        {
            if(bound||routeOwner==null||!resultPanel||!rankGroup||!newBestMarker||
                !xpFill||xpFill.type!=Image.Type.Filled||!replayButton||!homeButton||
                replayButton==homeButton||transform.IsChildOf(resultPanel.transform)||
                rankGroup==resultPanel||newBestMarker==resultPanel||rankGroup==newBestMarker)
                return false;
            var labels=new HashSet<Text>();
            foreach(var label in new[]{modeLabel,scoreLabel,rankLabel,bestLabel,coinAwardLabel,
                xpAwardLabel,levelLabel,balanceLabel,statusLabel})
                if(!label||!labels.Add(label)||!label.transform.IsChildOf(resultPanel.transform))return false;
            if(!rankGroup.transform.IsChildOf(resultPanel.transform)||
                !newBestMarker.transform.IsChildOf(resultPanel.transform)||
                !rankLabel.transform.IsChildOf(rankGroup.transform)||
                !xpFill.transform.IsChildOf(resultPanel.transform)||
                rankGroup.transform.IsChildOf(newBestMarker.transform)||
                newBestMarker.transform.IsChildOf(rankGroup.transform))return false;
            foreach(var label in labels)
                if(label.transform.IsChildOf(newBestMarker.transform)||
                    (label!=rankLabel&&label.transform.IsChildOf(rankGroup.transform)))return false;
            if(xpFill.transform.IsChildOf(rankGroup.transform)||xpFill.transform.IsChildOf(newBestMarker.transform))return false;
            foreach(var button in new[]{replayButton,homeButton})
                if(button.onClick.GetPersistentEventCount()!=0||
                    !button.transform.IsChildOf(resultPanel.transform)||
                    button.transform.IsChildOf(rankGroup.transform)||
                    button.transform.IsChildOf(newBestMarker.transform))return false;
            owner=routeOwner;bound=true;
            if(isActiveAndEnabled)Attach();
            Render();return true;
        }
        public bool SwitchContext(long context)
        {
            if(!bound||!state.SwitchContext(context))return false;
            message=string.Empty;Render();return true;
        }
        public bool BeginMatch(long match)
        {
            if(!bound||!state.BeginMatch(match))return false;
            message=string.Empty;Render();return true;
        }
        public bool RetireUnpresented(long context,long match)
        {return bound&&state.RetireUnpresented(context,match);}
        public bool Freeze(FinalMatch final)
        {return bound&&state.Freeze(final);}
        // Only after the actual existing save owner confirms durable commit.
        public bool ConfirmCommitted(MatchSettlementReceipt receipt)
        {
            if(!bound||!state.ConfirmCommitted(receipt))return false;
            message=string.Empty;Render();return true;
        }
        public void SetAvailability(bool replay,bool home)
        {if(bound){state.SetAvailability(replay,home);Render();}}
        public bool CompleteRoute(long token,long context,long match)
        {
            if(!bound||!state.CompleteRoute(token,context,match))return false;
            message=string.Empty;Render();return true;
        }
        public bool CompleteRejected(long token,long context,long match)
        {
            if(!bound||!state.CompleteRejected(token,context,match))return false;
            message="Navigation not completed.";Render();return true;
        }
        private void Submit(ResultRoute route)
        {
            if(!bound||!isActiveAndEnabled)return;
            var request=state.BeginRoute(route);if(request==null)return;
            message=string.Empty;Render();
            bool accepted=false;
            try{accepted=owner!=null&&owner(request);}
            catch(Exception){Debug.LogWarning("Dragon Arena result navigation failed.");}
            if(!accepted)CompleteRejected(request.Token,request.Context,request.Match);
        }
        private void Replay(){Submit(ResultRoute.Replay);}
        private void Home(){Submit(ResultRoute.Home);}
        private void Attach()
        {
            if(!bound||attached)return;
            replayButton.onClick.AddListener(Replay);homeButton.onClick.AddListener(Home);attached=true;
        }
        private void Detach()
        {
            if(!attached)return;
            if(replayButton)replayButton.onClick.RemoveListener(Replay);
            if(homeButton)homeButton.onClick.RemoveListener(Home);
            attached=false;
        }
        private static void Put(Text label,string value)
        {if(label){label.supportRichText=false;label.text=value;}}
        private static string ModeName(ModeCard mode)
        {
            switch(mode)
            {
                case ModeCard.QuickPlay:return "Quick Play";
                case ModeCard.Infinity:return "Infinity";
                case ModeCard.BattleRoyale:return "Battle Royale";
                case ModeCard.BossHunt:return "Boss Hunt";
                case ModeCard.Ghetto:return "Ghetto";
                default:return string.Empty;
            }
        }
        private void Render()
        {
            if(!bound)return;
            bool visible=state.Visible;
            var receipt=visible?state.Committed:null;
            var final=receipt?.Final;
            var profile=receipt?.Profile;
            Put(modeLabel,final==null?string.Empty:ModeName(final.Mode));
            Put(scoreLabel,final?.Score.ToString("N0")??string.Empty);
            Put(rankLabel,final?.Rank?.ToString()??string.Empty);
            Put(bestLabel,profile?.BestScore.ToString("N0")??string.Empty);
            Put(coinAwardLabel,receipt==null?string.Empty:"+"+receipt.CoinAward.ToString("N0"));
            Put(xpAwardLabel,receipt==null?string.Empty:"+"+receipt.XpAward.ToString("N0"));
            Put(levelLabel,profile?.Level.ToString()??string.Empty);
            Put(balanceLabel,receipt?.CoinsAfter.ToString("N0")??string.Empty);
            Put(statusLabel,visible?message:string.Empty);
            if(xpFill)xpFill.fillAmount=profile?.XpFraction??0f;
            if(rankGroup)rankGroup.SetActive(visible&&final.Rank.HasValue);
            if(newBestMarker)newBestMarker.SetActive(visible&&receipt.NewBest);
            if(replayButton)replayButton.interactable=isActiveAndEnabled&&state.CanReplay;
            if(homeButton)homeButton.interactable=isActiveAndEnabled&&state.CanHome;
            if(resultPanel)resultPanel.SetActive(visible);
        }
        private void OnEnable(){Attach();Render();}
        private void OnDisable(){Detach();Render();}
        private void OnDestroy(){Detach();owner=null;}
    }
}
