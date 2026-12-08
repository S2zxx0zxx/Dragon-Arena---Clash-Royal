using DragonArena.V5;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);checks++;Console.WriteLine("PASS: "+name);}
var skinCatalog=new SkinCatalog(Enumerable.Range(0,13).Select(i=>new SkinDefinition("s"+i,"h"+i,"b"+i,i==12?null:100L*i)));
var wheelCatalog=new WheelCatalog(Enum.GetValues<WheelPrize>().Concat(Enum.GetValues<WheelPrize>()));
var evidence=new Evidence();
EconomyState Initial(string profile="p",long coins=3000,long xp=20,long stock=2,long revision=0)=>
    new EconomyState(profile,revision,coins,xp,100,1,10,1,5,
        new[]{ModeCard.QuickPlay,ModeCard.Infinity,ModeCard.BattleRoyale},new[]{"s0"},"s0",
        new[]{stock,stock,stock,stock},0,0,true,Array.Empty<EconomyReceipt>());
var store=new Store(Initial());
EconomyAuthority Authority(Store st,string profile="p")=>new EconomyAuthority(profile,st,evidence,skinCatalog,wheelCatalog);
var a=Authority(store);
EconomyCommand Cmd(string id,EconomyOperation op,string skin=null,ModeCard? mode=null,HudBooster? booster=null,long? quote=null,
    long? rev=null,string profile="p")=>new EconomyCommand(profile,id,rev??store.Read(profile).Revision,op,skin,mode,booster,quote);
EconomyResult Run(EconomyCommand c)=>a.Execute(c);
Check(store.Read("p").Owns(ModeCard.BattleRoyale)&&store.Read("p").RemoveAds,"grandfather existing access and entitlement");
var unlock=Cmd("unlock",EconomyOperation.UnlockMode,mode:ModeCard.BossHunt,quote:500);
var u=Run(unlock);
Check(u.Status==EconomyStatus.Committed&&u.State.Coins==2500&&u.State.Owns(ModeCard.BossHunt),"atomic mode unlock");
Check(Run(unlock).Status==EconomyStatus.Duplicate&&store.Read("p").Coins==2500,"same receipt does not debit again");
Check(Run(Cmd("unlock",EconomyOperation.UnlockMode,mode:ModeCard.Ghetto,quote:800)).Status==EconomyStatus.Rejected,"ID cannot change intent");
Check(Run(Cmd("owned",EconomyOperation.UnlockMode,mode:ModeCard.BattleRoyale,quote:1200)).Status==EconomyStatus.Rejected,"grandfathered mode not charged");
Check(Run(Cmd("free",EconomyOperation.UnlockMode,mode:ModeCard.QuickPlay,quote:0)).Status==EconomyStatus.Rejected,"free mode cannot be purchased");
Check(Run(Cmd("wrong",EconomyOperation.UnlockMode,mode:ModeCard.Ghetto,quote:1)).Status==EconomyStatus.Rejected,"wrong quote rejected");
Check(Run(Cmd("deferred",EconomyOperation.UnlockMode,mode:(ModeCard)99,quote:1)).Status==EconomyStatus.Rejected,"unknown/deferred modes unavailable");
Check(Run(Cmd("stale",EconomyOperation.UnlockMode,mode:ModeCard.Ghetto,quote:800,rev:0)).Status==EconomyStatus.Conflict,"stale revision rejected");
Check(Run(Cmd("other",EconomyOperation.UnlockMode,mode:ModeCard.Ghetto,quote:800,rev:1,profile:"other")).Status==EconomyStatus.Rejected,"profile isolation");
Check(Run(Cmd("skin",EconomyOperation.BuySkin,skin:"s2",quote:200)).Status==EconomyStatus.Committed&&store.Read("p").Owns("s2")&&store.Read("p").Equipped=="s0","purchase no guessed auto equip");
Check(Run(Cmd("unknown-price",EconomyOperation.BuySkin,skin:"s12",quote:0)).Status==EconomyStatus.Rejected,"unknown skin price fail closed");
Check(Run(Cmd("equip-locked",EconomyOperation.EquipSkin,skin:"s3")).Status==EconomyStatus.Rejected,"locked equip denied");
Check(Run(Cmd("equip",EconomyOperation.EquipSkin,skin:"s2")).Status==EconomyStatus.Committed&&store.Read("p").Equipped=="s2","atomic equip");
Check(Run(Cmd("speed",EconomyOperation.BuyBooster,booster:HudBooster.Speed,quote:0)).Status==EconomyStatus.Rejected,"unknown Speed price unavailable");
Check(Run(Cmd("buy",EconomyOperation.BuyBooster,booster:HudBooster.Magnet,quote:750)).Status==EconomyStatus.Committed&&store.Read("p").Count(HudBooster.Magnet)==3&&store.Read("p").Coins==1550,"atomic booster debit plus stock");
evidence.Consume=false;
Check(Run(Cmd("deny-consume",EconomyOperation.ConsumeBooster,booster:HudBooster.Magnet)).Status==EconomyStatus.Rejected,"activation owner eligibility required");
evidence.Consume=true;
var consume=Cmd("consume",EconomyOperation.ConsumeBooster,booster:HudBooster.Magnet);
Check(Run(consume).Status==EconomyStatus.Committed&&store.Read("p").Count(HudBooster.Magnet)==2,"booster consumed before effect");
Check(Run(consume).Status==EconomyStatus.Duplicate&&store.Read("p").Count(HudBooster.Magnet)==2,"duplicate debit blocked");
evidence.Earned=false;
Check(Run(Cmd("unearned",EconomyOperation.EarnCoins)).Status==EconomyStatus.Rejected,"unearned callback cannot grant");
evidence.Earned=true;evidence.Event="event1";
var earned=Cmd("earned",EconomyOperation.EarnCoins);
Check(Run(earned).Status==EconomyStatus.Committed&&store.Read("p").Coins==1650,"earned 100 coins");
Check(Run(earned).Status==EconomyStatus.Duplicate,"same earned transaction replay");
Check(Run(Cmd("alias",EconomyOperation.EarnBooster,booster:HudBooster.Speed)).Status==EconomyStatus.Rejected,"same verified event cannot grant another reward");
evidence.Event="event2";
Check(Run(Cmd("earned-booster",EconomyOperation.EarnBooster,booster:HudBooster.Speed)).Status==EconomyStatus.Committed&&store.Read("p").Count(HudBooster.Speed)==3,"one corresponding earned booster");
evidence.Event="event3";
Check(Run(Cmd("extra-entitlement",EconomyOperation.EarnExtraSpin)).Status==EconomyStatus.Committed&&store.Read("p").ExtraSpins==1,"earned extra entitlement only");
evidence.Slot=4;evidence.Now=100;
var spin=Cmd("free-spin",EconomyOperation.FreeSpin);
Check(Run(spin).Status==EconomyStatus.Committed&&store.Read("p").NextFreeSpinUnix==3700&&store.Read("p").Coins==1750,"free spin prize and cooldown atomic");
Check(Run(spin).Status==EconomyStatus.Duplicate,"spin replay blocked");
Check(Run(Cmd("too-soon",EconomyOperation.FreeSpin)).Status==EconomyStatus.Rejected,"cooldown enforced");
evidence.Slot=7;
Check(Run(Cmd("extra-spin",EconomyOperation.ExtraSpin)).Status==EconomyStatus.Committed&&store.Read("p").ExtraSpins==0&&store.Read("p").NextFreeSpinUnix==3700,"extra no-prize consumes entitlement without resetting free cooldown");
Check(Run(Cmd("no-extra",EconomyOperation.ExtraSpin)).Status==EconomyStatus.Rejected,"no entitlement rejected");
evidence.Slot=99;evidence.Now=4000;
Check(Run(Cmd("bad-slot",EconomyOperation.FreeSpin)).Status==EconomyStatus.Rejected,"invalid owner slot rejected");
evidence.Slot=5;
var final=new FinalMatch(1,1,4,"game1",ModeCard.QuickPlay,800,2,3);
var match=EconomyBindings.Match("p",store.Read("p").Revision,final);
evidence.Award=new MatchAward("game1",10,5,800,1,30,3,40,false,ModeCard.QuickPlay,2,3);
Check(Run(Cmd("alternate-match",EconomyOperation.SettleMatch)).Status==EconomyStatus.Rejected,"canonical match key required");
var settlement=Run(match);
Check(settlement.Status==EconomyStatus.Committed&&settlement.State.Xp==25&&settlement.State.Coins==1760&&
    settlement.State.BestScore==800&&settlement.State.Games==2&&settlement.State.Seconds==40&&settlement.State.Kills==4&&settlement.State.Food==45,"atomic match wallet XP best score and career");
Check(Run(match).Status==EconomyStatus.Duplicate,"duplicate terminal callback");
var historical=new ProfileSnapshot(1,100,"Player",2,.5f,800,2,40,4,45);
var display=EconomyBindings.MatchReceipt(settlement,match,final,historical);
Check(display!=null&&display.CoinAward==10&&display.XpAward==5&&display.NewBest&&display.CoinsAfter==1760,"committed result adapter");
Check(EconomyBindings.MatchReceipt(settlement,match,new FinalMatch(1,1,4,"game1",ModeCard.QuickPlay,800,3,3),historical)==null,"rank cannot rewrite receipt");
Check(EconomyBindings.MatchReceipt(settlement,match,final,new ProfileSnapshot(1,100,"Player",2,.5f,801,2,40,4,45))==null,"historical stats checked");
var snapshot=store.Read("p");
Check(snapshot.Modes(1,100).CanPlay(ModeCard.BattleRoyale)&&snapshot.Skins(skinCatalog,1,100).EquippedId=="s2"&&snapshot.Boosters(1,100).Count(HudBooster.Speed)==3,"consistent dependent projections");
var modeReq=new ModeSelectionRequest(1,snapshot.Modes(1,100),ModeRoute.Unlock,ModeCard.Ghetto,800);
var modeCommand=EconomyBindings.Mode("p","mapped-mode",snapshot.Revision,modeReq);
Check(modeCommand!=null&&modeCommand.ExpectedRevision==snapshot.Revision&&modeCommand.Quote==800,"mode request maps durable revision separately");
Check(EconomyBindings.Mode("p","nav",snapshot.Revision,new ModeSelectionRequest(2,snapshot.Modes(1,100),ModeRoute.Play,ModeCard.BossHunt,0))==null,"navigation is not mutation");
var skinReq=new SkinRequest(1,snapshot.Skins(skinCatalog,1,100),SkinAction.Buy,"s3",300);
Check(EconomyBindings.Skin("p","mapped-skin",snapshot.Revision,skinReq).Operation==EconomyOperation.BuySkin,"skin mapping");
var boostReq=new BoosterShopRequest(1,snapshot.Boosters(1,100),BoosterShopAction.Buy,HudBooster.ZoomOut,500);
var mappedBoost=EconomyBindings.Booster("p","mapped-boost",snapshot.Revision,boostReq);
var b=Run(mappedBoost);
var boostReceipt=EconomyBindings.BoosterReceipt(b,mappedBoost,boostReq,101);
Check(boostReceipt!=null&&boostReceipt.CoinDebit==500&&boostReceipt.Granted==1&&boostReceipt.Snapshot.Count(HudBooster.ZoomOut)==3,"booster commit mapping");
Check(EconomyBindings.BoosterReceipt(b,mappedBoost,boostReq,100)==null,"projection revision must advance");
snapshot=store.Read("p");
var wheelReq=new WheelRequest(1,new WheelSnapshot(snapshot.Boosters(1,101),0,true,0),WheelAction.FreeSpin);
var mappedWheel=EconomyBindings.Wheel("p","mapped-wheel",snapshot.Revision,wheelReq);
var w=Run(mappedWheel);
var wheelProjection=new WheelSnapshot(w.State.Boosters(1,102),3600,false,0);
var wheelReceipt=EconomyBindings.WheelReceipt(w,mappedWheel,wheelReq,wheelProjection);
Check(wheelReceipt!=null&&wheelReceipt.Slot==5&&wheelReceipt.PrizeAmount==250&&wheelReceipt.FreeCooldownStartedSeconds==3600,"wheel committed adapter");
Check(EconomyBindings.WheelReceipt(w,mappedWheel,wheelReq,new WheelSnapshot(snapshot.Boosters(1,102),3600,false,0))==null,"wrong wallet projection rejected");
Check(EconomyBindings.MatchReceipt(Authority(store).Execute(match),match,final,historical).CoinsAfter==1760,"reopened match uses historical balance not live balance");
Check(ObservedPaidCatalog.Count==8&&Enum.GetValues<LogicalPaidOffer>().Select(ObservedPaidCatalog.Key).Distinct().Count()==8,"eight non-executable logical paid offers");
Check(ObservedPaidCatalog.ObservedCoins(LogicalPaidOffer.Coins3)==15000&&ObservedPaidCatalog.ObservedEachBooster(LogicalPaidOffer.BoosterPack)==20&&ObservedPaidCatalog.IncludesRemoveAds(LogicalPaidOffer.FullUnlock),"observed quantities and bundle scope");
var before=store.Read("p");
var fault=Cmd("fault",EconomyOperation.BuyBooster,booster:HudBooster.ZoomOut,quote:500);
store.Fault=1;
Check(Run(fault).Status==EconomyStatus.RecoveryRequired&&store.Read("p").Revision==before.Revision,"failure before promotion leaves state unchanged");
Check(Run(fault).Status==EconomyStatus.RecoveryRequired,"writes fail closed until recovery");
Check(a.Recover()&&Run(fault).Status==EconomyStatus.Committed,"verified recovery permits same stable retry");
before=store.Read("p");
evidence.Event="event4";
var lost=Cmd("lost-ack",EconomyOperation.EarnCoins);
store.Fault=2;
Check(Run(lost).Status==EconomyStatus.RecoveryRequired&&store.Read("p").Coins==before.Coins+100,"commit may succeed before acknowledgment loss");
Check(Run(lost).Status==EconomyStatus.RecoveryRequired,"ambiguous write blocks next request");
Check(a.Recover()&&Run(lost).Status==EconomyStatus.Duplicate&&store.Read("p").Coins==before.Coins+100,"recover without double grant");
var rebuilt=store.Read("p");
var reopened=new Store(rebuilt);
Check(Authority(reopened).Execute(lost).Status==EconomyStatus.Duplicate,"receipt history survives synthetic state reconstruction");
store.Fault=3;
before=store.Read("p");
Check(Run(Cmd("cas",EconomyOperation.EquipSkin,skin:"s0")).Status==EconomyStatus.Conflict&&store.Read("p").Revision==before.Revision,"CAS conflict no mutation");
var poorStore=new Store(Initial(coins:0,stock:0));
var poorAuth=Authority(poorStore);
Check(poorAuth.Execute(new EconomyCommand("p","poor",0,EconomyOperation.UnlockMode,mode:ModeCard.Ghetto,quote:800)).Status==EconomyStatus.Rejected&&poorStore.Read("p").Coins==0,"insufficient funds no unlock");
Check(poorAuth.Execute(new EconomyCommand("p","empty",0,EconomyOperation.ConsumeBooster,booster:HudBooster.Magnet)).Status==EconomyStatus.Rejected,"zero stock no consume");
var overflowStore=new Store(Initial(coins:long.MaxValue,stock:long.MaxValue));
var overflowAuth=Authority(overflowStore);
evidence.Event="overflow-event";
Check(overflowAuth.Execute(new EconomyCommand("p","overflow",0,EconomyOperation.EarnCoins)).Status==EconomyStatus.Rejected,"coin overflow rejected");
Check(overflowAuth.Execute(new EconomyCommand("p","stock-overflow",0,EconomyOperation.BuyBooster,booster:HudBooster.ZoomOut,quote:500)).Status==EconomyStatus.Rejected&&overflowStore.Read("p").Coins==long.MaxValue,"stock overflow no debit");
var revStore=new Store(Initial(revision:long.MaxValue));
Check(Authority(revStore).Execute(new EconomyCommand("p","rev-overflow",long.MaxValue,EconomyOperation.UnlockMode,mode:ModeCard.Ghetto,quote:800)).Status==EconomyStatus.Rejected,"revision overflow no write");
var raceStore=new Store(Initial());
var t1=Authority(raceStore);var t2=Authority(raceStore);
var c1=new EconomyCommand("p","race1",0,EconomyOperation.UnlockMode,mode:ModeCard.Ghetto,quote:800);
var c2=new EconomyCommand("p","race2",0,EconomyOperation.UnlockMode,mode:ModeCard.BossHunt,quote:500);
var tasks=new[]{Task.Run(()=>t1.Execute(c1)),Task.Run(()=>t2.Execute(c2))};
Task.WaitAll(tasks);
Check(tasks.Count(t=>t.Result.Status==EconomyStatus.Committed)==1&&tasks.Count(t=>t.Result.Status==EconomyStatus.Conflict)==1&&raceStore.Read("p").Revision==1,"two competing writers one CAS winner");
Check(store.Read("p").Owns(ModeCard.BattleRoyale)&&store.Read("p").RemoveAds,"existing access and ads entitlement remain");
Console.WriteLine($"All {checks} economy assertions passed; native durable store and provider verification NOT tested.");

// Synthetic atomic CAS and failure injection ONLY, not production storage.
sealed class Store:IEconomyStore
{
    private readonly object gate=new object();
    private EconomyState current;
    public int Fault;
    public Store(EconomyState state){current=state;}
    public EconomyState Read(string profile)
    {
        lock(gate)
        {
            if(current.ProfileId!=profile)throw new InvalidOperationException();
            return new EconomyState(current.ProfileId,current.Revision,current.Coins,current.Xp,current.BestScore,
                current.Games,current.Seconds,current.Kills,current.Food,current.CopyModes(),current.CopySkins(),
                current.Equipped,current.CopyStock(),current.NextFreeSpinUnix,current.ExtraSpins,current.RemoveAds,current.CopyReceipts());
        }
    }
    public SaveOutcome TryCommit(EconomyState expected,EconomyState candidate)
    {
        lock(gate)
        {
            if(current.ProfileId!=expected.ProfileId||current.Revision!=expected.Revision)return SaveOutcome.Conflict;
            int f=Fault;Fault=0;
            if(f==1)return SaveOutcome.Unknown;
            if(f==3)return SaveOutcome.Conflict;
            current=candidate;
            return f==2?SaveOutcome.Unknown:SaveOutcome.Committed;
        }
    }
}
sealed class Evidence:IEconomyEvidence
{
    public bool Consume=true,Earned=true;
    public string Event="event";
    public int Slot=4;
    public long Now=100;
    public MatchAward Award;
    public bool CanConsumeBooster(EconomyCommand c,EconomyState current)=>Consume;
    public bool TryEarned(EconomyCommand c,out string id){id=Event;return Earned;}
    public bool TryWheel(EconomyCommand c,EconomyState current,out int slot,out long unix){slot=Slot;unix=Now;return true;}
    public bool TryMatch(EconomyCommand c,out MatchAward award){award=Award;return award!=null;}
}
