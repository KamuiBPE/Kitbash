// ArtifactForgeRules.cs
// 神器锻造纯规则：350G；左右必须同部位、不同武器；数值取最大，宝石槽求和封顶4；左边为贴图/动作基底。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash.Weapons
{
    public static class ArtifactForgeRules
    {
        public const int Cost = 350;

        public static bool CanUseAsMaterial(PartInstance part) => part != null && !part.IsArtifact;

        public static bool Compatible(PartInstance left, PartInstance right)
        {
            return CanUseAsMaterial(left) && CanUseAsMaterial(right)
                && left != right && left.Slot == right.Slot && left.Weapon != right.Weapon;
        }

        /// <summary>仅用于预览/测试，不消耗输入；正式锻造由InventoryModel.ForgeParts负责原子扣料。</summary>
        public static PartInstance Preview(PartInstance left, PartInstance right)
        {
            if (!Compatible(left, right)) return null;
            var art = new PartInstance
            {
                Weapon = left.Weapon,
                Slot = left.Slot,
                StatValue = Mathf.Max(left.StatValue, right.StatValue),
                SocketCount = Mathf.Min(GemRules.SocketCapacity, left.SocketCount + right.SocketCount),
                GemSlots = new[] { -1, -1, -1, -1 },
                IsInitial = false,
                IsArtifact = true,
                ArtifactRightWeapon = right.Weapon
            };
            int write = 0;
            for (int i = 0; i < left.SocketCount && i < 4 && write < art.SocketCount; i++)
                if (left.GemSlots[i] >= 0) art.GemSlots[write++] = left.GemSlots[i];
            for (int i = 0; i < right.SocketCount && i < 4 && write < art.SocketCount; i++)
                if (right.GemSlots[i] >= 0) art.GemSlots[write++] = right.GemSlots[i];
            return art;
        }

        /// <summary>合并槽上限4；超出新神器承载能力的宝石必须退回背包，避免材料上的宝石被静默吞掉。</summary>
        public static List<int> OverflowGems(PartInstance left, PartInstance right)
        {
            var overflow = new List<int>();
            int keepLeft = Mathf.Min(left.SocketCount, 4);
            int keepRight = Mathf.Min(right.SocketCount, Mathf.Max(0, 4 - keepLeft));
            for (int i = keepLeft; i < left.SocketCount && i < 4; i++) if (left.GemSlots[i] >= 0) overflow.Add(left.GemSlots[i]);
            for (int i = keepRight; i < right.SocketCount && i < 4; i++) if (right.GemSlots[i] >= 0) overflow.Add(right.GemSlots[i]);
            return overflow;
        }
    }
}
