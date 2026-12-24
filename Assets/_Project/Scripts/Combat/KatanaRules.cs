// KatanaRules.cs
// 作用：太刀全部数值的唯一来源。把「表现参数」与「伤害倍率」分开，编辑器校验与运行时共用同一组值。
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>太刀（首=普攻、中=格挡/招架+一闪、后=Q、末=E）的规则常量与纯数值函数。</summary>
    public static class KatanaRules
    {
        // ---------------- 首部：三段普攻（与骑士剑相同的动作节奏、后摇和倍率） ----------------
        public const int NormalHitCount = 3;
        public const float NormalDamageMultiplier = 0.7f;
        /// <summary>与骑士剑普攻同款挥击：瞄准方向居中、120° 扇区、2.6 单位刀长。</summary>
        public const float NormalArcDegrees = 120f;
        public const float NormalRadius = 2.6f;
        public const float NormalWindupSeconds = 0.12f;
        public const float NormalSwingSeconds = 0.16f;
        /// <summary>100% 攻速时的后摇；与骑士剑一样实际后摇还要除以攻速倍率。</summary>
        public const float NormalRecoverySeconds = 0.3f;

        // ---------------- 中部：格挡 / 招架 / 完美格挡 / 一闪 ----------------
        /// <summary>第六轮：无敌帧 + 完美格挡判定缩短为0.4秒；长按松手时也重新打开同样的窗口。</summary>
        public const float GuardPerfectWindow = 0.4f;
        /// <summary>短按右键的横刀动画只持续0.3秒，之后仍是0.4秒判定窗但刀已收回。</summary>
        public const float GuardPoseDuration = 0.3f;
        /// <summary>右键按住不到 0.5 秒算短按格挡；满 0.5 秒后进入招架状态，松手才开启完美判定。</summary>
        public const float GuardHoldThreshold = 0.5f;
        /// <summary>完美格挡后允许释放一闪的时限（秒）。</summary>
        public const float IaiReadyWindow = 1.0f;
        /// <summary>一闪从起步到收势的完整动画时长，期间全程无敌。</summary>
        public const float IaiDuration = 0.3f;
        /// <summary>一闪基础伤害倍率 150%。</summary>
        public const float IaiBaseMultiplier = 1.5f;
        /// <summary>一闪命中走廊：在突进位移之外再向前延伸的刀刃长度、以及走廊半宽的两倍。</summary>
        public const float IaiPathReach = 1.25f;
        public const float IaiPathWidth = 2.0f;

        // ---------------- 后部：Q 居合势 ----------------
        public const int QSkillCost = 10;
        public const float IaiBuffDuration = 10.0f;
        /// <summary>Q 期间一闪增伤 +50%，按乘算：150% × 150% = 225%，不是 150% + 50%。</summary>
        public const float IaiBuffMultiplier = 1.5f;

        // ---------------- 末部：E 四连斩 ----------------
        public const int ESkillCost = 10;
        public const int EHitCount = 4;
        /// <summary>每一段斩击基础倍率 90%。</summary>
        public const float EBaseMultiplier = 0.9f;
        /// <summary>每次出刀后隔 0.18s 再出下一刀；刀先向前再收回，命中/刀光落在前伸顶点，四段严格依次出现。</summary>
        public const float EHitInterval = 0.18f;
        /// <summary>E 只挥刀不移动人物：刀身自身沿朝向前伸的短距离（世界单位）。</summary>
        public const float EWeaponLunge = 0.58f;
        /// <summary>第四轮：E 的伤害范围改为朝鼠标方向居中的90°扇形，半径翻倍：3.0→6.0世界单位（192px）。</summary>
        public const float EArcDegrees = 90f;
        public const float ERadius = 6.0f;
        /// <summary>E 剑气从太刀处飞出时的尺寸倍率（正常大小的一半），到技能末端成长到1.0。</summary>
        public const float EProjectileStartScale = 0.5f;
        /// <summary>新月两翼的回钩端离精灵中心约为当前半径的77%；起点让这条后缘正好贴着刀尖，视觉上确实从太刀生出。</summary>
        public const float EProjectileRearExtentFactor = 0.77f;
        /// <summary>每道剑气：起于本拍开始时刀尖，飞行0.144s到达末端并长到正常大小，随后0.028s淡出，总寿命0.172s（仍小于0.18s节拍，不会叠出两道）。</summary>
        public const float EProjectileFlightTime = 0.144f;
        public const float EProjectileLifetime = 0.172f;
        /// <summary>
        /// 四道剑气的正常大小（世界半径，沿用原来四刀由浅到深的尺寸）与扇面朝向。
        /// 所有 yaw±sweep/2 都落在鼠标方向左右±44.5°以内：合起来是一把整体朝鼠标、约90°的扇，不再向上下/后方乱散。
        /// </summary>
        public static readonly float[] EWaveFinalRadii = { 2.05f, 2.15f, 2.30f, 2.58f };
        public static readonly float[] EWaveYawOffsets = { -15.5f, 15.5f, -6f, 6f };
        public static readonly float[] EWaveSweepDegrees = { 58f, 58f, 62f, 64f };

        /// <summary>一次实际命中时的最终倍率：Q 的 +50% 以乘法叠加在一闪/被视为一闪的 E 上。</summary>
        public static float EffectiveIaiMultiplier(bool iaiBuffActive)
        {
            return IaiBaseMultiplier * (iaiBuffActive ? IaiBuffMultiplier : 1f);
        }

        /// <summary>E 每段的最终倍率：只有 Q 效果持续期间才被视作一闪并吃到 ×1.5 的乘算增伤。</summary>
        public static float EffectiveESlashMultiplier(bool iaiBuffActive)
        {
            return EBaseMultiplier * (iaiBuffActive ? IaiBuffMultiplier : 1f);
        }
    }
}
