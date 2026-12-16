// LootValidation.cs
// 作用：编辑器批量验证掉落表——部件/宝石数量分布、金币区间、宝箱产出数量。
// 技巧：10 万次抽样与策划案 5.3/5.7 比对，失败返回非 0 退出码。
using UnityEditor;
using UnityEngine;
using Kitbash.Loot;

namespace Kitbash.EditorTools
{
    /// <summary>掉落表的自动化验收。</summary>
    public static class LootValidation
    {
        private const int Samples = 100000;

        [MenuItem("Kitbash/Validate Loot Tables")]
        public static void Run()
        {
            int fails = 0;
            var rng = new System.Random(2026);

            // 部件数量 0/1/2/3
            var partCounts = new int[4];
            for (int i = 0; i < Samples; i++) partCounts[LootService.RollPartCount(rng)]++;
            fails += CheckDistribution("部件数量", partCounts, LootService.PartCountProbs);

            // 宝石数量
            var gemCounts = new int[4];
            for (int i = 0; i < Samples; i++) gemCounts[LootService.RollGemCount(rng)]++;
            fails += CheckDistribution("宝石数量", gemCounts, LootService.GemCountProbs);

            // 宝箱部件 2/3/4
            var chestParts = new int[3];
            for (int i = 0; i < Samples; i++) chestParts[LootService.RollChestPartCount(rng) - 2]++;
            fails += CheckDistribution("宝箱部件", chestParts, LootService.ChestPartProbs);

            // 宝箱宝石 2/3/4
            var chestGems = new int[3];
            for (int i = 0; i < Samples; i++) chestGems[LootService.RollChestGemCount(rng) - 2]++;
            fails += CheckDistribution("宝箱宝石", chestGems, LootService.ChestGemProbs);

            // 金币区间
            for (int layer = 1; layer <= 3; layer++)
            {
                int min = int.MaxValue;
                int max = int.MinValue;
                for (int i = 0; i < Samples; i++)
                {
                    int gold = LootService.RollGold(layer, rng, 0);
                    min = Mathf.Min(min, gold);
                    max = Mathf.Max(max, gold);
                }
                // RollGold 返回的是「区间总额 / 3」（金币贴图拆分用），这里跟着换算
                int expectedMin = Mathf.Max(1, LootService.GoldRanges[layer - 1][0] / 3);
                int expectedMax = Mathf.Max(1, LootService.GoldRanges[layer - 1][1] / 3);
                if (min < expectedMin || max > expectedMax)
                {
                    fails++;
                    Debug.LogError(string.Format("[LootValidation] 金币区间错误 layer={0} 实际 {1}~{2}", layer, min, max));
                }
            }

            // 金币贴图数量 2~5
            for (int i = 0; i < 1000; i++)
            {
                int sprites = LootService.RollGoldSpriteCount(rng);
                if (sprites < 2 || sprites > 5)
                {
                    fails++;
                    Debug.LogError("[LootValidation] 金币贴图数量越界 " + sprites);
                }
            }

            Debug.Log("[LootValidation] 完成，失败 " + fails + " 项");
            EditorApplication.Exit(fails == 0 ? 0 : 1);
        }

        private static int CheckDistribution(string label, int[] counts, float[] probs)
        {
            int fails = 0;
            int total = 0;
            for (int i = 0; i < counts.Length; i++) total += counts[i];

            for (int i = 0; i < counts.Length; i++)
            {
                float actual = counts[i] / (float)total;
                if (Mathf.Abs(actual - probs[i]) > 0.01f)
                {
                    fails++;
                    Debug.LogError(string.Format(
                        "[LootValidation] {0} 第 {1} 档 期望={2:F3} 实际={3:F3}", label, i, probs[i], actual));
                }
            }
            return fails;
        }
    }
}
