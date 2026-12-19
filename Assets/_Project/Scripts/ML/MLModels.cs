using Unity.InferenceEngine;
using UnityEngine;

namespace AfterHour.ML
{
    /// <summary>
    /// Optional trained models, one per role. Create it with Assets > Create > AfterHour > ML Models and
    /// save it as <c>Assets/_Project/Resources/ML/MLModels.asset</c>: roles with a model run in
    /// InferenceOnly mode, the others stay trainable / heuristic. Needs its own file: Unity only serializes a
    /// ScriptableObject whose file has the class name (in MLBrainInstaller.cs the asset lost its script).
    /// </summary>
    [CreateAssetMenu(menuName = "AfterHour/ML Models")]
    public sealed class MLModels : ScriptableObject
    {
        public ModelAsset Vampire, Boss, Partner, Player;

        public ModelAsset For(AgentRole r)
        {
            switch (r)
            {
                case AgentRole.Vampire: return Vampire;
                case AgentRole.Boss: return Boss;
                case AgentRole.Partner: return Partner;
                default: return Player;
            }
        }
    }
}
