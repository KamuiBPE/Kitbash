// CombatValidation.cs
// 作用：编辑器批量验证战斗数值——受伤向下取整、吸血向上取整、伤害倍率、扇形/线段命中。
// 技巧：纯函数直接断言，对应策划案 4.3 的两个例子。
using UnityEditor;
using UnityEngine;
using Kitbash.Combat;

namespace Kitbash.EditorTools
{
    /// <summary>战斗数学的自动化验收。</summary>
    public static class CombatValidation
    {
        [MenuItem("Kitbash/Validate Combat Math")]
        public static void Run()
        {
            int failures = 0;

            // 4.3 例 1：防御折算后 5.1~5.9 都应算 5
            float[] incoming = { 5.1f, 5.3f, 5.5f, 5.7f, 5.9f };
            foreach (float raw in incoming)
            {
                int dmg = DamageMath.DamageTaken(raw, 0);
                if (dmg != 5)
                {
                    failures++;
                    Debug.LogError("[CombatValidation] 受伤取整错误 raw=" + raw + " -> " + dmg);
                }
            }

            // 4.3 例 2：吸血 1.1~1.9 都应算 2
            float[] lifesteal = { 1.1f, 1.3f, 1.5f, 1.7f, 1.9f };
            foreach (float amount in lifesteal)
            {
                int heal = DamageMath.LifestealHeal(1, Mathf.RoundToInt(amount * 100f));
                if (heal != 2)
                {
                    failures++;
                    Debug.LogError("[CombatValidation] 吸血取整错误 amount=" + amount + " -> " + heal);
                }
            }

            // 防御 50% 时 10 点伤害 → 5
            if (DamageMath.DamageTaken(10f, 50) != 5) failures++;

            // 伤害倍率：5 攻击 × 70% = 3.5 → 4（四舍五入，自补规则）
            if (DamageMath.RollDamage(5, 0.7f) != 4) failures++;
            if (DamageMath.RollDamage(5, 1.5f) != 8) failures++;
            if (DamageMath.RollDamage(5, 3.0f) != 15) failures++;

            // 扇形：正前方 2 格的敌人命中，背后不命中
            if (!DamageMath.InSector(Vector2.zero, Vector2.right, 2.2f, 120f, new Vector2(2f, 0f))) failures++;
            if (DamageMath.InSector(Vector2.zero, Vector2.right, 2.2f, 120f, new Vector2(-2f, 0f))) failures++;
            if (DamageMath.InSector(Vector2.zero, Vector2.right, 2.2f, 120f, new Vector2(3f, 0f))) failures++;

            // 线段：沿 x 轴的 7 格裂痕
            if (!DamageMath.InLine(Vector2.zero, Vector2.right, 7f, 1.2f, new Vector2(5f, 0.4f))) failures++;
            if (DamageMath.InLine(Vector2.zero, Vector2.right, 7f, 1.2f, new Vector2(5f, 1.0f))) failures++;

            Debug.Log("[CombatValidation] 完成，失败 " + failures + " 项");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
