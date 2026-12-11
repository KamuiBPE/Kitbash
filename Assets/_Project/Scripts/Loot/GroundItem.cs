// GroundItem.cs
// 作用：地上的掉落物——部件/宝石/金币，靠近自动吸附，背包满时部件与宝石不再吸附（6.4）。
// 技巧：吸附判定先查背包容量，再做磁吸移动；金币永远可拾取。
using UnityEngine;
using Kitbash.Weapons;

namespace Kitbash.Loot
{
    public enum LootKind
    {
        Part,
        Gem,
        Gold
    }

    /// <summary>地面掉落物。</summary>
    public class GroundItem : MonoBehaviour
    {
        public LootKind Kind;
        public PartInstance Part;
        public GemType Gem;
        public int Gold;
        public float MagnetRadius = 2.5f;
        public float PickupRadius = 0.45f;
        public float MagnetSpeed = 7f;

        private InventoryModel _inventory;
        private GameBootstrap _boot;
        private Transform _player;
        private float _bob;

        public void Init(GameBootstrap boot, Transform player, InventoryModel inventory)
        {
            _boot = boot;
            _player = player;
            _inventory = inventory;
            _bob = Random.value * 6f;
        }

        private void Update()
        {
            if (_player == null || _inventory == null) return;

            // 上下轻微浮动，方便辨认
            _bob += Time.deltaTime * 3f;
            var t = transform;
            t.position = new Vector3(t.position.x, t.position.y, 0f);

            if (!CanPickup()) return;

            Vector2 toPlayer = (Vector2)_player.position - (Vector2)transform.position;
            float distance = toPlayer.magnitude;
            if (distance <= PickupRadius)
            {
                Collect();
                return;
            }
            if (distance <= MagnetRadius)
            {
                transform.position += (Vector3)(toPlayer.normalized * (MagnetSpeed * Time.deltaTime));
            }
        }

        /// <summary>背包满时部件/宝石不吸附；金币不受影响。</summary>
        private bool CanPickup()
        {
            switch (Kind)
            {
                case LootKind.Part: return !_inventory.PartsBagFull;
                case LootKind.Gem: return !_inventory.GemsBagFull;
                default: return true;
            }
        }

        private void Collect()
        {
            switch (Kind)
            {
                case LootKind.Part:
                    if (!_inventory.TryAddPart(Part)) return;
                    break;
                case LootKind.Gem:
                    if (!_inventory.TryAddGem(Gem)) return;
                    break;
                default:
                    if (_boot != null) _boot.AddGold(Gold);
                    break;
            }
            Destroy(gameObject);
        }
    }
}
