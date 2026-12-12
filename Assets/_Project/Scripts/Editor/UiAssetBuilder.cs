// UiAssetBuilder.cs
// 作用：uGUI + TMP 迁移的资源前置——导入 TMP 必需资源，并从像素字体 ark12.ttf 烘焙一个 TMP 字体资产。
// 技巧：ProjectSetup.Setup() 里调用，所以 batchmode 构建前会自动补齐，换机器/新克隆也不会缺 TMP Settings。
// 注意：TMP 的 "Essential Resources" 没导入时，运行时 TMP_Text 会报 TMP Settings 缺失并退化成无字体，
//       所以这一步是 uGUI 迁移的硬前提，不能省。
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Kitbash.EditorTools
{
    /// <summary>UI 相关资源的一键生成入口。</summary>
    public static class UiAssetBuilder
    {
        /// <summary>TMP Essential Resources 导入后的标志性资产。</summary>
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        /// <summary>像素中文字体（Ark Pixel 12px）源文件。</summary>
        private const string SourceFontPath = "Assets/_Project/Resources/Fonts/ark12.ttf";

        /// <summary>烘焙出来的 TMP 字体资产。</summary>
        public const string PixelFontAssetPath = "Assets/_Project/Resources/UI/ArkPixel12.asset";

        [MenuItem("Kitbash/Rebuild UI Assets")]
        public static void Build()
        {
            EnsureTmpEssentials();
            EnsurePixelFontAsset();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Kitbash] UI 资源就绪：TMP Essentials + 像素字体资产。");
        }

        /// <summary>
        /// 检查 TMP Essential Resources 是否就位。
        /// 注意：不要试图用 AssetDatabase.ImportPackage(..., interactive:false) 在 batchmode 里补，
        /// 实测不报错但文件不落盘；工程用的是 Tools/import_tmp_essentials.py 直接解包 unitypackage。
        /// </summary>
        public static void EnsureTmpEssentials()
        {
            if (File.Exists(TmpSettingsPath))
            {
                return;
            }

            Debug.LogError(
                "[Kitbash] 缺少 TMP Essential Resources（" + TmpSettingsPath + "）。" +
                "请先运行：python Tools/import_tmp_essentials.py");
        }

        /// <summary>
        /// 把 ark12.ttf 烘焙成 TMP 字体资产。
        /// 用 RASTER（位图）而不是 SDF：像素字体要的是 1:1 硬边，SDF 会把笔画糊成渐变。
        /// 采样点大小取字体原生 12px，UI 侧所有字号都用 12 的整数倍即可保持锐利。
        /// </summary>
        public static void EnsurePixelFontAsset()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null)
            {
                Debug.LogError("[Kitbash] 找不到像素字体源文件：" + SourceFontPath);
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PixelFontAssetPath) != null)
            {
                Debug.Log("[Kitbash] 像素字体资产已存在，跳过烘焙：" + PixelFontAssetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(PixelFontAssetPath));

            // 采样 12px + RASTER_HINTED，这是实测下来最稳的一档：
            // - RASTER（不带 hinting）：1.5 倍重采样时字形被横向切片，明显更差；
            // - SDFAA(24px)：不切片，但会把像素字的硬边糊掉，观感与位图版几乎一致，没有收益；
            // - RASTER_HINTED：字形完整、硬边，是当前效果最好的一档。
            var fontAsset = TMP_FontAsset.CreateFontAsset(
                source,
                12,                                  // samplingPointSize：与字体原生像素高度一致
                2,                                   // atlasPadding
                GlyphRenderMode.RASTER_HINTED,
                1024, 1024,
                AtlasPopulationMode.Dynamic,
                true);

            if (fontAsset == null)
            {
                Debug.LogError("[Kitbash] TMP 字体资产创建失败。");
                return;
            }

            fontAsset.name = "ArkPixel12";

            // 先落盘宿主资产，再把图集/材质作为子资产挂进去。
            // 顺序不能反：AddObjectToAsset 需要一个已存在的资产路径，否则子资产会丢，
            // 运行时 TMP 加载字体时就会在 LoadFontAsset() 里 NRE。
            AssetDatabase.CreateAsset(fontAsset, PixelFontAssetPath);

            if (fontAsset.atlasTextures != null)
            {
                foreach (var atlas in fontAsset.atlasTextures)
                {
                    if (atlas == null) continue;
                    atlas.name = fontAsset.name + " Atlas";
                    atlas.filterMode = FilterMode.Point;   // 像素字体不要双线性
                    AssetDatabase.AddObjectToAsset(atlas, PixelFontAssetPath);
                }
            }

            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, PixelFontAssetPath);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Kitbash] 已烘焙像素字体资产：" + PixelFontAssetPath);
        }
    }
}
