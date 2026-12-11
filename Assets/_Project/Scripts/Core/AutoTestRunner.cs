// AutoTestRunner.cs
// 作用：-autotest 自动跑“初始房换武器→进入地牢→背包装备/镶嵌→大地图→下一层→门洞→Boss 符号”并截图。
// 技巧：全部通过测试接口驱动，不依赖窗口焦点；背包打开时 timeScale=0，所以等待用 WaitForSecondsRealtime。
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

            // 2) 武器架换成长枪
            _boot.SelectWeapon(WeaponType.Spear);
            yield return new WaitForSeconds(0.35f);
            Shot("02_lobby_spear");
            yield return null;

            // 3) 换成巨斧
            _boot.SelectWeapon(WeaponType.Axe);
            yield return new WaitForSeconds(0.35f);
            Shot("03_lobby_axe");
            yield return null;

            // 4) 进入地牢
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

            // 6) 背包：发 6 个部件 + 4 颗宝石，打开界面
            for (int i = 0; i < 6; i++) _boot.DebugGrantPart();
            for (int i = 0; i < 4; i++) _boot.DebugGrantGem();

            var inv = _boot.Inventory;
            _boot.InventoryUI.SetOpen(true);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("06_inventory");
            yield return null;

            // 7) 装上一个部件并镶嵌一颗宝石
            int equipIndex = -1;
            PartSlot equipSlot = PartSlot.Head;
            for (int i = 0; i < InventoryModel.BagSize; i++)
            {
                if (inv.PartsBag[i] == null) continue;
                equipIndex = i;
                equipSlot = inv.PartsBag[i].Slot;
                break;
            }
            if (equipIndex >= 0) inv.EquipFromBag(equipIndex, equipSlot);

            int gemIndex = -1;
            for (int i = 0; i < InventoryModel.BagSize; i++)
            {
                if (inv.GemsBag[i] >= 0) { gemIndex = i; break; }
            }
            if (gemIndex >= 0)
            {
                for (int s = 0; s < 4; s++)
                {
                    var part = inv.Weapon.Parts[s];
                    if (part == null) continue;
                    // 测试时保证至少 2 个槽，便于验证宝石镶嵌与锁序显示
                    part.SocketCount = Mathf.Max(part.SocketCount, 2);
                    if (!part.HasGem(0))
                    {
                        inv.SocketGemFromBag(gemIndex, (PartSlot)s, 0);
                        break;
                    }
                }
            }

            yield return null;
            Shot("07_inventory_socketed");
            yield return null;
            _boot.InventoryUI.SetOpen(false);
            yield return new WaitForSecondsRealtime(0.3f);

            // 8) 大地图（截图在帧末完成，必须先等一帧再关闭）
            _map.SetBigMap(true);
            yield return new WaitForSeconds(0.3f);
            Shot("08_bigmap");
            yield return null;
            _map.SetBigMap(false);
            yield return new WaitForSeconds(0.3f);

            // 9) 下一层
            _boot.NextLayer();
            yield return new WaitForSeconds(0.6f);
            Shot("09_layer2");
            yield return null;

            // 10) 门洞通行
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
                Shot("10_door");
                yield return null;
            }

            // 11) 第三层 Boss 房：验证小地图提前显示 Boss 符号（3.3）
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
                Shot("11_boss_near");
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
