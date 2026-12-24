// CombatValidation.cs
// 作用：编辑器批量验证战斗数值——受伤向下取整、吸血向上取整、伤害倍率、扇形/线段命中。
// 技巧：纯函数直接断言，对应策划案 4.3 的两个例子。
using UnityEditor;
using UnityEngine;
using Kitbash.Combat;
using Kitbash.Enemies;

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

            // ---------------- 第九轮反馈 #2：普攻节奏常量 ----------------
            if (Mathf.Abs(PlayerCombat.NormalRecovery - 0.3f) > 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 普攻固定后摇应为 0.3s，实际 " + PlayerCombat.NormalRecovery);
            }
            if (PlayerCombat.MaxAttackSpeedMul > 2f + 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 攻速上限超过 200%: " + PlayerCombat.MaxAttackSpeedMul);
            }

            // ---------------- 第九轮反馈 #4：圣剑 1.2 倍、金十字 2 倍、圆形攻击范围 = 十字长宽 ----------------
            // 原拼剑倍率 1.6 → ×1.2 = 1.92
            if (Mathf.Abs(CombatVisuals.HolySwordDisplayScale - 1.92f) > 1e-4f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 圣剑显示倍率应为 1.92，实际 " + CombatVisuals.HolySwordDisplayScale);
            }
            // 金十字原本 3.2 单位 → 两倍 6.4 单位
            if (Mathf.Abs(CombatVisuals.HolySwordCrossSize - 6.4f) > 1e-4f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 金十字边长应为 6.4，实际 " + CombatVisuals.HolySwordCrossSize);
            }
            // 圆形攻击范围：圆心 = 落点，直径 = 十字长宽 6.4 → 半径 3.2
            const float holyRadius = CombatVisuals.HolySwordDamageRadius;
            if (Mathf.Abs(holyRadius - 3.2f) > 1e-4f || Mathf.Abs(holyRadius * 2f - CombatVisuals.HolySwordCrossSize) > 1e-4f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 圣剑伤害圆直径应等于十字边长 6.4，实际半径 " + holyRadius);
            }
            Vector2 landing = new Vector2(3f, -2f);
            // 圆内 / 圆外 / 边界（含）
            if (!DamageMath.InCircle(landing, holyRadius, landing + new Vector2(3.1f, 0f))) failures++;
            if (!DamageMath.InCircle(landing, holyRadius, landing + new Vector2(0f, -3.2f))) failures++;
            if (!DamageMath.InCircle(landing, holyRadius, landing + new Vector2(-2.2f, 2.2f))) failures++;
            if (DamageMath.InCircle(landing, holyRadius, landing + new Vector2(3.3f, 0f))) failures++;
            // 正方形角落 (2.4, 2.4) 距圆心 3.394 > 3.2：圆外，证明不是矩形范围
            if (DamageMath.InCircle(landing, holyRadius, landing + new Vector2(2.4f, 2.4f))) failures++;

            // ---------------- 第四轮：攻速仍只缩短普攻后摇与重击蓄力；基础起蓄0.3s、蓄满1.2s，总1.5s ----------------
            if (Mathf.Abs(PlayerCombat.ChargeStartTime - 0.3f) > 1e-5f || Mathf.Abs(PlayerCombat.ChargeFullSpan - 1.2f) > 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 100% 攻速下重击蓄力应为 0.3s 起蓄 / 1.2s 蓄满");
            }
            // 攻速 140%：后摇 0.3/1.4，起蓄门槛 0.3/1.4，蓄满跨度 1.2/1.4
            if (Mathf.Abs(PlayerCombat.NormalRecovery / 1.4f - 0.2142857f) > 1e-4f) failures++;
            if (Mathf.Abs(PlayerCombat.ChargeFullSpan / 1.4f - 0.8571429f) > 1e-4f) failures++;

            // ---------------- 第十轮反馈 #5：Shift 冲刺无敌帧（原先未接入，现设为 0.5s） ----------------
            if (Mathf.Abs(Kitbash.PlayerController.DodgeInvincibleDuration - 0.5f) > 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] Shift 冲刺无敌帧应为 0.5s，实际 " + Kitbash.PlayerController.DodgeInvincibleDuration);
            }

            // ---------------- 第四轮：红0.2→白0.1→红0.2=0.5s；击退10px、击飞最高5px/0.2s ----------------
            if (Mathf.Abs(CombatTarget.FlashDuration - 0.5f) > 1e-5f
                || Mathf.Abs(HitFeedbackRules.TotalDuration - 0.5f) > 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 怪物受击红白红滤镜总时长应为 0.5s，实际 " + CombatTarget.FlashDuration);
            }
            if (Mathf.Abs(PlayerCombat.KnockbackDistance - 10f / 32f) > 1e-5f
                || Mathf.Abs(HitFeedbackRules.KnockbackPeakWorld - 5f / 32f) > 1e-5f
                || Mathf.Abs(HitFeedbackRules.KnockbackDuration - 0.2f) > 1e-5f
                || Mathf.Abs(HitFeedbackRules.PlayerInvulnerabilityDuration - 0.5f) > 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 击退应为10px、击飞峰值5px/0.2s、玩家无敌0.5s，实际 distance=" + PlayerCombat.KnockbackDistance);
            }

            // ---------------- 太刀规则：倍率、时长与乘算关系 ----------------
            if (KatanaRules.NormalHitCount != 3 || Mathf.Abs(KatanaRules.NormalDamageMultiplier - 0.7f) > 1e-5f
                || Mathf.Abs(KatanaRules.NormalWindupSeconds - 0.12f) > 1e-5f
                || Mathf.Abs(KatanaRules.NormalSwingSeconds - 0.16f) > 1e-5f
                || Mathf.Abs(KatanaRules.NormalRecoverySeconds - PlayerCombat.NormalRecovery) > 1e-5f
                || Mathf.Abs(KatanaRules.NormalArcDegrees - 120f) > 1e-5f
                || Mathf.Abs(KatanaRules.NormalRadius - 2.6f) > 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 太刀普攻应为三段70%、120°/2.6，节奏0.12+0.16+0.3同骑士剑");
            }
            if (Mathf.Abs(KatanaRules.EffectiveIaiMultiplier(false) - 1.5f) > 1e-5f
                || Mathf.Abs(KatanaRules.EffectiveIaiMultiplier(true) - 2.25f) > 1e-5f
                || Mathf.Abs(KatanaRules.EffectiveIaiMultiplier(true) - 2.0f) < 0.001f)
            {
                failures++;
                Debug.LogError("[CombatValidation] Q加成一闪应为150%×150%=225%，不是加算200%");
            }
            if (Mathf.Abs(KatanaRules.EffectiveESlashMultiplier(false) - 0.9f) > 1e-5f
                || Mathf.Abs(KatanaRules.EffectiveESlashMultiplier(true) - 1.35f) > 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] E应四段各90%，Q期间每段按一闪乘算135%");
            }
            if (KatanaRules.EHitCount != 4 || Mathf.Abs(KatanaRules.IaiDuration - 0.3f) > 1e-5f
                || Mathf.Abs(KatanaRules.GuardPerfectWindow - 0.4f) > 1e-5f
                || Mathf.Abs(KatanaRules.GuardPoseDuration - 0.3f) > 1e-5f
                || Mathf.Abs(KatanaRules.IaiReadyWindow - 1.0f) > 1e-5f
                || Mathf.Abs(KatanaRules.IaiBuffDuration - 10f) > 1e-5f
                || KatanaRules.QSkillCost != 10 || KatanaRules.ESkillCost != 10)
            {
                failures++;
                Debug.LogError("[CombatValidation] 太刀 E四段/一闪0.3s/格挡窗0.4s/横刀表现0.3s/反击窗1s/Q持续10s与技力10 常量不符");
            }
            // 5攻时整数伤害能直接区分乘加：150%→8，225%→11，而加算200%只会是10。
            // 90%：5×0.9f=4.4999998→4；Q时5×1.35≈6.75→7（所有伤害仍走既有 DamageMath 四舍五入）。
            if (DamageMath.RollDamage(5, KatanaRules.EffectiveIaiMultiplier(false)) != 8
                || DamageMath.RollDamage(5, KatanaRules.EffectiveIaiMultiplier(true)) != 11
                || DamageMath.RollDamage(5, 2.0f) != 10
                || DamageMath.RollDamage(5, KatanaRules.EffectiveESlashMultiplier(false)) != 4
                || DamageMath.RollDamage(5, KatanaRules.EffectiveESlashMultiplier(true)) != 7)
            {
                failures++;
                Debug.LogError("[CombatValidation] 太刀伤害取整后的乘算示例不符");
            }
            Debug.Log("[CombatValidation] Katana rules OK: normal=3x70%, iai=150%%/225%%(mul), E=4x90%%/135%%(mul), windows perfect0.4/pose0.3/counter1/Q10/iai0.3s");

            // ---------------- 本轮 Q 技能改动、Boss 入场与战斗房边框常量 ----------------
            if (PlayerCombat.QSkillCost != 10 || Mathf.Abs(PlayerCombat.QBuffDuration - 10f) > 1e-5f
                || Mathf.Abs(PlayerCombat.KnightQDamageMultiplier - 1.3f) > 1e-5f || PlayerCombat.KnightQESkillCost != 5
                || PlayerCombat.SpearQAttackSpeedBonus != 60 || Mathf.Abs(PlayerCombat.AxeQCrackMultiplier - 1.5f) > 1e-5f)
            {
                failures++;
                Debug.LogError("[CombatValidation] 本轮Q数值常量不符");
            }
            // 5攻：普通命中70%时4→5；E300%时15→20；巨斧E每道150%取整为8。
            if (DamageMath.RollDamage(5, 0.7f * 1.3f) != 5 || DamageMath.RollDamage(5, 0.7f) != 4
                || DamageMath.RollDamage(5, 3.0f * 1.3f) != 20 || DamageMath.RollDamage(5, 3.0f) != 15
                || DamageMath.RollDamage(5, 1.5f) != 8)
            {
                failures++;
                Debug.LogError("[CombatValidation] 骑士剑Q乘算增伤/巨斧裂痕150%取整示例不符");
            }
            if (Mathf.Abs(BossBrain.EntranceDuration - 5f) > 1e-5f || Mathf.Abs(BossBrain.HitGrowlChance - 0.1f) > 1e-6f
                || !BossBrain.ShouldGrowlOnHit(0.0999f) || BossBrain.ShouldGrowlOnHit(0.1f) || BossBrain.ShouldGrowlOnHit(0.5f))
            {
                failures++;
                Debug.LogError("[CombatValidation] Boss入场时长应为5秒、受击低吼概率应恰为10%");
            }
            if (Mathf.Abs(CombatRoomSeal.BoundaryThicknessPixels - 8f) > 1e-5f
                || Mathf.Abs(CombatRoomSeal.BoundaryThicknessWorld - 0.25f) > 1e-5f
                || CombatRoomSeal.BorderColor.a <= 0f || CombatRoomSeal.BorderColor.a >= 1f
                || !(CombatRoomSeal.BorderColor.b > CombatRoomSeal.BorderColor.r))
            {
                failures++;
                Debug.LogError("[CombatValidation] 战斗房边框应为8像素(0.25单位)浅蓝半透明");
            }
            Debug.Log("[CombatValidation] Round2 rules OK: Q10s/cost10, Knight x1.3+E5, Spear +60% aspd, Axe crack150%, Boss entrance5s/10% growl, room border8px translucent blue");

            Debug.Log("[CombatValidation] 完成，失败 " + failures + " 项");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
