using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using System.Globalization;
using UnityEngine; using AfterHour.Core; using AfterHour.ML; using AfterHour.Enemies; using AfterHour.Partner; using AfterHour.Player;
/// <summary>Plays the real TrainingArena (same rules, config, bot) without Unity, many arenas in parallel, and prints the evaluation log lines.</summary>
public static class Harness {
  // repo folder from AH_REPO, else the current directory (run from the repo root)
  static readonly string Repo=System.IO.Path.Combine(Environment.GetEnvironmentVariable("AH_REPO")??".","Assets/_Project/");
  public static GameConfigAsset Cfg(){ return new GameConfigAsset{ files=GameConfig.Files.Select(f=>new TextAsset{bytes=System.IO.File.ReadAllBytes(Repo+"Config/"+f)}).ToArray() }; }
  public static TrainingArena Make(int seed,int seedOffset,string mode,string startWaves=null){
    var go=new GameObject("TrainingArena"); var ar=go.AddComponent<Arena>(); ar.AutoTick=false; var tc=go.AddComponent<TrainingConfig>(); var ta=go.AddComponent<TrainingArena>();
    var args=new List<string>{"-afterhourLogEpisodes","-afterhourMaxVampireAgents","200","-afterhourDeterministic","-afterhourStartWaves",startWaves??Environment.GetEnvironmentVariable("SW")??"1-30","-afterhourSeed",seedOffset.ToString()};
    var inf=new List<string>(); if(mode.Contains("neuralpartner"))inf.Add("partner"); if(mode.Contains("neuralvamp"))inf.Add("vampire"); if(inf.Count>0){args.Add("-afterhourInfer");args.Add(string.Join(",",inf));}
    if(mode.Contains("neural")&&Environment.GetEnvironmentVariable("AH_POLICY_DIR") is string pd){args.Add("-afterhourPolicyDir");args.Add(pd);} tc.ApplyCommandLine(args.ToArray()); ta.ConfigAsset=Cfg(); ta.Seed=seed; ta.AutoStart=false; ta.Begin();
    Variants.Apply(ta,mode); return ta; }
  public static void Init(){ Resources.Root=Repo+"Resources/"; CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture; Debug.Sink=_=>{}; Make(1,0,"warm").StepOnce(0.02f);} public static void Run(string[] a){
    Resources.Root=Repo+"Resources/"; CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
    string mode=a[0]; int so=int.Parse(a[1]); int eps=int.Parse(a[2]); int arenas=a.Length>3?int.Parse(a[3]):8;
    var outp=new List<string>(); Debug.Sink=s=>{ lock(outp) outp.Add(T.Value+" "+s); };
    Debug.Sink=_=>{}; Make(1,0,"warm").StepOnce(0.02f); Debug.Sink=s=>{ lock(outp) outp.Add(T.Value+" "+s); }; long ticks=0; var sw=System.Diagnostics.Stopwatch.StartNew();
    Parallel.For(0,arenas,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{ T.Value="a"+i; var ta=Make(1000+i*7919,so,mode); long n=0; while(ta.Episodes<eps&&n<20_000_000){ta.StepOnce(0.02f);n++;} Interlocked.Add(ref ticks,n); });
    foreach(var l in outp) Console.WriteLine(l);
    if(Teams.Count>0)Console.WriteLine($"# spread {Teams.Sum(t=>t.SpreadSum)/Math.Max(1,Teams.Sum(t=>t.SpreadN)):F3} near {Teams.Sum(t=>t.NearSum)/(double)Math.Max(1,Teams.Sum(t=>t.Ticks)):F2}");
    Console.Error.WriteLine($"{mode}: {ticks} ticks in {sw.Elapsed.TotalSeconds:F1}s = {ticks*0.02/sw.Elapsed.TotalSeconds:F0}x realtime");
  }
  public static readonly System.Collections.Concurrent.ConcurrentBag<VampireTeam> Teams=new();
  public static ThreadLocal<string> T=new(()=>"");
}
