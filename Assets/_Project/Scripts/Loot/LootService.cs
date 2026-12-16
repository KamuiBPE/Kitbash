// LootService.cs
// 作用：掉落表与开箱表——部件/宝石数量概率、金币区间、宝箱产出，全部对应策划案 5.3/5.5/5.7。
// 技巧：概率表与抽样分离，编辑器可批量验证分布；随机数由外部传入，种子可复现。
using System.Collections.Generic;
using Kitbash.Weapons;

namespace Kitbash.Loot
{
    /// <summary>掉落与宝箱的数值规则。</summary>
    public static class LootService
    {
        /// <summary>小怪掉部件数量：0/1/2/3 个 = 10/30/40/20%。</summary>
        public static readonly float[] PartCountProbs = { 0.10f, 0.30f, 0.40f, 0.20f };

        /// <summary>小怪掉宝石数量：0/1/2/3 个 = 40/30/20/10%。</summary>
        public static readonly float[] GemCountProbs = { 0.40f, 0.30f, 0.20f, 0.10f };

        /// <summary>宝箱部件数量：2/3/4 个 = 25/50/25%。</summary>
        public static readonly float[] ChestPartProbs = { 0.25f, 0.50f, 0.25f };

        /// <summary>宝箱宝石数量：2/3/4 个 = 30/50/20%。</summary>
        public static readonly float[] ChestGemProbs = { 0.30f, 0.50f, 0.20f };

        /// <summary>金币掉落区间（一层/二层/三层）。第六轮反馈 #2：三档各 -5。</summary>
        public static readonly int[][] GoldRanges =
        {
            new[] { 5, 15 },
            new[] { 15, 30 },
            new[] { 35, 55 }
        };

        public static int RollPartCount(System.Random rng) => Pick(PartCountProbs, rng);
        public static int RollGemCount(System.Random rng) => Pick(GemCountProbs, rng);
        public static int RollChestPartCount(System.Random rng) => 2 + Pick(ChestPartProbs, rng);
        public static int RollChestGemCount(System.Random rng) => 2 + Pick(ChestGemProbs, rng);

        /// <summary>金币掉落数量（含炼金宝石加成）。</summary>
        public static int RollGold(int layer, System.Random rng, int alchemyBonus)
        {
            int index = layer < 1 ? 0 : (layer > 3 ? 2 : layer - 1);
            int min = GoldRanges[index][0];
            int max = GoldRanges[index][1];
            int total = rng.Next(min, max + 1) + alchemyBonus;
            return System.Math.Max(1, total / 3);
        }

        /// <summary>金币贴图数量 2~5（与实际金币数量无关，5.3）。</summary>
        public static int RollGoldSpriteCount(System.Random rng) => rng.Next(2, 6);

        /// <summary>按数量抽部件，部位均等 25%，武器类型随机。</summary>
        public static List<PartInstance> RollParts(int layer, int count, System.Random rng)
        {
            var parts = new List<PartInstance>();
            for (int i = 0; i < count; i++)
            {
                parts.Add(WeaponFactory.CreateRandomPart(layer, (PartSlot)rng.Next(4), rng));
            }
            return parts;
        }

        public static List<GemType> RollGems(int count, System.Random rng)
        {
            var gems = new List<GemType>();
            for (int i = 0; i < count; i++)
            {
                gems.Add(WeaponCatalog.RollGem(rng));
            }
            return gems;
        }

        /// <summary>商店上架：首/中/后/末各一个，武器类型随机，词条与槽数按层规则。</summary>
        public static List<PartInstance> RollShopParts(int layer, System.Random rng)
        {
            var parts = new List<PartInstance>();
            for (int slot = 0; slot < 4; slot++)
            {
                parts.Add(WeaponFactory.CreateRandomPart(layer, (PartSlot)slot, rng));
            }
            return parts;
        }

        public static int Pick(float[] probs, System.Random rng)
        {
            double roll = rng.NextDouble();
            double acc = 0;
            for (int i = 0; i < probs.Length; i++)
            {
                acc += probs[i];
                if (roll < acc) return i;
            }
            return probs.Length - 1;
        }
    }
}

