using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Existing GameController owns actual simulation, pause, timers, settlement,
    // navigation and all booster effects. This component only projects state.
    [DisallowMultipleComponent]
    public sealed class V5GameplayHud : MonoBehaviour
    {
        [Serializable]
        public sealed class LeaderboardBinding
        {
            public GameObject root;
            public Text rank, nickname, score;
        }
        [Serializable]
        public sealed class BoosterBinding
        {
            public HudBooster kind;
            public Button button;
            public Text count;
            public Image activeFill;
        }
        [SerializeField] private Text scoreLabel, clockLabel, remainingLabel, rankLabel, eliminationsLabel, statusLabel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button pauseButton, resumeButton, homeButton;
        [SerializeField] private LeaderboardBinding[] leaderboard;
        [SerializeField] private BoosterBinding[] boosters;
        private readonly HudViewState state=new HudViewState();
        private readonly Dictionary<Button,UnityEngine.Events.UnityAction> listeners=
            new Dictionary<Button,UnityEngine.Events.UnityAction>();
        private Func<HudRequest,bool> owner;
        private bool bound,attached;
        private string message=string.Empty;

        // The private integrator must reconcile existing runtime listeners and
        // verify dedicated non-overlapping references before enabling this view.
        public bool BindOwner(Func<HudRequest,bool> requestOwner)
        {
            if(bound||requestOwner==null||!scoreLabel||!clockLabel||!remainingLabel||
                !rankLabel||!eliminationsLabel||!statusLabel||!pausePanel||
                !pauseButton||!resumeButton||!homeButton||leaderboard==null||
                leaderboard.Length==0||leaderboard.Length>10||boosters==null||boosters.Length!=4)
                return false;
            if(transform==pausePanel.transform||transform.IsChildOf(pausePanel.transform)||
                pauseButton.transform.IsChildOf(pausePanel.transform)||
                !resumeButton.transform.IsChildOf(pausePanel.transform)||
                !homeButton.transform.IsChildOf(pausePanel.transform))return false;
            var labels=new HashSet<Text>{scoreLabel,clockLabel,remainingLabel,rankLabel,eliminationsLabel,statusLabel};
            if(labels.Count!=6)return false;
            var buttons=new HashSet<Button>();
            foreach(var b in new[]{pauseButton,resumeButton,homeButton})
                if(!Unique(b,buttons))return false;
            var roots=new HashSet<GameObject>();
            foreach(var row in leaderboard)
            {
                if(row==null||!row.root||!row.rank||!row.nickname||!row.score||
                    !roots.Add(row.root)||!labels.Add(row.rank)||!labels.Add(row.nickname)||
                    !labels.Add(row.score)||row.root==pausePanel||
                    !row.rank.transform.IsChildOf(row.root.transform)||
                    !row.nickname.transform.IsChildOf(row.root.transform)||
                    !row.score.transform.IsChildOf(row.root.transform)||
                    transform.IsChildOf(row.root.transform)||row.root.transform==transform)
                    return false;
            }
            var kinds=new HashSet<HudBooster>();
            var fills=new HashSet<Image>();
            foreach(var b in boosters)
            {
                if(b==null||!Enum.IsDefined(typeof(HudBooster),b.kind)||!kinds.Add(b.kind)||
                    !Unique(b.button,buttons)||!b.count||!labels.Add(b.count)||
                    !b.activeFill||!fills.Add(b.activeFill)||b.activeFill.type!=Image.Type.Filled)
                    return false;
            }
            foreach(var root in roots)
            {
                foreach(var b in buttons)if(b.transform.IsChildOf(root.transform))return false;
                foreach(var other in roots)if(other!=root&&other.transform.IsChildOf(root.transform))return false;
            }
            owner=requestOwner; bound=true;
            if(isActiveAndEnabled)Attach();
            Render();return true;
        }
        private static bool Unique(Button b,HashSet<Button> seen)=>
            b&&b.onClick.GetPersistentEventCount()==0&&seen.Add(b);

        public bool SwitchMatch(long epoch)
        {
            if(!bound||!state.SwitchMatch(epoch))return false;
            message=string.Empty;Render();return true;
        }
        public bool RenderSnapshot(HudSnapshot snapshot)
        {
            // Never silently truncate the existing leaderboard; owner supplies
            // the supported visible rows (including fewer than ten).
            if(!bound||snapshot==null||snapshot.RowCount>leaderboard.Length||
                !state.Refresh(snapshot))return false;
            Render();return true;
        }
        public void SetAuthorityReady(bool ready)
        {if(bound){state.SetAuthorityReady(ready);Render();}}
        public bool AllowsMovement=>bound&&isActiveAndEnabled&&state.AllowsMovement;
        public bool AllowsBoost=>bound&&isActiveAndEnabled&&state.AllowsBoost;
        public bool CompleteApplied(long token,long match,HudSnapshot snapshot)
        {
            if(!bound||snapshot==null||snapshot.RowCount>leaderboard.Length||
                !state.CompleteApplied(token,match,snapshot))return false;
            message=string.Empty;Render();return true;
        }
        public bool CompleteHome(long token,long match)
        {
            if(!bound||!state.CompleteHome(token,match))return false;
            message=string.Empty;Render();return true;
        }
        public bool CompleteRejected(long token,long match)
        {
            if(!bound||!state.CompleteRejected(token,match))return false;
            message="Request not completed.";Render();return true;
        }
        private void Submit(HudAction action,HudBooster? kind=null)
        {
            if(!bound||!isActiveAndEnabled)return;
            var request=state.Begin(action,kind);
            if(request==null)return;
            message=string.Empty;Render();
            bool accepted=false;
            try{accepted=owner!=null&&owner(request);}
            catch(Exception){Debug.LogWarning("Dragon Arena HUD request failed.");}
            if(!accepted)CompleteRejected(request.Token,request.Match);
        }
        private void Add(Button b,UnityEngine.Events.UnityAction a)
        {if(b){listeners.Add(b,a);b.onClick.AddListener(a);}}
        private void Attach()
        {
            if(!bound||attached)return;
            Add(pauseButton,()=>Submit(HudAction.Pause));
            Add(resumeButton,()=>Submit(HudAction.Resume));
            Add(homeButton,()=>Submit(HudAction.Home));
            foreach(var b in boosters)
            {var kind=b.kind;Add(b.button,()=>Submit(HudAction.ActivateBooster,kind));}
            attached=true;
        }
        private void Detach()
        {
            if(!attached)return;
            foreach(var pair in listeners)if(pair.Key)pair.Key.onClick.RemoveListener(pair.Value);
            listeners.Clear();attached=false;
        }
        private static void Put(Text label,string value){if(label)label.text=value;}
        private void Render()
        {
            if(!bound)return;
            var s=state.Current;
            Put(scoreLabel,s==null?"—":s.Score.ToString("N0"));
            Put(clockLabel,s==null||s.Clock==HudClock.None?string.Empty:HudSnapshot.FormatClock(s.Seconds));
            Put(remainingLabel,s?.RemainingEnemies?.ToString()??string.Empty);
            Put(rankLabel,s?.Rank?.ToString()??string.Empty);
            Put(eliminationsLabel,s?.Eliminations?.ToString()??string.Empty);
            Put(statusLabel,message);
            bool active=isActiveAndEnabled;
            if(pausePanel)pausePanel.SetActive(s!=null&&s.Phase==HudPhase.Paused);
            if(pauseButton)pauseButton.interactable=active&&state.CanRequest(HudAction.Pause);
            if(resumeButton)resumeButton.interactable=active&&state.CanRequest(HudAction.Resume);
            if(homeButton)homeButton.interactable=active&&state.CanRequest(HudAction.Home);
            for(int i=0;i<leaderboard.Length;i++)
            {
                var row=leaderboard[i];
                bool show=s!=null&&i<s.RowCount;
                if(row.root)row.root.SetActive(show);
                var item=show?s.Row(i):null;
                if(row.nickname)row.nickname.supportRichText=false;
                Put(row.rank,item?.Rank.ToString()??string.Empty);
                Put(row.nickname,item?.Name??string.Empty);
                Put(row.score,item?.Score.ToString("N0")??string.Empty);
            }
            foreach(var b in boosters)
            {
                var info=s?.Booster(b.kind);
                Put(b.count,info==null?"—":info.Count.ToString("N0"));
                if(b.activeFill)b.activeFill.fillAmount=info==null?0f:info.ActiveFraction;
                if(b.button)b.button.interactable=active&&state.CanRequest(HudAction.ActivateBooster,b.kind);
            }
        }
        private void OnEnable(){Attach();Render();}
        private void OnDisable(){Detach();Render();}
        private void OnDestroy(){Detach();owner=null;}
    }
}
