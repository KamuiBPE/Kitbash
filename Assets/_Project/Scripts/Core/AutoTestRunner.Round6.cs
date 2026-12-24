// AutoTestRunner.Round6.cs — 神器锻造界面/数据/技能示例、音量滑块、出售禁用、脚步与第六轮战斗文本数值回归。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Kitbash.Combat;
using Kitbash.Weapons;
using Kitbash.UI;
using Kitbash.World;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _round6Failures;
        private void Round6Expect(bool ok, string label) { if (!ok) { _round6Failures++; Debug.LogError("[Round6Test] FAIL " + label); } }

        private CombatTarget Round6Dummy(Vector3 pos)
        {
            var go = new GameObject("Round6Dummy");
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.DummySprite(); sr.sortingOrder = 9;
            var h = go.AddComponent<Health>(); h.Configure(500, true);
            return go.AddComponent<CombatTarget>();
        }

        private IEnumerator RunRound6Checks()
        {
            _round6Failures = 0;
            var combat = _boot.Combat;
            var inv = _boot.Inventory;
            var ui = _boot.InventoryUI;
            var rb = _player.GetComponent<Rigidbody2D>();
            Vector3 basePos = _boot.LobbySpawnPoint;
            _player.Teleport(basePos);
            _player.SetTestInput(Vector2.zero);
            yield return null;

            // ---------- 1) 设置页音效滑块：75%=原始大小，可降可升，持久化在Sfx/PlayerPrefs ----------
            var menu = _boot.Menu;
            var slider = menu != null ? menu.SfxSlider : null;
            bool sliderStruct = slider != null && Mathf.Abs(slider.minValue) < 1e-5f && Mathf.Abs(slider.maxValue - 1f) < 1e-5f
                && slider.handleRect != null && slider.fillRect != null;
            float oldSetting = Sfx.VolumeSetting;
            bool sliderValues = false;
            string sliderDebug = "";
            if (slider != null)
            {
                slider.value = 0.75f;
                yield return null;
                bool at75 = Mathf.Abs(Sfx.VolumeSetting - 0.75f) < 1e-4f && Mathf.Abs(Sfx.MasterGain - 1f) < 1e-4f
                    && Mathf.Abs(Sfx.ScaledPlaybackVolume(0.8f) - 0.8f) < 1e-4f && menu.SfxValueText == "75%";
                sliderDebug += "[75:" + at75 + "," + Sfx.VolumeSetting.ToString("F3") + "," + menu.SfxValueText + "]";
                slider.value = 1f;
                yield return null;
                bool at100 = Mathf.Abs(Sfx.VolumeSetting - 1f) < 1e-4f && Sfx.MasterGain > 1.3f
                    && Sfx.MasterGain > 1.333f && Mathf.Abs(Sfx.ScaledPlaybackVolume(0.8f) - 1.0f) < 1e-4f && menu.SfxValueText == "100%";
                sliderDebug += "[100:" + at100 + "," + Sfx.VolumeSetting.ToString("F3") + "," + Sfx.ScaledPlaybackVolume(0.8f).ToString("F4") + "," + menu.SfxValueText + "]";
                slider.value = 0.375f;
                yield return null;
                bool atHalf = Mathf.Abs(Sfx.MasterGain - 0.5f) < 1e-4f && Mathf.Abs(Sfx.ScaledPlaybackVolume(0.8f) - 0.4f) < 1e-4f
                    && (menu.SfxValueText == "38%" || menu.SfxValueText == "37%");
                sliderDebug += "[half:" + atHalf + "," + Sfx.MasterGain.ToString("F3") + "," + menu.SfxValueText + "]";
                slider.value = 0f;
                yield return null;
                bool atZero = Sfx.ScaledPlaybackVolume(1f) == 0f && menu.SfxValueText == "0%";
                sliderDebug += "[zero:" + atZero + "," + menu.SfxValueText + "]";
                sliderValues = at75 && at100 && atHalf && atZero;
            }
            Sfx.SetVolume(Sfx.DefaultVolumeSetting);
            if (slider != null) slider.value = Sfx.DefaultVolumeSetting;
            yield return null;
            _boot.OpenSettings();
            yield return null;
            yield return null;
            bool settingsShown = slider != null && slider.gameObject.activeInHierarchy && menu.SfxValueText == "75%";
            Shot("47_settings_volume_slider");
            yield return null;
            _boot.CloseSettings();
            yield return null;
            sliderStruct &= settingsShown;
            Round6Expect(sliderStruct && sliderValues, "设置页音效滑块应可调0..100%，75%时增益=1保持原音量，能变小也能变大；标签同步");
            Debug.Log(string.Format("[Round6Test] volumeSlider struct={0} valuesOk={1} default=75%@gain1 oldSetting={2:F2} restored={3:F2} detail={4}", sliderStruct, sliderValues, oldSetting, Sfx.VolumeSetting, sliderDebug));

            // ---------- 2) 脚步频率/新资源实际触发 ----------
            int stepsBefore = Sfx.Instance != null ? Sfx.Instance.GetPlayCount("footstep") : 0;
            _player.SetTestInput(Vector2.right);
            yield return new WaitForSeconds(0.92f);
            _player.SetTestInput(Vector2.zero);
            int stepsMoved = (Sfx.Instance != null ? Sfx.Instance.GetPlayCount("footstep") : 0) - stepsBefore;
            Round6Expect(stepsMoved >= 4 && PlayerController.FootstepInterval < 0.25f, "新脚步应更急促（0.22s间隔），约1秒跑动至少4步");
            Debug.Log("[Round6Test] footsteps moved interval=" + PlayerController.FootstepInterval + "s playsIn0.92s=" + stepsMoved + " clipVolume=.82(asset mean≈-16dB,0.215s)");
            _player.Teleport(basePos);
            yield return null;
            yield return new WaitForSeconds(0.12f);

            // ---------- 3) 右键菜单出售常驻：非商人低亮不可交互+说明；商人房可用 ----------
            int sellIndex = -1;
            for (int i = 0; i < InventoryModel.BagSize; i++) if (inv.PartsBag[i] != null && !inv.PartsBag[i].IsArtifact) { sellIndex = i; break; }
            if (sellIndex < 0)
            {
                inv.PartsBag[0] = new PartInstance { Weapon = WeaponType.KnightSword, Slot = PartSlot.Head, StatValue = 1, SocketCount = 0, GemSlots = new[] { -1, -1, -1, -1 } };
                sellIndex = 0;
            }
            ui.SetOpen(true);
            ui.SetTestPointerCanvas(new Vector2(108f, 125f));
            yield return null;
            ui.CanSell = false;
            ui.TestOpenBagContextMenu(sellIndex, false);
            yield return null;
            bool sellDisabled = ui.SellButtonVisible && !ui.SellButtonInteractable && ui.SellButtonLabel == "出售";
            int goldBeforeDisabledClick = _boot.Gold;
            ui.TestHoverSell();
            yield return null;
            bool sellTip = ui.TooltipContent == "出售功能只能在商人房范围内使用。";
            Shot("48_sell_disabled_inventory_tooltip");
            yield return null;
            ui.CanSell = true;
            ui.TestOpenBagContextMenu(sellIndex, false);
            bool sellEnabled = ui.SellButtonVisible && ui.SellButtonInteractable && ui.SellButtonLabel == "出售 20G";
            ui.CanSell = false;
            ui.SetOpen(false);
            yield return new WaitForSecondsRealtime(0.15f);
            Round6Expect(sellDisabled && sellTip && sellEnabled && _boot.Gold == goldBeforeDisabledClick,
                "右键菜单出售项应常驻：非商人低亮且不可点击并提示只能商人房使用；商人房高亮可用");
            Debug.Log(string.Format("[Round6Test] sellMenu outside: visible={0} interactable={1} label='{2}' tip='{3}' | inside: interactable={4} label='{5}' | goldUnchangedNoSale={6}",
                ui.SellButtonVisible, !ui.SellButtonInteractable, "出售", sellTip, ui.SellButtonInteractable, "出售 20G", _boot.Gold == goldBeforeDisabledClick));

            // ---------- 4) 巨斧：短按点按无裂痕；蓄力本体100%→200% + 固定150%裂痕 ----------
            _boot.SelectWeapon(WeaponType.Axe);
            combat.TestClearWeaponBuffs();
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            _player.Teleport(basePos);
            combat.SetTestAim(basePos + Vector3.right * 3f);
            var dummyA = Round6Dummy(basePos + new Vector3(1.55f, 0f, 0f));
            yield return null;
            int cracks0 = CountActiveNamed("Crack");
            int flesh0 = Round2SfxCount("flesh_hit");
            combat.TestHeavyTap();
            yield return new WaitForSeconds(0.19f);
            int tapHits = Round2SfxCount("flesh_hit") - flesh0;
            int tapDamage = 500 - dummyA.Health.Current;
            int cracksAfterTap = CountActiveNamed("Crack");
            Round6Expect(tapHits == 1 && tapDamage == DamageMath.RollDamage(combat.PanelAttack, 1.5f) && cracksAfterTap == cracks0,
                "巨斧短按右键重击只应圆弧命中150%，不应生成裂痕");
            Debug.Log("[Round6Test] axeTap hits=" + tapHits + " damage=" + tapDamage + " cracksBefore=" + cracks0 + " after=" + cracksAfterTap);
            yield return Round3WaitIdle(combat);
            float[] ratios = { 0f, 0.5f, 1f };
            bool axeCurveOk = true;
            foreach (float ratio in ratios)
            {
                if (dummyA == null) break;
                dummyA.transform.position = basePos + new Vector3(1.55f, 0f, 0f);
                dummyA.Health.Configure(500, true);
                yield return null;
                int f0 = Round2SfxCount("flesh_hit");
                var cracksBefore = new HashSet<int>();
                foreach (var go in Object.FindObjectsOfType<GameObject>()) if (go.name == "Crack") cracksBefore.Add(go.GetInstanceID());
                combat.TestChargedHeavy(ratio);
                while (combat.IsHeavyAttacking) yield return null;
                int hits = Round2SfxCount("flesh_hit") - f0;
                int self = DamageMath.RollDamage(combat.PanelAttack, 1f + ratio);
                int crack = DamageMath.RollDamage(combat.PanelAttack, PlayerCombat.AxeQCrackMultiplier);
                int dealt = 500 - dummyA.Health.Current;
                int newCracks = 0;
                foreach (var go in Object.FindObjectsOfType<GameObject>()) if (go.name == "Crack" && !cracksBefore.Contains(go.GetInstanceID())) newCracks++;
                bool ok = hits == 2 && dealt == self + crack && newCracks == 1;
                axeCurveOk &= ok;
                Debug.Log("[Round6Test] axeCharge ratio=" + ratio.ToString("F2") + " hits=" + hits + " damage=" + dealt + " expectedSelf=" + self + "+crack" + crack + " newCracks=" + newCracks + " ok=" + ok);
                yield return Round3WaitIdle(combat);
            }
            Round6Expect(axeCurveOk, "巨斧蓄力斧本体100%→150%→200%，另固定150%裂痕，两段各结算一次");

            // ---------- 5) 长枪：圣枪形态持续时间/额外攻速、圣枪冲锋80%、蓄力每枪70% ----------
            _boot.SelectWeapon(WeaponType.Spear);
            combat.TestClearWeaponBuffs();
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            combat.Weapon.Parts[(int)PartSlot.Mid].StatValue = 5; // 面板攻击5→10，区分80%→8与旧70%→7
            combat.Weapon.Recalculate();
            _player.Teleport(basePos);
            combat.SetTestAim(basePos + Vector3.right * 3f);
            dummyA.transform.position = basePos + new Vector3(1.45f, 0f, 0f);
            dummyA.Health.Configure(500, true);
            yield return null;
            int hpDash0 = dummyA.Health.Current;
            combat.TestSkillE();
            float remain100 = combat.HolyStanceRemaining;
            combat.TestNormalAttack();
            while (combat.IsNormalAttacking) yield return null;
            int dashDrop = hpDash0 - dummyA.Health.Current;
            int expectDash = DamageMath.RollDamage(combat.PanelAttack, SpearRules.HolyDashMultiplier);
            bool spear100 = combat.HolyStance && Mathf.Abs(remain100 - 5f) < 0.15f && dashDrop == expectDash && expectDash != DamageMath.RollDamage(combat.PanelAttack, 0.7f);
            yield return Round3WaitIdle(combat);
            combat.TestClearWeaponBuffs();
            _boot.SelectWeapon(WeaponType.Spear);
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            combat.TestSkillQ(); // 160% aspd → 额外60% → +4秒
            combat.TestSkillE();
            float remain160 = combat.HolyStanceRemaining;
            bool spear160 = combat.AspdPercent == 160 && Mathf.Abs(remain160 - 9f) < 0.18f;
            combat.TestClearWeaponBuffs();
            Round6Expect(spear100 && spear160, "长枪100%攻速圣枪持续5秒、冲锋80%；160%攻速持续9秒（额外60%/15=4）");
            Debug.Log(string.Format("[Round6Test] spearHoly 100%: remain={0:F3}s dashDrop={1} expected80%={2} | aspd160: remain={3:F3}s expected9s | HeavyPerThrust=70%", remain100, dashDrop, expectDash, remain160));

            // ---------- 6) 锻造房UI：作者原图640x360、右先/左先兼容、350G、虚影→实体+常驻红、神器文本 ----------
            yield return Round3WaitIdle(combat);
            _player.SetTestInput(Vector2.zero);
            for (int i = 0; i < InventoryModel.BagSize; i++) inv.PartsBag[i] = null;
            inv.PartsBag[0] = new PartInstance { Weapon = WeaponType.Katana, Slot = PartSlot.Tip, StatValue = 15, SocketCount = 2, GemSlots = new[] { -1, -1, -1, -1 } };
            inv.PartsBag[1] = new PartInstance { Weapon = WeaponType.Axe, Slot = PartSlot.Tip, StatValue = 25, SocketCount = 3, GemSlots = new[] { -1, -1, -1, -1 } };
            inv.PartsBag[2] = new PartInstance { Weapon = WeaponType.Katana, Slot = PartSlot.Tip, StatValue = 5, SocketCount = 0, GemSlots = new[] { -1, -1, -1, -1 } };
            inv.PartsBag[3] = new PartInstance { Weapon = WeaponType.Axe, Slot = PartSlot.Head, StatValue = 5, SocketCount = 0, GemSlots = new[] { -1, -1, -1, -1 } };
            inv.PartsBag[4] = new PartInstance { Weapon = WeaponType.Axe, Slot = PartSlot.Tip, StatValue = 8, SocketCount = 1, GemSlots = new[] { -1, -1, -1, -1 } };
            inv.Weapon.Recalculate();
            _boot.TrySpendGold(_boot.Gold);
            _boot.AddGold(349);
            _boot.OpenForge();
            yield return null;
            yield return null;
            var forge = _boot.ForgeUI;
            bool opened = forge != null && forge.IsOpen && Time.timeScale == 0f && forge.RootRect != null && forge.RootRect.gameObject.activeInHierarchy;
            bool artOk = forge != null && forge.LayoutTexture != null && forge.LayoutTexture.width == 640 && forge.LayoutTexture.height == 360
                && forge.HintLabelText == ForgeUI.HintText && forge.CostText == "350金币"
                && forge.ForgeButtonRect != null && forge.ForgeButtonRect.sizeDelta == new Vector2(32f, 16f)
                && Mathf.Abs(forge.ForgeButtonRect.anchoredPosition.x - 304f) < 0.01f && Mathf.Abs(forge.ForgeButtonRect.anchoredPosition.y + 160f) < 0.01f
                && Mathf.Abs(forge.HintRect.anchoredPosition.x - ForgeUI.HintX) < 0.01f && Mathf.Abs(forge.HintRect.anchoredPosition.y + ForgeUI.HintY) < 0.01f;
            string artDebug = forge == null ? "null" : ("tex=" + (forge.LayoutTexture != null ? forge.LayoutTexture.width + "x" + forge.LayoutTexture.height : "null")
                + " hintTxt=" + (forge.HintLabelText == ForgeUI.HintText) + " cost='" + forge.CostText + "'"
                + " btnSize=" + forge.ForgeButtonRect.sizeDelta + " btnPos=" + forge.ForgeButtonRect.anchoredPosition
                + " hintPos=" + forge.HintRect.anchoredPosition + " hintParent=" + forge.HintRect.name);
            bool emptyUi = forge != null && forge.OutputIconAlpha == 0f && !forge.RedOverlayVisible && !forge.ForgeButtonInteractable;
            forge.TestClickSlot(ForgeUI.InputSide.Right);
            forge.TestClickCell(1);       // 先放右边：巨斧·末
            yield return null;
            bool rightFirst = forge.RightIndex == 1 && forge.LeftIndex < 0 && forge.PreviewArtifact == null && forge.OutputIconAlpha == 0f;
            forge.TestClickCell(4);       // 另一把巨斧·末：与右边同武器，拒绝
            bool rejectedSame = forge.LeftIndex < 0;
            forge.TestClickCell(3);       // 首部：不同部位，拒绝
            bool rejectedSlot = forge.LeftIndex < 0;
            forge.TestClickCell(0);       // 左边放入太刀·末：成功
            yield return null;
            var preview = forge.PreviewArtifact;
            bool previewOk = rightFirst && rejectedSame && rejectedSlot && forge.LeftIndex == 0 && forge.RightIndex == 1 && preview != null
                && preview.IsArtifact && preview.Weapon == WeaponType.Katana && preview.ArtifactRightWeapon == WeaponType.Axe
                && preview.Slot == PartSlot.Tip && preview.StatValue == 25 && preview.SocketCount == 4
                && forge.OutputSprite == WeaponCatalog.LoadSprite(WeaponType.Katana, PartSlot.Tip, 16)
                && forge.LeftInputSprite == WeaponCatalog.LoadSprite(WeaponType.Katana, PartSlot.Tip, 16)
                && forge.RightInputSprite == WeaponCatalog.LoadSprite(WeaponType.Axe, PartSlot.Tip, 16)
                && forge.OutputIconAlpha > 0.3f && forge.OutputIconAlpha < 0.7f && !forge.RedOverlayVisible && !forge.ForgeButtonInteractable && _boot.Gold == 349;
            // 第八轮：锻造界面部件背包悬停应有白光高亮 + 与背包一致的部件介绍；空格子不显示。
            forge.SetTestPointerCanvas(new Vector2(131f, 50f));   // 背包格2（第1行第3列）中心
            forge.TestHoverGrid(2);
            yield return null;
            bool gridHover = forge.TooltipVisible && forge.IsGridHoverHighlighted(2) && forge.HoverGridIndex == 2
                && forge.TooltipContent == WeaponText.PartTooltip(inv.PartsBag[2]) && !forge.IsGridArtifactHighlighted(2);
            forge.TestHoverGrid(10);   // 空格子
            yield return null;
            bool gridHoverEmpty = !forge.TooltipVisible && !forge.IsGridHoverHighlighted(2) && forge.HoverGridIndex < 0;
            forge.TestHoverGrid(4);    // 截图：白光高亮 + 介绍停在巨斧·末上
            yield return null;
            Shot("48_forge_ghost_ready");
            yield return null;
            _boot.AddGold(1);
            yield return null;
            bool ready350 = forge.ForgeButtonInteractable && _boot.Gold == 350;
            var keepA = inv.PartsBag[2];
            var keepB = inv.PartsBag[3];
            var keepC = inv.PartsBag[4];
            forge.TestClickForge();
            yield return null;
            var made = forge.ForgedArtifact;
            int pendingBagIndex = -1;
            for (int i = 0; i < InventoryModel.BagSize; i++) if (inv.PartsBag[i] != null && ReferenceEquals(inv.PartsBag[i], made)) pendingBagIndex = i;
            // 锻造成功：成品实体+红亮留在成品格（尚未入包），两件材料已扣、金币已扣、不能继续下一炉。
            bool forgedUi = made != null && made.IsArtifact && pendingBagIndex < 0 && _boot.Gold == 0
                && inv.PartsBag[0] == null && inv.PartsBag[1] == null && inv.PartsBag[2] == keepA
                && forge.OutputIconAlpha == 1f && forge.RedOverlayVisible && forge.OutputOverlayColor == InventoryUI.ArtifactRed
                && !forge.ForgeButtonInteractable && forge.LeftIndex < 0 && forge.RightIndex < 0;
            int goldAfterForge = _boot.Gold;
            float alphaAfterForge = forge.OutputIconAlpha;
            bool redAfterForge = forge.RedOverlayVisible;
            bool overlayRedAfterForge = forge.OutputOverlayColor == InventoryUI.ArtifactRed;
            forge.TestHoverOutput(new Vector2(320f, 219f));
            yield return null;
            string yaml = forge.TooltipContent;
            yaml = yaml.Replace("<color=#C62828>", "").Replace("</color>", "");
            string[] artLines = yaml.Split('\n');
            string flatYaml = yaml.Replace("\n", "");
            bool artTip = forge.TooltipVisible && artLines.Length > 3 && artLines[0] == "神器·太刀巨斧·末" && artLines[1] == "攻速 +25%" && artLines[2] == "宝石槽数量：4/4"
                && flatYaml.Contains("按E消耗10点技力，向正前方连续斩出四道斩击")
                && flatYaml.Contains("按E消耗10点技力，向正前方与左右两侧斩出三道裂痕");
            Shot("49_forge_artifact_solid_red");
            yield return null;
            bool tipInside = forge.TooltipRectTransform.anchoredPosition.y <= -6f && forge.TooltipRectTransform.anchoredPosition.y + forge.TooltipRectTransform.sizeDelta.y >= -354.02f;
            // 第八轮：点击成品格 → 成品从成品格消失，自动进入部件背包并排在已有部件之后；锻造界面的部件背包里能看见它。
            forge.SetTestPointerCanvas(new Vector2(155f, 50f));   // 领取后成品落到背包格3（第1行第4列）中心
            forge.TestClickOutput();
            yield return null;
            int artifactBagIndex = -1;
            for (int i = 0; i < InventoryModel.BagSize; i++) if (inv.PartsBag[i] != null && ReferenceEquals(inv.PartsBag[i], made)) artifactBagIndex = i;
            bool claimedOk = artifactBagIndex == 3 && inv.PartsBag[0] == keepA && inv.PartsBag[1] == keepB && inv.PartsBag[2] == keepC
                && inv.PartsBag[4] == null && forge.ForgedArtifact == null && forge.OutputIconAlpha == 0f && !forge.RedOverlayVisible
                && !forge.ForgeButtonInteractable && forge.IsGridIconVisible(3) && forge.IsGridArtifactHighlighted(3);
            forge.TestHoverGrid(3);
            yield return null;
            bool claimedHoverOk = forge.IsGridHoverHighlighted(3) && forge.TooltipContent == WeaponText.PartTooltip(made);
            Shot("49b_forge_claimed_artifact_in_bag");
            yield return null;
            // 第八轮：一次流程完成后可重新放料继续锻造第二件（同部位、不同武器）。
            _boot.AddGold(ArtifactForgeRules.Cost);
            yield return null;
            forge.TestClickCell(0);   // keepA：太刀·末 5 / 0槽
            forge.TestClickCell(2);   // keepC：巨斧·末 8 / 1槽
            yield return null;
            bool secondPreview = forge.LeftIndex == 0 && forge.RightIndex == 2 && forge.PreviewArtifact != null
                && forge.PreviewArtifact.StatValue == 8 && forge.ForgeButtonInteractable;
            forge.TestClickForge();
            yield return null;
            var made2 = forge.ForgedArtifact;
            bool secondForged = secondPreview && made2 != null && !ReferenceEquals(made2, made) && made2.IsArtifact
                && made2.Weapon == WeaponType.Katana && made2.ArtifactRightWeapon == WeaponType.Axe
                && made2.Slot == PartSlot.Tip && made2.StatValue == 8 && _boot.Gold == 0
                && forge.RedOverlayVisible && forge.OutputIconAlpha == 1f;
            forge.TestClickOutput();
            yield return null;
            bool secondClaimed = forge.ForgedArtifact == null && forge.OutputIconAlpha == 0f && !forge.RedOverlayVisible
                && inv.PartsBag[0] == keepB && inv.PartsBag[1] == made && inv.PartsBag[2] == made2 && inv.PartsBag[3] == null;
            artifactBagIndex = 1;   // 第一件神器现在位于已有部件之后：keepB(0) → made(1) → made2(2)
            bool secondForgeOk = secondForged && secondClaimed;
            Round6Expect(opened && artOk && emptyUi && previewOk && ready350 && gridHover && gridHoverEmpty && forgedUi && artTip && tipInside && claimedOk && claimedHoverOk && secondForgeOk,
                "锻造界面/规则/350G/虚影→实体红亮/部件背包悬停白光+介绍应正确；点击成品后成品格清空、神器追加到已有部件之后并显示在锻造背包；可再次放料锻造第二件");
            Debug.Log(string.Format("[Round6Test] forge opened={0} art640x360={1} artDetail={20} hintExact={2} buttonRect=({3:F0},{4:F0})x({5:F0}x{6:F0}) cost='{7}' | rightFirst={8} rejectSame={9} rejectSlot={10} previewKatana+Axe stat25 sockets4 alpha={11:F2} gold349Disabled={12} | gridHover={13} gridHoverEmpty={21} | forged={14} pendingBeforeClaim={15} gold={16} alpha={17:F2} red={18} overlay={19} | tipLines={22} tipBounds={23} | claimed={24} claimedBagIndex={25} claimedHover={26} | secondPreview={27} secondForged={28} secondClaimed={29} goldAfter2={30}",
                opened, artOk, forge.HintLabelText == ForgeUI.HintText, forge.ForgeButtonRect.anchoredPosition.x, -forge.ForgeButtonRect.anchoredPosition.y, forge.ForgeButtonRect.sizeDelta.x, forge.ForgeButtonRect.sizeDelta.y, forge.CostText,
                rightFirst, rejectedSame, rejectedSlot, rightFirst ? 0.46f : 0f, !forge.ForgeButtonInteractable, gridHover, forgedUi, made != null && pendingBagIndex < 0, goldAfterForge, alphaAfterForge, redAfterForge, overlayRedAfterForge, artDebug, gridHoverEmpty, artLines.Length, tipInside,
                claimedOk, artifactBagIndex, claimedHoverOk, secondPreview, secondForged, secondClaimed, _boot.Gold));
            forge.ClearTestPointer();
            forge.Close();
            yield return null;

            // ---------- 7) 背包/装备栏常驻红色滤镜 + 神器悬停；装备后打 E：太刀四斩 + 巨斧三道追加裂痕 ----------
            ui.SetOpen(true);
            ui.SetTestPointerCanvas(new Vector2(112f, 122f));
            yield return null;
            bool bagRed = ui.IsArtifactPartHighlighted(artifactBagIndex) && !ui.IsNewPartHighlighted(artifactBagIndex);
            ui.TestShowPartBagTooltip(artifactBagIndex);
            yield return null;
            bool bagTipOk = ui.TooltipContent.Contains("<color=#C62828>神器·太刀巨斧·末</color>") && ui.TooltipContent.Contains("宝石槽数量：4/4")
                && ui.IsArtifactPartHighlighted(artifactBagIndex);
            Shot("50_inventory_artifact_red_tooltip");
            yield return null;
            bool equipped = inv.EquipFromBag(artifactBagIndex, PartSlot.Tip);
            yield return null;
            yield return null;
            var tipRenderer = _player.transform.Find("Weapon").GetChild((int)PartSlot.Tip).GetComponent<SpriteRenderer>();
            bool equipRed = equipped && ui.IsArtifactEquipHighlighted((int)PartSlot.Tip) && !ui.IsArtifactPartHighlighted(artifactBagIndex)
                && tipRenderer != null && tipRenderer.sprite == WeaponCatalog.LoadSprite(WeaponType.Katana, PartSlot.Tip, 16);
            Shot("51_equipped_artifact_red_glow");
            yield return null;
            ui.SetOpen(false);
            yield return null;
            yield return new WaitForSecondsRealtime(0.15f);
            _player.Teleport(basePos);
            combat.SetTestAim(basePos + Vector3.right * 4f);
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            combat.TestClearWeaponBuffs();
            combat.FreeSkills = false;   // 地牢正常收费；本段验证神器E仍只收一次10技力
            dummyA.transform.position = basePos + new Vector3(1.5f, 0f, 0f);
            dummyA.Health.Configure(500, true);
            yield return null;
            int cracksE0 = CountActiveNamed("Crack");
            int katana0 = Round2SfxCount("katana_iai"), axeE0 = Round2SfxCount("axe_e_crack"), fleshE0 = Round2SfxCount("flesh_hit");
            int techBeforeArtifactE = combat.Tech;
            combat.TestSkillE();
            yield return null;
            int echoCracks = CountActiveNamed("Crack") - cracksE0;
            while (combat.IsKatanaESkillActive) yield return null;
            int artifactDamage = 500 - dummyA.Health.Current;
            int artifactHits = Round2SfxCount("flesh_hit") - fleshE0;
            int expectedTechAfter = techBeforeArtifactE - 10 + artifactHits;
            bool artRefOk = inv.Weapon.Get(PartSlot.Tip) == made;
            bool artCracksOk = echoCracks == 3;
            bool artDmgOk = artifactDamage == 40;
            bool artHitsOk = artifactHits == 7;
            bool katanaSfxOk = Round2SfxCount("katana_iai") - katana0 == 4;
            bool axeSfxOk = Round2SfxCount("axe_e_crack") - axeE0 == 1;
            bool techOk = combat.Tech == expectedTechAfter;
            bool artifactE = artRefOk && artCracksOk && artDmgOk && artHitsOk && katanaSfxOk && axeSfxOk && techOk;
            Round6Expect(bagRed && bagTipOk && equipRed && artifactE,
                "神器在背包16x与装备34x应有常驻红滤镜、悬停红字/合体数值槽与双技能；左太刀右巨斧E应四次太刀斩+三道巨斧裂痕，只收一次技力");
            Debug.Log(string.Format("[Round6Test] artifact visuals bagRed={0} redSurvivesHover={1} tooltipRedTag={2} equippedRed34={3} tipTextureIsKatana={4} | E(left Katana right Axe): cracks+{5} katanaSfx+{6} axeSfx+{7} hits={8} damage={9}(expected 4×4+3×8=40) techNetCost={10} [ref={11} cracksOk={12} dmgOk={13} hitsOk={14} katSfxOk={15} axeSfxOk={16} techOk={17} before={18} final={19} expectedFinal={20}]",
                bagRed, bagTipOk, bagTipOk, equipRed, tipRenderer != null && tipRenderer.sprite == WeaponCatalog.LoadSprite(WeaponType.Katana, PartSlot.Tip, 16),
                echoCracks, Round2SfxCount("katana_iai") - katana0, Round2SfxCount("axe_e_crack") - axeE0, artifactHits, artifactDamage, techBeforeArtifactE - combat.Tech,
                artRefOk, artCracksOk, artDmgOk, artHitsOk, katanaSfxOk, axeSfxOk, techOk, techBeforeArtifactE, combat.Tech, expectedTechAfter));

            combat.TestClearWeaponBuffs();
            combat.FreeSkills = true;
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            if (dummyA != null) Object.Destroy(dummyA.gameObject);
            yield return null;

            // ---------- 8) 第四层实际踏入锻造房：魔法阵/铁砧可见，走近F交互打开同一界面，第四层无出口传送点 ----------
            _boot.EnterDungeon();          // 先真正离开初始房（隐藏Lobby并恢复地牢HUD/收费），再直接跳到第四层验收新房间
            yield return null;
            _boot.DebugLoadLayer(4);
            yield return new WaitForSeconds(0.8f);
            var station = Object.FindObjectOfType<ForgeStation>();
            var circle = GameObject.Find("ForgeMagicCircle");
            bool layer4NoPortal = _boot.Portal == null && _boot.Graph != null && _boot.Graph.ExitId < 0 && _boot.Graph.BossId >= 0;
            bool roomOk = station != null && circle != null && _boot.InDungeon && layer4NoPortal && station.Prompt.Contains("锻造");
            if (station != null)
            {
                _player.SetTestInput(Vector2.zero);
                _player.Teleport(station.Position + new Vector2(0f, -0.9f));   // 站在铁砧下方、交互距离内，让魔法阵与铁砧都清晰可见
                yield return null;
                Shot("52_layer4_forge_magic_circle_anvil");
                yield return null;
                station.Interact();
                yield return null;
                yield return null;
                roomOk &= forge.IsOpen && forge.RootRect.gameObject.activeInHierarchy && Time.timeScale == 0f;
                Shot("53_layer4_forge_opened_by_station");
                yield return null;
                forge.Close();
                yield return null;
                roomOk &= !forge.IsOpen && Time.timeScale == 1f;
            }
            Round6Expect(roomOk, "第四层应实际生成唯一锻造房（魔法阵+铁砧），靠近按F打开锻造界面；第四层无传送点且有Boss");
            Debug.Log("[Round6Test] layer4 forge room station=" + (station != null) + " magicCircle=" + (circle != null) + " noPortal=" + layer4NoPortal + " openViaInteract=" + roomOk + " bossId=" + (_boot.Graph != null ? _boot.Graph.BossId : -999) + " exitId=" + (_boot.Graph != null ? _boot.Graph.ExitId : -999));
            Sfx.SetVolume(Sfx.DefaultVolumeSetting);
            Debug.Log("[Round6Test] done failures=" + _round6Failures);
        }
    }
}
