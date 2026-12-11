// LoadingScreen.cs
// 作用：10.1 的加载动画——白屏 + 屏幕中央偏下的进度条，进入游戏/下一层时短暂显示。
// 技巧：全部用 unscaledTime，即使 timeScale=0 也能正常推进；白屏期间屏蔽输入。
using UnityEngine;
using Kitbash.UI;

namespace Kitbash.UI
{
    /// <summary>白屏加载条。放在较高的执行顺序，保证盖在 HUD 之上。</summary>
    [DefaultExecutionOrder(1000)]
    public class LoadingScreen : MonoBehaviour
    {
        public bool IsShowing { get; private set; }

        private float _duration = 0.7f;
        private float _elapsed;

        public void Show(float duration = 0.7f)
        {
            _duration = Mathf.Max(0.2f, duration);
            _elapsed = 0f;
            IsShowing = true;
        }

        private void Update()
        {
            if (!IsShowing) return;
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= _duration) IsShowing = false;
        }

        private void OnGUI()
        {
            if (!IsShowing) return;

            float scale = Screen.height / 1080f;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), Color.white);

            var barBack = new Rect(Screen.width * 0.5f - 300f * scale, Screen.height * 0.62f, 600f * scale, 22f * scale);
            Fill(barBack, new Color(0.85f, 0.85f, 0.87f));
            Fill(new Rect(barBack.x + 2f, barBack.y + 2f,
                (barBack.width - 4f) * Mathf.Clamp01(_elapsed / _duration), barBack.height - 4f),
                new Color(0.25f, 0.45f, 0.75f));

            var style = UIFont.Label(Mathf.RoundToInt(24f * scale), new Color(0.35f, 0.4f, 0.5f), TextAnchor.MiddleCenter);
            GUI.Label(new Rect(0f, barBack.y - 46f * scale, Screen.width, 40f * scale), "加载中…", style);
        }

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
