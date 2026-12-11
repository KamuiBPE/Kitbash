// AutoTestRunner.cs
// 作用：命令行 -autotest 启动时自动跑一遍“静止→移动→朝向切换→闪避”并截图，用于无人值守验收。
// 技巧：通过 PlayerController 的测试注入接口驱动，不依赖窗口焦点和真实键鼠，保证截图可比对、结果可复现。
using System.Collections;
using System.IO;
using UnityEngine;

namespace Kitbash
{
    /// <summary>自动化冒烟测试：截图落在游戏根目录 Screenshots/，结束后自动退出。</summary>
    public class AutoTestRunner : MonoBehaviour
    {
        private PlayerController _player;

        public void Bind(PlayerController player)
        {
            _player = player;
        }

        private void Start()
        {
            if (_player == null) return;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            // 等一帧渲染稳定后再截第一张
            yield return new WaitForSeconds(0.8f);
            Shot("01_start");
            yield return new WaitForSeconds(0.4f);

            // 朝右上方移动：应显示背面、贴图水平翻转
            Vector2 startPos = _player.transform.position;
            _player.SetTestAimWorld(startPos + new Vector2(6f, 6f));
            _player.SetTestInput(Vector2.right);
            yield return new WaitForSeconds(1.0f);
            Shot("02_move_right_back");

            // 朝左下方 + 闪避：应显示正面朝左，HUD 无敌为 YES
            _player.SetTestAimWorld((Vector2)_player.transform.position + new Vector2(-6f, -6f));
            _player.TryDodge();
            yield return new WaitForSeconds(0.2f);
            Shot("03_dodge");

            // 停稳后再截一张，用于比对位移与最终状态
            yield return new WaitForSeconds(1.0f);
            _player.SetTestInput(Vector2.zero);
            yield return new WaitForSeconds(0.3f);
            Shot("04_settle");

            Vector3 endPos = _player.transform.position;
            Debug.Log(string.Format(
                "[AutoTest] start={0} end={1} deltaX={2:F3} charges={3}",
                startPos, endPos, endPos.x - startPos.x, _player.DodgeCharges));

            yield return new WaitForSeconds(0.4f);
            Application.Quit();
        }

        private void Shot(string tag)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, tag + "_" + System.DateTime.Now.ToString("HHmmss_fff") + ".png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[AutoTest] shot -> " + file);
        }
    }
}
