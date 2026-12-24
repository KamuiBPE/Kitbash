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
            // key, 当前版本最小/最大秒数。第十轮：holy_sword_land 重制为纯金属/石头撞击+短金属余震（去乐声，1.30s≤1.5s）；
            // axe_e_crack 只保留前半段裂地（0.98s，后段余韵切掉）；buff_q 仍是第八轮的前半上扬段约1.05s。
            (string key, float min, float max)[] revised =
            {
                ("ui_click", 0.100f, 0.150f),
                ("weapon_swing", 0.240f, 0.320f),
                ("flesh_hit", 0.600f, 0.720f),
                ("buff_q", 0.980f, 1.120f),
                ("holy_sword_land", 1.200f, 1.360f),   // 第十轮：去乐声重制，1.30s（≤1.5s）
                ("axe_e_crack", 0.920f, 1.040f),       // 第十轮：只留前半段裂地，0.98s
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
