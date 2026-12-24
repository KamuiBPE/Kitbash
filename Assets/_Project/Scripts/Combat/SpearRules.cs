// SpearRules.cs
// 第四轮长枪重击（原地直线连戳）与戳刺气浪的共享参数。
using UnityEngine;

namespace Kitbash.Combat
{
    public static class SpearRules
    {
        /// <summary>像太刀 E 的节拍：每 0.18s 一枪，枪到最前（中间点）命中并生成气浪。</summary>
        public const float HeavyThrustBeat = 0.18f;
        public const int HeavyMaxThrusts = 4;
        /// <summary>只移动武器贴图，角色本体与刚体完全不动。</summary>
        public const float HeavyWeaponLunge = 0.92f;
        /// <summary>第六轮按新说明：蓄力连戳每枪70%；至多4枪=280%。</summary>
        public const float HeavyPerThrustMultiplier = 0.7f;
        public const float HeavyHitWidth = 1.4f;
        /// <summary>戳刺直线必达距离：从角色中心沿朝向，覆盖武器长度与向前推出的一小段。</summary>
        public const float HeavyThrustReach = 3.2f;
        public const float HolyDashMultiplier = 0.8f;

        /// <summary>V 形气浪内凹（靠枪尖一侧）与枪尖之间的空隙：8 游戏像素。</summary>
        public const float AirWaveGapPixels = 8f;
        public const float AirWaveGapWorld = AirWaveGapPixels / PixelArt.PPU;
        public const float AirWaveDuration = 0.16f;

        /// <summary>
        /// 蓄力进度 0..1 → 戳刺次数：0 为1次；每完成三分之一进度（基础蓄力跨度1.2s的三分之一=0.4s）多1次；满进度4次。
        /// 用极小的正容差吸收浮点末位，确保恰好在0.3/0.7/1.1/1.5秒释放时得到1/2/3/4次。
        /// </summary>
        public static int ThrustCountForCharge(float ratio)
        {
            ratio = Mathf.Clamp01(ratio);
            int extra = Mathf.FloorToInt(ratio * (HeavyMaxThrusts - 1) + 0.0001f);
            return Mathf.Clamp(1 + extra, 1, HeavyMaxThrusts);
        }
    }
}
