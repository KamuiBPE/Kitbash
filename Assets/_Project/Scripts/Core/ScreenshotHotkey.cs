// ScreenshotHotkey.cs
// 作用：F12 在游戏根目录 Screenshots/ 下保存一张原生分辨率截图，方便 Agent 与美术核对像素完美效果。
// 技巧：ScreenCapture.CaptureScreenshot 直接抓渲染结果，不受 Windows 125% 缩放影响，像素块可逐格检查。
using System;
using System.IO;
using UnityEngine;

namespace Kitbash
{
    /// <summary>调试用截图快捷键，后续可保留在设置页的“按键说明”里或不对外暴露。</summary>
    public class ScreenshotHotkey : MonoBehaviour
    {
        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.F12)) return;

            // 构建后 Application.dataPath 指向 Kitbash_Data，向上一级就是游戏根目录
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
            Directory.CreateDirectory(dir);

            string file = Path.Combine(dir, "shot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[Kitbash] screenshot saved: " + file);
        }
    }
}
