using System;
using System.Security.Cryptography;

namespace DragonArena.V5
{
    public enum CloudStatus { Guest, Offline, NeedsRead, Reading, Conflict, Restoring, Uploading, Synced, RecoveryRequired, DeletionHold }
    public enum CloudChoice { KeepLocal, UseCloud }
    public enum CloudAction { Read, RestoreLocal, Upload }
    // Verified existing save envelope, not a new wallet format. The owner
    // parses full P07 schema, including receipt history and unsupported legacy
    // data, and checks binding before constructing this object.
    public sealed class CloudCopy
    {
        private readonly byte[] bytes;
        public string Profile {get;}
        public long Revision {get;}
        public int Schema {get;}
        public string Digest {get;}
        public bool Fresh {get;}
        public long Coins {get;}
        public long Xp {get;}
        public long Best {get;}
        public int Size=>bytes.Length;
        public CloudCopy(string profile,long revision,int schema,byte[] payload,string expectedDigest,
            bool fresh,long coins,long xp,long best,int maxBytes,int supportedSchema)
        {
            if(string.IsNullOrWhiteSpace(profile)||revision<0||schema<=0||schema>supportedSchema||
                payload==null||payload.Length==0||maxBytes<=0||payload.Length>maxBytes||
                coins<0||xp<0||best<0)throw new ArgumentException("Invalid save envelope.");
            bytes=(byte[])payload.Clone();
            using(var sha=SHA256.Create())
                Digest=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
            if(!string.Equals(expectedDigest,Digest,StringComparison.Ordinal))
                throw new ArgumentException("Checksum mismatch.");
            Profile=profile;Revision=revision;Schema=schema;Fresh=fresh;Coins=coins;Xp=xp;Best=best;
        }
        public byte[] CopyBytes()=>(byte[])bytes.Clone();
        public bool Same(CloudCopy other)=>other!=null&&Profile==other.Profile&&Digest==other.Digest&&
            Revision==other.Revision&&Schema==other.Schema&&Fresh==other.Fresh&&Coins==other.Coins&&Xp==other.Xp&&Best==other.Best;
    }
    // Opaque platform-authorized scope is separate from local game profile.
    // Epoch is in-process; actual owner persistently binds account partitions.
    public sealed class CloudTicket
    {
        public long Token {get;}
        public long Context {get;}
        public CloudAction Action {get;}
        public string Profile {get;}
        public string PlatformScope {get;}
        public string RemoteVersion {get;}
        public CloudCopy ExpectedLocal {get;}
        public CloudCopy Selected {get;}
        internal CloudTicket(long token,long context,CloudAction action,string profile,string scope,
            string remoteVersion,CloudCopy expected,CloudCopy selected)
        {Token=token;Context=context;Action=action;Profile=profile;PlatformScope=scope;
         RemoteVersion=remoteVersion;ExpectedLocal=expected;Selected=selected;}
    }

    // No network calls, no credentials, no save writes. Existing native
    // P07 owner applies CAS restore and billing reconciliation. All callbacks
    // main-thread serialized. Ordinary gameplay never waits on this gate.
    public sealed class CloudSyncState
    {
        private long context,sequence;
        private string profile,scope,remoteVersion;
        private bool online,authenticated,remoteKnown,deletionHold,recovery;
        private CloudCopy local,remote;
        public long Context=>context;
        public CloudCopy Local=>local;
        public CloudCopy Remote=>remote;
        public CloudTicket Pending {get;private set;}
        public bool Conflict=>remoteKnown&&local!=null&&remote!=null&&!local.Same(remote)&&!local.Fresh;
        public CloudStatus Status
        {
            get
            {
                if(deletionHold)return CloudStatus.DeletionHold;
                if(recovery)return CloudStatus.RecoveryRequired;
                if(!authenticated)return CloudStatus.Guest;
                if(!online)return CloudStatus.Offline;
                if(Pending!=null)return Pending.Action==CloudAction.Read?CloudStatus.Reading:
                    Pending.Action==CloudAction.Upload?CloudStatus.Uploading:CloudStatus.Restoring;
                if(!remoteKnown)return CloudStatus.NeedsRead;
                if(Conflict)return CloudStatus.Conflict;
                return local!=null&&remote!=null&&local.Same(remote)?CloudStatus.Synced:CloudStatus.NeedsRead;
            }
        }
        public bool SwitchProfile(long next,string localProfile,string verifiedPlatformScope,bool persistedDeletionHold)
        {
            if(next<=context||string.IsNullOrWhiteSpace(localProfile)||
                (verifiedPlatformScope!=null&&string.IsNullOrWhiteSpace(verifiedPlatformScope)))return false;
            context=next;profile=localProfile;scope=verifiedPlatformScope;authenticated=scope!=null;
            deletionHold=persistedDeletionHold;recovery=false;local=null;InvalidateRemote();return true;
        }
        private void InvalidateRemote()
        {Pending=null;remoteKnown=false;remote=null;remoteVersion=null;}
        private bool Valid(CloudCopy copy)=>copy!=null&&copy.Profile==profile;
        // A committed local write during sync invalidates decisions but an
        // in-flight native operation still needs actual owner reconciliation.
        // Owner serializes local restore CAS and native write per partition.
        public bool ObserveLocal(long c,CloudCopy copy)
        {
            if(c!=context||deletionHold||recovery||!Valid(copy)||
                (local!=null&&copy.Revision<=local.Revision))return false;
            local=copy;
            // Keep a matching in-flight ticket for scoped completion; remote
            // observation/decision is no longer safe without a new read.
            remoteKnown=false;remote=null;remoteVersion=null;return true;
        }
        public void SetOnline(bool value){online=value;}
        private bool Ready=>context>0&&authenticated&&online&&!deletionHold&&!recovery&&Pending==null;
        private CloudTicket Begin(CloudAction action,CloudCopy selected)
        {
            if(sequence==long.MaxValue)return null;
            Pending=new CloudTicket(++sequence,context,action,profile,scope,remoteVersion,local,selected);
            return Pending;
        }
        public CloudTicket BeginRead()=>Ready?Begin(CloudAction.Read,null):null;
        // Only when owner verifies dispatch never began (not a timeout).
        public bool CancelBeforeDispatch(CloudTicket t)
        {
            if(t==null||!ReferenceEquals(t,Pending))return false;
            InvalidateRemote();return true;
        }
        private bool Matches(CloudTicket t,CloudAction a)=>t!=null&&ReferenceEquals(Pending,t)&&t.Action==a&&
            t.Context==context&&t.Profile==profile&&t.PlatformScope==scope;
        private bool SameLocal(CloudTicket t)=>local==null?t.ExpectedLocal==null:local.Same(t.ExpectedLocal);
        // Missing must mean confirmed remote absence from authorized provider;
        // never map network errors, invalid bytes or cached unknown to missing.
        public bool CompleteRead(CloudTicket t,bool success,bool confirmedMissing,string version,CloudCopy copy)
        {
            if(!Matches(t,CloudAction.Read))return false;
            Pending=null;
            if(!success||!SameLocal(t)||string.IsNullOrWhiteSpace(version)||
                (confirmedMissing?copy!=null:!Valid(copy)))
            {InvalidateRemote();return false;}
            remote=copy;remoteVersion=version;remoteKnown=true;return true;
        }
        // No upload from empty/fresh local profile. Divergence requires explicit
        // choice; matching digest is already synced. No revision/currency merge.
        public CloudTicket BeginUploadMissing()
        {
            if(!Ready||!remoteKnown||remote!=null||local==null||local.Fresh)return null;
            return Begin(CloudAction.Upload,local);
        }
        public CloudTicket BeginRestoreExisting()
        {
            if(!Ready||!remoteKnown||remote==null||remote.Fresh||
                (local!=null&&!local.Fresh))return null;
            return Begin(CloudAction.RestoreLocal,remote);
        }
        public CloudTicket Resolve(CloudChoice choice,string expectedLocalDigest,string expectedRemoteDigest)
        {
            if(!Ready||!Conflict||local.Digest!=expectedLocalDigest||remote.Digest!=expectedRemoteDigest)return null;
            if(choice==CloudChoice.KeepLocal)return Begin(CloudAction.Upload,local);
            if(choice==CloudChoice.UseCloud&&!remote.Fresh)return Begin(CloudAction.RestoreLocal,remote);
            return null;
        }
        // Owner must use provider version precondition/manual conflict flow.
        // Commit success alone isn't enough: require verified readback of the
        // exact uploaded envelope. Never mark a newer local write synced.
        public bool CompleteUpload(CloudTicket t,bool verifiedSuccess,string newVersion,CloudCopy readback)
        {
            if(!Matches(t,CloudAction.Upload))return false;
            Pending=null;
            if(!verifiedSuccess||string.IsNullOrWhiteSpace(newVersion)||!t.Selected.Same(readback))
            {InvalidateRemote();return false;}
            if(!SameLocal(t)){InvalidateRemote();return true;}
            remote=readback;remoteVersion=newVersion;remoteKnown=true;return true;
        }
        // Restore uses existing local CAS and billing/receipt reconciliation,
        // not an overwrite of a live wallet. Owner confirms verified durable
        // result; reconciliation may yield different digest/new revision.
        // Failure/unknown commit blocks cloud writes until verified recovery.
        public bool CompleteRestore(CloudTicket t,bool verifiedCommit,CloudCopy committed)
        {
            if(!Matches(t,CloudAction.RestoreLocal))return false;
            Pending=null;
            if(!verifiedCommit||!SameLocal(t)||!Valid(committed)||committed.Fresh||
                (local!=null&&committed.Revision<=local.Revision))
            {recovery=true;InvalidateRemote();return false;}
            local=committed;InvalidateRemote();return true;
        }
        public bool RecoverLocal(long c,CloudCopy verified)
        {
            if(c!=context||deletionHold||!recovery||!Valid(verified))return false;
            local=verified;recovery=false;InvalidateRemote();return true;
        }
        // Existing deletion coordinator persists hold/tombstone BEFORE calling.
        // Native owner cancels or drains old operations, verifies deletion of
        // local/cloud data and prevents resurrection on future sessions.
        public bool EnterDeletionHold(long c,bool durableHoldConfirmed)
        {
            if(c!=context||context<=0||!durableHoldConfirmed)return false;
            deletionHold=true;InvalidateRemote();return true;
        }
    }
}
