// SpearRules.cs
// 第四轮长枪重击（原地直线连戳）与戳刺气浪的共享参数。
using UnityEngine;
using Kitbash.Weapons;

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
        /// <summary>神器追加的“隐形长枪判定”沿用旧线宽（无对应可见长枪特效时使用）。</summary>
        public const float HeavyHitWidth = 1.4f;
        /// <summary>神器追加的“隐形长枪判定”沿用旧线长（无对应可见长枪特效时使用）。</summary>
        public const float HeavyThrustReach = 3.2f;
        public const float HolyDashMultiplier = 0.8f;

        /// <summary>
        /// V 形气浪后缘（精灵左端锚点）与枪尖之间的空隙：16 游戏像素。
        /// 气浪在存活期间每帧跟随枪尖当前位置，枪身收回时也保持这 16px，不会被甩在远处。
        /// </summary>
        public const float AirWaveGapPixels = 16f;
        public const float AirWaveGapWorld = AirWaveGapPixels / PixelArt.PPU;
        public const float AirWaveDuration = 0.16f;

        // ---------------- 长枪戳刺的矩形命中判定（第十七轮：完全按可见特效包围盒） ----------------

        /// <summary>V 形气浪贴图尺寸：32×24 游戏像素（与 CombatVisuals.BuildSpearAirWaveSprite 一致）。</summary>
        public const float AirWaveSpriteWidthPixels = 32f;
        public const float AirWaveSpriteHeightPixels = 24f;
        public const float AirWaveSpriteWidthWorld = AirWaveSpriteWidthPixels / PixelArt.PPU;

        /// <summary>从武器旋转轴（末件中心）到枪尖的长度：53 游戏像素，与 WeaponView.BladeLength 完全相同。</summary>
        public const float WeaponBladeLengthPixels = WeaponView.BladeLength * PixelArt.PPU;
        /// <summary>武器旋转轴到枪柄最尾端（末件贴图下半）的长度：8 游戏像素。</summary>
        public const float WeaponTailPixels = 8f;

        /// <summary>矩形判定宽度：V 气浪高度 24px + 左右各 1px 余量 = 26px；刚好把整条 V 气浪包住。</summary>
        public const float ThrustHitPaddingPixels = 1f;
        public const float ThrustHitWidthPixels = AirWaveSpriteHeightPixels + ThrustHitPaddingPixels * 2f;
        public const float ThrustHitWidthWorld = ThrustHitWidthPixels / PixelArt.PPU;
        /// <summary>
        /// 矩形判定长度：枪柄尾端→枪尖 61px（8+53）+ 气浪与枪尖间隙 16px + V 气浪贴图沿朝向宽度 32px = 109px。
        /// 即从枪柄最尾端一直包到 V 气浪最前端。
        /// </summary>
        public const float ThrustHitLengthPixels = WeaponTailPixels + WeaponBladeLengthPixels + AirWaveGapPixels + AirWaveSpriteWidthPixels;
        public const float ThrustHitLengthWorld = ThrustHitLengthPixels / PixelArt.PPU;

        /// <summary>
        /// 按“此刻枪尖世界坐标”求长枪戳刺的矩形命中区：起点 = 枪尖向回 61px（枪柄尾端），
        /// 沿朝向长 109px（最前端 = 枪尖 + 16px 气浪间隙 + 32px 气浪宽度），宽 26px，中心线就是枪身/气浪的朝向线。
        /// 气浪跟随当前枪尖，所以该矩形与可见的“枪身+枪尖+V气浪”完全贴合。
        /// </summary>
        public static void ThrustHitRect(Vector2 currentTipWorld, Vector2 direction, out Vector2 origin, out Vector2 dir, out float length, out float width)
        {
            dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            origin = currentTipWorld - dir * ((WeaponTailPixels + WeaponBladeLengthPixels) / PixelArt.PPU);
            length = ThrustHitLengthWorld;
            width = ThrustHitWidthWorld;
        }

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
