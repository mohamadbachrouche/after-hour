using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.Json; using UnityEngine; using AfterHour.Core; using AfterHour.ML; using AfterHour.Enemies; using AfterHour.Player; using V2=UnityEngine.Vector2;
/// <summary>Reward weights of the learning vampires (vampire_reward.json). Hits and trap (share of the eight walking directions of the player that are blocked) count positive at difficulty 1 and negative at 0; pressure and spread always count.</summary>
public sealed class VW{ public float ownHit,teamHit,engage,engageRadius,spread,trap,trapRadius=90; }

/// <summary>Difficulty per wave (difficulty.json: wave -> 0..1), straight lines in between. Changing the balance means editing this file, not training again.</summary>
public sealed class DifficultyCurve{ readonly float[] w,g;
 public DifficultyCurve(string file){ var d=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(File.ReadAllText(file)).Where(p=>int.TryParse(p.Key,out _)).OrderBy(p=>int.Parse(p.Key)).ToArray(); w=d.Select(p=>(float)int.Parse(p.Key)).ToArray(); g=d.Select(p=>p.Value.GetSingle()).ToArray(); }
 public float At(float wave){ if(wave<=w[0])return g[0]; for(int i=1;i<w.Length;i++)if(wave<=w[i])return g[i-1]+(g[i]-g[i-1])*(wave-w[i-1])/(w[i]-w[i-1]); return g[^1]; } }

/// <summary>
/// The vampire team of one arena, one shared network with a difficulty input (0 easy .. 1 hard). Every vampire decides about three times a second which point
/// near the player it walks to and whether it throws its bottle. The body enforces all rules. Learn: samples, stores and changes the difficulty at random.
/// </summary>
public sealed class VampireTeam:IArenaSystem{ public const int Period=15,Obs=58; const float Unit=60f; public int Order=>1003; readonly TrainingArena ta; public readonly Arena A; public RawNet Net; public float[] Sigma; public VW R; public bool Learn,Teach; public Func<float> Level; readonly System.Random rng;
 public float G=0.5f; float nextG; readonly List<Mate> all=new(); public readonly List<Traj> Done=new(); int dmg; public int Quad; readonly int[] quad=new int[4]; int near; float blocked;
 public double SpreadSum; public long SpreadN,NearSum,Ticks; readonly float[] mu=new float[2],lg=new float[2];
 public VampireTeam(TrainingArena t,int seed){ ta=t;A=t.Arena;rng=new System.Random(seed); A.Events.EntitySpawned+=e=>{ if(e is VampireBody b&&b.Brain is ScriptedVampireBrain s){ var m=new Mate(this,b,s); all.Add(m); b.Brain=m; } }; A.Events.EntityKilled+=(v,h)=>{ for(int i=0;i<all.Count;i++)if(all[i].B==v){ all[i].Close(true); all.RemoveAt(i); break; } }; ta.EpisodeEnded+=w=>{ foreach(var m in all)m.Close(w==EpisodeEndReason.PlayerDied); all.Clear(); dmg=0; nextG=0; }; A.Register(this); }
 static int Q(V2 d)=>(d.x>=0?1:0)+(d.y>=0?2:0);
 public void SimTick(float dt){ if(A.Phase!=RunPhase.Playing)return; int d=A.Run.DamageTaken-dmg; if(d<0)d=0; dmg=A.Run.DamageTaken; var pl=A.Get<IPlayerInfo>().Body; Array.Clear(quad,0,4); near=0; int sec=0; foreach(var m in all){ var r=m.B.Position-pl.Position; if(r.magnitude<130){quad[Q(r)]++;near++;} if(R!=null&&r.magnitude<R.trapRadius)sec|=1<<((int)Math.Floor((Math.Atan2(r.y,r.x)/Math.PI+1)*4+0.5)&7); float o=m.B.HeroDamage-m.Hit; m.Hit=m.B.HeroDamage; if(R!=null&&d>0)m.Acc+=(2*m.G-1)*(R.teamHit*d+R.ownHit*Math.Min(o,d)); if(d>0)m.Own+=Math.Min(o,d); }
  blocked=System.Numerics.BitOperations.PopCount((uint)sec)/8f; Ticks++; NearSum+=near; if(near>=4){ double h=0; foreach(var n in quad)if(n>0){double p=n/(double)near;h-=p*Math.Log(p);} SpreadSum+=h/Math.Log(4); SpreadN++; }
  if(Learn&&A.SimTime>=nextG){ G=(float)rng.NextDouble(); nextG=A.SimTime+15+15*(float)rng.NextDouble(); } else if(!Learn&&Level!=null)G=Level(); }
 double N()=>Math.Sqrt(-2*Math.Log(1-rng.NextDouble()))*Math.Cos(2*Math.PI*rng.NextDouble());
 /// <summary>One vampire of the team: its brain and its record.</summary>
 sealed class Mate:IVampireBrain{ readonly VampireTeam T; public readonly VampireBody B; readonly ScriptedVampireBrain S; readonly ObservationBuilder ob=new(AgentRole.Vampire); readonly float[] o53=new float[53],o=new float[Obs]; public float Hit,Acc,G,Own; int wait; bool open,thr; V2 off; readonly Traj t=new(); readonly float ph; readonly float born;
  public Mate(VampireTeam t,VampireBody b,ScriptedVampireBrain s){T=t;B=b;S=s;ph=b.Position.x*7+b.Position.y*3;wait=1+T.all.Count%5;born=t.A.SimTime;}
  void See(V2 H){ ob.Build(T.A,B,o53); Array.Copy(o53,o,53); o[53]=T.G; int q=Q(B.Position-H); for(int i=0;i<4;i++)o[54+i]=Mathf.Clamp01(T.quad[q^i]/8f); }   // own side first, then the neighbours, then opposite
  public void Close(bool end){ if(!open)return; t.D.Add(Acc); Acc=0; open=false; if(!end)See(T.A.Get<IPlayerInfo>().Body.Position); t.Dead=end; t.Last=(float[])o.Clone(); t.Stat=new[]{end?1f:0,Own,T.A.SimTime-born,G}; if(t.T>0)T.Done.Add(t); }
  public VampireCommand Decide(HostileBody b,float dt){ var a=T.A; var hero=a.Get<IPlayerInfo>().Body; var H=hero.ChasePoint; var P=b.Position; VampireCommand sc=default; if(T.Teach)sc=S.Decide(b,dt); var c=a.Config.Enemies;
   if(--wait<=0){ wait=Period; var rel=P-H; float dist=rel.magnitude; if(open&&T.R!=null){ if(dist<T.R.engageRadius)Acc+=T.R.engage+(2*G-1)*T.R.trap*T.blocked+(T.near>1?T.R.spread*(0.5f-T.quad[Q(rel)]/(float)T.near):0); }
    if(open){t.D.Add(Acc);} Acc=0; open=false; G=T.G; See(H); bool can=B.CanThrow; int mask=can?3:1,btn=0; float lp=0; var mu=T.mu;var lg=T.lg;
    if(T.Teach){ var g=(P+sc.MoveDir.normalized*40-H)/Unit; if(!B.Def.ranged&&(B.HasAttackSlot||dist>c.slotWaitRadius+c.slotWaitBand))g=V2.zero; mu[0]=g.x;mu[1]=g.y; btn=can&&sc.Throw?1:0; }
    else { T.Net.Run(o,mu,lg); btn=can&&lg[1]>lg[0]?1:0; if(T.Learn){ if(can){float p=1/(1+MathF.Exp(lg[0]-lg[1]));btn=T.rng.NextDouble()<p?1:0;lp=MathF.Log(MathF.Max(1e-8f,btn==1?p:1-p));} for(int i=0;i<2;i++){float n=(float)T.N();mu[i]+=T.Sigma[i]*n;lp+=-0.5f*n*n-MathF.Log(T.Sigma[i])-0.9189385f;} } }
    if(T.Learn||T.Teach){ t.D.AddRange(o); t.D.Add(mu[0]);t.D.Add(mu[1]);t.D.Add(btn);t.D.Add(mask);t.D.Add(lp);t.T++;open=true; } off=V2.ClampMagnitude(new V2(mu[0],mu[1])*Unit,300); thr=btn==1; }
   if(T.Teach)return sc; var cmd=new VampireCommand{SpeedMul=1}; var dl=H+off-P; float len=dl.magnitude; cmd.MoveDir=len>3?dl/len:V2.zero;
   if(B.Def.zigzag&&len>3){ float s=Mathf.Sin(a.SimTime*c.zigzagFreq+ph)*c.zigzagAmp; cmd.MoveDir+=new V2(-dl.y/len*s,dl.x/len*s); }   // the glowstick raver keeps its walk
   if(thr&&B.CanThrow){cmd.Throw=true;cmd.ThrowTarget=hero.Position+hero.Velocity*c.bottleLead;thr=false;} return cmd; } } }
