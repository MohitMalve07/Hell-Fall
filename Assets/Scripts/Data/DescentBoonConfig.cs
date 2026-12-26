using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Run-only tactical boon drafted at depth milestones (250m, 500m, 1000m, 1500m...).
    /// Strictly resets on StartNewRun so every descent builds a distinct synergy.
    /// </summary>
    [CreateAssetMenu(fileName = "DescentBoonConfig", menuName = "HellFall/Descent Boon Config")]
    public class DescentBoonConfig : ScriptableObject
    {
        public string id;
        public string displayName;
        public string shortTag;       // e.g. "STOMP", "WEAPON", "SURVIVAL", "RISK"
        public string description;
        public BoonEffectType effectType;
        public Color accentColor = new Color(0.384f, 0.847f, 0.910f, 1f);
        public bool isRiskReward;
    }
}
