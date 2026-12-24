// Round3Validation.cs
// 验证第三轮替换后的七个游戏音效确实导入为新版素材（用时长/频谱处理后的特征区间，防止误留旧文件）。
using UnityEngine;

namespace Kitbash.EditorTools
{
    public static partial class WeaponValidation
    {
        private static int CheckRound3AudioRevisions()
        {
            int fails = 0;
            // key, 当前版本最小/最大秒数。第四轮把 buff_q 换成3.4s竖琴+和声，holy_sword_land 换成3.9s卷积混响版。
            (string key, float min, float max)[] revised =
            {
                ("ui_click", 0.100f, 0.150f),
                ("weapon_swing", 0.240f, 0.320f),
                ("flesh_hit", 0.600f, 0.720f),
                ("buff_q", 3.200f, 3.600f),
                ("holy_sword_land", 1.880f, 2.020f),   // 第七轮：只保留落地冲击与前半段，1.95s收尾
                ("axe_e_crack", 1.750f, 2.000f),
                ("katana_iai", 0.340f, 0.480f),
            };
            foreach (var item in revised)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + item.key);
                bool ok = clip != null && clip.length >= item.min && clip.length <= item.max;
                if (!ok)
                {
                    fails++;
                    Debug.LogError("[Round3Validation] 新版音效未替换或时长异常: " + item.key + " len=" + (clip != null ? clip.length.ToString("F3") : "null"));
                }
            }
            Debug.Log("[Round3Validation] revised game-feel audio clips=" + revised.Length + " failures=" + fails);
            return fails;
        }
    }
}
