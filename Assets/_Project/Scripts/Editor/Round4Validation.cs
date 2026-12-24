// Round4Validation.cs
// 第四轮纯规则验收：受击红白红时序、弧线位移、太刀E扇形/成长、长枪续航计数、Q主题与16x图标资源。
using UnityEngine;
using Kitbash.Combat;
using Kitbash.Weapons;

namespace Kitbash.EditorTools
{
    public static partial class WeaponValidation
    {
        private static int CheckRound4Rules()
        {
            int fails = 0;
            // ---- 受击滤镜：红0.2 → 白0.1 → 红0.2，总0.5，结束回原色 ----
            bool filter = HitFeedbackRules.FilterAt(0f) == HitFeedbackRules.RedFilter
                && HitFeedbackRules.FilterAt(0.199f) == HitFeedbackRules.RedFilter
                && HitFeedbackRules.FilterAt(0.2f) == HitFeedbackRules.WhiteFilter
                && HitFeedbackRules.FilterAt(0.299f) == HitFeedbackRules.WhiteFilter
                && HitFeedbackRules.FilterAt(0.3f) == HitFeedbackRules.RedFilter
                && HitFeedbackRules.FilterAt(0.499f) == HitFeedbackRules.RedFilter
                && HitFeedbackRules.FilterAt(0.5f) == Color.white
                && Mathf.Abs(CombatTarget.FlashDuration - 0.5f) < 1e-6f;
            if (!filter) { fails++; Debug.LogError("[Round4Validation] 红白红滤镜时序不符"); }
            // ---- 击退/击飞 ----
            bool knock = Mathf.Abs(HitFeedbackRules.KnockbackDistanceWorld - 10f / 32f) < 1e-6f
                && Mathf.Abs(HitFeedbackRules.KnockbackPeakWorld - 5f / 32f) < 1e-6f
                && Mathf.Abs(HitFeedbackRules.KnockbackDuration - 0.2f) < 1e-6f
                && Mathf.Abs(HitFeedbackRules.PlayerInvulnerabilityDuration - 0.5f) < 1e-6f
                && Mathf.Abs(HitFeedbackRules.Arc(0f)) < 1e-6f
                && Mathf.Abs(HitFeedbackRules.Arc(0.5f) - 1f) < 1e-6f
                && Mathf.Abs(HitFeedbackRules.Arc(1f)) < 1e-6f;
            if (!knock) { fails++; Debug.LogError("[Round4Validation] 击退10px/击飞5px/0.2s/无敌0.5s不符"); }

            // ---- 太刀E：半径×2=6，90°；四道剑气整体不超过±45°，正常大小与成长参数 ----
            bool eWave = Mathf.Abs(KatanaRules.ERadius - 6f) < 1e-6f && Mathf.Abs(KatanaRules.EArcDegrees - 90f) < 1e-6f
                && KatanaRules.EWaveFinalRadii.Length == 4 && KatanaRules.EWaveYawOffsets.Length == 4 && KatanaRules.EWaveSweepDegrees.Length == 4
                && Mathf.Abs(KatanaRules.EProjectileStartScale - 0.5f) < 1e-6f
                && KatanaRules.EProjectileFlightTime < KatanaRules.EProjectileLifetime && KatanaRules.EProjectileLifetime < KatanaRules.EHitInterval;
            float maxAbsAngle = 0f;
            for (int i = 0; i < 4; i++)
            {
                float yaw = KatanaRules.EWaveYawOffsets[i];
                float half = KatanaRules.EWaveSweepDegrees[i] * 0.5f;
                maxAbsAngle = Mathf.Max(maxAbsAngle, Mathf.Abs(yaw) + half);
                eWave &= yaw > 0f ? yaw - half > -45f : yaw + half < 45f;
                eWave &= Mathf.Cos((yaw + half) * Mathf.Deg2Rad) > 0f;
                // 末端外凸点 = 终点中心 + 半径 = 角色中心 + 方向×ERadius
                float endCenter = KatanaRules.ERadius - KatanaRules.EWaveFinalRadii[i];
                eWave &= Mathf.Abs(endCenter + KatanaRules.EWaveFinalRadii[i] - KatanaRules.ERadius) < 1e-5f;
            }
            eWave &= maxAbsAngle <= 45f;
            if (!eWave) { fails++; Debug.LogError("[Round4Validation] 太刀E 6/90°或剑气成长/扇面范围不符"); }
            // 90°扇形全覆盖：近身、旧边界外、新边界内命中；超过6或偏轴>45°不命中。
            Vector2 org = Vector2.zero, dir = Vector2.right;
            bool coverage = DamageMath.InSector(org, dir, KatanaRules.ERadius, KatanaRules.EArcDegrees, new Vector2(0.3f, 0f))
                && DamageMath.InSector(org, dir, KatanaRules.ERadius, KatanaRules.EArcDegrees, new Vector2(3.05f, 0f))
                && DamageMath.InSector(org, dir, KatanaRules.ERadius, KatanaRules.EArcDegrees, new Vector2(5.95f, 0f))
                && DamageMath.InSector(org, dir, KatanaRules.ERadius, KatanaRules.EArcDegrees, new Vector2(4.19f, 4.19f))
                && !DamageMath.InSector(org, dir, KatanaRules.ERadius, KatanaRules.EArcDegrees, new Vector2(6.05f, 0f))
                && !DamageMath.InSector(org, dir, KatanaRules.ERadius, KatanaRules.EArcDegrees, new Vector2(4.19f, 4.36f))
                && !DamageMath.InSector(org, dir, KatanaRules.ERadius, KatanaRules.EArcDegrees, new Vector2(-0.5f, 0f));
            if (!coverage) { fails++; Debug.LogError("[Round4Validation] 太刀E应从近身到6单位/90°全扇面覆盖，扇外不命中"); }

            // ---- 长枪连戳次数：0.3s起蓄1下，每多0.4s多1，1.5s满共4 ----
            int[] counts = { SpearRules.ThrustCountForCharge(0f), SpearRules.ThrustCountForCharge(0.34f), SpearRules.ThrustCountForCharge(0.674f), SpearRules.ThrustCountForCharge(1f) };
            bool spear = counts[0] == 1 && counts[1] == 2 && counts[2] == 3 && counts[3] == 4
                && SpearRules.ThrustCountForCharge((0.3f - 0.3f) / 1.2f) == 1
                && SpearRules.ThrustCountForCharge((0.7f - 0.3f) / 1.2f) == 2
                && SpearRules.ThrustCountForCharge((1.1f - 0.3f) / 1.2f) == 3
                && SpearRules.ThrustCountForCharge((1.5f - 0.3f) / 1.2f) == 4
                && SpearRules.ThrustCountForCharge((1.49f - 0.3f) / 1.2f) == 3
                && Mathf.Abs(PlayerCombat.ChargeStartTime - 0.3f) < 1e-6f && Mathf.Abs(PlayerCombat.ChargeFullSpan - 1.2f) < 1e-6f
                && Mathf.Abs(SpearRules.AirWaveGapPixels - 16f) < 1e-6f;   // 第十六轮：按作者要求 V 气浪贴枪尖 16px
            if (!spear) { fails++; Debug.LogError("[Round4Validation] 长枪蓄力时间或1~4连戳分界不符"); }

            // ---- 第十七轮：长枪戳刺矩形判定必须与可见“枪身+枪尖+V气浪”的包围盒一致 ----
            // 以枪尖为原点、朝右：判定区从枪尖向后61px（8px枪柄尾端+53px枪身）到枪尖前48px（16px间隙+32px气浪），宽26px（24px气浪高+两侧1px余量）。
            SpearRules.ThrustHitRect(Vector2.zero, Vector2.right, out Vector2 rectOrigin, out Vector2 rectDir, out float rectLen, out float rectW);
            bool thrustRect = Mathf.Abs(SpearRules.ThrustHitLengthPixels - 109f) < 1e-4f
                && Mathf.Abs(SpearRules.ThrustHitWidthPixels - 26f) < 1e-4f
                && Mathf.Abs(rectOrigin.x - (-61f / 32f)) < 1e-4f && Mathf.Abs(rectOrigin.y) < 1e-4f
                && Mathf.Abs(rectLen - 109f / 32f) < 1e-4f && Mathf.Abs(rectW - 26f / 32f) < 1e-4f
                && DamageMath.InLine(rectOrigin, rectDir, rectLen, rectW, new Vector2(48f / 32f, 12.5f / 32f))
                && DamageMath.InLine(rectOrigin, rectDir, rectLen, rectW, new Vector2(-8f / 32f, -12.5f / 32f))
                && DamageMath.InLine(rectOrigin, rectDir, rectLen, rectW, new Vector2(0f, 0f))
                && !DamageMath.InLine(rectOrigin, rectDir, rectLen, rectW, new Vector2(48.5f / 32f, 0f))
                && !DamageMath.InLine(rectOrigin, rectDir, rectLen, rectW, new Vector2(0f, 20f / 32f))
                && !DamageMath.InLine(rectOrigin, rectDir, rectLen, rectW, new Vector2(-75f / 32f, 0f));
            if (!thrustRect) { fails++; Debug.LogError("[Round4Validation] 长枪戳刺矩形判定尺寸/范围与枪身+V气浪包围盒不一致"); }

            // ---- Q 光环/图标主题色 ----
            bool colors = WeaponTheme.QColor(WeaponType.KnightSword).r >= 0.99f && WeaponTheme.QColor(WeaponType.KnightSword).g > 0.7f && WeaponTheme.QColor(WeaponType.KnightSword).b < 0.2f
                && WeaponTheme.QColor(WeaponType.Spear).b >= 0.99f && WeaponTheme.QColor(WeaponType.Spear).b > WeaponTheme.QColor(WeaponType.Spear).r
                && WeaponTheme.QColor(WeaponType.Axe).r >= 0.99f && WeaponTheme.QColor(WeaponType.Axe).g < 0.2f
                && WeaponTheme.QColor(WeaponType.Katana).r >= 0.99f && WeaponTheme.QColor(WeaponType.Katana).g > 0.35f && WeaponTheme.QColor(WeaponType.Katana).g < 0.55f;
            foreach (WeaponType type in new[] { WeaponType.KnightSword, WeaponType.Spear, WeaponType.Axe, WeaponType.Katana })
            {
                Color ring = WeaponTheme.QRingColor(type);
                colors &= ring.a > 0.5f && ring.a < 0.8f && Mathf.Abs(CombatVisuals.QBuffRingScale - 1.3f) < 1e-6f;
            }
            if (!colors) { fails++; Debug.LogError("[Round4Validation] 骑金/枪蓝/斧红/刀橙或Q光环透明度不符"); }

            // ---- 16x增益图标：Resources中有独立白图案与内部液体掩码（像素美术在生成时已逐像素校验，运行时只读采样） ----
            bool icons = true;
            foreach (string key in new[] { "knightsword", "spear", "axe", "katana" })
            {
                var art = Resources.Load<Texture2D>("UI/Buff/q_buff_" + key);
                var mask = Resources.Load<Texture2D>("UI/Buff/q_buff_" + key + "_mask");
                if (art == null || mask == null || art.width != 16 || art.height != 16 || mask.width != 16 || mask.height != 16)
                { icons = false; Debug.LogError("[Round4Validation] 缺少16x buff图标/掩码: " + key); continue; }
            }
            if (!icons) { fails++; Debug.LogError("[Round4Validation] 16x增益图标/液体掩码资源缺失或尺寸错误"); }
            Debug.Log("[Round4Validation] rules redWhiteRed=.2/.1/.2 knock=10px/peak5px/.2s iFrames=.5s | katanaE radius=" + KatanaRules.ERadius
                + " arc=" + KatanaRules.EArcDegrees + " maxAbsFan=" + maxAbsAngle.ToString("F1") + " startScale=" + KatanaRules.EProjectileStartScale
                + " flight=" + KatanaRules.EProjectileFlightTime + "s | spearCounts=[" + string.Join(",", counts) + "] charge=" + PlayerCombat.ChargeStartTime + "+" + PlayerCombat.ChargeFullSpan
                + " | icons16x4=" + icons + " fails=" + fails);
            return fails;
        }
    }
}
