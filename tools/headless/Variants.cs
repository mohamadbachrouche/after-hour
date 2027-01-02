using System; using System.Collections.Generic; using System.Linq; using System.Globalization; using UnityEngine; using AfterHour.Core; using AfterHour.ML; using AfterHour.Enemies; using AfterHour.Partner;
// Parameterised brains to measure how much better (or worse) than the script a brain could be. The bodies still enforce all rules.
public sealed class PV:IArenaSystem{ public int Order=>1002; Arena _a; Func<IPartnerBrain,IPartnerBrain> _p; Func<VampireBody,IVampireBrain> _v;
 public PV(Arena a,Func<IPartnerBrain,IPartnerBrain> p,Func<VampireBody,IVampireBrain> v){_a=a;_p=p;_v=v; if(v!=null)a.Events.EntitySpawned+=e=>{ if(e is VampireBody b&&b.Brain is ScriptedVampireBrain)b.Brain=v(b);}; Sync(); }
 public void SimTick(float dt)=>Sync(); void Sync(){ if(_p==null)return; foreach(var e in _a.Roster.Of(EntityKind.Partner)) if(e is PartnerBody b&&b.Brain is ScriptedPartnerBrain s) b.Brain=_p(s);} }
public sealed class FnPartner:IPartnerBrain{ public Func<HeroBody,float,PartnerCommand> F; public PartnerCommand Decide(HeroBody b,float dt)=>F(b,dt);}
public sealed class ParamPartner:IPartnerBrain,IRunResettable{
 // p: 0 weight dist to player, 1 thrower bonus px, 2 hp weight, 3 follow distance, 4 angle from "behind" (rad), 5 keepaway, 6 lead time, 7 switch cooldown
 readonly Arena A; readonly float[] p; HostileBody t; float next; readonly List<Vector2> pos=new();
 public ParamPartner(Arena a,float[] q){A=a;p=q;} public void ResetForRun(){t=null;next=0;}
 public PartnerCommand Decide(HeroBody me,float dt){ var c=A.Config.Partner; var pl=A.Get<IPlayerInfo>()?.Body; var P=me.Position; var H=pl!=null?pl.Position:P;
  pos.Clear(); float bs=float.MaxValue; Vector2 th=default; bool has=false; HostileBody best=null; float bsc=float.MaxValue; bool keep=t!=null&&t.Targetable&&!t.Removed&&A.SimTime<next&&Vector2.Distance(P,t.Position)<=c.range&&A.Geometry.HasLineOfSight(P,t.Position);
  foreach(var k in new[]{EntityKind.Vampire,EntityKind.Boss}) foreach(var e in A.Roster.Of(k)){ if(e is not HostileBody h||!h.IsAlive)continue; if(k==EntityKind.Vampire){pos.Add(h.Position); float s=(h.Position-H).sqrMagnitude; if(s<bs){bs=s;th=h.Position;has=true;}}
   if(keep||!h.Targetable)continue; float d=Vector2.Distance(P,h.Position); if(d>c.range||!A.Geometry.HasLineOfSight(P,h.Position))continue;
   float sc=d+p[0]*Vector2.Distance(H,h.Position)+p[2]*h.Hp-((h as VampireBody)?.Def.ranged==true?p[1]:0); if(sc<bsc){bsc=sc;best=h;} }
  if(!keep){ if(best!=t)next=A.SimTime+p[7]; t=best; }
  Vector2 goal; if(has){ var aw=H-th; if(aw.sqrMagnitude<1e-4f)aw=Vector2.left; aw.Normalize(); float cs=Mathf.Cos(p[4]),sn=Mathf.Sin(p[4]); var o1=new Vector2(aw.x*cs-aw.y*sn,aw.x*sn+aw.y*cs); var o2=new Vector2(aw.x*cs+aw.y*sn,-aw.x*sn+aw.y*cs); var g1=H+o1*p[3]; var g2=H+o2*p[3]; goal=(g1-P).sqrMagnitude<(g2-P).sqrMagnitude?g1:g2; if((goal-P).sqrMagnitude<64)goal=P; } else goal=PartnerLogic.FollowPoint(H,P,false,default,c.followMin,c.followMax);
  var rep=PartnerLogic.Repulsion(P,pos,p[5]); Vector2 m; if(rep.sqrMagnitude>1e-4f)m=rep.normalized; else { var dl=goal-P; m=dl.magnitude>2?dl/Mathf.Max(10,dl.magnitude):Vector2.zero; }
  m=PartnerLogic.AvoidWalls(A.Geometry,P,m,me.Radius,14f); var cmd=new PartnerCommand{Move=m,AimPoint=P+me.Facing};
  if(t!=null&&t.Targetable){ cmd.AimPoint=t.Position+t.Velocity*(p[6]*Vector2.Distance(P,t.Position)/c.bulletSpeed); cmd.Fire=Vector2.Distance(P,t.Position)<=c.range&&A.Geometry.HasLineOfSight(P,t.Position);} return cmd; } }
public sealed class ParamVampire:IVampireBrain{
 // p: 0 lead seconds, 1 encircle strength (0..1), 2 wait radius extra, 3 waiting: go ahead of the player (0..1), 4 thrower flee dist, 5 thrower strafe dist, 6 zigzag scale, 7 radius at which encircling stops
 readonly Arena A; readonly float[] p; readonly float ph; public ParamVampire(Arena a,float[] q){A=a;p=q;ph=a.Rng.Range(0f,Mathf.PI*2);}
 public VampireCommand Decide(HostileBody b,float dt){ var cmd=new VampireCommand{SpeedMul=1}; var h=A.Get<IPlayerInfo>()?.Body; if(h==null)return cmd; var c=A.Config.Enemies; var v=(VampireBody)b; var vel=h.Hidden?Vector2.zero:h.Velocity; var C=h.ChasePoint; var d=C-b.Position; float dist=Mathf.Max(1e-3f,d.magnitude);
  if(v.Def.ranged){ var dir=d/dist; if(dist<p[4])dir=-dir; else if(dist<p[5])dir=new Vector2(-dir.y,dir.x)*(ph<Mathf.PI?1:-1); if(v.CanThrow){cmd.Throw=true;cmd.ThrowTarget=h.Position+h.Velocity*c.bottleLead;} cmd.MoveDir=dir; return cmd; }
  float lead=Mathf.Min(p[0],dist/Mathf.Max(20,v.MoveSpeed)); var goal=C+vel*lead;
  if(v.HasAttackSlot||dist>c.slotWaitRadius+c.slotWaitBand+p[2]){ if(dist>p[7]) goal+=new Vector2(Mathf.Cos(ph),Mathf.Sin(ph))*(dist*p[1]); var g=goal-b.Position; cmd.MoveDir=g.sqrMagnitude>1?g.normalized:d/dist;
    if(v.Def.zigzag&&p[6]>0){ float s=Mathf.Sin(A.SimTime*c.zigzagFreq+ph)*c.zigzagAmp*p[6]; cmd.MoveDir+=new Vector2(-d.y/dist*s,d.x/dist*s);} }
  else { var side=new Vector2(-d.y/dist,d.x/dist); if(vel.sqrMagnitude>100&&p[3]>0.5f){ var ahead=C+vel.normalized*80; if(Vector2.Dot(side,ahead-b.Position)<0)side=-side; } else if(ph>=Mathf.PI)side=-side; cmd.MoveDir=dist<c.slotWaitRadius? d/dist*-0.6f+side*0.8f:side; }
  return cmd; } }
public static class Variants {
 public static float[] VP={0,0,0,0,110,160,1,60}; public static float[] PP={.5f,0,0,50,0,45,0,.5f};
 /// <summary>The team presses while the player is healthy and lets go when the player is hurt: 1 above 70 % health, 0 below 25 %.</summary>
 public static float Adaptive(Arena a){ var p=a.Get<IPlayerInfo>().Body; return Mathf.Clamp01((p.Hp/p.MaxHp-0.25f)/0.45f); }
 public static void Apply(TrainingArena ta,string mode){ var a=ta.Arena; Func<IPartnerBrain,IPartnerBrain> p=null; Func<VampireBody,IVampireBrain> v=null;
  foreach(var m in mode.Split('+')){ var x=m.Split(':'); var q=x.Length>1&&!x[0].EndsWith("net")&&x[0]!="team"?x[1].Split(',').Select(s=>float.Parse(s,CultureInfo.InvariantCulture)).ToArray():null;
   if(x[0]=="nopartner")a.Get<PartnerSpawner>().ForceEnabled=false;
   if(x[0]=="idle")p=s=>new FnPartner{F=(b,dt)=>default};
   if(x[0]=="nofire")p=s=>new FnPartner{F=(b,dt)=>{var c=s.Decide(b,dt);c.Fire=false;return c;}};
   if(x[0]=="dmg")a.Config.Partner.damage*=q[0];
   if(x[0]=="pp"){var w=q??PP;p=s=>new ParamPartner(a,w);}
   if(x[0]=="vp"){var w=q??VP;v=b=>new ParamVampire(a,w);}
   if(x[0]=="net")new TacticalBrain(ta,0){Net=new RawNet(System.IO.File.ReadAllBytes(x[1]))};
   // vnet:<file>:<level> - vampire network at a fixed difficulty, or with a file wave -> difficulty (difficulty.json)
   if(x[0]=="vnet"){ var t=new VampireTeam(ta,0){Net=new RawNet(System.IO.File.ReadAllBytes(x[1]))}; if(x[2]=="adaptive")t.Level=()=>Adaptive(a); else if(x[2].EndsWith(".json")){ var c=new DifficultyCurve(x[2]); t.Level=()=>c.At(ta.Arena.Run.Wave); } else t.G=float.Parse(x[2],CultureInfo.InvariantCulture); Harness.Teams.Add(t); }
   // team:<file> - the same network through the class the real game uses (NeuralVampireTeam), pressure follows the player's health
   if(x[0]=="team"){ var t=new NeuralVampireTeam(a,new PolicyNet(System.IO.File.ReadAllBytes(x[1]))); a.Register(t); a.Events.EntitySpawned+=e=>{ if(e is VampireBody b&&b.Brain is ScriptedVampireBrain)t.Join(b); }; a.Config.Waves.NetworkVampires=true; }
   if(x[0]=="vbase"){ var t=new VampireTeam(ta,0){Teach=true}; Harness.Teams.Add(t); }   // the script, only measured
   if(x[0]=="slots")a.Config.Enemies.attackSlots=(int)q[0];
   // vadapt:<health share> - the tactic follows the player: pressing while healthy, wide interception (much easier) when hurt
   if(x[0]=="vadapt")v=b=>{ var hard=new ParamVampire(a,new float[]{0,0,0,0,65,120,0.7f,60}); var easy=new ParamVampire(a,new float[]{1,0,0,1,110,160,1,60}); return new FnVamp{F=(h,dt)=>{ var pl=a.Get<IPlayerInfo>().Body; return (pl.Hp<q[0]*pl.MaxHp?easy:hard).Decide(h,dt);}}; };
   if(x[0]=="vstill")v=b=>new FnV(); }
  if(p!=null||v!=null)a.Register(new PV(a,p,v)); } }
public sealed class FnV:IVampireBrain{ public VampireCommand Decide(HostileBody b,float dt)=>new(){SpeedMul=1}; }
public sealed class FnVamp:IVampireBrain{ public Func<HostileBody,float,VampireCommand> F; public VampireCommand Decide(HostileBody b,float dt)=>F(b,dt); }
