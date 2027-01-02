using System; using System.IO; using NUnit.Framework;
/// <summary>The tests load "Assets/_Project/..." relative to the project folder, so run them from there.</summary>
[SetUpFixture] public class Setup{ [OneTimeSetUp] public void Go(){ var d=new DirectoryInfo(AppContext.BaseDirectory); while(d!=null&&!Directory.Exists(Path.Combine(d.FullName,"Assets/_Project")))d=d.Parent; Directory.SetCurrentDirectory(d.FullName); UnityEngine.Resources.Root="Assets/_Project/Resources/"; } }
