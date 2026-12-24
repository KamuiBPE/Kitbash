// WeaponFactory.cs
// 作用：生成初始武器（无词条无槽）与随机掉落部件/宝石，是 M3 背包与 M5 掉落的共同入口。
// 技巧：随机数由调用方提供（种子可控），方便验证概率与复现问题。
namespace Kitbash.Weapons
{
    /// <summary>武器/宝石工厂。</summary>
    public static class WeaponFactory
    {
        /// <summary>初始武器：四个部位同类型、无词条、4 槽全锁（策划案 3.7）。</summary>
        public static WeaponRuntime CreateDefault(WeaponType type)
        {
            var weapon = new WeaponRuntime();
            for (int i = 0; i < 4; i++)
            {
                weapon.Parts[i] = new PartInstance
                {
                    Weapon = type,
                    Slot = (PartSlot)i,
                    StatValue = 0,
                    SocketCount = 0,
                    GemSlots = new[] { -1, -1, -1, -1 },
                    IsInitial = true
                };
            }
            weapon.Recalculate();
            return weapon;
        }

        /// <summary>随机掉落的单个部件：随机武器类型 + 指定部位 + 该层词条与槽数。</summary>
        public static PartInstance CreateRandomPart(int layer, PartSlot slot, System.Random rng)
        {
            return new PartInstance
            {
                // 太刀加入掉落池：与骑士剑/长枪/巨斧等概率（各 25%）。
                Weapon = WeaponCatalog.AllWeaponTypes[rng.Next(WeaponCatalog.AllWeaponTypes.Length)],
                Slot = slot,
                StatValue = WeaponCatalog.RollStatValue(slot, layer, rng),
                SocketCount = WeaponCatalog.RollSocketCount(layer, rng),
                GemSlots = new[] { -1, -1, -1, -1 }
            };
        }

        /// <summary>随机部位的部件（掉落时部位概率均等，5.2）。</summary>
        public static PartInstance CreateRandomPart(int layer, System.Random rng)
        {
            return CreateRandomPart(layer, (PartSlot)rng.Next(4), rng);
        }

        /// <summary>随机一整把武器（四个部位各自随机，用于调试/测试）。</summary>
        public static WeaponRuntime CreateRandomWeapon(int layer, System.Random rng)
        {
            var weapon = new WeaponRuntime();
            for (int i = 0; i < 4; i++)
            {
                weapon.Parts[i] = CreateRandomPart(layer, (PartSlot)i, rng);
            }
            weapon.Recalculate();
            return weapon;
        }

        public static GemType CreateRandomGem(System.Random rng)
        {
            return WeaponCatalog.RollGem(rng);
        }
    }
}
