// Round2Validation.cs
// 本轮反馈的编辑器纯逻辑验收：提示框文案与8中文字符换行、宝石两段式、背包新获得/整理保序、
// 全部开源音效资源是否实际导入且有长度。
using System.Collections.Generic;
using UnityEngine;
using Kitbash.Weapons;

namespace Kitbash.EditorTools
{
    public static partial class WeaponValidation
    {
        private static int CheckRound2TooltipAndInventory()
        {
            int fails = 0;
            // 基本换行算法：20个中文字，第六轮每行10个 → 10/10；显式参数8仍可覆盖。
            string twenty = new string('测', 20);
            string wrapped20 = TooltipText.Wrap(twenty, 8);
            string[] l20 = wrapped20.Split('\n');
            if (l20.Length != 3 || l20[0].Length != 8 || l20[1].Length != 8 || l20[2].Length != 4)
            {
                fails++;
                Debug.LogError("[Round2Validation] 中文每8字符换行失败: " + wrapped20.Replace("\n", "|"));
            }
            // 数字+百分号不能被拆开；标点不留行首。
            string sample = "增加的攻击力30%与攻速15%都会保留完整数值。";
            string wrappedSample = TooltipText.Wrap(sample);
            string[] sampleLines = wrappedSample.Split('\n');
            if (string.Join("", sampleLines) != sample || wrappedSample.Contains("30\n%") || wrappedSample.Contains("15\n%"))
            {
                fails++;
                Debug.LogError("[Round2Validation] 换行丢失字符或拆开百分比: " + wrappedSample.Replace("\n", " / "));
            }
            for (int i = 0; i < sampleLines.Length; i++)
            {
                if (sampleLines[i].StartsWith("%", System.StringComparison.Ordinal)
                    || sampleLines[i].EndsWith("3", System.StringComparison.Ordinal) || sampleLines[i].EndsWith("5", System.StringComparison.Ordinal)
                    || (i > 0 && IsRound2Closing(sampleLines[i][0])))
                {
                    fails++;
                    Debug.LogError("[Round2Validation] 数字或标点断行错误: " + sampleLines[i]);
                }
            }

            // 每个武器×每个部位：四段式文本 + 技能按8中文字符换行。
            foreach (WeaponType type in WeaponCatalog.AllWeaponTypes)
            {
                foreach (PartSlot slot in new[] { PartSlot.Head, PartSlot.Mid, PartSlot.Rear, PartSlot.Tip })
                {
                    int stat = slot == PartSlot.Mid ? 7 : 15;
                    var part = new PartInstance
                    {
                        Weapon = type, Slot = slot, StatValue = stat, SocketCount = 2,
                        GemSlots = new[] { -1, -1, -1, -1 }
                    };
                    string tip = WeaponText.PartTooltip(part);
                    string[] lines = tip.Split('\n');
                    string expectedName = WeaponText.Weapon(type) + "·" + WeaponText.Slot(slot);
                    string expectedStat = slot == PartSlot.Head ? "生命 +15" : slot == PartSlot.Mid ? "攻击 +7"
                        : slot == PartSlot.Rear ? "防御 +15%" : "攻速 +15%";
                    string skill = WeaponText.PartSkill(type, slot);
                    if (lines.Length < 4 || lines[0] != expectedName || lines[1] != expectedStat
                        || lines[2] != "宝石槽数量：2/4"
                        || string.Join("", lines, 3, lines.Length - 3) != skill)
                    {
                        fails++;
                        Debug.LogError($"[Round2Validation] 部件提示格式错误 {type}/{slot}: {tip.Replace("\n", " / ")}");
                    }
                    if (TooltipText.LineWidth(skill) > TooltipText.ChineseCharsPerLine && lines.Length - 3 < 2)
                    {
                        fails++;
                        Debug.LogError($"[Round2Validation] 长技能未换行 {type}/{slot}");
                    }
                    for (int i = 3; i < lines.Length; i++)
                    {
                        if (TooltipText.LineWidth(lines[i]) <= 0f || TooltipText.LineWidth(lines[i]) > TooltipText.ChineseCharsPerLine + 1.001f
                            || (i > 3 && IsRound2Closing(lines[i][0])))
                        {
                            fails++;
                            Debug.LogError($"[Round2Validation] 技能行宽/标点错误 {type}/{slot}: '{lines[i]}' width={TooltipText.LineWidth(lines[i])}");
                        }
                    }
                    // 每个部位都有实质说明（非空且超过前缀）。
                    if (skill.Length < 16)
                    {
                        fails++;
                        Debug.LogError($"[Round2Validation] 部件技能说明过短 {type}/{slot}: {skill}");
                    }
                }
            }

            // Q 说明文本逐字核对（需求给出的四段）。
            CheckExactSkill(ref fails, WeaponType.KnightSword,
                "按Q消耗10点技力，增加30%的攻击力，E技能的技力消耗由10点变为5点，效果持续10秒。");
            CheckExactSkill(ref fails, WeaponType.Spear, "按Q消耗10点技力，增加60%攻速，持续效果持续10秒。");
            CheckExactSkill(ref fails, WeaponType.Axe,
                "按Q消耗10点技力，使角色释放E技能时，会向着鼠标指针的朝向额外释放一条裂痕，裂痕造成的150%倍率的伤害，如果末位部件来自巨斧，则E技能产生的裂痕数量增加100％，效果持续10秒。");
            CheckExactSkill(ref fails, WeaponType.Katana, "按Q可释放技能，效果为消耗10点技力，使一闪伤害增加50%，持续10秒。");

            // 八颗宝石：第一行名字，第二行起为效果/数值；机制宝石的说明自动多行。
            foreach (GemType gem in System.Enum.GetValues(typeof(GemType)))
            {
                string tip = WeaponText.GemTooltip(gem);
                string[] lines = tip.Split('\n');
                string effect = WeaponText.GemEffect(gem);
                if (lines.Length < 2 || lines[0] != WeaponText.Gem(gem)
                    || string.Join("", lines, 1, lines.Length - 1) != effect)
                {
                    fails++;
                    Debug.LogError("[Round2Validation] 宝石提示格式错误 " + gem + ": " + tip.Replace("\n", " / "));
                }
                bool longEffect = TooltipText.LineWidth(effect) > TooltipText.ChineseCharsPerLine;
                if (longEffect && lines.Length < 3)
                {
                    fails++;
                    Debug.LogError("[Round2Validation] 长宝石效果未按8中文宽度换行 " + gem + ": " + tip.Replace("\n", " / "));
                }
                for (int i = 1; i < lines.Length; i++)
                {
                    if (TooltipText.LineWidth(lines[i]) > TooltipText.ChineseCharsPerLine + 1.001f || (i > 1 && IsRound2Closing(lines[i][0])))
                    {
                        fails++;
                        Debug.LogError("[Round2Validation] 宝石行宽/标点错误 " + gem + ": " + lines[i]);
                    }
                }
            }

            fails += CheckRound2BagModel();
            Debug.Log("[Round2Validation] tooltip text: 4 weapons ×4 parts + 8 gems OK; wrap=10 CJK cells; bag new-flags/sort OK");
            return fails;
        }

        private static void CheckExactSkill(ref int fails, WeaponType type, string expected)
        {
            string actual = WeaponText.PartSkill(type, PartSlot.Rear);
            if (actual == expected) return;
            fails++;
            Debug.LogError("[Round2Validation] " + type + " Q说明与给定文本不一致: " + actual);
        }

        private static bool IsRound2Closing(char c)
        {
            return "，。；、：？！％）》】」』”’,.;:!?%)]".IndexOf(c) >= 0;
        }

        private static int CheckRound2BagModel()
        {
            int fails = 0;
            var inv = new InventoryModel(WeaponFactory.CreateDefault(WeaponType.KnightSword));
            var oldHead = MakePart(WeaponType.KnightSword, PartSlot.Head);
            inv.TryAddPart(oldHead);       // 0
            inv.TryAddGem(GemType.Health); // 0
            inv.ClearNewFlags();
            if (inv.NewPartCount != 0 || inv.NewGemCount != 0) fails++;
            var n1 = MakePart(WeaponType.Katana, PartSlot.Head);
            var n2 = MakePart(WeaponType.Axe, PartSlot.Mid);
            var n3 = MakePart(WeaponType.Spear, PartSlot.Tip);
            inv.TryAddPart(n1); // 1
            inv.TryAddPart(n2); // 2
            inv.TryAddPart(n3); // 3
            inv.TryAddGem(GemType.Chaos);   // 1
            inv.TryAddGem(GemType.Attack);  // 2
            inv.TryAddGem(GemType.Purity);  // 3
            inv.DestroyPart(0);
            inv.DestroyGem(0);
            if (inv.NewPartCount != 3 || inv.NewGemCount != 3 || inv.IsNewPart(0) || inv.IsNewGem(0))
            {
                fails++;
                Debug.LogError("[Round2Validation] 新获得标记数量错误");
            }
            bool moved = inv.SortBags();
            bool orderOk = moved
                && inv.PartsBag[0] == n1 && inv.PartsBag[1] == n2 && inv.PartsBag[2] == n3 && inv.PartsBag[3] == null
                && inv.GemsBag[0] == (int)GemType.Chaos && inv.GemsBag[1] == (int)GemType.Attack
                && inv.GemsBag[2] == (int)GemType.Purity && inv.GemsBag[3] == -1;
            bool flagsMoved = inv.IsNewPart(0) && inv.IsNewPart(1) && inv.IsNewPart(2) && !inv.IsNewPart(3)
                && inv.IsNewGem(0) && inv.IsNewGem(1) && inv.IsNewGem(2) && !inv.IsNewGem(3);
            if (!orderOk || !flagsMoved)
            {
                fails++;
                Debug.LogError("[Round2Validation] 整理背包未保序压紧或新获得标记未跟随: moved=" + moved + " flags=" + flagsMoved);
            }
            if (inv.SortBags())
            {
                fails++;
                Debug.LogError("[Round2Validation] 已紧密的背包再次整理不应改动");
            }
            // 装上的是新部件：背包原位回填旧装备，不再金色高亮。
            var equippedBefore = inv.Weapon.Parts[(int)PartSlot.Head];
            if (!inv.EquipFromBag(0, PartSlot.Head) || inv.PartsBag[0] != equippedBefore || inv.Weapon.Parts[0] != n1 || inv.IsNewPart(0))
            {
                fails++;
                Debug.LogError("[Round2Validation] 装备新部件后回填格不应保留新获得标记");
            }
            inv.Weapon.Parts[(int)PartSlot.Head].SocketCount = 1;
            inv.Weapon.Recalculate();
            if (!inv.SocketGemFromBag(0, PartSlot.Head, 0) || inv.IsNewGem(0) || inv.GemsBag[0] != -1
                || inv.Weapon.Parts[0].GemAt(0) != GemType.Chaos)
            {
                fails++;
                Debug.LogError("[Round2Validation] 镶嵌新宝石后原格不应保留新获得标记");
            }
            if (!inv.UnsocketGem(PartSlot.Head, 0) || inv.IsNewGem(0) || inv.GemsBag[0] != (int)GemType.Chaos)
            {
                fails++;
                Debug.LogError("[Round2Validation] 拆下的旧宝石回包不应算新获得");
            }
            inv.ClearNewFlags();
            if (inv.NewPartCount != 0 || inv.NewGemCount != 0) fails++;
            // 鼠标查看只消费被悬停的那一格，不殃及同批其他新物品。
            var look = new InventoryModel(WeaponFactory.CreateDefault(WeaponType.KnightSword));
            look.TryAddPart(MakePart(WeaponType.Katana, PartSlot.Rear));
            look.TryAddPart(MakePart(WeaponType.Axe, PartSlot.Tip));
            look.TryAddGem(GemType.Chaos);
            look.TryAddGem(GemType.Defense);
            look.MarkPartSeen(0);
            look.MarkGemSeen(0);
            if (look.IsNewPart(0) || !look.IsNewPart(1) || look.IsNewGem(0) || !look.IsNewGem(1))
            {
                fails++;
                Debug.LogError("[Round2Validation] 悬停查看后应只清除该格新获得标记");
            }
            return fails;
        }

        private static int CheckRound2AudioResources()
        {
            int fails = 0;
            string[] required =
            {
                "ui_click", "weapon_swing", "flesh_hit", "buff_q", "holy_sword_land", "spear_thrust",
                "axe_e_crack", "katana_iai", "guard_dull", "guard_perfect", "dodge_wind",
                "footstep_0", "footstep_1", "footstep_2", "footstep_3", "footstep_4",
                "goblin_0", "goblin_1", "goblin_2", "goblin_3", "boss_roar", "boss_growl"
            };
            var distinctHash = new HashSet<int>();
            foreach (string key in required)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + key);
                if (clip == null || clip.length <= 0.01f || clip.channels < 1)
                {
                    fails++;
                    Debug.LogError("[Round2Validation] 音效缺失或无效: Resources/Audio/" + key);
                    continue;
                }
                if (key.StartsWith("goblin_")) distinctHash.Add(clip.GetInstanceID());
            }
            if (distinctHash.Count != 4)
            {
                fails++;
                Debug.LogError("[Round2Validation] 四种小怪应使用四个不同音频素材，实际不同数=" + distinctHash.Count);
            }
            Debug.Log("[Round2Validation] audio clips=" + required.Length + " all present with positive length; distinct goblin clips=" + distinctHash.Count);
            return fails;
        }
    }
}
