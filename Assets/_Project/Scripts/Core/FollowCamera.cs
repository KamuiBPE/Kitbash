// FollowCamera.cs
// 作用：相机跟随玩家，并把相机位置吸附到 1/32 世界单位（= 1 个游戏像素）的栅格上。
// 技巧：LateUpdate 里 Round 到像素栅格，配合 Pixel Perfect Camera 的 Pixel Snapping，避免移动时画面出现半像素抖动。
using UnityEngine;

namespace Kitbash
{
    /// <summary>
    /// 像素级跟随相机：只跟随位置，不做平滑；平滑会引入亚像素位移，和像素完美冲突。
    /// </summary>
    public class FollowCamera : MonoBehaviour
    {
        public Transform target;
        public float depth = -10f;

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 p = target.position;
            // 吸附到 1/32 单位栅格：PPU=32 时正好是一个游戏像素
            p.x = Mathf.Round(p.x * PixelArt.PPU) / PixelArt.PPU;
            p.y = Mathf.Round(p.y * PixelArt.PPU) / PixelArt.PPU;
            p.z = depth;
            transform.position = p;
        }
    }
}
