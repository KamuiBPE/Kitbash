// AutoTestRunner.Round2.cs
// 本轮反馈的运行时验收：提示框排版/锚点、新获得金色高亮与整理、四把武器的 Q、
// 音效触发记录、怪物房空气墙/边框以及 Boss 五秒渐弱入场。
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Kitbash.UI;
using Kitbash.Weapons;
using Kitbash.Combat;
using Kitbash.Enemies;
using Kitbash.Map;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _round2Failures;

        private void Round2Expect(bool ok, string label)
        {
            if (ok) return;
            _round2Failures++;
            Debug.LogError("[Round2Test] FAIL " + label);
        }

        private static int Round2SfxCount(string key)
        {
            return Sfx.Instance != null ? Sfx.Instance.GetPlayCount(key) : 0;
        }

        private static PartInstance Round2Part(WeaponType weapon, PartSlot slot, int stat, int sockets)
        {
            return new PartInstance
            {
                Weapon = weapon,
                Slot = slot,
                StatValue = stat,
                SocketCount = sockets,
                GemSlots = new[] { -1, -1, -1, -1 }
            };
        }

        private static void Round2Place(PlayerController player, Rigidbody2D rb, Vector3 position)
        {
            if (player != null) player.transform.position = position;
            if (rb != null)
            {
                rb.position = position;
                rb.linearVelocity = Vector2.zero;
            }
        }

        // ============================================================
        // 1/2. 提示框、新获得金色高亮、整理背包
        // ============================================================
        private IEnumerator RunRound2InventoryChecks()
        {
            _round2Failures = 0;
            var inv = _boot.Inventory;
            var ui = _boot.InventoryUI;
            _boot.SelectWeapon(WeaponType.KnightSword);
            ui.ClearTestPointer();
            for (int i = 0; i < InventoryModel.BagSize; i++)
            {
                inv.PartsBag[i] = null;
                inv.GemsBag[i] = -1;
            }
            inv.ClearNewFlags();
            yield return null;

            // 模拟上一轮打开遗留下来的旧物品：先入包，再消费掉它的“新获得”标记。
            var oldHead = Round2Part(WeaponType.KnightSword, PartSlot.Head, 3, 0);
            inv.TryAddPart(oldHead);                    // 0
            inv.TryAddGem(GemType.Health);              // 0
            inv.ClearNewFlags();
            // 这期间新捡到的三件部件、三颗宝石：带新获得标记，故意从索引1开始留下空洞。
            var midKatana = Round2Part(WeaponType.Katana, PartSlot.Mid, 7, 2);
            var headKatana = Round2Part(WeaponType.Katana, PartSlot.Head, 12, 1);
            var tipKatana = Round2Part(WeaponType.Katana, PartSlot.Tip, 15, 0);
            inv.TryAddPart(midKatana);                  // 1
            inv.TryAddPart(headKatana);                 // 2
            inv.TryAddPart(tipKatana);                  // 3
            inv.TryAddGem(GemType.Chaos);               // 1
            inv.TryAddGem(GemType.Attack);              // 2
            inv.TryAddGem(GemType.Purity);              // 3
            inv.DestroyPart(0);                         // 旧物品被丢掉，留下索引0空洞
            inv.DestroyGem(0);
            Round2Expect(inv.NewPartCount == 3 && inv.NewGemCount == 3
                && !inv.IsNewPart(0) && inv.IsNewPart(1) && inv.IsNewPart(2) && inv.IsNewPart(3)
                && !inv.IsNewGem(0) && inv.IsNewGem(1) && inv.IsNewGem(2) && inv.IsNewGem(3),
                "新获得标记应只标记本次打开前新入包的3部件+3宝石，不标记旧物/空格");

            ui.SetOpen(true);
            yield return new WaitForSecondsRealtime(0.18f);
            yield return null;

            Color gold = ui.NewHighlightColor;
            bool goldOverlayOk = gold.a > 0.05f && gold.a < 1f && gold.r > 0.9f && gold.g > 0.55f && gold.b < 0.45f;
            bool beforeOk = goldOverlayOk;
            for (int i = 0; i < 4; i++)
            {
                beforeOk &= ui.IsNewPartHighlighted(i) == (i >= 1 && i <= 3);
                beforeOk &= ui.IsNewGemHighlighted(i) == (i >= 1 && i <= 3);
            }
            Round2Expect(beforeOk, "打开背包时新入包的格子应显示半透明金色滤镜，旧物和空格不显示");
            Shot("35_inventory_new_gold_before_sort");
            yield return null;
            Debug.Log(string.Format("[Round2Test] newDropHighlight beforeSort parts={0} gems={1} color=({2:F2},{3:F2},{4:F2},{5:F2}) ok={6}",
                inv.NewPartCount, inv.NewGemCount, gold.r, gold.g, gold.b, gold.a, beforeOk));

            // UI 点击音效：既验证 TextButton（整理按钮真实 onClick），也验证 UiClickTarget 格子点击桥。
            int clickBeforeCell = Round2SfxCount("ui_click");
            var clicker = ui.GetComponentInChildren<UiClickTarget>();
            Round2Expect(clicker != null, "背包格子应挂 UiClickTarget");
            if (clicker != null)
            {
                clicker.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
            }
            yield return null;
            bool cellClickSfx = Round2SfxCount("ui_click") == clickBeforeCell + 1;
            Round2Expect(cellClickSfx, "点击背包格子的 UiClickTarget 应播放 UI 点击音效");

            // 右键菜单：在部件包索引1（有物、且是新获得）右键，最底部应出现“整理背包”。
            Vector2 partCell1 = new Vector2(106f, 50f);
            ui.SetTestPointerCanvas(partCell1);
            ui.TestOpenBagContextMenu(1, false);
            yield return null;
            bool menuOk = ui.ContextMenuOpen && ui.SortButtonAvailable;
            Shot("42_bag_sort_context_menu");
            yield return null;
            int clickBeforeSort = Round2SfxCount("ui_click");
            ui.TestInvokeSortFromMenu();
            yield return null;
            bool sortClickSfx = Round2SfxCount("ui_click") == clickBeforeSort + 1;
            int[] expectedGemOrder = { (int)GemType.Chaos, (int)GemType.Attack, (int)GemType.Purity, -1 };
            bool compactOk = !ui.ContextMenuOpen
                && inv.PartsBag[0] == midKatana && inv.PartsBag[1] == headKatana && inv.PartsBag[2] == tipKatana && inv.PartsBag[3] == null
                && inv.GemsBag[0] == expectedGemOrder[0] && inv.GemsBag[1] == expectedGemOrder[1]
                && inv.GemsBag[2] == expectedGemOrder[2] && inv.GemsBag[3] == -1;
            bool flagsFollow = inv.IsNewPart(0) && inv.IsNewPart(1) && inv.IsNewPart(2) && !inv.IsNewPart(3)
                && inv.IsNewGem(0) && inv.IsNewGem(1) && inv.IsNewGem(2) && !inv.IsNewGem(3);
            bool uiFlagsAfterSort = ui.IsNewPartHighlighted(0) && ui.IsNewPartHighlighted(1) && ui.IsNewPartHighlighted(2) && !ui.IsNewPartHighlighted(3)
                && ui.IsNewGemHighlighted(0) && ui.IsNewGemHighlighted(1) && ui.IsNewGemHighlighted(2) && !ui.IsNewGemHighlighted(3);
            Round2Expect(menuOk && sortClickSfx && compactOk && flagsFollow && uiFlagsAfterSort,
                "整理背包应位于右键菜单并通过真实按钮回调保序压紧两类背包，金色标记应跟随原物品");
            Debug.Log(string.Format("[Round2Test] sortBags menuOpenWithSort={0} buttonClickSfx={1} orderPreservedAndCompacted={2} flagsFollow={3} uiGoldFlags={4} | parts order=KatanaMid,KatanaHead,KatanaTip | gems order=Chaos,Attack,Purity",
                menuOk, sortClickSfx, compactOk, flagsFollow, uiFlagsAfterSort));
            Shot("36_inventory_new_gold_sorted");
            yield return null;

            // ---- 部件提示框：第一行名字、第二行属性、第三行宝石槽数量、第四行起技能（每8中文字符换行） ----
            Vector2 pointer = new Vector2(82f, 50f);
            ui.SetTestPointerCanvas(pointer);
            ui.TestShowPartBagTooltip(0);   // 整理后索引0是 Katana Mid，较长，能覆盖多行
            yield return null;
            string partTip = ui.TooltipContent;
            string[] pl = partTip.Split('\n');
            bool partLines = pl.Length >= 4 && pl[0] == "太刀·中" && pl[1] == "攻击 +7"
                && pl[2] == "宝石槽数量：2/4" && string.Join("", pl, 3, pl.Length - 3) == WeaponText.PartSkill(WeaponType.Katana, PartSlot.Mid);
            bool partWrapped = pl.Length >= 7 && Round2WrappedWidthOk(pl, 3);
            var rt = ui.TooltipRectTransform;
            float left = rt.anchoredPosition.x, top = -rt.anchoredPosition.y, w = rt.sizeDelta.x, h = rt.sizeDelta.y;
            float viewH = ((RectTransform)rt.parent).rect.height;
            bool partPos = !ui.TooltipAnchoredLeft && Mathf.Abs(left - (pointer.x + 12f)) < 0.01f
                && Mathf.Abs(top - Mathf.Max(6f, Mathf.Min(pointer.y, viewH - h - 6f))) < 0.05f
                && Round2TipInside(ui);
            bool partHoverConsumed = !inv.IsNewPart(0) && !ui.IsNewPartHighlighted(0) && inv.IsNewPart(1) && inv.IsNewPart(2);
            Round2Expect(partLines && partWrapped && partPos && partHoverConsumed,
                "部件提示框应四段成文、换行正确且右置；悬停查看新部件后只消费该格金色提醒");
            Debug.Log(string.Format("[Round2Test] partTooltip lines={0} first3=[{1} | {2} | {3}] skillWrappedLines={4} wrapWidthOk={5} rect=({6:F1},{7:F1},{8:F1}x{9:F1}) pointer=({10},{11}) rightSideGap={12:F1} topAligned={13} insideScreen={14}",
                pl.Length, pl[0], pl.Length > 1 ? pl[1] : "", pl.Length > 2 ? pl[2] : "", pl.Length - 3, partWrapped,
                left, top, w, h, pointer.x, pointer.y, left - pointer.x, Mathf.Abs(top - pointer.y) < 0.01f, Round2TipInside(ui)));
            Debug.Log("[Round2Test] partTooltipText -> " + partTip.Replace("\n", " / "));
            Shot("37_tooltip_part_bag_katana_mid");
            yield return null;

            // ---- 底部行的长部件提示：仍右对齐指针，但整体向上回拉，不能掉出360高的画面 ----
            Vector2 bottomPointer = new Vector2(82f, 266f);
            ui.SetTestPointerCanvas(bottomPointer);
            ui.TestShowPartBagTooltip(0);
            yield return null;
            rt = ui.TooltipRectTransform;
            left = rt.anchoredPosition.x; top = -rt.anchoredPosition.y; w = rt.sizeDelta.x; h = rt.sizeDelta.y;
            float expectedTop = Mathf.Max(6f, Mathf.Min(bottomPointer.y, viewH - h - 6f));
            bool bottomClamp = Mathf.Abs(left - (bottomPointer.x + 12f)) < 0.01f
                && Mathf.Abs(top - expectedTop) < 0.05f && top + h <= viewH - 6f + 0.02f && Round2TipInside(ui);
            Round2Expect(bottomClamp && top < bottomPointer.y, "底部长部件提示应保留右向间距，并回拉到屏幕内不出画");
            Debug.Log(string.Format("[Round2Test] bottomClamp pointerY={0} rectTop={1:F1} height={2:F1} bottom={3:F1} viewBottom={4:F1} margin=6 rightGap={5:F1} clampedUp={6}",
                bottomPointer.y, top, h, top + h, viewH, left - bottomPointer.x, top < bottomPointer.y));
            Shot("41_tooltip_part_bottom_clamped");
            yield return null;

            // ---- 装备栏 34×34 部件 ----
            Vector2 equipPointer = new Vector2(320f, 58f);
            ui.SetTestPointerCanvas(equipPointer);
            ui.TestShowEquipTooltip(0);
            yield return null;
            var equipPart = inv.Weapon.Get(PartSlot.Head);
            rt = ui.TooltipRectTransform;
            float equipLeft = rt.anchoredPosition.x, equipTop = -rt.anchoredPosition.y;
            bool equipOk = ui.TooltipContent == WeaponText.PartTooltip(equipPart)
                && ui.TooltipContent.StartsWith("骑士剑·首\n生命 +0\n宝石槽数量：", StringComparison.Ordinal)
                && !ui.TooltipAnchoredLeft && Mathf.Abs(equipLeft - (equipPointer.x + 12f)) < 0.01f
                && Mathf.Abs(equipTop - equipPointer.y) < 0.05f && Round2TipInside(ui);
            Round2Expect(equipOk, "装备栏34x部件应使用四段式提示并在指针右侧12像素、顶部齐平");
            Shot("38_tooltip_equip_part_34");
            yield return null;

            // ---- 装备栏宝石槽：只读取当前装备，不改动真实存档；这里临时给首部件嵌一颗混沌宝石 ----
            var socketPart = inv.Weapon.Parts[(int)PartSlot.Head];
            socketPart.SocketCount = 1;
            socketPart.GemSlots[0] = (int)GemType.Chaos;
            inv.Weapon.Recalculate();
            Vector2 socketPointer = new Vector2(280f, 43f);
            ui.SetTestPointerCanvas(socketPointer);
            ui.TestShowSocketTooltip(0, 0);
            yield return null;
            string socketTip = ui.TooltipContent;
            string[] sl = socketTip.Split('\n');
            rt = ui.TooltipRectTransform;
            bool socketPos = !ui.TooltipAnchoredLeft && Mathf.Abs(rt.anchoredPosition.x - (socketPointer.x + 12f)) < 0.01f
                && Mathf.Abs(-rt.anchoredPosition.y - socketPointer.y) < 0.05f && Round2TipInside(ui);
            bool socketText = sl.Length >= 2 && sl[0] == "混沌宝石"
                && string.Join("", sl, 1, sl.Length - 1) == WeaponText.GemEffect(GemType.Chaos)
                && sl.Length >= 3 && Round2WrappedWidthOk(sl, 1);
            Round2Expect(socketText && socketPos, "宝石槽提示应第一行宝石名、第二行起为效果并按8中文字符换行，位于右侧");
            Debug.Log(string.Format("[Round2Test] socketGemTooltip lines={0} text='{1}' rightGap={2:F1} wrapped={3}",
                sl.Length, socketTip.Replace("\n", " / "), rt.anchoredPosition.x - socketPointer.x, socketText));
            Shot("39_tooltip_socket_gem");
            yield return null;

            // ---- 右侧宝石背包：提示框必须整体放到鼠标左边，右边缘距鼠标正好12 Canvas像素 ----
            Vector2 gemPointer = new Vector2(437f, 50f);
            ui.SetTestPointerCanvas(gemPointer);
            ui.TestShowGemBagTooltip(0);   // 整理后索引0是混沌宝石（长效果）
            yield return null;
            rt = ui.TooltipRectTransform;
            float gemRight = rt.anchoredPosition.x, gemTop = -rt.anchoredPosition.y, gemW = rt.sizeDelta.x, gemH = rt.sizeDelta.y;
            float gemLeft = gemRight - gemW;
            bool gemOnLeft = ui.TooltipAnchoredLeft && rt.pivot.x > 0.99f
                && Mathf.Abs(gemRight - (gemPointer.x - 12f)) < 0.01f
                && gemLeft >= 4f && gemTop >= 4f && gemTop + gemH <= 356f && Round2TipInside(ui);
            Round2Expect(gemOnLeft, "右侧宝石包提示应在鼠标左侧，右边缘距鼠标12像素且完全在屏幕内");
            string gemTip = ui.TooltipContent;
            string[] gl = gemTip.Split('\n');
            bool gemText = gl.Length >= 3 && gl[0] == "混沌宝石"
                && string.Join("", gl, 1, gl.Length - 1) == WeaponText.GemEffect(GemType.Chaos) && Round2WrappedWidthOk(gl, 1);
            bool gemHoverConsumed = !inv.IsNewGem(0) && !ui.IsNewGemHighlighted(0) && inv.IsNewGem(1) && inv.IsNewGem(2);
            Round2Expect(gemText && gemHoverConsumed, "宝石提示格式正确；悬停右侧新宝石后只消费该格金色提醒");
            Debug.Log(string.Format("[Round2Test] rightGemBag tooltipLeft=true pivotRight={0} rightEdge={1:F1} pointerX={2:F1} gap={3:F1} leftEdge={4:F1} top={5:F1} lines={6} text='{7}'",
                rt.pivot.x > 0.99f, gemRight, gemPointer.x, gemPointer.x - gemRight, gemLeft, gemTop, gl.Length, gemTip.Replace("\n", " / ")));
            Shot("40_tooltip_right_gem_bag_left");
            yield return null;

            // 数值宝石：短效果不换行，仍为两行；同样在鼠标左侧。
            Vector2 gemPtr2 = new Vector2(461f, 50f);
            ui.SetTestPointerCanvas(gemPtr2);
            ui.TestShowGemBagTooltip(1);   // 攻击宝石
            yield return null;
            bool numericGem = ui.TooltipContent == "攻击宝石\n攻击+3" && ui.TooltipContent.Split('\n').Length == 2
                && ui.TooltipAnchoredLeft && Mathf.Abs(ui.TooltipRectTransform.anchoredPosition.x - (gemPtr2.x - 12f)) < 0.01f;
            bool gemHover2Consumed = !inv.IsNewGem(1) && !ui.IsNewGemHighlighted(1) && inv.IsNewGem(2) && ui.IsNewGemHighlighted(2);
            Round2Expect(numericGem && gemHover2Consumed, "数值宝石两行显示且位于左侧；悬停后金色消失且不影响未查看的新宝石");
            Debug.Log(string.Format("[Round2Test] hoverConsumeGold part0Seen={0} remainingNewParts=1,2:{1}/{2} | gem0Seen={3} gem1Seen={4} remainingNewGem2={5}",
                partHoverConsumed, inv.IsNewPart(1), inv.IsNewPart(2), gemHoverConsumed, gemHover2Consumed, inv.IsNewGem(2)));
            yield return null;

            // ---- 关包消费标记：再打开不应继续金色；只高亮关闭期间新捡到的物品 ----
            ui.ClearTestPointer();
            ui.SetOpen(false);
            yield return new WaitForSecondsRealtime(0.1f);
            Round2Expect(inv.NewPartCount == 0 && inv.NewGemCount == 0, "关闭背包后应消费本次新获得标记");
            ui.SetOpen(true);
            yield return new WaitForSecondsRealtime(0.12f);
            yield return null;
            bool clearedUi = true;
            for (int i = 0; i < 4; i++) clearedUi &= !ui.IsNewPartHighlighted(i) && !ui.IsNewGemHighlighted(i);
            Round2Expect(clearedUi, "重新打开且期间无新掉落时不应再金色高亮旧物");
            ui.SetOpen(false);
            yield return new WaitForSecondsRealtime(0.08f);

            var newMid2 = Round2Part(WeaponType.KnightSword, PartSlot.Mid, 6, 1);
            Round2Expect(inv.TryAddPart(newMid2) && inv.TryAddGem(GemType.Defense), "测试用新物品应放到索引3");
            ui.SetOpen(true);
            yield return new WaitForSecondsRealtime(0.12f);
            yield return null;
            bool onlyNew = ui.IsNewPartHighlighted(3) && ui.IsNewGemHighlighted(3) && !ui.IsNewPartHighlighted(0)
                && !ui.IsNewGemHighlighted(0) && !ui.IsNewGemHighlighted(1) && !ui.IsNewGemHighlighted(2);
            // 使用掉新部件/新宝石后，对应的金色滤镜在这一帧刷新后消失；旧装备回填不继承新物标记。
            bool equipped = inv.EquipFromBag(3, PartSlot.Mid);
            yield return null;
            bool equipClears = equipped && inv.PartsBag[3] != newMid2 && !ui.IsNewPartHighlighted(3);
            var tipPartNow = inv.Weapon.Parts[(int)PartSlot.Tip];
            tipPartNow.SocketCount = 1;
            tipPartNow.GemSlots[0] = -1;
            inv.Weapon.Recalculate();
            bool socketed = inv.SocketGemFromBag(3, PartSlot.Tip, 0);
            yield return null;
            bool socketClears = socketed && inv.GemsBag[3] == -1 && !ui.IsNewGemHighlighted(3) && tipPartNow.GemAt(0) == GemType.Defense;
            Round2Expect(onlyNew && equipClears && socketClears, "再次打开只高亮期间新入包的物品；装上/镶上后金牌应消失");
            Debug.Log(string.Format("[Round2Test] newFlags reopenCleared={0} onlyIndex3Highlighted={1} equipClearsGold={2} socketClearsGold={3}",
                clearedUi && inv.NewPartCount == 0, onlyNew, equipClears, socketClears));

            // 清空测试背包并恢复默认武器，后续原有冒烟流程从干净状态继续。
            ui.SetOpen(false);
            yield return new WaitForSecondsRealtime(0.08f);
            for (int i = 0; i < InventoryModel.BagSize; i++)
            {
                inv.PartsBag[i] = null;
                inv.GemsBag[i] = -1;
            }
            inv.ClearNewFlags();
            _boot.SelectWeapon(WeaponType.KnightSword);
            ui.ClearTestPointer();
            yield return null;
            Debug.Log("[Round2Test] inventory checks failures=" + _round2Failures);
        }

        /// <summary>换行后：除最后一行外每行不超过8个中文字符宽（收尾标点可贴在第8格后），末行也不超限。</summary>
        private static bool Round2WrappedWidthOk(string[] lines, int start)
        {
            bool hasWrap = false;
            for (int i = start; i < lines.Length; i++)
            {
                if (i > start) hasWrap = true;
                float width = TooltipText.LineWidth(lines[i]);
                if (width <= 0f || width > TooltipText.ChineseCharsPerLine + 1.001f) return false;
                if (i > start && IsClosingPunct(lines[i][0])) return false;   // 标点不能落在行首
            }
            return hasWrap;
        }

        private static bool IsClosingPunct(char c)
        {
            return "，。；、：？！％）》】」』”’,.;:!?%)]".IndexOf(c) >= 0;
        }

        private static bool Round2TipInside(InventoryUI ui)
        {
            var rt = ui.TooltipRectTransform;
            if (rt == null) return false;
            float w = rt.sizeDelta.x, h = rt.sizeDelta.y;
            float left = ui.TooltipAnchoredLeft ? rt.anchoredPosition.x - w : rt.anchoredPosition.x;
            float top = -rt.anchoredPosition.y;
            var parent = rt.parent as RectTransform;
            float viewW = parent != null ? parent.rect.width : 640f;
            float viewH = parent != null ? parent.rect.height : 360f;
            return left >= 5.99f && left + w <= viewW - 5.99f && top >= 5.99f && top + h <= viewH - 5.99f;
        }

        // ============================================================
        // 6 + 3. 四把武器 Q 的新效果/数值与对应音效接线
        // ============================================================
        private IEnumerator RunRound2SkillChecks(CombatTarget dummy)
        {
            var combat = _boot.Combat;
            var rb = _player.GetComponent<Rigidbody2D>();
            Vector3 playerHome = _player.transform.position;
            Vector3 dummyHome = dummy.transform.position;
            Vector3 attackPos = dummyHome + new Vector3(-1.8f, 0f, 0f);

            // ---------- 骑士剑 Q：+30%乘算、10秒、E消耗10→5 ----------
            _boot.SelectWeapon(WeaponType.KnightSword);
            combat.TestClearWeaponBuffs();
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            Round2Place(_player, rb, attackPos);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            combat.SetTestAim(dummyHome);
            yield return null;
            int buffSfxBeforeKnight = Round2SfxCount("buff_q");
            int landSfxBeforeKnight = Round2SfxCount("holy_sword_land");
            int techBeforeKnightQ = combat.Tech;
            combat.TestSkillQ();
            bool knightQ = combat.KnightQActive && combat.Tech == techBeforeKnightQ - 10
                && combat.KnightQRemaining > 9.75f && combat.KnightQRemaining <= 10.001f
                && Mathf.Abs(combat.CurrentDamageMultiplier - 1.3f) < 1e-4f
                && Round2SfxCount("buff_q") == buffSfxBeforeKnight + 1;
            // 普攻70%：5×0.7×1.3=4.55→5（未加成的同一次是3.5→4），证明乘算生效。
            int knightHp0 = dummy.Health.Current;
            float tk = Time.time;
            combat.TestLeftClick();
            while (combat.IsBusy && Time.time - tk < 1.5f) yield return null;
            int knightNormalDrop = knightHp0 - dummy.Health.Current;
            int knightNormalExpected = DamageMath.RollDamage(combat.PanelAttack, 0.7f * 1.3f);
            int knightNormalUnbuffed = DamageMath.RollDamage(combat.PanelAttack, 0.7f);
            bool knightNormal = knightNormalDrop == knightNormalExpected && knightNormalDrop != knightNormalUnbuffed;
            yield return new WaitForSeconds(0.55f);   // 连招窗口，不影响Q buff
            // E 消耗从10降至5；圣剑300%×1.3=390%→5×3.9=19.5→20（未加成15）。
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            dummy.Health.Configure(dummy.Health.Max, true);
            combat.SetTestAim(dummyHome);
            int techBeforeKnightE = combat.Tech;
            int knightEHp0 = dummy.Health.Current;
            combat.TestSkillE();
            int knightECost = techBeforeKnightE - combat.Tech;
            yield return new WaitForSeconds(0.6f);
            int knightEDrop = knightEHp0 - dummy.Health.Current;
            int knightEExpected = DamageMath.RollDamage(combat.PanelAttack, 3.0f * 1.3f);
            bool knightE = knightECost == PlayerCombat.KnightQESkillCost && knightEDrop == knightEExpected
                && knightEDrop != DamageMath.RollDamage(combat.PanelAttack, 3.0f);
            bool knightLandSfx = Round2SfxCount("holy_sword_land") == landSfxBeforeKnight + 1;
            Round2Expect(knightQ && knightNormal && knightE && knightLandSfx,
                "骑士剑Q应10秒内乘算+30%、E消耗降为5；普攻与圣剑伤害提升；圣剑落地应播放专用音效");
            Debug.Log(string.Format("[Round2Test] KnightQ active={0} cost={1}->{2} remain={3:F3}s dmgMul={4:F2} | normalDrop={5} expected(70%×1.3)={6} unbuffed={7} | E cost={8} drop={9} expected(300%×1.3)={10} | landSfx={11}",
                combat.KnightQActive, techBeforeKnightQ, techBeforeKnightQ - 10, combat.KnightQRemaining,
                combat.CurrentDamageMultiplier, knightNormalDrop, knightNormalExpected, knightNormalUnbuffed,
                knightECost, knightEDrop, knightEExpected, knightLandSfx));

            // ---------- 巨斧 Q：仅E追加/倍增裂痕，3→6道，每道150%，共450%→900%；不再影响蓄力砸地 ----------
            _boot.SelectWeapon(WeaponType.Axe);
            combat.TestClearWeaponBuffs();
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            Round2Place(_player, rb, attackPos);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            combat.SetTestAim(dummyHome);
            yield return null;
            int axePerHit = DamageMath.RollDamage(combat.PanelAttack, PlayerCombat.AxeQCrackMultiplier);
            int fleshBeforePlainAxe = Round2SfxCount("flesh_hit");
            int plainAxeHp0 = dummy.Health.Current;
            int techBeforePlainAxe = combat.Tech;
            combat.TestSkillE();
            int plainAxeDrop = plainAxeHp0 - dummy.Health.Current;
            int plainAxeHits = Round2SfxCount("flesh_hit") - fleshBeforePlainAxe;
            // 每次命中会按既有规则回1技力，所以“基础消耗10”用 开始时技力 - 当前技力 + 命中次数 == 10 验证。
            int plainAxeNetCost = techBeforePlainAxe - combat.Tech + plainAxeHits;
            bool plainAxeOk = plainAxeHits == 3 && plainAxeDrop == 3 * axePerHit && plainAxeNetCost == 10;
            // 受击后的弧线击退现在持续0.2s；等木桩完整落地后再复位，避免把尚未结束的位移带入下一段伤害测试。
            yield return new WaitForSeconds(0.23f);

            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            int buffSfxBeforeAxe = Round2SfxCount("buff_q");
            int crackSfxBeforeAxe = Round2SfxCount("axe_e_crack");
            int techBeforeAxeQ = combat.Tech;
            combat.TestSkillQ();
            bool axeQ = combat.AxeQActive && combat.Tech == techBeforeAxeQ - 10
                && combat.AxeQRemaining > 9.75f && combat.AxeQRemaining <= 10.001f && !combat.KnightQActive
                && Mathf.Abs(combat.CurrentDamageMultiplier - 1f) < 1e-4f
                && Round2SfxCount("buff_q") == buffSfxBeforeAxe + 1;
            int fleshBeforeAxeQ = Round2SfxCount("flesh_hit");
            int axeQHp0 = dummy.Health.Current;
            combat.TestSkillE();
            int axeQDrop = axeQHp0 - dummy.Health.Current;
            int axeQHits = Round2SfxCount("flesh_hit") - fleshBeforeAxeQ;
            bool axeQMultiply = axeQHits == 6 && axeQDrop == 6 * axePerHit && axeQDrop == 2 * plainAxeDrop
                && Round2SfxCount("axe_e_crack") == crackSfxBeforeAxe + 1;
            // 新规则下 Q 不应给蓄力砸地再补一道裂痕：基线近/远两条线=2次命中×200%=20伤害；带Q仍应只有2次。
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            int fleshBeforeAxeSlam = Round2SfxCount("flesh_hit");
            int axeSlamHp0 = dummy.Health.Current;
            combat.TestChargedHeavy(0f);
            yield return new WaitForSeconds(0.42f);
            int axeSlamDrop = axeSlamHp0 - dummy.Health.Current;
            int axeSlamHits = Round2SfxCount("flesh_hit") - fleshBeforeAxeSlam;
            // 第六轮：蓄力斧本体按蓄力比例100%~200%，另固定附带一条150%裂痕；此处是刚过起蓄门槛(ratio≈0)，Q不改变蓄力伤害。
            int axeSlamSelf = DamageMath.RollDamage(combat.PanelAttack, 1.0f);
            int axeSlamCrack = DamageMath.RollDamage(combat.PanelAttack, PlayerCombat.AxeQCrackMultiplier);
            bool axeHeavyUnaffected = combat.AxeQActive && axeSlamHits == 2 && axeSlamDrop == axeSlamSelf + axeSlamCrack;
            Round2Expect(plainAxeOk && axeQ && axeQMultiply && axeHeavyUnaffected,
                "巨斧Q应只强化E：未强化3道×150%，强化后6道共900%；蓄力重击保持原样");
            Debug.Log(string.Format("[Round2Test] AxeQ active={0} cost={1}->{2} remain={3:F3}s | E plain hits={4} drop={5} (3×{6}=450%) netCostAfterHitRegen={7} | E with Q hits={8} drop={9} (6×{6}=900%, ratio={10:F2}) | chargedHeavy with Q hits={11} drop={12} expected self{13}+baseCrack{14} unaffected={15} | buffSfx+1={16}",
                combat.AxeQActive, techBeforeAxeQ, techBeforeAxeQ - 10, combat.AxeQRemaining,
                plainAxeHits, plainAxeDrop, axePerHit, plainAxeNetCost,
                axeQHits, axeQDrop, plainAxeDrop > 0 ? axeQDrop / (float)plainAxeDrop : 0f,
                axeSlamHits, axeSlamDrop, axeSlamSelf, axeSlamCrack, axeHeavyUnaffected, Round2SfxCount("buff_q") - buffSfxBeforeAxe));
            combat.TestClearWeaponBuffs();

            // ---------- 长枪 Q：+60%攻速10秒；Q与E开启共用buff声；圣枪突刺有“咻”声 ----------
            _boot.SelectWeapon(WeaponType.Spear);
            combat.TestClearWeaponBuffs();
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            Round2Place(_player, rb, attackPos);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            combat.SetTestAim(dummyHome);
            yield return null;
            int aspdBefore = combat.AspdPercent;
            int techBeforeSpearQ = combat.Tech;
            int buffSfxBeforeSpear = Round2SfxCount("buff_q");
            combat.TestSkillQ();
            bool spearQ = combat.SpearQActive && combat.Tech == techBeforeSpearQ - 10
                && combat.SpearQRemaining > 9.75f && combat.SpearQRemaining <= 10.001f
                && combat.AspdPercent == aspdBefore + PlayerCombat.SpearQAttackSpeedBonus
                && Round2SfxCount("buff_q") == buffSfxBeforeSpear + 1;
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            int techBeforeSpearE = combat.Tech;
            int buffSfxBeforeSpearE = Round2SfxCount("buff_q");
            combat.TestSkillE();
            bool spearEOk = combat.HolyStance && combat.Tech == techBeforeSpearE - 10
                && Round2SfxCount("buff_q") == buffSfxBeforeSpearE + 1;   // 与Q同一个 key/素材
            int thrustSfxBefore = Round2SfxCount("spear_thrust");
            combat.TestNormalAttack();   // 圣枪形态下替换成 HolyDash
            yield return new WaitForSeconds(0.25f);
            bool thrustSfx = Round2SfxCount("spear_thrust") == thrustSfxBefore + 1;
            yield return new WaitForSeconds(0.55f);
            Round2Expect(spearQ && spearEOk && thrustSfx, "长枪Q应+60%攻速持续10秒；E开启与Q共用音效；圣枪突刺播放突刺咻声");
            Debug.Log(string.Format("[Round2Test] SpearQ aspd {0}->{1} (+{2}) cost={3}->{4} remain={5:F3}s | E cast stance={6} sharesBuffClipDelta=1 | holyDash thrustSfx={7}",
                aspdBefore, combat.AspdPercent, combat.AspdPercent - aspdBefore, techBeforeSpearQ,
                combat.Tech, combat.SpearQRemaining, combat.HolyStance && spearEOk, thrustSfx));
            combat.TestClearWeaponBuffs();
            _boot.SelectWeapon(WeaponType.KnightSword);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            Round2Place(_player, rb, playerHome);
            yield return new WaitForSeconds(0.35f);
            Debug.Log("[Round2Test] skill checks failuresSoFar=" + _round2Failures);
        }

        // ============================================================
        // 4/3. 怪物房封锁、边框、空气墙、清房解除、仅实际出场时叫声
        // ============================================================
        private IEnumerator RunRound2RoomChecks(EnemyRoom room)
        {
            var combat = _boot.Combat;
            var rb = _player.GetComponent<Rigidbody2D>();
            var seal = room.Seal;
            if (seal == null)
            {
                Round2Expect(false, "怪物房缺少 CombatRoomSeal");
                yield break;
            }
            bool lockAtEntry = room.Activated && room.IsCombatLocked && seal.IsShown
                && seal.ActiveBarrierCount == seal.OpeningCount && seal.OpeningCount > 0;
            bool borderOk = seal.BorderStrips.Count == 4;
            for (int i = 0; i < seal.BorderStrips.Count; i++)
            {
                var sr = seal.BorderStrips[i];
                borderOk &= sr != null && sr.gameObject.activeInHierarchy && sr.color.a > 0f && sr.color.a < 0.6f
                    && sr.color.b > sr.color.r && sr.color.b > 0.7f && sr.sortingOrder == CombatRoomSeal.BorderSortingOrder;
            }
            float topBand = seal.BorderStrips.Count > 0 ? seal.BorderStrips[0].transform.localScale.y : 0f;
            float sideBand = seal.BorderStrips.Count > 2 ? seal.BorderStrips[2].transform.localScale.x : 0f;
            borderOk &= Mathf.Abs(topBand - 0.25f) < 1e-4f && Mathf.Abs(sideBand - 0.25f) < 1e-4f
                && Mathf.Abs(CombatRoomSeal.BoundaryThicknessPixels - 8f) < 0.001f;
            int goblinAtEntry = 0;
            for (int k = 0; k < 4; k++) goblinAtEntry += Round2SfxCount("goblin_" + k);
            bool goblinOnlySpawned = goblinAtEntry == room.SpawnedCount && room.SpawnedCount > 0;
            Round2Expect(lockAtEntry && borderOk && goblinOnlySpawned,
                "进入怪物房应立即封所有开口并显示8px浅蓝边框；进房前隐藏怪不应提前叫");
            Debug.Log(string.Format("[Round2Test] roomLock active={0} locked={1} openings={2} activeBarriers={3} borderStrips={4} thicknessPx=8 topBand={5:F3} sideBand={6:F3} | goblinCallsAtEntry={7} spawnedAtEntry={8} onlyOnSpawn={9}",
                room.Activated, room.IsCombatLocked, seal.OpeningCount, seal.ActiveBarrierCount, seal.BorderStrips.Count,
                topBand, sideBand, goblinAtEntry, room.SpawnedCount, goblinOnlySpawned));

            // 用玩家真实 Rigidbody2D 向第一个开口冲刺/行走：空气墙必须拦在房间内。 
            var barrier = seal.Barriers[0];
            Vector2 barrierCenter = barrier.bounds.center;
            Vector2 fromCenter = barrierCenter - room.Rect.center;
            Vector2 outward = Mathf.Abs(fromCenter.x) > Mathf.Abs(fromCenter.y)
                ? new Vector2(Mathf.Sign(fromCenter.x), 0f)
                : new Vector2(0f, Mathf.Sign(fromCenter.y));
            Vector3 startInside = barrierCenter - outward * 0.80f;
            Round2Place(_player, rb, startInside);
            _player.SetTestInput(outward);
            yield return new WaitForSeconds(0.55f);
            _player.SetTestInput(Vector2.zero);
            rb.linearVelocity = Vector2.zero;
            bool blockedByAirWall = room.Rect.Contains(_player.transform.position);
            float wallTravel = Vector2.Dot((Vector2)_player.transform.position - (Vector2)startInside, outward);
            Round2Expect(blockedByAirWall && wallTravel < 0.70f, "战斗房间空气墙应阻止玩家从开口离开");
            Debug.Log(string.Format("[Round2Test] airWall roomBounds={0} playerAfterWalk={1} insideRoom={2} outwardTravel={3:F3} (free walk would exceed1.5) barrierNormalAxis=({4:F0},{5:F0})",
                room.Rect, _player.transform.position, blockedByAirWall, wallTravel, outward.x, outward.y));

            // 把玩家放回出生房后再逐批清完（不拾取掉落，以免影响后续背包随机测试）。
            var spawn = _boot.Graph.Get(_boot.Graph.SpawnId);
            Round2Place(_player, rb, spawn.Center);
            combat.Health.SetCurrent(combat.Health.Max);
            int killed = 0, loops = 0;
            while (!room.IsRoomCleared && loops < 80)
            {
                yield return new WaitForSeconds(0.40f);
                for (int i = 0; i < room.Enemies.Count; i++)
                {
                    var e = room.Enemies[i];
                    if (e == null || !e.gameObject.activeInHierarchy || e.Health == null || e.Health.IsDead) continue;
                    e.Health.Take(99999);
                    killed++;
                }
                loops++;
            }
            yield return new WaitForSeconds(0.15f);
            bool allDead = killed == room.Enemies.Count;
            bool unlocked = room.IsRoomCleared && !room.IsCombatLocked && !seal.IsShown && seal.ActiveBarrierCount == 0;
            bool wallsOff = true;
            for (int i = 0; i < seal.Barriers.Count; i++)
                wallsOff &= seal.Barriers[i] == null || (!seal.Barriers[i].enabled && !seal.Barriers[i].gameObject.activeInHierarchy);
            int goblinAfterClear = 0;
            for (int k = 0; k < 4; k++) goblinAfterClear += Round2SfxCount("goblin_" + k);
            bool callsMatchSpawns = goblinAfterClear == killed;
            Round2Expect(allDead && unlocked && wallsOff && callsMatchSpawns,
                "击杀本房全部渐进波次后应解锁：边框消失、所有空气墙失效；叫声次数与实际出场次数一致");
            Debug.Log(string.Format("[Round2Test] roomClear killed={0}/{1} iterations={2} cleared={3} locked={4} borderShown={5} activeBarriers={6}/{7} allWallsDisabled={8} | goblin calls 0/1/2/3={9}/{10}/{11}/{12} total={13} matchesSpawns={14}",
                killed, room.Enemies.Count, loops, room.IsRoomCleared, room.IsCombatLocked, seal.IsShown,
                seal.ActiveBarrierCount, seal.OpeningCount, wallsOff,
                Round2SfxCount("goblin_0"), Round2SfxCount("goblin_1"), Round2SfxCount("goblin_2"), Round2SfxCount("goblin_3"),
                goblinAfterClear, callsMatchSpawns));
            _player.SetTestInput(Vector2.zero);
            rb.linearVelocity = Vector2.zero;
            combat.Health.SetCurrent(combat.Health.Max);
        }

        // ============================================================
        // 5/3. Boss 五秒入场：半空出现→缓慢降落到场地中央；低吼+震屏同步持续并在末段渐弱
        // ============================================================
        private IEnumerator RunRound2BossChecks(RoomNode bossRoom)
        {
            var boss = _boot.Boss;
            var rb = _player.GetComponent<Rigidbody2D>();
            var combat = _boot.Combat;
            var cam = Camera.main != null ? Camera.main.GetComponent<FollowCamera>() : null;
            var bossRoomComp = boss != null ? boss.Room : null;
            if (boss == null || cam == null || bossRoomComp == null || bossRoomComp.Seal == null)
            {
                Round2Expect(false, "Boss 入场测试缺少 BossBrain/FollowCamera/房间封锁组件");
                yield break;
            }
            int roarCountBefore = Round2SfxCount("boss_roar");
            int deathGrowlBefore = Round2SfxCount("boss_growl_death");
            int hpBeforeEntrance = boss.Health.Current;
            // 尚未踏入 Boss 房：只有预创建的隐藏 Boss，不能提前入吼或震动。
            bool quietBeforeEntry = roarCountBefore == 0 && !boss.IsEntering && !boss.gameObject.activeInHierarchy
                && !cam.IsShaking && !bossRoomComp.IsCombatLocked;
            Round2Expect(quietBeforeEntry, "到达楼层/在Boss房外时不应提前播放Boss入场吼叫或震屏");

            Vector3 enterPos = bossRoom.Center + new Vector2(0f, -2f);
            Round2Place(_player, rb, enterPos);
            float tQuery = Time.time;
            while ((boss == null || !boss.IsEntering) && Time.time - tQuery < 1f) yield return null;
            bool started = boss.IsEntering && boss.EntranceElapsed <= 0.25f;
            float entranceT0 = Time.time - boss.EntranceElapsed;
            int roarOnEntry = Round2SfxCount("boss_roar");
            bool roarOnce = roarOnEntry == roarCountBefore + 1;
            bool roomLocked = bossRoomComp.IsCombatLocked && bossRoomComp.Seal.IsShown
                && bossRoomComp.Seal.ActiveBarrierCount == bossRoomComp.Seal.OpeningCount;
            bool shakeStarted = cam.IsShaking && cam.CurrentShakeAmplitudePixels > 0f;
            bool startHigh = boss.transform.position.y > boss.LandingCenter.y + 5f;
            bool isInvulnerable = boss.BlocksIncomingHit;
            // 对Boss投一次真实攻击流程的命中（IInvulnerableTarget），入场期间必须完全免伤。
            combat.HitTargetDirect(boss.GetComponent<CombatTarget>(), 1.5f, true);
            bool entranceNoDamage = boss.Health.Current == hpBeforeEntrance;
            yield return null;   // 让 Sfx.Update 完成极短的起音斜坡（0.06s），再验证确实已发声
            bool sfxStarted = Sfx.Instance != null && Sfx.Instance.BossRoarActive && Sfx.Instance.BossRoarVolume > 0f;
            Round2Expect(started && roarOnce && roomLocked && sfxStarted && shakeStarted && startHigh && isInvulnerable && entranceNoDamage,
                "进入Boss房应立即封房、从高空出现、吼叫与震屏各触发一次，入场降落期间不可受击");

            float peakVol = 0f, peakAmp = 0f, midVol = -1f, midAmp = -1f, lateVol = -1f, lateAmp = -1f;
            float midY = 0f, lateY = 0f, lastY = boss.transform.position.y;
            bool yMonotonic = true;
            bool shotDescending = false, shotMid = false;
            float hardTimeout = entranceT0 + 6.5f;
            while (boss.IsEntering && Time.time < hardTimeout)
            {
                float elapsed = boss.EntranceElapsed;
                float y = boss.transform.position.y;
                if (y > lastY + 0.0005f) yMonotonic = false;
                lastY = y;
                float vol = Sfx.Instance != null ? Sfx.Instance.BossRoarVolume : 0f;
                float amp = cam.CurrentShakeAmplitudePixels;
                peakVol = Mathf.Max(peakVol, vol);
                peakAmp = Mathf.Max(peakAmp, amp);
                if (midVol < 0f && elapsed >= 3.80f) { midVol = vol; midAmp = amp; midY = y; }
                if (lateVol < 0f && elapsed >= 4.60f && elapsed < 4.95f) { lateVol = vol; lateAmp = amp; lateY = y; }
                if (!shotDescending && elapsed >= 0.85f) { shotDescending = true; Shot("22_boss_fight"); }
                if (!shotMid && elapsed >= 2.50f) { shotMid = true; Shot("22a_boss_descending"); }
                yield return null;
            }
            yield return null;   // 让 FollowCamera.LateUpdate 跑完落地这一帧
            float landedAfter = Time.time - entranceT0;
            float landingOffset = Vector2.Distance(boss.transform.position, boss.LandingCenter);
            bool atCenter = landingOffset < 0.001f && Vector2.Distance(boss.LandingCenter, bossRoom.Center) < 0.001f;
            bool landed = !boss.IsEntering && !boss.BlocksIncomingHit && boss.EntranceElapsed == BossBrain.EntranceDuration;
            bool endedSync = Sfx.Instance != null && !Sfx.Instance.BossRoarActive && Sfx.Instance.BossRoarVolume <= 0.0001f
                && !cam.IsShaking && cam.CurrentShakeAmplitudePixels <= 0.0001f;
            bool stillLockedUntilDeath = bossRoomComp.IsCombatLocked && bossRoomComp.Seal.IsShown;
            bool fadeAudio = peakVol > midVol + 0.04f && midVol > lateVol + 0.04f && lateVol >= 0f;
            bool fadeShake = peakAmp > midAmp + 0.15f && midAmp > lateAmp + 0.15f && lateAmp >= 0f;
            bool durationOk = Mathf.Abs(landedAfter - BossBrain.EntranceDuration) < 0.15f;
            Round2Expect(landed && atCenter && endedSync && stillLockedUntilDeath && yMonotonic && fadeAudio && fadeShake && durationOk,
                "Boss应恰在5秒抵达中央并开始战斗；吼叫/震屏同帧结束，末段音量与振幅逐级渐弱，落地前仍封房");
            Debug.Log(string.Format("[Round2Test] bossEntrance startHigh={0} yStart={1:F2} land={2:F2} duration={3:F3}s realElapsed={4:F3}s atCenterOffset={5:F4} monotonicDown={6} invulnerableDuringEntry={7} blockedDmg={8} aliveAfterBlock={9} lockedAtLanding={10} combatStarted={11}",
                startHigh, boss.LandingCenter.y + BossBrain.EntranceDropHeight, boss.LandingCenter.y,
                boss.EntranceElapsed, landedAfter, landingOffset, yMonotonic, isInvulnerable, entranceNoDamage,
                boss.Health.Current == hpBeforeEntrance, landed, stillLockedUntilDeath, landed));
            Debug.Log(string.Format("[Round2Test] bossEntranceFx roarOnce={0} roarCalls={1} | audio volume peak={2:F3} mid@3.8s={3:F3} late@4.6s={4:F3} end={5:F3} fadeOk={6} | shakeAmpPx peak={7:F3} mid={8:F3} late={9:F3} end={10:F3} fadeOk={11} | endSync={12} | yAt3.8s={13:F2} yAt4.6s={14:F2}",
                roarOnce, Round2SfxCount("boss_roar"), peakVol, midVol, lateVol, Sfx.Instance.BossRoarVolume, fadeAudio,
                peakAmp, midAmp, lateAmp, cam.CurrentShakeAmplitudePixels, fadeShake, endedSync, midY, lateY));
            Shot("22b_boss_landed");
            yield return null;

            // 落地开战后验证受击低吼：用固定随机种子连续造成至多100次1点真实伤害，10%概率路径应被命中且Boss仍存活。
            int hitGrowlBefore = Round2SfxCount("boss_growl_hit");
            UnityEngine.Random.InitState(20261223);
            int hitAttempts = 0;
            while (Round2SfxCount("boss_growl_hit") == hitGrowlBefore && hitAttempts < 100 && !boss.Health.IsDead)
            {
                boss.Health.Take(1);
                hitAttempts++;
            }
            int hitGrowlDelta = Round2SfxCount("boss_growl_hit") - hitGrowlBefore;
            bool hitGrowlPlayed = hitGrowlDelta > 0 && !boss.Health.IsDead;
            Round2Expect(hitGrowlPlayed, "Boss落地后受到攻击应按10%概率触发低吼，死亡那一下只算死亡低吼");
            Debug.Log(string.Format("[Round2Test] bossHitGrowl chance={0:F2} attempts={1} triggeredCount={2} alive={3} hpBeforeRestore={4}",
                BossBrain.HitGrowlChance, hitAttempts, hitGrowlDelta, !boss.Health.IsDead, boss.Health.Current));
            boss.Health.Configure(500, true);   // 还原测试扣掉的少量血量

            // 第四轮：Boss受击同样闪红白，但作为巨物绝不吃击退/击飞；位置不能因玩家命中改变。
            var bossTarget = boss.GetComponent<CombatTarget>();
            Vector2 bossPosBeforeHit = boss.transform.position;
            combat.HitTargetDirect(bossTarget, 0.1f, false);
            Color bossHitColor = bossTarget.Renderer.color;
            bool bossNoKnockback = !bossTarget.IsKnockbackActive
                && Vector2.Distance(boss.transform.position, bossPosBeforeHit) < 0.00001f;
            bool bossFlashRed = bossTarget.IsFlashing && bossHitColor.r > 1.5f && bossHitColor.g < 0.5f;
            yield return new WaitForSeconds(0.23f);
            Color bossWhiteColor = bossTarget.Renderer.color;
            bool bossFlashWhite = bossTarget.IsFlashing && bossWhiteColor.g > 1.5f && bossTarget.Renderer.color.r > 1.5f;
            Round2Expect(bossNoKnockback && bossFlashRed && bossFlashWhite,
                "Boss受击应同走红→白→红滤镜，但完全不被击退/击飞");
            Debug.Log(string.Format("[Round2Test] round4 bossHitFeedback redStart={0} whiteAt0.23s={1} immuneToKnockback={2} positionDeltaWhenHit=0",
                bossFlashRed, bossFlashWhite, bossNoKnockback));
            boss.Health.Configure(500, true);

            // 旧版调试占位检查（保持原有回归日志）
            bool noLegacyBoss = GameObject.Find("BossPlaceholder") == null;
            bool hasCurrentBoss = GameObject.Find("Boss") != null;
            Debug.Log(string.Format("[AutoTest] round10 boss legacyPlaceholderGone={0} currentBossPresent={1}", noLegacyBoss, hasCurrentBoss));

            // 击败 Boss：死亡低吼恰好一次；胜利弹窗会把 timeScale 置0，仍需下一帧自动解除封房/边框。
            if (_boot.BossHealth != null) _boot.BossHealth.Take(99999);
            yield return new WaitForSecondsRealtime(0.30f);
            bool deathGrowlOnce = Round2SfxCount("boss_growl_death") == deathGrowlBefore + 1;
            bool releasedOnDeath = bossRoomComp.IsRoomCleared && !bossRoomComp.IsCombatLocked
                && !bossRoomComp.Seal.IsShown && bossRoomComp.Seal.ActiveBarrierCount == 0;
            Round2Expect(deathGrowlOnce && releasedOnDeath, "Boss死亡应再低吼一次，并自动撤掉Boss房边框/空气墙");
            Debug.Log(string.Format("[Round2Test] bossDeath growlOnce={0} deathGrowlCalls={1} hitGrowlsTotal={2} chance={3:F2} | roomReleasedEvenWhileVictoryModalPaused={4} cleared={5} locked={6} borderShown={7} activeBarriers={8} timeScale={9}",
                deathGrowlOnce, Round2SfxCount("boss_growl_death"), Round2SfxCount("boss_growl_hit"), BossBrain.HitGrowlChance,
                releasedOnDeath, bossRoomComp.IsRoomCleared, bossRoomComp.IsCombatLocked, bossRoomComp.Seal.IsShown,
                bossRoomComp.Seal.ActiveBarrierCount, Time.timeScale));
            Shot("23_victory");
            yield return null;
            if (_boot.VictoryDialog != null) _boot.VictoryDialog.ContinueGame();
            yield return new WaitForSecondsRealtime(0.3f);
        }

        // ============================================================
        // 3. 音频总线最终审计：从真实游戏动作里累计的播放次数
        // ============================================================
        private void RunRound2AudioAudit()
        {
            string[] required =
            {
                "ui_click", "weapon_swing", "flesh_hit", "buff_q", "holy_sword_land", "spear_thrust",
                "axe_e_crack", "katana_iai", "guard_dull", "guard_perfect", "dodge_wind", "footstep",
                "goblin_0", "goblin_1", "goblin_2", "goblin_3", "boss_roar", "boss_growl_death"
            };
            bool all = Sfx.Instance != null;
            var missing = new List<string>();
            for (int i = 0; i < required.Length; i++)
            {
                if (Round2SfxCount(required[i]) > 0) continue;
                all = false;
                missing.Add(required[i]);
            }
            bool listenerOk = UnityEngine.Object.FindObjectOfType<AudioListener>() != null;
            Round2Expect(all && listenerOk, "应至少实测触发全部18类音效且场景存在 AudioListener；缺失=" + string.Join(",", missing));
            Debug.Log("[Round2Test] audioAudit allTriggered=" + all + " listener=" + listenerOk
                + " missing=[" + string.Join(",", missing) + "] counts={" + (Sfx.Instance != null ? Sfx.Instance.CountsReport() : "no Sfx") + "}");
            Debug.Log("[Round2Test] done failures=" + (_round2Failures + _round3Failures + _round4Failures + _round5Failures + _round6Failures + _katanaTestFailures));
        }
    }
}
