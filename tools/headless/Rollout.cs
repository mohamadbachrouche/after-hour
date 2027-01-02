using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Numerics; using System.Text.Json; using System.Threading.Tasks;
using UnityEngine; using AfterHour.Core; using AfterHour.ML; using AfterHour.Partner; using AfterHour.Player; using V2=UnityEngine.Vector2;

/// <summary>The network of a .bytes file with its raw outputs (PolicyNet only gives the best action), for sampling while learning. One per arena.</summary>
public sealed class RawNet{ public int In,Width,Hidden,Cont,But; float[] mean,inv; float[][] w,b,x;
 public RawNet(byte[] d){ using var r=new BinaryReader(new MemoryStream(d)); r.ReadInt32(); In=r.ReadInt32();Width=r.ReadInt32();Hidden=r.ReadInt32();Cont=r.ReadInt32();But=r.ReadInt32(); float[] F(int n){var v=new float[n];for(int i=0;i<n;i++)v[i]=r.ReadSingle();return v;}
  mean=F(In);inv=F(In);w=new float[Hidden+2][];b=new float[Hidden+2][];x=new float[Hidden+1][];x[0]=new float[In]; for(int l=0;l<Hidden+2;l++){int a=l==0?In:Width,o=l<Hidden?Width:l==Hidden?Cont:But;w[l]=F(a*o);b[l]=F(o);if(l<Hidden)x[l+1]=new float[o];} }
 static float Dot(ReadOnlySpan<float> a,ReadOnlySpan<float> c){ int n=Vector<float>.Count,i=0; var s=Vector<float>.Zero; for(;i+n<=a.Length;i+=n)s+=new Vector<float>(a.Slice(i,n))*new Vector<float>(c.Slice(i,n)); float t=Vector.Sum(s); for(;i<a.Length;i++)t+=a[i]*c[i]; return t; }
 public void Run(float[] obs,float[] mu,float[] logits){ for(int i=0;i<In;i++)x[0][i]=Mathf.Clamp((obs[i]-mean[i])*inv[i],-5,5); for(int l=0;l<Hidden;l++){var y=x[l+1];int n=x[l].Length;for(int o=0;o<y.Length;o++){float v=Dot(w[l].AsSpan(o*n,n),x[l])+b[l][o];y[o]=v/(1+MathF.Exp(-v));}}
  var h=x[Hidden]; for(int o=0;o<Cont;o++)mu[o]=Dot(w[Hidden].AsSpan(o*Width,Width),h)+b[Hidden][o]; for(int o=0;o<But;o++)logits[o]=Dot(w[Hidden+1].AsSpan(o*Width,Width),h)+b[Hidden+1][o]; } }

/// <summary>Reward weights of the learning partner, read from partner_reward.json so the meaning of "better" can be changed without code.</summary>
public sealed class RW{ public float ownKill,ownDamage,playerHpLost,playerDeath,waveCleared,partnerDown,holdPerDecision,holdRange,focusDamage; }

/// <summary>One finished game: every decision with its reward, and the last observation.</summary>
public sealed class Traj{ public List<float> D=new(); public int T; public bool Dead; public float[] Last; public float[] Stat; }

/// <summary>
/// Partner whose network decides tactics: WHERE to stand (point relative to the player) and WHOM to shoot (one of 11 candidates). Walking there and aiming
/// use the same helpers as the scripted partner, and the body enforces all rules. Why not raw stick movement: random noise on the stick is
/// corrected again within a few pixels, so the network never tried another position. Mode Learn samples and stores, otherwise it plays its best choice.
/// </summary>
public sealed class TacticalBrain:IPartnerBrain,IArenaSystem{ public const int Period=15,Cand=11; public const float Unit=60f; public int Order=>1002; readonly TrainingArena ta; readonly Arena a; public RawNet Net; public float[] Sigma; public RW R; public bool Learn,Teach; readonly System.Random rng; readonly ObservationBuilder ob=new(AgentRole.Partner);
 readonly float[] o=new float[130],mu=new float[2],lg=new float[Cand],pr=new float[Cand]; readonly HostileBody[] cd=new HostileBody[Cand]; HostileBody tgt; V2 off; int wait; float acc; bool open,down; Traj t=new(); public readonly List<Traj> Done=new(); int dmg0,k0; ScriptedPartnerBrain script;
 public TacticalBrain(TrainingArena ta,int seed){ this.ta=ta;a=ta.Arena;rng=new System.Random(seed); ta.EpisodeEnded+=End; a.Events.WaveCleared+=_=>{if(R!=null)acc+=R.waveCleared;};
  a.Events.DamageDealt+=(v,h,x)=>{ if(R==null||h.Source!=DamageSource.Partner)return; acc+=x*R.ownDamage; var i=a.Get<IPlayerInfo>(); if(i.PartnerOrder==PartnerOrder.Focus&&v==i.FocusTarget)acc+=x*R.focusDamage; }; a.Register(this); Sync(); }
 public void SimTick(float dt)=>Sync(); void Sync(){ foreach(var e in a.Roster.Of(EntityKind.Partner))if(e is PartnerBody p){ if(p.Brain!=this){ script=p.Brain as ScriptedPartnerBrain??script; p.Brain=this; } if(p.IsDown&&!down&&R!=null)acc+=R.partnerDown; down=p.IsDown; } }
 void Count(){ if(R==null)return; var s=a.Get<PartnerSpawner>(); int dm=a.Run.DamageTaken,k=s.Kills; if(k<k0||dm<dmg0){k0=0;dmg0=0;} acc+=(k-k0)*R.ownKill+(dm-dmg0)*R.playerHpLost; k0=k;dmg0=dm; }
 double N(){return Math.Sqrt(-2*Math.Log(1-rng.NextDouble()))*Math.Cos(2*Math.PI*rng.NextDouble());}
 void Close(){ Count(); if(open)t.D.Add(acc); acc=0; open=false; }
 bool Ok(HostileBody h,V2 p)=>h!=null&&h.Targetable&&!h.Removed&&V2.Distance(p,h.Position)<=a.Config.Partner.range&&a.Geometry.HasLineOfSight(p,h.Position);
 void Nearest(V2 p,int at,int n){ for(int i=0;i<n;i++)cd[at+i]=null; foreach(var k in new[]{EntityKind.Vampire,EntityKind.Boss})foreach(var e in a.Roster.Of(k)){ if(e is not HostileBody h||!h.IsAlive||h.Spawning||h.Removed)continue; float d=(h.Position-p).sqrMagnitude; for(int i=0;i<n;i++)if(cd[at+i]==null||d<(cd[at+i].Position-p).sqrMagnitude){ for(int j=n-1;j>i;j--)cd[at+j]=cd[at+j-1]; cd[at+i]=h; break; } } }
 public PartnerCommand Decide(HeroBody me,float dt){ var inf=a.Get<IPlayerInfo>(); var H=inf.Body.Position; var P=me.Position; PartnerCommand sc=default; if(Teach)sc=script.Decide(me,dt);
  if(tgt!=null&&(!tgt.Targetable||tgt.Removed)){tgt=null;wait=Math.Min(wait,1);}
  if(a.Phase==RunPhase.Playing&&--wait<=0){ wait=Period; if(open&&inf.PartnerOrder==PartnerOrder.Hold&&me is PartnerBody pb)acc+=R.holdPerDecision*Mathf.Clamp(1-V2.Distance(P,pb.HoldPoint)/R.holdRange,-1,1);
   Close(); ob.Build(a,me,o); Nearest(P,0,6); Nearest(H,6,4); cd[10]=inf.FocusTarget; int mask=0; for(int i=0;i<Cand;i++)if(Ok(cd[i],P))mask|=1<<i; bool none=mask==0; if(none)mask=1;
   int b=0; float lp=0; if(Teach){ var m=sc.Move; var g=(P+m*30-H)/Unit; mu[0]=g.x;mu[1]=g.y; b=-1; for(int i=0;i<Cand&&b<0;i++)if(cd[i]!=null&&cd[i]==script.Target&&(mask>>i&1)==1)b=i; }
   else { Net.Run(o,mu,lg); float mx=float.MinValue; for(int i=0;i<Cand;i++)if((mask>>i&1)==1&&lg[i]>mx){mx=lg[i];b=i;}
    if(Learn){ float z=0; for(int i=0;i<Cand;i++){pr[i]=(mask>>i&1)==1?MathF.Exp(lg[i]-mx):0;z+=pr[i];} double u=rng.NextDouble()*z; for(int i=0;i<Cand;i++){ if(pr[i]<=0)continue; b=i; u-=pr[i]; if(u<=0)break; } lp=MathF.Log(pr[b]/z); for(int i=0;i<2;i++){float n=(float)N();mu[i]+=Sigma[i]*n;lp+=-0.5f*n*n-MathF.Log(Sigma[i])-0.9189385f;} } }
   if(Learn||Teach){ t.D.AddRange(o); t.D.Add(mu[0]);t.D.Add(mu[1]); t.D.Add(b); t.D.Add(mask); t.D.Add(lp); t.T++; open=true; }
   off=V2.ClampMagnitude(new V2(mu[0],mu[1])*Unit,250); if(!Teach)tgt=none?null:cd[b]; }
  if(Teach)return sc; var dl=H+off-P; var mv=dl.magnitude>2?dl/Mathf.Max(10,dl.magnitude):V2.zero; mv=PartnerLogic.AvoidWalls(a.Geometry,P,mv,me.Radius,14f); var c=new PartnerCommand{Move=mv,AimPoint=P+me.Facing}; if(tgt!=null){c.AimPoint=tgt.Position;c.Fire=Ok(tgt,P);} return c; }
 void End(EpisodeEndReason w){ if(R!=null&&w==EpisodeEndReason.PlayerDied)acc+=R.playerDeath; Close(); var s=a.Get<PartnerSpawner>(); var pl=a.Roster.Of(EntityKind.Partner); if(pl.Count>0)ob.Build(a,pl[0],o); t.Dead=w==EpisodeEndReason.PlayerDied; t.Last=(float[])o.Clone(); t.Stat=new float[]{t.Dead?1:0,s.Kills,a.Run.DamageTaken,a.SimTime}; if(t.T>0)Done.Add(t); t=new(); k0=dmg0=0; acc=0; open=false; down=false; wait=0; tgt=null; off=default; script?.ResetForRun(); } }

/// <summary>Worker for train.py: one line on stdin = one round of games, written as float32 (see train.py for the layout).</summary>
public static class Rollout{
 static void Save(string file,List<Traj> all){ using var w=new BinaryWriter(new BufferedStream(File.Create(file),1<<20)); w.Write(all.Count); foreach(var t in all){ w.Write(t.T); w.Write(t.Dead?1:0); foreach(var f in t.Stat)w.Write(f); foreach(var f in t.Last)w.Write(f); w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(t.D))); } }
 /// <summary>The same worker for the vampire team (train.py vampire): one record per vampire. Player "human": complete runs with the human-like player,
 /// a round is a fixed number of simulated seconds (so late waves are seen as well), every arena has its own danger around the configured one.</summary>
 public static void RunVampires(string[] arg){ int arenas=int.Parse(arg[1]),seed=int.Parse(arg[2]); bool human=arg.Length>4&&arg[4]=="human"; var L=new VampireTeam[arenas]; var A=new TrainingArena[arenas];
  for(int i=0;i<arenas;i++){ A[i]=human?HumanTest.Make(seed+i*7919,-1,true,out _):Harness.Make(seed+i*7919,0,"learn"); L[i]=new VampireTeam(A[i],seed+i);
   if(human)foreach(var g in A[i].Arena.Config.Waves.deathRates)for(int k=0;k<g.danger.Length;k++)g.danger[k]*=0.6f+0.7f*((i*5%arenas)/(float)arenas); if(((PlayerBody)A[i].Arena.Get<IPlayerInfo>()).Brain is BotPlayerBrain bot)bot.Aggression=0.75f+0.5f*((i*7%arenas)/(float)arenas); }
  Console.WriteLine("ready"); string line; while((line=Console.ReadLine())!=null){ var q=line.Split(' '); bool teach=q[0]=="teacher"; var net=teach?null:File.ReadAllBytes(q[0]); var sg=q[1].Split(',').Select(s=>float.Parse(s,CultureInfo.InvariantCulture)).ToArray(); int games=int.Parse(q[2]); var rw=JsonSerializer.Deserialize<VW>(File.ReadAllText(q[4]),new JsonSerializerOptions{IncludeFields=true});
   Parallel.For(0,arenas,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{ var l=L[i]; l.Teach=teach; l.Learn=!teach; if(!teach)l.Net=new RawNet(net); l.Sigma=sg; l.R=rw; l.Done.Clear(); if(human){ for(int n=games*50;n>0;n--)A[i].StepOnce(0.02f); } else { int e=A[i].Episodes+games; while(A[i].Episodes<e)A[i].StepOnce(0.02f); } }); Save(q[3],L.SelectMany(l=>l.Done).ToList()); Console.WriteLine("ok"); } } public static void Run(string[] arg){ int arenas=int.Parse(arg[1]),seed=int.Parse(arg[2]); float orders=float.Parse(arg[3],CultureInfo.InvariantCulture); var L=new TacticalBrain[arenas]; var A=new TrainingArena[arenas];
  for(int i=0;i<arenas;i++){ A[i]=Harness.Make(seed+i*7919,0,"learn"); L[i]=new TacticalBrain(A[i],seed+i); if(((PlayerBody)A[i].Arena.Get<IPlayerInfo>()).Brain is BotPlayerBrain bot){ bot.GiveOrders=i<arenas*orders; bot.Aggression=0.75f+0.5f*((i*7%arenas)/(float)arenas); } }
  Console.WriteLine("ready"); string line; while((line=Console.ReadLine())!=null){ var q=line.Split(' '); var net=q[0]=="teacher"?null:File.ReadAllBytes(q[0]); var sg=q[1].Split(',').Select(s=>float.Parse(s,CultureInfo.InvariantCulture)).ToArray(); int games=int.Parse(q[2]);
   var rw=JsonSerializer.Deserialize<RW>(File.ReadAllText(q[4]),new JsonSerializerOptions{IncludeFields=true});
   Parallel.For(0,arenas,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{ var l=L[i]; l.Teach=q[0]=="teacher"; l.Learn=!l.Teach; if(l.Learn)l.Net=new RawNet(net); l.Sigma=sg; l.R=rw; l.Done.Clear(); while(l.Done.Count<games)A[i].StepOnce(0.02f); });
   Save(q[3],L.SelectMany(l=>l.Done.Take(games)).ToList());
   Console.WriteLine("ok"); } }
 /// <summary>Compares RawNet with the game's PolicyNet on random inputs; returns the largest difference.</summary>
 public static void Check(string f){ var d=File.ReadAllBytes(f); var r=new RawNet(d); var p=new PolicyNet(d); var g=new System.Random(1); float m=0; var o=new float[r.In];var mu=new float[r.Cont];var c=new float[r.Cont];var l=new float[r.But]; for(int k=0;k<500;k++){for(int i=0;i<o.Length;i++)o[i]=(float)g.NextDouble()*2-1;r.Run(o,mu,l);p.Decide(o,c,out int b);for(int i=0;i<c.Length;i++)m=Math.Max(m,Math.Abs(Mathf.Clamp(mu[i],-3,3)/3-c[i]));if(b!=(l[1]>l[0]?1:0))m=9;} Console.WriteLine("largest difference "+m); } }
