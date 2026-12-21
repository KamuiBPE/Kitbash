// DamageMath.cs
// 作用：战斗数值的纯函数——受伤向下取整、吸血向上取整、扇形/线段命中判定。
// 技巧：不依赖场景，编辑器与单元测试可直接调用；所有取整规则对应策划案 4.3。
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>战斗数学与命中形状。</summary>
    public static class DamageMath
    {
        /// <summary>角色受到的伤害 = 伤害值 × (1 − 防御%)，向下取整到整数。</summary>
        public static int DamageTaken(float rawDamage, int defensePercent)
        {
            int def = Mathf.Clamp(defensePercent, 0, 90);
            return Mathf.FloorToInt(rawDamage * (1f - def / 100f));
        }

        /// <summary>吸血量 = 造成的伤害 × 吸血率，向上取整。</summary>
        public static int LifestealHeal(int damage, int lifestealPercent)
        {
            if (damage <= 0 || lifestealPercent <= 0) return 0;
            return Mathf.CeilToInt(damage * lifestealPercent / 100f);
        }

        /// <summary>面板伤害：面板攻击力 × 倍率，四舍五入（策划案未规定，自补）。</summary>
        public static int RollDamage(int attack, float multiplier)
        {
            return Mathf.RoundToInt(attack * multiplier);
        }

        /// <summary>点是否落在以 origin 为顶点、direction 为中心线、张角 angleDeg 的扇形内。</summary>
        public static bool InSector(Vector2 origin, Vector2 direction, float radius, float angleDeg, Vector2 point)
        {
            Vector2 delta = point - origin;
            if (delta.sqrMagnitude > radius * radius) return false;
            if (delta.sqrMagnitude < 0.0001f) return true;
            float angle = Vector2.Angle(direction.sqrMagnitude > 0.0001f ? direction : Vector2.right, delta);
            return angle <= angleDeg * 0.5f;
        }

        /// <summary>
        /// 点是否落在以 center 为圆心、radius 为半径的圆内（含边界）。
        /// 第九轮反馈 #4：圣剑落点的攻击范围用这个圆形判定，圆心=剑尖落点，半径=十字边长的一半。
        /// </summary>
        public static bool InCircle(Vector2 center, float radius, Vector2 point)
        {
            Vector2 delta = point - center;
            return delta.sqrMagnitude <= radius * radius;
        }

        /// <summary>点是否落在以 origin 为起点、沿 dir 延伸的矩形（长 length、宽 width）内。</summary>
        public static bool InLine(Vector2 origin, Vector2 dir, float length, float width, Vector2 point)
        {
            Vector2 unit = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            Vector2 delta = point - origin;
            float along = Vector2.Dot(delta, unit);
            if (along < -width * 0.5f || along > length) return false;
            float perp = Mathf.Abs(Vector2.Dot(delta, new Vector2(-unit.y, unit.x)));
            return perp <= width * 0.5f;
        }
    }
}
