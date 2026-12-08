using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Existing persistent cloud owner holds state and performs actual SDK
    // read/restore/upload. No automatic mutation on rendering or opening UI.
    [DisallowMultipleComponent]
    public sealed class V5CloudStatus : MonoBehaviour
    {
        [SerializeField] private Text statusLabel,localSummary,remoteSummary;
        [SerializeField] private GameObject conflictPanel;
        [SerializeField] private Button keepLocal,useCloud,refresh;
        private CloudSyncState state;
        private Action<CloudTicket> dispatch;
        private bool attached;
        private string displayedLocal,displayedRemote;
        public bool BindOwner(CloudSyncState actualState,Action<CloudTicket> ownerDispatch)
        {
            if(state!=null||actualState==null||ownerDispatch==null||!statusLabel||!localSummary||
                !remoteSummary||!conflictPanel||transform.IsChildOf(conflictPanel.transform)||
                statusLabel==localSummary||statusLabel==remoteSummary||localSummary==remoteSummary||
                !keepLocal||!useCloud||!refresh||keepLocal==useCloud||keepLocal==refresh||useCloud==refresh||
                keepLocal.onClick.GetPersistentEventCount()!=0||useCloud.onClick.GetPersistentEventCount()!=0||
                refresh.onClick.GetPersistentEventCount()!=0)return false;
            if(!localSummary.transform.IsChildOf(conflictPanel.transform)||
                !remoteSummary.transform.IsChildOf(conflictPanel.transform)||
                !keepLocal.transform.IsChildOf(conflictPanel.transform)||
                !useCloud.transform.IsChildOf(conflictPanel.transform)||
                refresh.transform.IsChildOf(conflictPanel.transform)||
                statusLabel.transform.IsChildOf(conflictPanel.transform))return false;
            state=actualState;dispatch=ownerDispatch;
            if(isActiveAndEnabled)Attach();Render();return true;
        }
        private void Send(CloudTicket ticket)
        {
            if(ticket==null)return;
            Render();
            // Do not guess whether a thrown/ambiguous dispatch committed.
            // Owner must reconcile it and publish actual outcome.
            try{dispatch(ticket);}
            catch(Exception){Debug.LogWarning("Cloud request requires owner reconciliation.");}
            Render();
        }
        private void Refresh(){if(state!=null&&isActiveAndEnabled)Send(state.BeginRead());}
        private void Keep(){if(state!=null&&isActiveAndEnabled)Send(state.Resolve(CloudChoice.KeepLocal,displayedLocal,displayedRemote));}
        private void Use(){if(state!=null&&isActiveAndEnabled)Send(state.Resolve(CloudChoice.UseCloud,displayedLocal,displayedRemote));}
        private void Attach()
        {
            if(state==null||attached)return;
            refresh.onClick.AddListener(Refresh);keepLocal.onClick.AddListener(Keep);useCloud.onClick.AddListener(Use);attached=true;
        }
        private void Detach()
        {
            if(!attached)return;
            if(refresh)refresh.onClick.RemoveListener(Refresh);
            if(keepLocal)keepLocal.onClick.RemoveListener(Keep);
            if(useCloud)useCloud.onClick.RemoveListener(Use);attached=false;
        }
        private static void Put(Text t,string value){if(t){t.supportRichText=false;t.text=value;}}
        private static string Summary(CloudCopy c)=>c==null?"Unavailable":
            "Coins: "+c.Coins.ToString("N0")+"\nXP: "+c.Xp.ToString("N0")+"\nBest: "+c.Best.ToString("N0");
        private static string Status(CloudStatus s)
        {
            switch(s)
            {
                case CloudStatus.Guest:return "Play Games unavailable — local mode";
                case CloudStatus.Offline:return "Offline — cloud backup unavailable";
                case CloudStatus.NeedsRead:return "Cloud backup pending";
                case CloudStatus.Reading:return "Checking cloud backup";
                case CloudStatus.Conflict:return "Choose a save to keep";
                case CloudStatus.Restoring:return "Restoring verified save";
                case CloudStatus.Uploading:return "Backing up progress";
                case CloudStatus.Synced:return "Cloud backup verified";
                case CloudStatus.RecoveryRequired:return "Save recovery required";
                case CloudStatus.DeletionHold:return "Cloud backup disabled — deletion pending";
                default:return "Cloud unavailable";
            }
        }
        // Existing owner calls after every scoped operation/host change.
        public void Render()
        {
            if(state==null)return;
            var status=state.Status;
            bool choice=status==CloudStatus.Conflict&&state.Local!=null&&state.Remote!=null;
            displayedLocal=choice?state.Local.Digest:null;displayedRemote=choice?state.Remote.Digest:null;
            Put(statusLabel,Status(status));Put(localSummary,choice?Summary(state.Local):string.Empty);
            Put(remoteSummary,choice?Summary(state.Remote):string.Empty);
            if(keepLocal)keepLocal.interactable=isActiveAndEnabled&&choice;
            if(useCloud)useCloud.interactable=isActiveAndEnabled&&choice&&!state.Remote.Fresh;
            if(refresh)refresh.interactable=isActiveAndEnabled&&
                (status==CloudStatus.NeedsRead||status==CloudStatus.Synced||status==CloudStatus.Conflict);
            if(conflictPanel)conflictPanel.SetActive(choice);
        }
        private void OnEnable(){Attach();Render();}
        private void OnDisable(){Detach();}
        private void OnDestroy(){Detach();dispatch=null;state=null;}
    }
}
