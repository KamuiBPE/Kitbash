// HitFeedbackRules.cs
// 第四轮受击反馈的唯一参数表：红→白→红滤镜、受击弧线击退、玩家受击无敌。
using UnityEngine;

namespace Kitbash.Combat
{
    public static class HitFeedbackRules
    {
        public const float FirstRedDuration = 0.2f;
        public const float WhiteDuration = 0.1f;
        public const float SecondRedDuration = 0.2f;
        public const float TotalDuration = FirstRedDuration + WhiteDuration + SecondRedDuration; // 0.5s

        /// <summary>受击闪红：仍走现有 SpriteRenderer 颜色滤镜（乘以高红、低绿蓝的 HDR 色调）。</summary>
        public static readonly Color RedFilter = new Color(3f, 0.26f, 0.26f, 1f);
        /// <summary>受击闪白：沿用现有的 &gt;1 颜色乘法，把贴图提亮为白。</summary>
        public static readonly Color WhiteFilter = new Color(3f, 3f, 3f, 1f);

        /// <summary>普通受击/小怪的被击退距离；被击飞的最高点；整套弧线运动时长。</summary>
        public const float KnockbackPixels = 10f;
        public const float KnockbackPeakPixels = 5f;
        public const float KnockbackDuration = 0.2f;
        public const float KnockbackDistanceWorld = KnockbackPixels / PixelArt.PPU;
        public const float KnockbackPeakWorld = KnockbackPeakPixels / PixelArt.PPU;
        /// <summary>玩家受击后的无敌时间与整套红白红滤镜相同：从受击帧起 0.5s。</summary>
        public const float PlayerInvulnerabilityDuration = TotalDuration;

        /// <summary>按受击已过时间返回滤镜颜色：[0,.2)红，[.2,.3)白，[.3,.5)红，结束恢复原本颜色。</summary>
        public static Color FilterAt(float elapsed)
        {
            if (elapsed < 0f) elapsed = 0f;
            if (elapsed < FirstRedDuration) return RedFilter;
            if (elapsed < FirstRedDuration + WhiteDuration) return WhiteFilter;
            if (elapsed < TotalDuration) return RedFilter;
            return Color.white;
        }

        /// <summary>归一化时间 t∈[0,1] 的离地弧线系数：起落为0、正中达到1（即最高5px）。</summary>
        public static float Arc(float t)
        {
            t = Mathf.Clamp01(t);
            return 4f * t * (1f - t);
        }
    }
}
