// AutoTestRunner.Round10Focus.cs
// 第十轮专项轻量运行时验收（-round10test）：只跑本轮改动的相关功能，不跑全量回归。
// 覆盖：① 局内HUD四项面板数值随装备部件/宝石同步背包；② 大地图视野解锁进度与小地图一致（不再全图可见）；
//       ③ 大地图点击已进入且已通关房间传送到房间正中央；通道不可传送；怪物未清场战斗中不能打开/保持打开大地图，清场后恢复。
//       ④ 骑士剑E重制音效时长≤1.5s、巨斧E截短为前半段。
using System.Collections;
using UnityEngine;
using Kitbash.Map;
using Kitbash.UI;
using Kitbash.Weapons;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _round10FocusFailures;
        private void Focus10Expect(bool ok, string label) { if (!ok) { _round10FocusFailures++; Debug.LogError("[Round10Focus] FAIL " + label); } }

        private IEnumerator RunRound10Focus()
        {
            _round10FocusFailures = 0;
            yield return new WaitForSecondsRealtime(0.6f);
            var inv = _boot.Inventory;
            var hud = _boot.Hud;
            var invUi = _boot.InventoryUI;
            var map = _map;
            var combat = _boot.Combat;
            _player.SetTestInput(Vector2.zero);
            combat.Health.SetCurrent(combat.Health.Max);

            // ============ 1) HUD 面板数值实时同步背包（换部件 + 镶宝石）============
            string hudBefore = hud.WeaponStatsText;
            for (int i = 0; i < InventoryModel.BagSize; i++) { inv.PartsBag[i] = null; inv.GemsBag[i] = -1; }
            inv.PartsBag[0] = new PartInstance { Weapon = WeaponType.Katana, Slot = PartSlot.Mid, StatValue = 4, SocketCount = 3, GemSlots = new[] { -1, -1, -1, -1 } };
            inv.PartsBag[1] = new PartInstance { Weapon = WeaponType.Katana, Slot = PartSlot.Rear, StatValue = 12, SocketCount = 3, GemSlots = new[] { -1, -1, -1, -1 } };
            inv.PartsBag[2] = new PartInstance { Weapon = WeaponType.Katana, Slot = PartSlot.Tip, StatValue = 18, SocketCount = 3, GemSlots = new[] { -1, -1, -1, -1 } };
            bool equipOk = inv.EquipFromBag(0, PartSlot.Mid) && inv.EquipFromBag(1, PartSlot.Rear) && inv.EquipFromBag(2, PartSlot.Tip);
            inv.GemsBag[0] = (int)GemType.Attack;
            inv.GemsBag[1] = (int)GemType.Defense;
            inv.GemsBag[2] = (int)GemType.Lifesteal;
            inv.GemsBag[3] = (int)GemType.AttackSpeed;
            bool socketOk = inv.SocketGemFromBag(0, PartSlot.Mid, 0) && inv.SocketGemFromBag(1, PartSlot.Rear, 0)
                && inv.SocketGemFromBag(2, PartSlot.Tip, 0) && inv.SocketGemFromBag(3, PartSlot.Rear, 1);
            yield return null;
            // 打开背包界面看一眼（与玩家操作一致），此时背包底部数值已正常；随后关闭背包看 HUD 是否同步。
            invUi.SetOpen(true);
            yield return null;
            yield return null;
            string invStats = invUi.StatsText;
            Shot("round10focus_01_inventory_stats");
            yield return null;
            invUi.SetOpen(false);
            yield return new WaitForSecondsRealtime(0.15f);
            yield return null;
            yield return null;
            var w = inv.Weapon;
            string expectedHud = HudDebug.FormatWeaponStats(w);
            string invFormula = string.Format("攻击 {0}   生命 {1}   防御 {2}%   攻速 {3}%   吸血 {4}%",
                5 + w.BonusAttack, 20 + w.BonusHealth, w.BonusDefensePercent, 100 + w.BonusAttackSpeedPercent, w.BonusLifestealPercent);
            string hudAfter = hud.WeaponStatsText;
            bool hudOk = equipOk && socketOk && ReferenceEquals(combat.Weapon, inv.Weapon)
                && invStats == invFormula && hudAfter == expectedHud && hudAfter != hudBefore
                && w.BonusAttack > 0 && w.BonusDefensePercent > 0 && w.BonusAttackSpeedPercent > 0 && w.BonusLifestealPercent > 0;
            Debug.Log("[Round10Focus] hud before='" + hudBefore + "' after='" + hudAfter + "' inv='" + invStats + "' expected='" + expectedHud + "' equip=" + equipOk + " socket=" + socketOk + " ok=" + hudOk);

            // ============ 2) 进入地牢：大地图探索进度必须与小地图一致 ============
            _boot.EnterDungeon();
            yield return new WaitForSeconds(1.0f);
            yield return null;
            var graph = _boot.Graph;
            if (graph == null || graph.Corridors.Count == 0 || graph.Rooms.Count < 3)
            {
                Focus10Expect(false, "地牢地图未生成或结构异常");
                Debug.Log("[Round10Focus] done failures=" + _round10FocusFailures);
                yield break;
            }

            int spawnId = graph.SpawnId;
            var spawnRoom = graph.Get(spawnId);
            _player.Teleport(spawnRoom.Center);
            yield return null;
            yield return null;
            int corrIdx = 0;
            var corr = graph.Corridors[corrIdx];
            _player.Teleport(corr.WorldRect.center);   // 走到通道里：揭示该通道（以及邻近的房间）
            yield return null;
            yield return null;

            bool miniProgressStarted = map.IsRoomEntered(spawnId) && map.IsRoomRevealed(spawnId) && map.IsCorridorRevealed(corrIdx);
            bool openOk = map.TryToggleBigMap();
            yield return null;
            yield return null;
            bool bigOpen = openOk && map.BigMapOpen;
            int revealedRooms = 0, revealedCorridors = 0;
            bool roomsSyncBig = bigOpen, corridorsSyncBig = bigOpen;
            for (int i = 0; i < graph.Rooms.Count; i++)
            {
                if (map.IsRoomRevealed(i)) revealedRooms++;
                roomsSyncBig &= map.BigMapShowsRoom(i) == map.IsRoomRevealed(i);
            }
            for (int i = 0; i < graph.Corridors.Count; i++)
            {
                if (map.IsCorridorRevealed(i)) revealedCorridors++;
                corridorsSyncBig &= map.BigMapShowsCorridor(i) == map.IsCorridorRevealed(i) && !map.BigMapCorridorHasButton(i);
            }
            Shot("round10focus_02_bigmap_revealed_sync");
            yield return null;
            bool hiddenRemain = revealedRooms < graph.Rooms.Count || revealedCorridors < graph.Corridors.Count;
            bool toggleClosed = !map.TryToggleBigMap() && !map.BigMapOpen;
            yield return null;
            yield return null;
            bool roomsSyncMini = true, corridorsSyncMini = true;
            for (int i = 0; i < graph.Rooms.Count; i++) roomsSyncMini &= map.MiniMapShowsRoom(i) == map.IsRoomRevealed(i);
            for (int i = 0; i < graph.Corridors.Count; i++) corridorsSyncMini &= map.MiniMapShowsCorridor(i) == map.IsCorridorRevealed(i);
            bool revealSyncOk = miniProgressStarted && bigOpen && roomsSyncBig && corridorsSyncBig && hiddenRemain
                && toggleClosed && roomsSyncMini && corridorsSyncMini && revealedRooms > 0 && revealedCorridors > 0;
            Debug.Log("[Round10Focus] revealSync rooms=" + revealedRooms + "/" + graph.Rooms.Count + " corridors=" + revealedCorridors + "/" + graph.Corridors.Count
                + " miniStarted=" + miniProgressStarted + " bigOpen=" + bigOpen + " roomsSyncBig=" + roomsSyncBig + " corridorsSyncBig=" + corridorsSyncBig
                + " hiddenRemain=" + hiddenRemain + " roomsSyncMini=" + roomsSyncMini + " corridorsSyncMini=" + corridorsSyncMini);

            // ============ 3) 点击已进入的普通房间（出生房，非战斗）→ 传送到房间正中央 ============
            openOk = map.TryToggleBigMap();
            yield return null;
            yield return null;
            bool spawnTeleportable = openOk && map.BigMapOpen && map.IsRoomTeleportable(spawnId);
            map.TestClickBigMapRoom(spawnId);
            yield return null;
            yield return null;
            bool atSpawn = Vector2.Distance(_player.transform.position, spawnRoom.Center) < 0.05f && !map.BigMapOpen;
            bool spawnTeleportOk = spawnTeleportable && atSpawn;

            // ============ 4) 只靠近揭示但未进入的普通房间：不能传送 ============
            int otherId = -1;
            for (int i = 0; i < graph.Rooms.Count; i++)
                if (i != spawnId && _boot.GetEnemyRoom(i) == null) { otherId = i; break; }
            bool nonEnteredRevealOk = true, nonEnteredBlockOk = true;
            if (otherId >= 0)
            {
                var other = graph.Get(otherId);
                Vector2 probe = new Vector2(other.Center.x, other.WorldRect.yMax + 2.5f);   // 距房间边 2.5（<4 揭示半径）但在房间外
                _player.Teleport(probe);
                yield return null;
                yield return null;
                nonEnteredRevealOk = map.IsRoomRevealed(otherId) && !map.IsRoomEntered(otherId);
                map.TryToggleBigMap();
                yield return null;
                yield return null;
                nonEnteredBlockOk = map.BigMapOpen && map.BigMapShowsRoom(otherId) && !map.IsRoomTeleportable(otherId);
                Vector2 beforePos = _player.transform.position;
                map.TestClickBigMapRoom(otherId);
                yield return null;
                nonEnteredBlockOk &= Vector2.Distance(_player.transform.position, beforePos) < 0.01f && map.BigMapOpen;
                map.TryToggleBigMap();   // 关掉
                yield return null;
                yield return null;
                Debug.Log("[Round10Focus] nonEntered room=" + otherId + " type=" + other.Type + " revealed=" + map.IsRoomRevealed(otherId) + " entered=" + map.IsRoomEntered(otherId) + " revealOk=" + nonEnteredRevealOk + " blockOk=" + nonEnteredBlockOk);
            }

            // ============ 5) 怪物房：战斗中禁止打开大地图；清场后脱战可打开并传送 ============
            int monsterId = -1;
            for (int i = 0; i < graph.Rooms.Count; i++)
                if (graph.Rooms[i].Type == RoomType.Monster && _boot.GetEnemyRoom(i) != null) { monsterId = i; break; }
            bool combatBlockOk = false, clearedOk = false, teleportMonsterOk = false;
            if (monsterId >= 0)
            {
                var mRoom = graph.Get(monsterId);
                var er = _boot.GetEnemyRoom(monsterId);
                _player.Teleport(spawnRoom.Center);
                yield return null;
                map.TryToggleBigMap();               // 脱战状态下先打开大地图
                yield return null;
                yield return null;
                bool mapOpenBeforeCombat = map.BigMapOpen;
                _player.Teleport(mRoom.Center);      // 踏入怪物房：立刻触发战斗
                combat.Health.SetCurrent(combat.Health.Max);
                yield return null;
                yield return null;
                bool inCombat = er.Activated && er.IsCombatLocked && !er.IsRoomCleared && _boot.IsInCombat;
                bool autoClosed = mapOpenBeforeCombat && !map.BigMapOpen;   // 战斗一开始大地图自动收起
                bool blockedToggle = !map.TryToggleBigMap() && !map.BigMapOpen;   // 战斗中按 M 无效
                map.SetBigMap(true);
                yield return null;
                bool blockedSet = !map.BigMapOpen;
                bool blockedDirectTeleport = !_boot.TryTeleportToRoom(monsterId);
                combatBlockOk = inCombat && autoClosed && blockedToggle && blockedSet && blockedDirectTeleport;

                // 把玩家放回出生房（安全）后逐批清完全部波次
                _player.Teleport(spawnRoom.Center);
                combat.Health.SetCurrent(combat.Health.Max);
                int loops = 0;
                while (!er.IsRoomCleared && loops < 160)
                {
                    yield return new WaitForSeconds(0.10f);
                    for (int i = 0; i < er.Enemies.Count; i++)
                    {
                        var e = er.Enemies[i];
                        if (e == null || !e.gameObject.activeInHierarchy || e.Health == null || e.Health.IsDead) continue;
                        e.Health.Take(99999);
                    }
                    loops++;
                }
                yield return new WaitForSeconds(0.10f);
                clearedOk = er.IsRoomCleared && !er.IsCombatLocked && !_boot.IsInCombat;
                bool openAfterClear = map.TryToggleBigMap();
                yield return null;
                yield return null;
                bool monsterTeleportable = openAfterClear && map.BigMapOpen && map.IsRoomTeleportable(monsterId);
                Shot("round10focus_03_bigmap_after_clear");
                yield return null;
                map.TestClickBigMapRoom(monsterId);
                yield return null;
                yield return null;
                teleportMonsterOk = monsterTeleportable && Vector2.Distance(_player.transform.position, mRoom.Center) < 0.05f
                    && !map.BigMapOpen && er.IsRoomCleared && !_boot.IsInCombat;
                Debug.Log("[Round10Focus] monster room=" + monsterId + " inCombat=" + inCombat + " autoClosed=" + autoClosed + " blockedToggle=" + blockedToggle
                    + " blockedSet=" + blockedSet + " blockedDirect=" + blockedDirectTeleport + " clearLoops=" + loops + " cleared=" + clearedOk
                    + " teleportable=" + monsterTeleportable + " teleported=" + teleportMonsterOk);
            }

            // ============ 6) 本轮音效：骑士剑E≤1.5s（去乐声重制）；巨斧E只留前半段 ============
            var holyClip = Resources.Load<AudioClip>("Audio/holy_sword_land");
            var axeClip = Resources.Load<AudioClip>("Audio/axe_e_crack");
            float holyLen = holyClip != null ? holyClip.length : -1f;
            float axeLen = axeClip != null ? axeClip.length : -1f;
            bool audioOk = holyLen > 1.0f && holyLen <= 1.5f && axeLen > 0.80f && axeLen < 1.05f;

            Focus10Expect(hudOk, "换武器部件并镶嵌宝石后，局内血条下方四项数值应实时同步背包面板（攻击/防御/攻速/吸血）");
            Focus10Expect(revealSyncOk, "大地图探索进度应与小地图一致：未揭示的通道/房间在大地图上也不显示，两张图内容一致");
            Focus10Expect(spawnTeleportOk, "大地图点击已进入的普通房间应传送到该房间正中央并关闭地图");
            Focus10Expect(nonEnteredRevealOk && nonEnteredBlockOk, "只靠近揭示但未进入的房间不能传送");
            Focus10Expect(combatBlockOk, "怪物未清场视为战斗中：不能打开/保持打开大地图，也不能传送；清场前大地图不可用");
            Focus10Expect(clearedOk && teleportMonsterOk, "怪物房全部清场后应脱战：可打开大地图并点击该房间传送到房间正中央");
            Focus10Expect(audioOk, "骑士剑E新音效不超过1.5秒；巨斧E已截为前半段裂地声");
            Debug.Log(string.Format("[Round10Focus] hud={0} revealSync={1} spawnTeleport={2} nonEntered={3} combatBlock={4} cleared={5} monsterTeleport={6} audio={7} holyLen={8:F3} axeLen={9:F3}",
                hudOk, revealSyncOk, spawnTeleportOk, nonEnteredRevealOk && nonEnteredBlockOk, combatBlockOk, clearedOk, teleportMonsterOk, audioOk, holyLen, axeLen));
            Debug.Log("[Round10Focus] done failures=" + _round10FocusFailures);
        }
    }
}
