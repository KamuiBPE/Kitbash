// TooltipText.cs
// 作用：背包提示框的纯文本排版——只依赖字符串，方便编辑器校验换行结果。
// 规则：宽度以“一个中文字符 = 1 格”计，中文/全角标点占 1 格，半角字母数字占 0.5 格；
//       每行最多 10 个中文字符宽度。数字/字母/百分号组成的小段保持完整，句读标点不摔到下一行行首。
using System.Text;

namespace Kitbash.Weapons
{
    /// <summary>提示框中文自动换行工具（每行 10 个中文字符宽度）。</summary>
    public static class TooltipText
    {
        public const int ChineseCharsPerLine = 10;

        public static float CharWidth(char c)
        {
            return c <= 0x7F ? 0.5f : 1f;
        }

        /// <summary>一行文本按中文字符宽度计算的视觉长度（测试/排版用）。</summary>
        public static float LineWidth(string line)
        {
            if (string.IsNullOrEmpty(line)) return 0f;
            float w = 0f;
            for (int i = 0; i < line.Length; i++) w += CharWidth(line[i]);
            return w;
        }

        private static bool IsClosingPunctuation(string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            switch (token[0])
            {
                case '，': case '。': case '；': case '、': case '：': case '？': case '！':
                case '％': case '）': case '》': case '】': case '」': case '』': case '”': case '’':
                case ',': case '.': case ';': case ':': case '!': case '?': case '%': case ')': case ']':
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsAsciiWordChar(char c)
        {
            return c > 0x20 && c <= 0x7E && c != ',' && c != ';' && c != ':' && c != '!' && c != '?' && c != ')' && c != ']';
        }

        /// <summary>
        /// 按 10 个中文字符宽度换行。已有换行保留；不会在数字/字母/百分号组合中间强行断开；
        /// 逗号、句号等收尾标点允许跟在第 10 格后，但不会落到下一行开头。
        /// </summary>
        public static string Wrap(string text, int maxChineseChars = ChineseCharsPerLine)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            float max = maxChineseChars <= 0 ? ChineseCharsPerLine : maxChineseChars;
            var sb = new StringBuilder(text.Length + 16);
            float lineWidth = 0f;
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '\r') { i++; continue; }
                if (c == '\n')
                {
                    sb.Append('\n');
                    lineWidth = 0f;
                    i++;
                    continue;
                }

                string token;
                if (c > 0x20 && c <= 0x7E && IsAsciiWordChar(c))
                {
                    int start = i;
                    while (i < text.Length && IsAsciiWordChar(text[i])) i++;
                    token = text.Substring(start, i - start);
                }
                else
                {
                    token = c.ToString();
                    i++;
                }

                float w = LineWidth(token);
                if (lineWidth > 0f && lineWidth + w > max + 0.001f && !IsClosingPunctuation(token))
                {
                    sb.Append('\n');
                    lineWidth = 0f;
                }
                sb.Append(token);
                lineWidth += w;
            }
            return sb.ToString();
        }

        /// <summary>取换行后的最大行宽（不含换行符）。</summary>
        public static float MaxLineWidth(string wrapped)
        {
            float max = 0f;
            if (string.IsNullOrEmpty(wrapped)) return max;
            string[] lines = wrapped.Split('\n');
            for (int i = 0; i < lines.Length; i++) max = System.Math.Max(max, LineWidth(lines[i]));
            return max;
        }
    }
}
