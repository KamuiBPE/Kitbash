// WeaponCatalog.cs
// 作用：集中存放武器/宝石的全部数值规则——贴图路径、词条档位、槽位概率、宝石概率。
// 技巧：所有概率表与策划案 5.4/5.5/5.8 一一对应；随机数由外部传入，保证同种子可复现。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash.Weapons
{
    /// <summary>武器数值与资源目录。</summary>
    public static class WeaponCatalog
    {
        public static readonly string[] SlotKeys = { "head", "mid", "rear", "tip" };

        /// <summary>全部可掉落/可选武器（顺序与旧存档的 WeaponType 数值一致）。</summary>
        public static readonly WeaponType[] AllWeaponTypes =
        {
            WeaponType.KnightSword, WeaponType.Spear, WeaponType.Axe, WeaponType.Katana
        };

        // ---------------- 词条档位（5.4） ----------------

        /// <summary>攻击：低/中/高三档，档内等概率。</summary>
        public static readonly int[][] AttackValues =
        {
            new[] { 1, 2, 3, 4 },
            new[] { 4, 5, 6, 7 },
            new[] { 7, 8, 9, 10 }
        };

        /// <summary>生命：低/中/高三档。</summary>
        public static readonly int[][] HealthValues =
        {
            new[] { 10, 15, 20, 25 },
            new[] { 25, 30, 35, 40 },
            new[] { 40, 45, 50, 55 }
        };

        /// <summary>防御（百分数）：低/中/高三档。</summary>
        public static readonly int[][] DefenseValues =
        {
            new[] { 10, 15, 20, 25 },
            new[] { 25, 30, 35, 40 },
            new[] { 40, 45, 50, 55 }
        };

        /// <summary>攻速（百分数）：低/中/高三档。</summary>
        public static readonly int[][] AttackSpeedValues =
        {
            new[] { 15, 20, 25, 30 },
            new[] { 30, 35, 40, 45 },
            new[] { 45, 50, 55, 60 }
        };

        /// <summary>档位概率：行=层数(1~3)，列=低/中/高。</summary>
        public static readonly float[][] TierProbs =
        {
            new[] { 0.80f, 0.20f, 0.00f },
            new[] { 0.10f, 0.70f, 0.20f },
            new[] { 0.00f, 0.20f, 0.80f }
        };

        // ---------------- 宝石槽（5.5） ----------------

        /// <summary>槽位数量概率：行=层数，列=0~4 个槽。</summary>
        public static readonly float[][] SocketProbs =
        {
            new[] { 0.20f, 0.60f, 0.20f, 0f, 0f },
            new[] { 0f, 0.20f, 0.60f, 0.20f, 0f },
            new[] { 0f, 0f, 0.20f, 0.50f, 0.30f }
        };

        // ---------------- 宝石（5.8） ----------------

        /// <summary>宝石掉落概率：攻/防/生/速/吸各 14%，炼金/混沌/精纯各 10%。</summary>
        public static readonly float[] GemProbs =
        {
            0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.10f, 0.10f, 0.10f
        };

        // ---------------- 贴图 ----------------

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();

        public static string PrefixOf(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Spear: return "spear";
                case WeaponType.Axe: return "axe";
                case WeaponType.Katana: return "katana";
                default: return "sword";
            }
        }

        public static string SpritePath(WeaponType type, PartSlot slot, int size)
        {
            return string.Format("Art/Weapons/{0}_{1}_{2}", PrefixOf(type), SlotKeys[(int)slot], size);
        }

        /// <summary>按武器/部位/像素尺寸取贴图（10 掉落、16 手持、34 背包装备格）。</summary>
        public static Sprite LoadSprite(WeaponType type, PartSlot slot, int size)
        {
            string path = SpritePath(type, slot, size);
            if (SpriteCache.TryGetValue(path, out Sprite cached)) return cached;

            var sprite = Resources.Load<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning("[Weapon] 找不到贴图: " + path);
            }
            SpriteCache[path] = sprite;
            return sprite;
        }

        // ---------------- 随机 ----------------

        /// <summary>按层数概率抽档位，再在档位内等概率抽具体数值。</summary>
        public static int RollStatValue(PartSlot slot, int layer, System.Random rng)
        {
            float[] probs = TierProbs[Mathf.Clamp(layer - 1, 0, 2)];
            int tier = PickIndex(probs, rng);
            int[] values = ValuesTable(slot)[tier];
            return values[rng.Next(values.Length)];
        }

        public static int[][] ValuesTable(PartSlot slot)
        {
            switch (slot)
            {
                case PartSlot.Head: return HealthValues;
                case PartSlot.Mid: return AttackValues;
                case PartSlot.Rear: return DefenseValues;
                default: return AttackSpeedValues;
            }
        }

        /// <summary>按层数抽宝石槽数量。</summary>
        public static int RollSocketCount(int layer, System.Random rng)
        {
            float[] probs = SocketProbs[Mathf.Clamp(layer - 1, 0, 2)];
            return PickIndex(probs, rng);
        }

        /// <summary>按权重抽一颗宝石。</summary>
        public static GemType RollGem(System.Random rng)
        {
            return (GemType)PickIndex(GemProbs, rng);
        }

        private static int PickIndex(float[] probs, System.Random rng)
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
