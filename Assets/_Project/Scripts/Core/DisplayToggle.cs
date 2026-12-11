// DisplayToggle.cs
// 作用：F11 在全屏 1920×1080（640×360 的 3 倍）与窗口 1280×720（2 倍）之间切换。
// 技巧：Screen.SetResolution 只在构建后的播放器生效；编辑器里点 Play 不受影响。
using UnityEngine;

namespace Kitbash
{
    /// <summary>只负责分辨率切换，避免玩家在非整数倍分辨率下看到糊掉的像素。</summary>
    public class DisplayToggle : MonoBehaviour
    {
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F11))
            {
                Toggle();
            }
        }

        private static void Toggle()
        {
            bool isFullscreen = Screen.fullScreenMode == FullScreenMode.FullScreenWindow;
            if (isFullscreen)
            {
                // 窗口模式：1280×720 = 640×360 的 2 倍
                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            }
            else
            {
                // 全屏模式：1920×1080 = 640×360 的 3 倍
                Screen.SetResolution(1920, 1080, FullScreenMode.FullScreenWindow);
            }
        }
    }
}
