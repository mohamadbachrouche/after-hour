using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Globalization; using System.Threading; using System.Threading.Tasks; using UnityEngine; using AfterHour.Core; using AfterHour.ML; using AfterHour.Enemies; using AfterHour.Items; using AfterHour.Player;
/// <summary>
/// Plays complete runs (wave 1 to 40, with shop, items, level-ups, chests and bosses) with the human-like test player and writes one line per
/// played wave. Command: human &lt;variant&gt; &lt;first seed&gt; &lt;runs&gt; &lt;out.csv&gt; [skill, -1 = a new person per run]. "oldbot" in the variant = the simple bot.
/// Every run has its own arena and seed, so the same command always gives the same file, whatever the number of threads.
/// </summary>
public static class HumanTest {
  public const string Header="run,skill,katana,wave,boss,seconds,dmg,minHp,startHp,maxHp,died,killer,level,items,marks,kills,partnerKills,near,sides,playerDmg,hits,abilities,q,space";
  const float MaxRunSeconds=2*3600; const int NearRadius=130;
  public static void Run(string[] a){
    Harness.Init(); string mode=a[1]; int first=int.Parse(a[2]),runs=int.Parse(a[3]); float skill=a.Length>5?float.Parse(a[5],CultureInfo.InvariantCulture):-1f;
    var rows=new string[runs]; long ticks=0; var sw=System.Diagnostics.Stopwatch.StartNew(); int next=-1;
    Parallel.For(0,Math.Min(runs,Environment.ProcessorCount),_=>{ for(int i;(i=Interlocked.Increment(ref next))<runs;){ rows[i]=Play(mode,first+i,skill,out long n); Interlocked.Add(ref ticks,n);} });
    File.WriteAllText(a[4],Header+"\n"+string.Concat(rows)); Console.Error.WriteLine($"{mode}: {runs} runs, {ticks*0.02/sw.Elapsed.TotalSeconds:F0}x real time, {sw.Elapsed.TotalSeconds:F0}s");
  }
  /// <summary>Overrides for balance tests: AH_DANGER = danger per wave group ("0,1.5,2,3,3"), AH_DANGER_STEP = hp,damage,speed,spawn factor per step.</summary>
  static void Balance(WavesConfig w){
    float[] Get(string n)=>Environment.GetEnvironmentVariable(n)?.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
    if(Get("AH_DANGER") is float[] d){ int[] to={7,15,23,30,40}; w.deathRates=d.Select((x,i)=>new DeathRateGroup{fromWave=i==0?1:to[i-1]+1,toWave=to[i],danger=new[]{x},deathPct=new[]{0f}}).ToArray(); }
    if(Get("AH_DANGER_STEP") is float[] s){ w.dangerHpMul=s[0];w.dangerDmgMul=s[1];w.dangerSpeedMul=s[2];w.dangerSpawnMul=s[3]; }
  }
  /// <summary>An arena that plays complete runs one after the other, by default with the human-like player.</summary>
  public static TrainingArena Make(int seed,float fixedSkill,bool human,out HumanLikeRunDecider me){
    var ta=Harness.Make(seed,0,"warm","1-1"); ta.Config.EpisodeWaves=int.MaxValue; ta.Config.MaxEpisodeSeconds=MaxRunSeconds; me=null;
    if(human){ me=HumanLikeRunDecider.Attach(ta.Arena,seed); me.FixedSkill=fixedSkill; ta.Decider=me; me.NewPerson(); }
    Balance(ta.Arena.Config.Waves); return ta; }
  static string Play(string mode,int seed,float fixedSkill,out long n){
    var ta=Make(seed,fixedSkill,!mode.Contains("oldbot"),out var me); var A=ta.Arena; Variants.Apply(ta,mode);
    var sb=new System.Text.StringBuilder(); var pl=(PlayerBody)A.Get<IPlayerInfo>(); var ps=A.Get<AfterHour.Partner.PartnerSpawner>(); bool done=false,died=false; string killer="";
    int wave=0,dmg0=0,kills0=0,pk0=0,hits=0,abil=0; float t0=0,minHp=1,startHp=1,pdmg=0; double near=0,sides=0; long nt=0,ns=0; var quad=new int[4];
    void Begin(int w){ wave=w;dmg0=A.Run.DamageTaken;kills0=A.Run.Kills;pk0=ps?.Kills??0;t0=A.SimTime;minHp=startHp=pl.Hp/pl.MaxHp;hits=abil=0;pdmg=0;near=sides=0;nt=ns=0; }
    void End(){ if(wave==0)return; var r=A.Run; string F(double x)=>x.ToString("0.###",CultureInfo.InvariantCulture);
      sb.Append(string.Join(",",seed,F(me?.Skill??-1),F(me?.KatanaTaste??-1),wave,wave%A.Config.Waves.bossEvery==0?1:0,F(A.SimTime-t0),r.DamageTaken-dmg0,F(minHp),F(startHp),F(pl.MaxHp),died?1:0,died?killer:"",r.Level,r.Owned.Count,r.Marks,r.Kills-kills0,(ps?.Kills??0)-pk0,F(nt>0?near/nt:0),F(ns>0?sides/ns:0),F(pdmg),hits,abil,r.AbilityQ,r.AbilitySpace)).Append('\n'); wave=0; }
    A.Events.WaveStarted+=Begin; int stop=int.Parse(Environment.GetEnvironmentVariable("AH_STOP_AFTER")??"999"); A.Events.WaveCleared+=w=>{ End(); if(w>=stop)done=true; };
    A.Events.DamageDealt+=(v,h,x)=>{ if(ReferenceEquals(v,pl)){ hits++; killer=h.Source==DamageSource.Boss?"boss":h.Source==DamageSource.EnemyProjectile?"bottle":(h.Attacker as VampireBody)?.Def.id??h.Source.ToString(); } else if(h.Source is DamageSource.PlayerGun or DamageSource.PlayerKatana or DamageSource.PlayerAbility)pdmg+=x; };
    A.Events.CueRaised+=(c,p)=>{ if(c is Cue.Dash or Cue.Bats or Cue.Mist or Cue.Surf or Cue.Ult or Cue.Subwoofer or Cue.Hypnose)abil++; };
    ta.EpisodeEnded+=why=>{ done=true; died=why==EpisodeEndReason.PlayerDied; End(); };
    Begin(1);
    for(n=0;!done&&n<2_000_000;n++){ ta.StepOnce(0.02f); if(wave>0&&!done&&A.Phase==RunPhase.Playing){ minHp=Math.Min(minHp,pl.Hp/pl.MaxHp); if(n%5==0){ Array.Clear(quad,0,4); int k=0; foreach(var e in A.Roster.Of(EntityKind.Vampire)){ var d=e.Position-pl.Position; if(d.sqrMagnitude<NearRadius*NearRadius){k++;quad[(d.x>=0?1:0)+(d.y>=0?2:0)]++;} } near+=k;nt++; if(k>=4){ double h=0; foreach(var q in quad)if(q>0){double p=q/(double)k;h-=p*Math.Log(p);} sides+=h/Math.Log(4);ns++; } } } }
    return sb.ToString(); }
}
