/// <summary>Command line of the headless simulator, see README.md.</summary>
public static class P{ public static void Main(string[] a){ if(a[0]=="search"){ Harness.Init(); Search.Run(a[1],int.Parse(a[2]),int.Parse(a[3]),int.Parse(a[4]),int.Parse(a[5])); } else if(a[0]=="rew"){Harness.Init();Rew.Run(a[1],int.Parse(a[2]));} else Harness.Run(a);} }
