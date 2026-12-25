using UnityEngine;

namespace HellFall
{
    [CreateAssetMenu(fileName = "EnemyConfig", menuName = "HellFall/Enemy Config")]
    public class EnemyConfig : ScriptableObject
    {
        public EnemyType enemyType;
        public string displayName;
        public DifficultyTier minTier = DifficultyTier.Easy;
        public int maxHealth = 2;
        public float moveSpeed = 2.2f;
        public int contactDamage = 1;
        public bool stompVulnerable = true;
        public int stompBonusCoins = 2;
        public int coinReward = 2;
        public float armorDamageMultiplier = 1f;
        public float attackCooldown = 2.2f;
        public float projectileSpeed = 5.5f;
        public float detectionRange = 9f;
        public Vector2 colliderSize = new Vector2(0.8f, 0.8f);
        public bool startsGrounded;
    }
}
