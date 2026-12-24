// AutoTestRunner.cs
// 作用：-autotest 自动跑“初始房换武器→进入地牢→背包装备/镶嵌→大地图→下一层→门洞→Boss 符号”并截图。
// 技巧：全部通过测试接口驱动，不依赖窗口焦点；背包打开时 timeScale=0，所以等待用 WaitForSecondsRealtime。
using System.Collections;
using System.IO;
using UnityEngine;
using Kitbash.UI;
using Kitbash.Weapons;
using Kitbash.Combat;
using Kitbash.World;
using Kitbash.Enemies;

namespace Kitbash
{
    /// <summary>自动化冒烟测试：结束后自动退出。</summary>
    public partial class AutoTestRunner : MonoBehaviour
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
            // 第八轮：-forgetest 只跑本轮改动相关的轻量专项验收，不跑整套回归。
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forgetest") >= 0)
            {
                yield return RunForgeFocus();
                yield return new WaitForSecondsRealtime(0.3f);
                Application.Quit();
                yield break;
            }
            // 第十轮：-round10test 只跑本轮改动（HUD数值同步 / 地图视野同步与传送 / 音效时长）的轻量专项验收。
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-round10test") >= 0)
            {
                yield return RunRound10Focus();
                yield return new WaitForSecondsRealtime(0.3f);
                Application.Quit();
                yield break;
            }
            // 第十一轮：-footsteptest 只检查重制后的脚步素材加载/时长/播放接线。
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-footsteptest") >= 0)
            {
                yield return RunFootstepFocus();
                yield break;
            }
            // 第十六轮：-spearvtest 只验证长枪 V 形气浪与枪尖的 16px 贴合及跟随。
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spearvtest") >= 0)
            {
                yield return RunSpearVFocus();
                yield return new WaitForSecondsRealtime(0.3f);
                Application.Quit();
                yield break;
            }

            // 1) 初始房：默认骑士剑
            yield return new WaitForSeconds(0.8f);
            Shot("01_lobby_sword");
            yield return null;

            // 第七轮 #3：初始房内技能不消耗技力——放一次 E，技力应保持不变
            int lobbyTechBefore = _boot.Combat.Tech;
            _boot.Combat.TestSkillE();
            yield return null;
            Debug.Log("[AutoTest] lobby free skill tech " + lobbyTechBefore + " -> " + _boot.Combat.Tech);

            // 第十轮反馈：挂点位置 / Shift 冲刺无敌帧 / HUD 黑色描边 的运行时验收（在无怪物的初始房做）
            yield return RunRound10LobbyChecks();

            // 本轮 UI：提示框左右定位/多行换行、新获得金色高亮、右键整理背包。
            yield return RunRound2InventoryChecks();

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

            // 新增太刀：大厅手持 16×16 四段贴图实机截图，随后恢复原流程的巨斧状态。
            _boot.SelectWeapon(WeaponType.Katana);
            yield return new WaitForSeconds(0.35f);
            Shot("03b_lobby_katana");
            yield return null;
            _boot.SelectWeapon(WeaponType.Axe);
            yield return new WaitForSeconds(0.2f);

            // 4) 进入地牢
            _boot.EnterDungeon();
            yield return new WaitForSeconds(1.2f);
            Shot("04_dungeon_weapon");
            yield return null;

            // 新增太刀专项验收：贴图、普攻倍率、格挡/招架、完美格挡、一闪优先级、Q乘算增伤、E四段。
            yield return RunKatanaChecks();

            // 5) 移动与翻滚表现
            _player.SetTestInput(Vector2.right);
            yield return new WaitForSeconds(0.4f);
            Shot("05_walk");
            yield return null;
            _player.TestDodge();
            yield return new WaitForSeconds(0.15f);
            Shot("05b_roll");
            yield return null;
            _player.SetTestInput(Vector2.zero);
            yield return new WaitForSeconds(0.4f);

            // 6) 进入一间小怪房，验证房间激活
            var enemyRoom = Object.FindObjectOfType<EnemyRoom>();
            if (enemyRoom != null)
            {
                _player.transform.position = enemyRoom.Rect.center;
                yield return new WaitForSeconds(0.8f);
                Shot("05_enemies");
                yield return null;
                Debug.Log(string.Format("[AutoTest] enemy room activated={0} count={1}",
                    enemyRoom.Activated, enemyRoom.Enemies.Count));
                yield return RunRound2RoomChecks(enemyRoom);
            }

            // 6) 战斗：传送到木桩旁，普攻三连 + 技能二（圣剑）
            var targets = CombatTarget.All;
            if (targets.Count > 0)
            {
                var dummy = targets[0];
                _player.transform.position = (Vector2)dummy.transform.position + new Vector2(-1.6f, 0f);
                _boot.Combat.SetTestAim(dummy.transform.position);

                int hpBefore = dummy.Health.Current;
                _boot.Combat.TestNormalAttack();
                yield return new WaitForSeconds(1.4f);
                Shot("06_attack_normal");
                yield return null;

                int hpAfterNormal = dummy.Health.Current;
                _boot.Combat.TestSkillE();
                yield return new WaitForSeconds(0.4f);
                Shot("07_skill_e");
                yield return null;

                Debug.Log(string.Format("[AutoTest] combat hp {0}->{1}->{2} tech={3}",
                    hpBefore, hpAfterNormal, dummy.Health.Current, _boot.Combat.Tech));

                // 长枪：E 圣枪形态 + 冲刺普攻
                _boot.SelectWeapon(WeaponType.Spear);
                _boot.Combat.SetTestAim(dummy.transform.position);
                _boot.Combat.TestSkillE();
                yield return new WaitForSeconds(0.25f);
                Shot("08_spear_stance");
                yield return null;
                _boot.Combat.TestNormalAttack();
                yield return new WaitForSeconds(0.6f);

                // 第七轮 #1：长枪普攻三段——前两段戳刺（无扇形）、第三段横扫（扇形）
                // 先等长枪 E 的「圣枪形态」（5 秒）结束，否则普攻会被替换成形态内的冲刺攻击
                yield return new WaitForSeconds(5.2f);
                _boot.Combat.SetTestAim(dummy.transform.position);
                int sweepHp0 = dummy.Health.Current;
                // 第九轮 #2：每段普攻 = 前摇 + 挥砍/戳刺 + 0.3s 固定后摇，测试也必须等这一段完整结束再点下一段
                _boot.Combat.TestNormalAttack();
                yield return new WaitForSeconds(0.7f);
                _boot.Combat.TestNormalAttack();
                yield return new WaitForSeconds(0.7f);
                _boot.Combat.TestNormalAttack();
                // 第三段上挑横扫：前摇 0.10s 后起手，挥到一半（再 0.08s）才生成扇形——此时截图正好是刀到中段
                yield return new WaitForSeconds(0.2f);
                Shot("08c_spear_sweep");
                yield return null;
                yield return new WaitForSeconds(0.5f);
                Debug.Log("[AutoTest] spear 3-hit hp " + sweepHp0 + " -> " + dummy.Health.Current);

                // 骑士剑：Q 增伤 + E 圣剑
                _boot.SelectWeapon(WeaponType.KnightSword);
                _boot.Combat.SetTestAim(dummy.transform.position);
                _boot.Combat.TestSkillQ();
                _boot.Combat.TestSkillE();
                yield return new WaitForSeconds(0.35f);
                Shot("09_sword_skill_e");
                yield return null;
            }

            // 第九轮 #1/#2/#3/#4：用一把四部位武器类型各不相同的拼装武器实测——
            // 首=巨斧(普攻) / 中=骑士剑(重击) / 后=长枪(Q) / 末=骑士剑(E)。
            if (targets.Count >= 3 && _boot.Combat != null)
            {
                yield return RunRound9Checks(targets[1], targets[2]);
            }
            if (targets.Count >= 1 && _boot.Combat != null)
            {
                yield return RunRound2SkillChecks(targets[0]);
            }
            // 第三轮：普攻/重击独立后摇与互相取消、太刀无后摇抖刀、蓄力条新位置。
            if (targets.Count >= 1 && _boot.Combat != null)
            {
                yield return RunRound3Checks(targets[0]);
            }
            // 第四轮：太刀E飞行剑气、受击滤镜与击退、Q主题光环和底部液态增益HUD。
            if (targets.Count >= 1 && _boot.Combat != null)
            {
                yield return RunRound4Checks(targets[0]);
            }

            // 7) 击杀木桩 → 掉落（金币/部件/宝石）
            var lootDummy = CombatTarget.All.Count > 0 ? CombatTarget.All[0] : null;
            if (lootDummy != null)
            {
                _player.transform.position = Vector3.zero;
                lootDummy.Health.Take(9999);
                yield return new WaitForSeconds(0.6f);
                Shot("10_loot");
                yield return null;

                // 8) 走近拾取
                _player.transform.position = lootDummy.transform.position;
                yield return new WaitForSeconds(1.4f);
                Shot("11_loot_picked");
                yield return null;
                Debug.Log(string.Format("[AutoTest] loot gold={0} parts={1} gems={2}",
                    _boot.Gold, CountParts(_boot.Inventory), CountGems(_boot.Inventory)));
            }

            // 9) 宝箱（本层没有宝箱房时临时生成一个用于验收）
            Chest chest = Object.FindObjectOfType<Chest>();
            if (chest == null) chest = _boot.DebugSpawnChestNearPlayer();
            if (chest != null)
            {
                _player.transform.position = (Vector2)chest.transform.position + new Vector2(0f, -1.2f);
                chest.Interact();
                yield return new WaitForSeconds(0.8f);
                Shot("12_chest");
                yield return null;
                Debug.Log("[AutoTest] chest opened=" + chest.Opened);
            }

            // 10) 商店：给金币、生成商品、打开购买对话框并买下
            _boot.AddGold(600);
            _boot.DebugSpawnShopNearPlayer();
            if (_boot.ShopItems.Count > 0)
            {
                var shopItem = _boot.ShopItems[0];
                _player.transform.position = (Vector2)shopItem.transform.position + new Vector2(0f, -0.7f);
                _boot.ShopDialog.Open(shopItem);
                yield return new WaitForSecondsRealtime(0.25f);
                Shot("13_shop");
                yield return null;

                bool bought = _boot.ShopDialog.Buy();
                yield return new WaitForSecondsRealtime(0.25f);
                Shot("14_shop_bought");
                yield return null;
                Debug.Log(string.Format("[AutoTest] shop bought={0} gold={1}", bought, _boot.Gold));
            }

            // 10b) 第六轮反馈 #12/#21：商人营地——帐篷在商品右边、篝火在帐篷下面、商人在篝火右边
            _boot.DebugSpawnMerchantCampNearPlayer();
            yield return new WaitForSeconds(0.4f);
            Shot("15_merchant_camp");
            yield return null;

            // 11) 出售：验证移除物品与金币增加
            _boot.DebugSell(0, false);

            // 12) 背包：发 6 个部件 + 4 颗宝石，打开界面
            for (int i = 0; i < 6; i++) _boot.DebugGrantPart();
            for (int i = 0; i < 4; i++) _boot.DebugGrantGem();

            var inv = _boot.Inventory;
            _boot.InventoryUI.SetOpen(true);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("16_inventory");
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
            Shot("17_inventory_socketed");
            yield return null;
            _boot.InventoryUI.SetOpen(false);
            yield return new WaitForSecondsRealtime(0.3f);

            // 8) 大地图（截图在帧末完成，必须先等一帧再关闭）
            _map.SetBigMap(true);
            yield return new WaitForSeconds(0.3f);
            Shot("18_bigmap");
            yield return null;
            _map.SetBigMap(false);
            yield return new WaitForSeconds(0.3f);

            // 9) 下一层
            _boot.NextLayer();
            yield return new WaitForSeconds(1.2f);
            Shot("19_layer2");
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
                Shot("20_door");
                yield return null;
            }

            // 11) 第六轮起 Boss 移到第四层：第三层已有通往第四层的出口，第四层无出口并迎接 Boss。
            _boot.DebugLoadLayer(4);
            yield return new WaitForSeconds(1.2f);
            var layer3 = _boot.Graph;
            if (layer3 != null && layer3.BossId >= 0)
            {
                var bossRoom = layer3.Get(layer3.BossId);
                _player.transform.position = new Vector3(
                    bossRoom.Center.x,
                    bossRoom.Center.y - bossRoom.Height * 0.5f - 2.5f,
                    0f);
                yield return new WaitForSeconds(0.4f);
                Shot("21_boss_near");
                yield return null;

                // 22/23) 进入 Boss 房：五秒裂地入场与渐弱相位 → 落地开战 → 击杀/死亡低吼/胜利弹窗/解除封锁。
                yield return RunRound2BossChecks(bossRoom);
            }

            // 24) 第五轮反馈 #4 + 第五轮回归：移动中真实致死→死亡停顿→回初始房复活，整张大厅地图与物理位置必须恢复。
            yield return RunRound5DeathReviveChecks();
            Debug.Log(string.Format("[AutoTest] death gold={0} layerLabel='{1}' goldLabel='{2}'",
                _boot.Gold,
                _boot.Hud != null ? _boot.Hud.LayerLabelText : "?",
                _boot.Hud != null ? _boot.Hud.GoldLabelText : "?"));
            yield return null;

            var combat = _player.GetComponent<PlayerCombat>();
            if (combat != null)
            {
                // 25) 第五轮反馈 #1：月牙剑气（实色 / 凸面朝鼠标 / 两倍大 / 射程两倍）
                _boot.SelectWeapon(WeaponType.KnightSword);
                combat.SetTestAim((Vector2)_player.transform.position + Vector2.right * 4f);
                combat.TestChargedHeavy(1f);
                yield return new WaitForSecondsRealtime(0.18f);
                Shot("25_crescent_wave");
                yield return null;

                // 26) 第五轮反馈 #2：圣剑下落（拼剑 / 剑尖落点 / 金色十字）
                yield return new WaitForSecondsRealtime(0.8f);
                combat.TestSkillE();
                yield return new WaitForSecondsRealtime(0.22f);
                Shot("26_holy_sword_fall");
                yield return new WaitForSecondsRealtime(0.12f);
                Shot("27_holy_sword_cross");
                yield return null;

                // 27) 第五轮反馈 #3：巨斧的地面裂痕（点按重击 / 蓄力砸地 / E 技能三种都要）
                yield return new WaitForSecondsRealtime(0.6f);
                _boot.SelectWeapon(WeaponType.Axe);
                yield return new WaitForSecondsRealtime(0.2f);
                combat.TestHeavyTap();
                // 第九轮 #1：点按重击挥到一半（0.15s）才出金扇/裂痕，0.25s 截图正好落在金扇可见期
                yield return new WaitForSecondsRealtime(0.25f);
                Shot("28_axe_tap_crack");
                yield return new WaitForSecondsRealtime(0.9f);
                combat.TestChargedHeavy(0f);
                yield return new WaitForSecondsRealtime(0.25f);
                Shot("29_axe_slam_crack");
                yield return new WaitForSecondsRealtime(0.9f);
                combat.TestSkillE();
                yield return new WaitForSecondsRealtime(0.3f);
                Shot("30_axe_skill_e_crack");
                yield return null;
            }

            // 30b) 第六轮 #8/#16：小怪预警（扇形 / 圆形 / 瞄准线）
            // 第六轮新增系统验收：先跑神器/音量/出售/战斗数值，再恢复测试现场播放原有警告截图。
            yield return RunRound6Checks();
            _boot.DebugSpawnWarningsNearPlayer();
            yield return new WaitForSeconds(0.9f);
            Shot("31_warnings");
            yield return null;

            RunRound2AudioAudit();
            Debug.Log("[AutoTest] done, screenshots saved");
            yield return new WaitForSeconds(0.4f);
            Application.Quit();
        }

        /// <summary>
        /// 第十轮反馈的初始房验收（日志前缀 [AutoTest] round10）：
        /// 手持武器挂点是否在 (10/32, 0)、HUD 文字是否带黑色描边组件、
        /// Shift 冲刺是否实际无敌 0.5s（位移 0.28s 结束后仍无敌，到 0.55s 才可受伤）。
        /// </summary>
        private IEnumerator RunRound10LobbyChecks()
        {
            var combat = _boot.Combat;
            var pc = _player.GetComponent<PlayerController>();
            var rb = _player.GetComponent<Rigidbody2D>();
            Vector3 home = _player.transform.position;

            Transform weaponTf = _player.transform.Find("Weapon");
            Vector3 local = weaponTf != null ? weaponTf.localPosition : new Vector3(-99f, -99f, 0f);
            bool anchorOk = Mathf.Abs(local.x - 10f / 32f) < 1e-4f && Mathf.Abs(local.y + 3f / 32f) < 1e-4f;
            int outlineCount = Object.FindObjectsOfType<UITextOutline>().Length;
            Debug.Log(string.Format("[AutoTest] round10 weaponAnchor local=({0:F4},{1:F4}) expected=(0.3125,-0.0938) ok={2} hudTextOutlines={3}",
                local.x, local.y, anchorOk, outlineCount));

            float hp0 = combat.Health.Current;
            float t0 = Time.time;
            pc.TestDodge();
            bool invulnAtStart = pc.IsInvulnerable && combat.IsInvulnerable;
            combat.TakeHit(6f);
            bool blockedAtStart = combat.Health.Current == hp0;

            yield return new WaitForSeconds(0.3f);
            bool stillInvulnAt030 = pc.IsInvulnerable && combat.IsInvulnerable;   // 冲刺位移 0.28s 已结束，但无敌帧还在
            combat.TakeHit(6f);
            bool blockedAt030 = combat.Health.Current == hp0;

            yield return new WaitForSeconds(0.25f);
            float elapsed = Time.time - t0;
            bool expiredAt055 = !pc.IsInvulnerable && !combat.IsInvulnerable;      // 0.5s 无敌帧已过
            combat.TakeHit(6f);
            bool hurtAfterExpire = combat.Health.Current < hp0;
            combat.Health.SetCurrent((int)hp0);                                     // 还原测试造成的伤害
            yield return new WaitForSeconds(0.35f);                                // 等受击闪红/受击无敌结束
            _player.transform.position = home;
            if (rb != null) { rb.position = home; rb.linearVelocity = Vector2.zero; }

            Debug.Log(string.Format(
                "[AutoTest] round10 dodge aspd={0}% invulnAtStart={1} blockedAtStart={2} stillInvulnAt0.30s={3} blockedAt0.30s={4} expiredAt{5:F3}s={6} hurtAfterExpire={7}",
                combat.AspdPercent, invulnAtStart, blockedAtStart, stillInvulnAt030, blockedAt030, elapsed, expiredAt055, hurtAfterExpire));
        }

        /// <summary>
        /// 第九轮反馈的运行时验收（不改截图编号，结果写日志前缀 [AutoTest] round9）：
        /// 1) 普攻：实测扇形特效延迟、整段 busy 时长（含 0.3s 后摇）、出招中狂点不会多打一下；
        /// 2) 点按重击用【中】部骑士剑：金扇、无巨斧裂痕；
        /// 3) 蓄力重击用【中】部骑士剑：挥到一半才放月牙剑气；
        /// 4) Q 用【后】部长枪：攻速 +40%（首部是巨斧也不影响）；
        /// 5) E 用【末】部骑士剑：召唤圣剑（首部是巨斧也不会变成三道裂痕）。
        /// </summary>
        private IEnumerator RunRound9Checks(CombatTarget front, CombatTarget back)
        {
            var combat = _boot.Combat;
            var rb = _player.GetComponent<Rigidbody2D>();
            Vector3 playerHome = _player.transform.position;
            Vector3 frontHome = front.transform.position;
            Vector3 backHome = back.transform.position;

            // 拼装：首=巨斧 / 中=骑士剑 / 后=长枪 / 末=骑士剑
            var w = _boot.Weapon;
            w.Parts[0].Weapon = WeaponType.Axe;
            w.Parts[1].Weapon = WeaponType.KnightSword;
            w.Parts[2].Weapon = WeaponType.Spear;
            w.Parts[3].Weapon = WeaponType.KnightSword;
            w.Recalculate();
            combat.SetWeapon(w);
            yield return null;
            Debug.Log(string.Format("[AutoTest] round9 hybrid parts head={0} mid={1} rear={2} tip={3}",
                w.NormalAttackType, w.HeavyAttackType, w.SkillQType, w.SkillEType));

            // 摆位：玩家在 front 左侧 2 格、面朝 front；back 放在玩家正后方 1.5 格
            Vector3 attackPos = frontHome + new Vector3(-2f, 0f, 0f);
            _player.transform.position = attackPos;
            if (rb != null) { rb.position = attackPos; rb.linearVelocity = Vector2.zero; }
            back.transform.position = attackPos + new Vector3(-1.5f, 0f, 0f);
            combat.SetTestAim(front.transform.position);
            yield return null;

            // ---------------- 1) 普攻：首=巨斧 → 360° 回旋，前后的木桩都要掉血 ----------------
            float baseRecovery = combat.EffectiveNormalRecovery;
            float baseChargeStart = combat.EffectiveChargeStartTime;
            float baseChargeSpan = combat.EffectiveChargeFullSpan;
            int hpFront0 = front.Health.Current;
            int hpBack0 = back.Health.Current;
            float t0 = Time.time;
            combat.TestNormalAttack();
            GameObject slash = null;
            while (slash == null && Time.time - t0 < 0.8f)
            {
                yield return null;
                slash = GameObject.Find("Slash");
            }
            float fxDelay = Time.time - t0;
            bool hitFront = front.Health.Current < hpFront0;
            bool hitBack = back.Health.Current < hpBack0;
            // 第十轮反馈 #7：命中瞬间记录闪白颜色与后方木桩受击位置（击退位移稍后结算）
            float hitAt = Time.time;
            bool flashWhiteAtHit = front.Renderer != null && front.Renderer.color.g > 1.5f;
            Vector3 backAtHit = back.transform.position;
            Shot("09a_hybrid_normal_axe_ring");

            // 出招途中再点：TestNormalAttack 与真实左键一样受 _busy 限制，不应多出第二段
            int hpFront1 = front.Health.Current;
            int hpBack1 = back.Health.Current;
            combat.TestNormalAttack();
            bool flashStillAt020 = false;
            bool sampled020 = false;
            while (combat.IsBusy && Time.time - t0 < 2f)
            {
                yield return null;
                if (!sampled020 && Time.time - hitAt >= 0.2f)
                {
                    sampled020 = true;
                    flashStillAt020 = front.Renderer != null && front.Renderer.color.g > 1.5f;
                }
            }
            float busyTotal = Time.time - t0;
            yield return new WaitForSeconds(0.12f);
            bool spamIgnored = front.Health.Current == hpFront1 && back.Health.Current == hpBack1;
            bool flashRestoredAfter = front.Renderer != null && front.Renderer.color.g <= 1.01f;
            float knockbackMoved = Vector3.Distance(backAtHit, back.transform.position);
            Debug.Log(string.Format(
                "[AutoTest] round9 normal head=Axe fxDelay={0:F3}s busy={1:F3}s afterFxToReady={2:F3}s hitFront={3} hitBack={4} spamIgnored={5}",
                fxDelay, busyTotal, busyTotal - fxDelay, hitFront, hitBack, spamIgnored));
            Debug.Log(string.Format(
                "[AutoTest] round10 hitFlash whiteAtHit={0} stillWhiteAt0.20s={1} restoredAfter0.30s={2} knockbackMoved={3:F3}units",
                flashWhiteAtHit, flashStillAt020, flashRestoredAfter, knockbackMoved));

            // ---------------- 2) 点按重击：中=骑士剑 → 180° 金扇，不该出现巨斧的裂痕 ----------------
            int cracksBefore = CountActiveNamed("Crack");
            float th = Time.time;
            combat.TestHeavyTap();
            GameObject heavySlash = null;
            while (heavySlash == null && Time.time - th < 0.6f)
            {
                yield return null;
                heavySlash = GameObject.Find("Slash");
            }
            float heavyFxDelay = Time.time - th;
            Color heavyColor = heavySlash != null ? heavySlash.GetComponent<SpriteRenderer>().color : Color.clear;
            bool goldFan = heavySlash != null && heavyColor.b < 0.7f;
            bool noAxeCrack = CountActiveNamed("Crack") == cracksBefore;
            while (combat.IsBusy && Time.time - th < 2f) yield return null;
            float heavyBusy = Time.time - th;
            Debug.Log(string.Format(
                "[AutoTest] round9 heavyTap mid=KnightSword fxDelay={0:F3}s busy={1:F3}s afterFxToReady={2:F3}s goldFan={3} noAxeCrack={4}",
                heavyFxDelay, heavyBusy, heavyBusy - heavyFxDelay, goldFan, noAxeCrack));

            // ---------------- 3) 蓄力重击：中=骑士剑 → 挥到一半才生成月牙剑气 ----------------
            float tc = Time.time;
            combat.TestChargedHeavy(1f);
            GameObject wave = null;
            while (wave == null && Time.time - tc < 0.6f)
            {
                yield return null;
                wave = GameObject.Find("CrescentWave");
            }
            float waveDelay = Time.time - tc;
            bool waveSpawned = wave != null;
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log(string.Format("[AutoTest] round9 chargedHeavy mid=KnightSword crescentDelay={0:F3}s spawned={1}", waveDelay, waveSpawned));

            // ---------------- 4) Q：后=长枪 → 攻速 +40%（首部巨斧不参与） ----------------
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            int aspdBefore = combat.AspdPercent;
            int techBeforeQ = combat.Tech;
            combat.TestSkillQ();
            int aspdAfter = combat.AspdPercent;
            Debug.Log(string.Format("[AutoTest] round9 skillQ rear=Spear aspd {0}->{1} tech {2}->{3} ok={4}",
                aspdBefore, aspdAfter, techBeforeQ, combat.Tech, aspdAfter == aspdBefore + PlayerCombat.SpearQAttackSpeedBonus));

            // 第十轮反馈 #4：攻速 100% → 140% 后，前摇/挥扫固定，只有后摇变短；蓄力门槛与蓄满跨度同步缩短
            float fastRecovery = combat.EffectiveNormalRecovery;
            float fastChargeStart = combat.EffectiveChargeStartTime;
            float fastChargeSpan = combat.EffectiveChargeFullSpan;
            float tf = Time.time;
            combat.TestNormalAttack();
            yield return null;
            while (combat.IsBusy && Time.time - tf < 2f) yield return null;
            float fastBusy = Time.time - tf;
            Debug.Log(string.Format(
                "[AutoTest] round10 aspd100 recovery={0:F3}s chargeStart={1:F3}s chargeSpan={2:F3}s busy={3:F3}s | aspd{4}% recovery={5:F3}s chargeStart={6:F3}s chargeSpan={7:F3}s busy={8:F3}s faster={9}",
                baseRecovery, baseChargeStart, baseChargeSpan, busyTotal,
                aspdAfter, fastRecovery, fastChargeStart, fastChargeSpan, fastBusy, fastBusy < busyTotal - 0.03f));

            // ---------------- 5) E：末=骑士剑 → 召唤圣剑（不是首部巨斧的三道裂痕） ----------------
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            combat.SetTestAim(frontHome);
            int cracksBeforeE = CountActiveNamed("Crack");
            bool holyBefore = GameObject.Find("HolySword") != null;
            combat.TestSkillE();
            yield return null;
            bool holySpawned = GameObject.Find("HolySword") != null;
            bool noExtraCrack = CountActiveNamed("Crack") == cracksBeforeE;
            yield return new WaitForSecondsRealtime(0.32f);
            Shot("09b_hybrid_holy_sword");
            Debug.Log(string.Format("[AutoTest] round9 skillE tip=KnightSword holyBefore={0} holySpawned={1} noExtraCrack={2}",
                holyBefore, holySpawned, noExtraCrack));
            yield return null;
            yield return new WaitForSecondsRealtime(0.7f);

            // 攻速堆到 240%（超过上限）：有效倍率应封顶 2.0，后摇 0.15s、起蓄 0.25s、蓄满跨度 0.5s
            w.Parts[(int)PartSlot.Tip].StatValue = 100;
            w.Recalculate();
            Debug.Log(string.Format(
                "[AutoTest] round10 aspdCap rawAspd={0}% mul={1:F2} recovery={2:F3}s chargeStart={3:F3}s chargeSpan={4:F3}s",
                combat.AspdPercent, combat.EffectiveAttackSpeedMul, combat.EffectiveNormalRecovery,
                combat.EffectiveChargeStartTime, combat.EffectiveChargeFullSpan));

            // 还原木桩位置、玩家位置与默认武器，后面的流程不受影响
            front.transform.position = frontHome;
            back.transform.position = backHome;
            _player.transform.position = playerHome;
            if (rb != null) { rb.position = playerHome; rb.linearVelocity = Vector2.zero; }
            _boot.SelectWeapon(WeaponType.KnightSword);
            yield return null;
        }

        /// <summary>数当前场景里叫 name 的激活物体（特效根节点用）。</summary>
        private static int CountActiveNamed(string name)
        {
            int count = 0;
            var all = Object.FindObjectsOfType<GameObject>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == name) count++;
            }
            return count;
        }

        private void Shot(string tag)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, tag + "_" + System.DateTime.Now.ToString("HHmmss_fff") + ".png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[AutoTest] shot -> " + file);
        }

        private static int CountParts(InventoryModel inventory)
        {
            int count = 0;
            for (int i = 0; i < InventoryModel.BagSize; i++) if (inventory.PartsBag[i] != null) count++;
            return count;
        }

        private static int CountGems(InventoryModel inventory)
        {
            int count = 0;
            for (int i = 0; i < InventoryModel.BagSize; i++) if (inventory.GemsBag[i] >= 0) count++;
            return count;
        }
    }
}
