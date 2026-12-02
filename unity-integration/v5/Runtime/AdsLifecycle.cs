using System;

namespace DragonArena.V5
{
    public enum AdFormat { Rewarded, Interstitial, AppOpen }
    public enum AdSurface { Startup, Menu, Shop, Wheel, Result, Transition, LiveMatch }
    public enum AdReward { None, Coins, ZoomOut, Magnet, ScoreDouble, Speed, ExtraSpin }
    public enum PrivacyEntry { Unknown, NotRequired, Required }
    public enum AdStage { Loading, Ready, Showing }

    public sealed class AdTicket
    {
        public long Generation {get;}
        public long Context {get;}
        public long SurfaceEpoch {get;}
        public long ConsentEpoch {get;}
        public AdFormat Format {get;}
        public AdReward Reward {get;}
        internal AdTicket(long generation,long context,long surface,long consent,AdFormat format,AdReward reward)
        {Generation=generation;Context=context;SurfaceEpoch=surface;ConsentEpoch=consent;Format=format;Reward=reward;}
    }

    // Process-wide, main-thread gate. No SDK, consent inference, reward grants,
    // or timers. Owner must serialize actual navigation and provider callbacks.
    public sealed class AdsLifecycle
    {
        private long context,surfaceEpoch,consentEpoch,sequence;
        private bool surfaceKnown,configured,online,foreground,entitlementKnown,removeAds,
            consentReady,canRequest,sdkReady,policyApproved,interstitialEligible,appOpenEligible,
            rewardedReady,privacyBusy,forcedShown,consentInvalidated;
        private AdSurface surface;
        private AdStage stage;
        private bool rewardRegistrationClaimed;
        public PrivacyEntry PrivacyOptions {get;private set;}
        public AdTicket Pending {get;private set;}
        public bool FullscreenReserved=>Pending!=null&&stage==AdStage.Showing;
        public bool MayEnterMatch=>!FullscreenReserved&&!privacyBusy;
        public bool PrivacyRequired=>PrivacyOptions==PrivacyEntry.Required;
        private bool BaseAllowed=>context>0&&surfaceKnown&&surface!=AdSurface.LiveMatch&&
            configured&&online&&foreground&&entitlementKnown&&consentReady&&canRequest&&sdkReady&&
            policyApproved&&!privacyBusy;
        public bool SwitchContext(long next)
        {
            if(next<=context||FullscreenReserved||privacyBusy)return false;
            context=next;surfaceEpoch=0;surfaceKnown=false;entitlementKnown=false;removeAds=false;
            rewardedReady=false;interstitialEligible=false;appOpenEligible=false;
            consentReady=false;canRequest=false;PrivacyOptions=PrivacyEntry.Unknown;
            Pending=null;return true;
        }
        public bool EnterSurface(long ownerContext,long epoch,AdSurface next)
        {
            if(ownerContext!=context||context<=0||epoch<=surfaceEpoch||
                !Enum.IsDefined(typeof(AdSurface),next)||FullscreenReserved||privacyBusy)return false;
            surfaceEpoch=epoch;surface=next;surfaceKnown=true;
            interstitialEligible=false;appOpenEligible=false;forcedShown=false;Pending=null;return true;
        }
        public void SetHost(bool connected,bool focused)
        {online=connected;foreground=focused;InvalidateUnshown();}
        // actual provider/configuration owner verifies own IDs or test mode,
        // applicable audience/consent policy and actual SDK initialization.
        public void SetProvider(bool verifiedConfig,bool initialized,bool approvedPolicy)
        {configured=verifiedConfig;sdkReady=initialized;policyApproved=approvedPolicy;
            if(!configured){consentReady=false;canRequest=false;if(privacyBusy)consentInvalidated=true;}
            InvalidateUnshown();}
        public void SetEntitlement(long ownerContext,bool known,bool ownsRemoveAds)
        {if(ownerContext==context){entitlementKnown=known;removeAds=ownsRemoveAds;InvalidateUnshown();}}
        public void SetPlacementEligibility(long ownerContext,long epoch,bool interstitial,bool appOpen,bool verifiedRewardPipeline)
        {
            if(ownerContext!=context||epoch!=surfaceEpoch||!surfaceKnown)return;
            interstitialEligible=interstitial;appOpenEligible=appOpen;rewardedReady=verifiedRewardPipeline;
            InvalidateUnshown();
        }
        // Owner calls on every launch, after account/audience changes, or to
        // request privacy options. No local consent boolean persistence.
        public long BeginConsentRefresh(bool privacyOptions)
        {
            if(context<=0||!surfaceKnown||surface==AdSurface.LiveMatch||
                FullscreenReserved||privacyBusy||!online||!foreground||!configured||
                sequence==long.MaxValue||(privacyOptions&&PrivacyOptions!=PrivacyEntry.Required))return 0;
            Pending=null;consentReady=false;canRequest=false;privacyBusy=true;
            consentInvalidated=false;consentEpoch=++sequence;return consentEpoch;
        }
        // Actual UMP adapter calls only after update and required form flow
        // conclude. Conservative policy: errors disable ads this session.
        public bool CompleteConsent(long generation,bool success,bool sdkCanRequest,PrivacyEntry entry)
        {
            if(!privacyBusy||generation!=consentEpoch||
                !Enum.IsDefined(typeof(PrivacyEntry),entry))return false;
            privacyBusy=false;PrivacyOptions=entry;
            consentReady=success&&configured&&!consentInvalidated&&entry!=PrivacyEntry.Unknown;canRequest=consentReady&&sdkCanRequest;
            return true;
        }
        // Timeout/error recovery only after owner confirms no native privacy
        // form is visible or scheduled. Never guess overlay termination.
        public bool AbortConsentWithoutOverlay(long generation)
        {
            if(!privacyBusy||generation!=consentEpoch)return false;
            privacyBusy=false;consentReady=false;canRequest=false;return true;
        }
        private bool Allowed(AdFormat format,AdReward reward)
        {
            if(!BaseAllowed||!Enum.IsDefined(typeof(AdFormat),format)||!Enum.IsDefined(typeof(AdReward),reward))return false;
            switch(format)
            {
                case AdFormat.Rewarded:
                    if(!rewardedReady||reward==AdReward.None)return false;
                    return reward==AdReward.ExtraSpin?surface==AdSurface.Wheel:
                        surface==AdSurface.Shop||(surface==AdSurface.Menu&&reward==AdReward.Coins);
                case AdFormat.Interstitial:
                    return reward==AdReward.None&&!removeAds&&!forcedShown&&interstitialEligible&&surface==AdSurface.Transition;
                case AdFormat.AppOpen:
                    return reward==AdReward.None&&!removeAds&&!forcedShown&&appOpenEligible&&
                        (surface==AdSurface.Startup||surface==AdSurface.Menu);
                default:return false;
            }
        }
        private void InvalidateUnshown()
        {
            if(Pending!=null&&stage!=AdStage.Showing&&!Allowed(Pending.Format,Pending.Reward))Pending=null;
        }
        public AdTicket Begin(AdFormat format,AdReward reward,bool explicitOptIn)
        {
            if(Pending!=null||sequence==long.MaxValue||!Allowed(format,reward)||
                (format==AdFormat.Rewarded&&!explicitOptIn))return null;
            stage=AdStage.Loading;Pending=new AdTicket(++sequence,context,surfaceEpoch,consentEpoch,format,reward);
            return Pending;
        }
        private bool Matches(AdTicket ticket)=>ticket!=null&&ReferenceEquals(ticket,Pending);
        public bool CompleteLoad(AdTicket ticket,bool loaded)
        {
            if(!Matches(ticket)||stage!=AdStage.Loading)return false;
            if(!loaded||!Allowed(ticket.Format,ticket.Reward)){Pending=null;return true;}
            stage=AdStage.Ready;return true;
        }
        // Call immediately before native Show, only if native CanShowAd and
        // freshness checks pass. Reservation blocks navigation into gameplay.
        public bool ReserveShow(AdTicket ticket,bool providerCanShow)
        {
            if(!Matches(ticket)||stage!=AdStage.Ready)return false;
            if(!providerCanShow||!Allowed(ticket.Format,ticket.Reward)){Pending=null;return false;}
            stage=AdStage.Showing;rewardRegistrationClaimed=false;
            if(ticket.Format!=AdFormat.Rewarded)forcedShown=true;
            if(ticket.Format==AdFormat.Interstitial)interstitialEligible=false;
            if(ticket.Format==AdFormat.AppOpen)appOpenEligible=false;
            return true;
        }
        // One registration attempt per actual reservation. If durable
        // registration fails or is ambiguous, retire without native Show.
        internal bool TryClaimRewardRegistration(AdTicket ticket)
        {
            if(!Matches(ticket)||stage!=AdStage.Showing||ticket.Format!=AdFormat.Rewarded||
                rewardRegistrationClaimed)return false;
            rewardRegistrationClaimed=true;return true;
        }
        public bool CancelUnshown(AdTicket ticket)
        {if(!Matches(ticket)||stage==AdStage.Showing)return false;Pending=null;return true;}
        // Only actual verified terminal close/failure. Ambiguous Show failure
        // cannot release reservation until provider owner reconciles overlay.
        public bool ConfirmTerminal(AdTicket ticket)
        {if(!Matches(ticket)||stage!=AdStage.Showing)return false;Pending=null;return true;}
    }
}
