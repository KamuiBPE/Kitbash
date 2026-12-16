// LightFx.cs
// 作用：篝火逐帧动画（4 帧循环）。
// 第七轮 #1：火把和所有暖光/光影滤镜已移除，这里只保留篝火自身的帧动画。
using UnityEngine;

namespace Kitbash.World
{
    /// <summary>篝火逐帧动画（4 帧循环）。</summary>
    public class CampfireAnim : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private float _t;
        private float _fps = 8f;

        public void Init(SpriteRenderer sr, float fps = 8f)
        {
            _sr = sr;
            _fps = fps;
            Apply(0);
        }

        private void Update()
        {
            _t += Time.deltaTime * _fps;
            Apply(Mathf.FloorToInt(_t));
        }

        private void Apply(int frame)
        {
            if (_sr != null) _sr.sprite = PixelArt.CampfireFrame(frame);
        }
    }
}
