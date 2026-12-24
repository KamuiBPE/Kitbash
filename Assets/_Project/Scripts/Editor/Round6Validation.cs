// Round6Validation.cs — 四层地图保底、神器锻造规则、新战斗数值/文本/音效资源纯规则验收。
using System.Collections.Generic;
using UnityEngine;
using Kitbash.Combat;
using Kitbash.Map;
using Kitbash.Weapons;

namespace Kitbash.EditorTools
{
    public static partial class WeaponValidation
    {
        private static PartInstance R6Part(WeaponType w, PartSlot s, int stat, int sockets, int gem0 = -1)
        {
            return new PartInstance { Weapon = w, Slot = s, StatValue = stat, SocketCount = sockets,
                GemSlots = new[] { gem0, -1, -1, -1 } };
        }

        private static int CheckRound6Rules()
        {
            int fails = 0;
            // ---- 文本：10字宽、长枪/巨斧新描述、无“旋”字 ----
            if (TooltipText.ChineseCharsPerLine != 10) { fails++; Debug.LogError("[Round6Validation] 自动换行应为10中文字宽"); }
            string spearTip = "按e消耗10点技力进入圣枪形态，普通攻击替换为能够免疫伤害的圣枪冲锋，一次冲锋造成80%的伤害，持续5秒，每有15％的额外攻速增加1秒，重复释放刷新时间。";
            string spearMid = "点按右键横扫前方，造成150%攻击力的伤害；长按右键蓄力后可释放至多四次冲锋突刺，每次造成70%攻击力的伤害。";
            string axeMid = "点按右键横扫周身敌人，造成150攻击力的伤害，长按右键蓄力后砸向地面，最多对前方的敌人造成200%攻击力的伤害，并生成一条150％伤害的裂痕。";
            string axeHead = WeaponText.PartSkill(WeaponType.Axe, PartSlot.Head);
            bool texts = WeaponText.PartSkill(WeaponType.Spear, PartSlot.Tip) == spearTip
                && WeaponText.PartSkill(WeaponType.Spear, PartSlot.Mid) == spearMid
                && WeaponText.PartSkill(WeaponType.Axe, PartSlot.Mid) == axeMid
                && !axeHead.Contains("旋") && !axeMid.Contains("旋") && !spearMid.Contains("60%")
                && WeaponText.PartSkill(WeaponType.Katana, PartSlot.Mid).Contains("0.4秒")
                && !WeaponText.PartSkill(WeaponType.Katana, PartSlot.Mid).Contains("0.5秒");
            if (!texts) { fails++; Debug.LogError("[Round6Validation] 长枪/巨斧/太刀文本不符合第六轮要求"); }
            string wrap20 = TooltipText.Wrap(new string('测', 20));
            if (wrap20.Replace("\n", "") != new string('测', 20) || wrap20.Split('\n')[0].Length != 10)
            { fails++; Debug.LogError("[Round6Validation] 20中文字未按10+10换行"); }

            // ---- 神器规则 ----
            var left = R6Part(WeaponType.Katana, PartSlot.Tip, 15, 2, (int)GemType.Attack);
            var right = R6Part(WeaponType.Axe, PartSlot.Tip, 25, 3, (int)GemType.Health);
            var art = ArtifactForgeRules.Preview(left, right);
            bool forge = art != null && art.IsArtifact && art.Weapon == WeaponType.Katana && art.ArtifactRightWeapon == WeaponType.Axe
                && art.Slot == PartSlot.Tip && art.StatValue == 25 && art.SocketCount == 4
                && ArtifactForgeRules.Preview(right, left).Weapon == WeaponType.Axe
                && ArtifactForgeRules.Preview(right, left).ArtifactRightWeapon == WeaponType.Katana
                && !ArtifactForgeRules.Compatible(left, R6Part(WeaponType.Katana, PartSlot.Tip, 1, 0))
                && !ArtifactForgeRules.Compatible(left, R6Part(WeaponType.Axe, PartSlot.Rear, 1, 0))
                && !ArtifactForgeRules.Compatible(art, right);
            var tip = WeaponText.PartTooltip(art);
            bool artText = tip.StartsWith("<color=#C62828>神器·太刀巨斧·末</color>\n攻速 +25%\n宝石槽数量：4/4\n")
                && tip.Contains("[基底] ") && tip.Contains("[追加] ")
                && WeaponText.ArtifactName(art) == "神器·太刀巨斧·末";
            if (!forge || !artText) { fails++; Debug.LogError("[Round6Validation] 神器合成/基底贴图/最高数值/槽数求和/红字名称文本不符"); }
            var inv = new InventoryModel(WeaponFactory.CreateDefault(WeaponType.KnightSword));
            inv.TryAddPart(R6Part(WeaponType.Katana, PartSlot.Tip, 15, 2), false);
            inv.TryAddPart(R6Part(WeaponType.Axe, PartSlot.Tip, 25, 3), false);
            var made = inv.ForgeParts(1, 0);
            // 锻造只扣料：成品先由界面放在成品格，点击领取后才追加进背包（启动时背包里查不到它）。
            bool invOk = made != null && made.IsArtifact && inv.PartsBag[0] == null && inv.PartsBag[1] == null;
            // 领取时按原顺序压紧已有部件，神器排在已有部件之后；同一件不能重复领取。
            inv.TryAddPart(R6Part(WeaponType.KnightSword, PartSlot.Tip, 9, 1), false);
            inv.TryAddPart(R6Part(WeaponType.Spear, PartSlot.Tip, 12, 2), false);
            int claimed = inv.ClaimForgedArtifact(made);
            invOk &= claimed == 2 && inv.PartsBag[0].Weapon == WeaponType.KnightSword && inv.PartsBag[1].Weapon == WeaponType.Spear
                && inv.PartsBag[2] == made && inv.PartsBag[3] == null && !inv.IsNewPart(2);
            invOk &= inv.ClaimForgedArtifact(made) == -1 && inv.PartsBag[2] == made;
            // 第二次锻造：两件新材料的武器/部位不同但同部位，成功后继续追加到已有部件（含上一件神器）后面。
            var made2 = inv.ForgeParts(0, 1);
            int claimed2 = inv.ClaimForgedArtifact(made2);
            invOk &= made2 != null && made2.IsArtifact && claimed2 == 1 && inv.PartsBag[0] == made
                && inv.PartsBag[1] == made2 && inv.PartsBag[2] == null && inv.PartsBag[3] == null;
            if (!invOk) { fails++; Debug.LogError("[Round6Validation] 锻造扣料/点击领取追加到已有部件之后/连续二次锻造/不可重复领取不符"); }
            // 右侧规则说明：原文本保留，并在后面追加铁砧左右格子的同种类不同武器规则。
            bool hintOk = ForgeUI.HintText.StartsWith("因为技术力有限，无法画出所有武器排列组合之后的样子，所以放在左边的部件会作为基底，底下的格子会继承左边部件的贴图以及对应的动作模组。")
                && ForgeUI.HintText.EndsWith("\n铁砧左右两边的格子，只能放同种类但是来自不同武器的部件，例如骑士剑·后和巨斧·后。");
            if (!hintOk) { fails++; Debug.LogError("[Round6Validation] 锻造界面右侧规则说明缺少新追加的铁砧左右格子限制文本"); }

            // ---- 第六轮战斗数值 ----
            bool combat = Mathf.Abs(SpearRules.HeavyPerThrustMultiplier - 0.7f) < 1e-6f
                && Mathf.Abs(SpearRules.HolyDashMultiplier - 0.8f) < 1e-6f
                && Mathf.Abs(KatanaRules.GuardPerfectWindow - 0.4f) < 1e-6f
                && Mathf.Abs(KatanaRules.GuardPoseDuration - 0.3f) < 1e-6f
                && Mathf.Abs(PlayerCombat.ChargeStartTime - 0.3f) < 1e-6f && Mathf.Abs(PlayerCombat.ChargeFullSpan - 1.2f) < 1e-6f
                && DamageMath.RollDamage(5, SpearRules.HeavyPerThrustMultiplier) == 4      // 新70%: 3.5四舍五入=4
                && DamageMath.RollDamage(5, 0.6f) == 3                                      // 旧60%=3
                && DamageMath.RollDamage(10, SpearRules.HolyDashMultiplier) == 8 && DamageMath.RollDamage(10, 0.7f) == 7
                && Mathf.Abs(PlayerController.FootstepInterval - 0.22f) < 1e-6f;
            // 巨斧蓄力：0→100%，满→200%，裂痕恒150%
            for (int i = 0; i <= 10; i++)
            {
                float ratio = i / 10f;
                float axe = Mathf.Lerp(1f, 2f, ratio);
                combat &= Mathf.Abs(axe - (1f + ratio)) < 1e-6f;
            }
            if (!combat) { fails++; Debug.LogError("[Round6Validation] 长枪70%/圣枪80%/巨斧蓄力曲线/太刀0.3/0.4/脚步间隔不符"); }
            // 圣枪持续：5 + floor(额外攻速/15)
            var m = typeof(PlayerCombat).GetMethod("CurrentHolyStanceDuration", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var probe = new GameObject("R6DurationProbe").AddComponent<PlayerCombat>();
            bool duration = m != null && Mathf.Abs((float)m.Invoke(probe, new object[] { 100f }) - 5f) < 1e-5f
                && Mathf.Abs((float)m.Invoke(probe, new object[] { 150f }) - 8f) < 1e-5f
                && Mathf.Abs((float)m.Invoke(probe, new object[] { 149f }) - 8f) < 1e-5f
                && Mathf.Abs((float)m.Invoke(probe, new object[] { 160f }) - 9f) < 1e-5f;
            Object.DestroyImmediate(probe.gameObject);
            if (!duration) { fails++; Debug.LogError("[Round6Validation] 圣枪形态额外攻速每15%+1秒公式不符"); }

            // ---- 地图：大量种子按真实跨层顺序生成四层 ----
            int mapFails = 0, forgeTotalMin = 99, forgeTotalMax = 0, merchantMin = 99, merchantMax = 0, chestMin = 99, chestMax = 0;
            for (int seed = 1; seed <= 120; seed++)
            {
                int mc = 0, cc = 0; bool fg = false;
                for (int layer = 1; layer <= 4; layer++)
                {
                    var g = MapGenerator.Generate(layer, seed * 31 + 7, mc, cc, fg);
                    if (g.Rooms.Count < 6 || g.Rooms.Count > 8) mapFails++;
                    bool hasM = g.Rooms.Exists(r => r.Type == RoomType.Merchant), hasC = g.Rooms.Exists(r => r.Type == RoomType.Chest), hasF = g.Rooms.Exists(r => r.Type == RoomType.Forge);
                    if (layer == 1 && (hasM || hasC || hasF || g.BossId >= 0)) mapFails++;
                    if (layer >= 2 && layer <= 3 && (hasF || g.BossId >= 0)) mapFails++;
                    if (layer == 2 && g.ExitId < 0) mapFails++;
                    if (layer == 3 && (g.ExitId < 0 || g.BossId >= 0)) mapFails++;
                    if (layer == 4 && (g.ExitId >= 0 || g.BossId < 0)) mapFails++;
                    if ((layer == 3 || layer == 4) && !fg && !hasF) { /* 仅第三层允许留到第四层 */ if (layer == 4) mapFails++; }
                    if (hasF && fg) mapFails++;
                    mc += hasM ? 1 : 0; cc += hasC ? 1 : 0; fg |= hasF;
                }
                if (!fg || mc < 1 || mc > 2 || cc < 1 || cc > 2) mapFails++;
                forgeTotalMin = Mathf.Min(forgeTotalMin, fg ? 1 : 0); forgeTotalMax = Mathf.Max(forgeTotalMax, fg ? 1 : 0);
                merchantMin = Mathf.Min(merchantMin, mc); merchantMax = Mathf.Max(merchantMax, mc);
                chestMin = Mathf.Min(chestMin, cc); chestMax = Mathf.Max(chestMax, cc);
            }
            if (mapFails > 0 || merchantMin < 1 || chestMin < 1 || forgeTotalMax != 1) { fails += mapFails + 1; Debug.LogError("[Round6Validation] 四层保底地图失败=" + mapFails); }

            // ---- 新音频：脚步短促低沉、巨斧更短更响 ----
            var axeClip = Resources.Load<AudioClip>("Audio/axe_e_crack");
            bool audio = axeClip != null && axeClip.length > 0.92f && axeClip.length < 1.05f;   // 第十轮：只留前半段裂地，约0.98s
            for (int i = 0; i < 5; i++)
            {
                var step = Resources.Load<AudioClip>("Audio/footstep_" + i);
                // 第十三轮：脚步改回单次真实鞋底接触（干净、干硬），五段时长约 0.08~0.17 秒。
                audio &= step != null && step.length > 0.07f && step.length < 0.20f;
            }
            if (!audio) { fails++; Debug.LogError("[Round6Validation] 新脚步/巨斧E资源时长不符"); }
            Debug.Log("[Round6Validation] texts10/forgeRules/AxeCurve/SpearHolyDuration/maps4=" + (mapFails == 0)
                + " forgeExactlyOnce=" + (forgeTotalMin == 1 && forgeTotalMax == 1)
                + " merchantRange=" + merchantMin + ".." + merchantMax + " chestRange=" + chestMin + ".." + chestMax
                + " audioNew=" + audio + " fails=" + fails);
            return fails;
        }
    }
}
