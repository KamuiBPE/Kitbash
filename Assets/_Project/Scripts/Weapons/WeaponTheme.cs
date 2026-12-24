// WeaponTheme.cs
// Q 光环与底部增益图标使用的统一主题色：饱和、明亮、高对比；光环另叠半透明。
using UnityEngine;

namespace Kitbash.Weapons
{
    public static class WeaponTheme
    {
        public static Color QColor(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.KnightSword: return new Color(1.00f, 0.78f, 0.12f, 1f);   // 金
                case WeaponType.Spear: return new Color(0.12f, 0.55f, 1.00f, 1f);         // 蓝
                case WeaponType.Axe: return new Color(1.00f, 0.12f, 0.10f, 1f);           // 红
                default: return new Color(1.00f, 0.43f, 0.04f, 1f);                       // 橙（太刀）
            }
        }

        /// <summary>Q 释放光环：主题色鲜艳、但整体半透明（alpha 0.62~0.68），扩大后仍能清楚辨认角色动作。</summary>
        public static Color QRingColor(WeaponType type)
        {
            Color c = QColor(type);
            c.a = 0.64f;
            return c;
        }
    }
}
