// AutoTestRunner.ForgeFocus.cs
// 第八轮专项轻量运行时验收（-forgetest）：只跑本轮改动的相关功能，不跑全量回归。
// 覆盖：锻造界面部件背包悬停白光+装备介绍、右侧追加规则文本、锻造成品留格→点击领取追加到背包末尾→连续第二炉、未领取关闭不吞成品、Q音效已截短。
using System.Collections;
using UnityEngine;
using Kitbash.Weapons;
using Kitbash.UI;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _forgeFocusFailures;
        private void FocusExpect(bool ok, string label) { if (!ok) { _forgeFocusFailures++; Debug.LogError("[ForgeFocus] FAIL " + label); } }

        private static int IndexOfPart(InventoryModel inv, PartInstance part)
        {
            if (part == null) return -1;
            for (int i = 0; i < InventoryModel.BagSize; i++) if (ReferenceEquals(inv.PartsBag[i], part)) return i;
            return -1;
        }

        private static PartInstance FocusPart(WeaponType weapon, PartSlot slot, int stat, int sockets)
        {
            return new PartInstance { Weapon = weapon, Slot = slot, StatValue = stat, SocketCount = sockets,
                GemSlots = new[] { -1, -1, -1, -1 } };
        }

        private IEnumerator RunForgeFocus()
        {
            _forgeFocusFailures = 0;
            yield return new WaitForSecondsRealtime(0.6f);
            var inv = _boot.Inventory;
            _player.SetTestInput(Vector2.zero);

            // 测试背包：太刀·末15/2槽、巨斧·末25/3槽、太刀·末5/0槽、巨斧·首5/0槽、巨斧·末8/1槽
            for (int i = 0; i < InventoryModel.BagSize; i++) inv.PartsBag[i] = null;
            inv.PartsBag[0] = FocusPart(WeaponType.Katana, PartSlot.Tip, 15, 2);
            inv.PartsBag[1] = FocusPart(WeaponType.Axe, PartSlot.Tip, 25, 3);
            inv.PartsBag[2] = FocusPart(WeaponType.Katana, PartSlot.Tip, 5, 0);
            inv.PartsBag[3] = FocusPart(WeaponType.Axe, PartSlot.Head, 5, 0);
            inv.PartsBag[4] = FocusPart(WeaponType.Axe, PartSlot.Tip, 8, 1);
            var keepA = inv.PartsBag[2];
            var keepB = inv.PartsBag[3];
            var keepC = inv.PartsBag[4];
            inv.Weapon.Recalculate();
            _boot.TrySpendGold(_boot.Gold);
            _boot.AddGold(700);
            _boot.OpenForge();
            yield return null;
            yield return null;
            var forge = _boot.ForgeUI;

            // ---------- 1) 右侧规则说明：原文本保留 + 末尾追加铁砧左右格子规则 ----------
            bool hintOk = forge.HintLabelText == ForgeUI.HintText
                && forge.HintLabelText.StartsWith("因为技术力有限，无法画出所有武器排列组合之后的样子，所以放在左边的部件会作为基底，底下的格子会继承左边部件的贴图以及对应的动作模组。")
                && forge.HintLabelText.EndsWith("\n铁砧左右两边的格子，只能放同种类但是来自不同武器的部件，例如骑士剑·后和巨斧·后。");

            // ---------- 2) 部件背包悬停：白光高亮 + 与背包一致的部件介绍；空格子不显示 ----------
            forge.SetTestPointerCanvas(new Vector2(107f, 50f));   // 背包格1（巨斧·末）中心
            forge.TestHoverGrid(1);
            yield return null;
            bool hoverOk = forge.TooltipVisible && forge.IsGridHoverHighlighted(1) && forge.HoverGridIndex == 1
                && forge.TooltipContent == WeaponText.PartTooltip(inv.PartsBag[1]) && forge.TooltipContent.Length > 0;
            Shot("forgefocus_01_bag_hover");
            yield return null;
            forge.TestHoverGrid(10);   // 空格子
            yield return null;
            bool emptyHoverOk = !forge.TooltipVisible && !forge.IsGridHoverHighlighted(1) && forge.HoverGridIndex < 0;

            // ---------- 3) 第一炉：右先左后放料、非法材料拒绝、虚影预览 ----------
            forge.TestClickSlot(ForgeUI.InputSide.Right);
            forge.TestClickCell(1);   // 巨斧·末
            forge.TestClickCell(4);   // 另一把巨斧·末：同武器 → 拒绝
            bool rejectSameWeapon = forge.LeftIndex < 0;
            forge.TestClickCell(3);   // 巨斧·首：不同部位 → 拒绝
            bool rejectWrongSlot = forge.LeftIndex < 0;
            forge.TestClickCell(0);   // 太刀·末 → 成功
            yield return null;
            var preview = forge.PreviewArtifact;
            bool previewOk = rejectSameWeapon && rejectWrongSlot && forge.LeftIndex == 0 && forge.RightIndex == 1 && preview != null
                && preview.IsArtifact && preview.Weapon == WeaponType.Katana && preview.ArtifactRightWeapon == WeaponType.Axe
                && preview.Slot == PartSlot.Tip && preview.StatValue == 25 && preview.SocketCount == 4
                && forge.OutputIconAlpha > 0.3f && forge.OutputIconAlpha < 0.7f && !forge.RedOverlayVisible && forge.ForgeButtonInteractable;
            Shot("forgefocus_02_preview");
            yield return null;
            forge.TestClickForge();
            yield return null;
            var made = forge.ForgedArtifact;
            bool firstForgedOk = previewOk && made != null && made.IsArtifact && IndexOfPart(inv, made) < 0 && _boot.Gold == 350
                && inv.PartsBag[0] == null && inv.PartsBag[1] == null && inv.PartsBag[2] == keepA
                && forge.OutputIconAlpha == 1f && forge.RedOverlayVisible && forge.OutputOverlayColor == InventoryUI.ArtifactRed
                && !forge.ForgeButtonInteractable && forge.LeftIndex < 0 && forge.RightIndex < 0;

            // 成品还在成品格时，点材料/料口不能把未领取的成品清掉
            forge.TestClickCell(2);
            forge.TestClickSlot(ForgeUI.InputSide.Left);
            yield return null;
            bool pendingProtected = forge.ForgedArtifact == made && forge.LeftIndex < 0 && forge.RightIndex < 0 && IndexOfPart(inv, made) < 0;

            // ---------- 4) 悬停成品格 → 点击成品：成品格清空、追加到已有部件之后、锻造背包里可见 ----------
            forge.SetTestPointerCanvas(new Vector2(320f, 219f));
            forge.TestHoverOutput(new Vector2(320f, 219f));
            yield return null;
            bool outTipOk = forge.TooltipVisible && forge.TooltipContent == WeaponText.PartTooltip(made) && forge.OutputHoverHighlighted;
            Shot("forgefocus_03_output_solid_red");
            yield return null;

            forge.SetTestPointerCanvas(new Vector2(155f, 50f));   // 领取后落到背包格3（第1行第4列）中心
            forge.TestClickOutput();
            yield return null;
            int claimedIndex = IndexOfPart(inv, made);
            bool claimedOk = claimedIndex == 3 && inv.PartsBag[0] == keepA && inv.PartsBag[1] == keepB && inv.PartsBag[2] == keepC && inv.PartsBag[4] == null
                && forge.ForgedArtifact == null && forge.OutputIconAlpha == 0f && !forge.RedOverlayVisible && !forge.ForgeButtonInteractable
                && forge.IsGridIconVisible(3) && forge.IsGridArtifactHighlighted(3)
                && forge.IsGridIconVisible(2) && !forge.IsGridArtifactHighlighted(2) && _boot.Gold == 350;
            forge.TestHoverGrid(3);
            yield return null;
            bool claimedHoverOk = forge.IsGridHoverHighlighted(3) && forge.IsGridArtifactHighlighted(3)
                && forge.TooltipVisible && forge.TooltipContent == WeaponText.PartTooltip(made);
            Shot("forgefocus_04_claimed_in_bag");
            yield return null;
            forge.TestClickCell(3);   // 神器不能当材料
            yield return null;
            bool artifactNotMaterial = forge.LeftIndex < 0 && forge.RightIndex < 0 && forge.ForgedArtifact == null;
            forge.TestHoverGrid(10);
            yield return null;

            // ---------- 5) 连续第二炉：领取后可以重新放同部位、不同武器的材料继续锻造 ----------
            forge.TestClickCell(0);   // 太刀·末 5/0槽 → 左
            yield return null;
            bool leftFirstSecond = forge.LeftIndex == 0 && forge.RightIndex < 0 && forge.ActiveInput == ForgeUI.InputSide.Right;
            forge.TestClickCell(2);   // 巨斧·末 8/1槽 → 右
            yield return null;
            var preview2 = forge.PreviewArtifact;
            bool preview2Ok = leftFirstSecond && forge.LeftIndex == 0 && forge.RightIndex == 2 && preview2 != null
                && preview2.StatValue == 8 && preview2.SocketCount == 1 && preview2.Weapon == WeaponType.Katana && preview2.ArtifactRightWeapon == WeaponType.Axe
                && forge.ForgeButtonInteractable;
            forge.TestClickForge();
            yield return null;
            var made2 = forge.ForgedArtifact;
            bool secondForgedOk = preview2Ok && made2 != null && !ReferenceEquals(made2, made) && made2.IsArtifact
                && IndexOfPart(inv, made2) < 0 && _boot.Gold == 0 && inv.PartsBag[0] == null && inv.PartsBag[2] == null
                && inv.PartsBag[1] == keepB && inv.PartsBag[3] == made
                && forge.OutputIconAlpha == 1f && forge.RedOverlayVisible;
            forge.SetTestPointerCanvas(new Vector2(131f, 50f));   // 第二件应落到背包格2（第1行第3列）中心
            forge.TestClickOutput();
            yield return null;
            bool secondClaimedOk = forge.ForgedArtifact == null && forge.OutputIconAlpha == 0f && !forge.RedOverlayVisible
                && inv.PartsBag[0] == keepB && inv.PartsBag[1] == made && inv.PartsBag[2] == made2 && inv.PartsBag[3] == null
                && forge.IsGridIconVisible(1) && forge.IsGridArtifactHighlighted(1) && forge.IsGridIconVisible(2) && forge.IsGridArtifactHighlighted(2) && _boot.Gold == 0;
            Shot("forgefocus_05_two_artifacts_in_bag");
            yield return null;

            // ---------- 6) 未领取直接关闭：自动放回背包，不吞已付费的成品 ----------
            inv.PartsBag[3] = FocusPart(WeaponType.Spear, PartSlot.Tip, 6, 0);
            inv.PartsBag[4] = FocusPart(WeaponType.KnightSword, PartSlot.Tip, 7, 1);
            _boot.AddGold(350);
            forge.TestClickCell(3);
            forge.TestClickCell(4);
            yield return null;
            bool thirdPreview = forge.PreviewArtifact != null;
            forge.TestClickForge();
            yield return null;
            var made3 = forge.ForgedArtifact;
            forge.Close();
            yield return null;
            bool closeClaimed = thirdPreview && made3 != null && IndexOfPart(inv, made3) == 3 && inv.PartsBag[1] == made && inv.PartsBag[2] == made2;
            bool closeStateOk = !forge.IsOpen && !ForgeUI.AnyOpen && Mathf.Abs(Time.timeScale - 1f) < 1e-4f;

            // ---------- 7) 全武器 Q 共用 buff_q：素材已裁成前半上扬段（约1.05秒），余韵已切 ----------
            var buffClip = Resources.Load<AudioClip>("Audio/buff_q");
            bool audioOk = buffClip != null && buffClip.length > 0.95f && buffClip.length < 1.15f;

            FocusExpect(hintOk, "右侧原有说明不应改动，且末尾应追加「铁砧左右两边的格子，只能放同种类但是来自不同武器的部件，例如骑士剑·后和巨斧·后。」");
            FocusExpect(hoverOk && emptyHoverOk, "锻造界面部件背包悬停应显示白光高亮与装备介绍；空格子不显示");
            FocusExpect(previewOk && firstForgedOk && pendingProtected && outTipOk, "第一炉：右先左后放料、非法材料拒绝、虚影预览、成品留格红亮且未入包；待领取期间不能被清掉");
            FocusExpect(claimedOk && claimedHoverOk && artifactNotMaterial, "点击成品：成品格消失、神器追加到已有部件之后、锻造部件背包可见(红亮+悬停介绍)且不能再当材料");
            FocusExpect(secondForgedOk && secondClaimedOk, "连续第二炉：领取后能再次放料锻造，第二件成品正确追加在已有部件/第一件神器之后");
            FocusExpect(closeClaimed && closeStateOk, "未领取直接关闭界面时应自动把成品放回背包，不吞成品");
            FocusExpect(audioOk, "buff_q 应为裁短后的前半上扬段（约1.05秒）");
            Debug.Log(string.Format("[ForgeFocus] hint={0} hover={1} emptyHover={2} preview={3} firstForged={4} pendingProtected={5} outTip={6} claimed={7} claimedIndex={8} claimedHover={9} notMaterial={10} secondForged={11} secondClaimed={12} closeClaimed={13} closeState={14} goldAfter2={15} buffQLength={16:F3}",
                hintOk, hoverOk, emptyHoverOk, previewOk, firstForgedOk, pendingProtected, outTipOk, claimedOk, claimedIndex, claimedHoverOk, artifactNotMaterial,
                secondForgedOk, secondClaimedOk, closeClaimed, closeStateOk, _boot.Gold, buffClip != null ? buffClip.length : -1f));
            Debug.Log("[ForgeFocus] done failures=" + _forgeFocusFailures);
        }
    }
}
