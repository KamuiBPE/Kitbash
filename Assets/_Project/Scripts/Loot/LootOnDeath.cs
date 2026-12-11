// LootOnDeath.cs
// 作用：死亡时按 5.3 掉落金币/部件/宝石；练习木桩与后续小怪共用。
// 技巧：只监听 Health.OnDied，掉落逻辑集中在 GameBootstrap，避免每个怪各写一套。
using UnityEngine;
using Kitbash.Weapons;
using Kitbash.Combat;

namespace Kitbash.Loot
{
    /// <summary>死亡掉落挂件。</summary>
    public class LootOnDeath : MonoBehaviour
    {
        public Health Health;
        public int Layer;
        public WeaponRuntime Weapon;

        private void Awake()
        {
            if (Health == null) Health = GetComponent<Health>();
            Health.OnDied += OnDied;
        }

        private void OnDied()
        {
            if (GameBootstrap.Instance != null)
            {
                GameBootstrap.Instance.SpawnKillLoot(transform.position, Layer, Weapon);
            }
        }
    }
}
