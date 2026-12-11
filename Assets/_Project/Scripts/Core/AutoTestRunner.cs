// AutoTestRunner.cs
// 作用：-autotest 启动时自动跑“初始房换武器→进入地牢→移动→大地图→下一层→门洞→Boss 符号”并截图。
// 技巧：通过玩家/地图/武器的测试接口驱动，不依赖窗口焦点；截图落在游戏根目录 Screenshots/。
using System.Collections;
using System.IO;
using UnityEngine;
using Kitbash.UI;
using Kitbash.Weapons;

namespace Kitbash
{
    /// <summary>自动化冒烟测试：结束后自动退出。</summary>
    public class AutoTestRunner : MonoBehaviour
    {
        private PlayerController _player;
        private GameBootstrap _boot;
        private MinimapUI _map;

        public void Bind(PlayerController player, GameBootstrap boot, MinimapUI map)
        {
            _player = player;
            _boot = boot;
            _map = map;
        }

        private void Start()
        {
            if (_player == null || _boot == null || _map == null) return;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            // 1) 初始房：默认骑士剑
            yield return new WaitForSeconds(0.8f);
            Shot("01_lobby_sword");
            yield return null;

            // 2) 武器架换成长枪（整套四部位）
            _boot.SelectWeapon(WeaponType.Spear);
            yield return new WaitForSeconds(0.35f);
            Shot("02_lobby_spear");
            yield return null;

            // 3) 换成巨斧
            _boot.SelectWeapon(WeaponType.Axe);
            yield return new WaitForSeconds(0.35f);
            Shot("03_lobby_axe");
            yield return null;

            // 4) 进入地牢，武器带进局内
            _boot.EnterDungeon();
            yield return new WaitForSeconds(0.6f);
            Shot("04_dungeon_weapon");
            yield return null;

            // 5) 出生房内移动
            _player.SetTestInput(Vector2.right);
            yield return new WaitForSeconds(0.8f);
            _player.SetTestInput(Vector2.zero);
            Shot("05_room");
            yield return null;

            // 6) 大地图（截图在帧末完成，必须先等一帧再关闭）
            _map.SetBigMap(true);
            yield return new WaitForSeconds(0.3f);
            Shot("06_bigmap");
            yield return null;
            _map.SetBigMap(false);
            yield return new WaitForSeconds(0.3f);

            // 7) 下一层
            _boot.NextLayer();
            yield return new WaitForSeconds(0.6f);
            Shot("07_layer2");
            yield return null;

            // 8) 门洞通行：站到通道中心，沿通道走进房间
            var graph = _boot.Graph;
            if (graph != null && graph.Corridors.Count > 0)
            {
                var corridor = graph.Corridors[0];
                var roomA = graph.Get(corridor.A);
                var roomB = graph.Get(corridor.B);
                Vector2 dir = corridor.Horizontal
                    ? new Vector2(Mathf.Sign(roomA.Center.x - roomB.Center.x), 0f)
                    : new Vector2(0f, Mathf.Sign(roomA.Center.y - roomB.Center.y));

                var start = new Vector3(corridor.WorldRect.center.x, corridor.WorldRect.center.y, 0f);
                _player.transform.position = start;
                _player.SetTestInput(dir);
                yield return new WaitForSeconds(1.2f);
                _player.SetTestInput(Vector2.zero);
                float moved = Vector2.Distance(start, _player.transform.position);
                Debug.Log("[AutoTest] door walk moved=" + moved.ToString("F2"));
                Shot("08_door");
                yield return null;
            }

            // 9) 第三层 Boss 房：验证小地图提前显示 Boss 符号（3.3）
            _boot.DebugLoadLayer(3);
            yield return new WaitForSeconds(0.5f);
            var layer3 = _boot.Graph;
            if (layer3 != null && layer3.BossId >= 0)
            {
                var bossRoom = layer3.Get(layer3.BossId);
                _player.transform.position = new Vector3(
                    bossRoom.Center.x,
                    bossRoom.Center.y - bossRoom.Height * 0.5f - 2.5f,
                    0f);
                yield return new WaitForSeconds(0.4f);
                Shot("09_boss_near");
                yield return null;
            }

            Debug.Log("[AutoTest] done, screenshots saved");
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
