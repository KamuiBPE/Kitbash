// PixelArtImporter.cs
// 作用：对 Assets/_Project/Art 下的所有贴图统一套用像素画导入设置（Point、无压缩、PPU 32、无 mipmap）。
// 技巧：AssetPostprocessor 在导入前拦截，避免每张图手工改 Import Settings；M3 导入武器 PNG 时直接生效。
using UnityEditor;
using UnityEngine;

namespace Kitbash.EditorTools
{
    /// <summary>像素素材统一导入规则。</summary>
    public class PixelArtImporter : AssetPostprocessor
    {
        private const string ArtFolder = "/_Project/Art/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains(ArtFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;

            // 平铺用的图必须用 FullRect 网格，否则 Tiled 绘制会缺块；该字段在 TextureImporterSettings 上
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }
    }
}
