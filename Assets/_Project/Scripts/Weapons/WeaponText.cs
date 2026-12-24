// WeaponText.cs
// 作用：武器类型/部位/宝石的中文名、部件技能描述，以及背包悬停提示框的完整多行文本。
namespace Kitbash.Weapons
{
    /// <summary>中文显示名。</summary>
    public static class WeaponText
    {
        public static string Weapon(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Spear: return "长枪";
                case WeaponType.Axe: return "巨斧";
                case WeaponType.Katana: return "太刀";
                default: return "骑士剑";
            }
        }

        public static string Slot(PartSlot slot)
        {
            switch (slot)
            {
                case PartSlot.Mid: return "中";
                case PartSlot.Rear: return "后";
                case PartSlot.Tip: return "末";
                default: return "首";
            }
        }

        public static string Gem(GemType gem)
        {
            switch (gem)
            {
                case GemType.Attack: return "攻击宝石";
                case GemType.Defense: return "防御宝石";
                case GemType.Health: return "生命宝石";
                case GemType.AttackSpeed: return "攻速宝石";
                case GemType.Lifesteal: return "吸血宝石";
                case GemType.Alchemy: return "炼金宝石";
                case GemType.Chaos: return "混沌宝石";
                default: return "精纯宝石";
            }
        }

        /// <summary>第七轮 #5：宝石能提供的效果（紧跟在名字后面显示在提示框里）。</summary>
        public static string GemEffect(GemType gem)
        {
            switch (gem)
            {
                case GemType.Attack: return "攻击+3";
                case GemType.Defense: return "防御+10%";
                case GemType.Health: return "生命+10";
                case GemType.AttackSpeed: return "攻速+15%";
                case GemType.Lifesteal: return "吸血+10%";
                case GemType.Alchemy: return "每击杀+5金币";
                case GemType.Chaos: return "武器类型独特的部位每个攻击+2";
                default: return "与其它部位同类型的部位每个攻击+2";
            }
        }

        /// <summary>
        /// 某把武器某个部位自带技能的说明。Q 的文案按需求逐字收录；
        /// 其余文案与当前 PlayerCombat 的实际效果保持一致。
        /// </summary>
        public static string PartSkill(WeaponType type, PartSlot slot)
        {
            if (slot == PartSlot.Rear)
            {
                // 后部 Q：四把武器的说明文本
                switch (type)
                {
                    case WeaponType.KnightSword:
                        return "按Q消耗10点技力，增加30%的攻击力，E技能的技力消耗由10点变为5点，效果持续10秒。";
                    case WeaponType.Spear:
                        return "按Q消耗10点技力，增加60%攻速，持续效果持续10秒。";
                    case WeaponType.Axe:
                        return "按Q消耗10点技力，使角色释放E技能时，会向着鼠标指针的朝向额外释放一条裂痕，裂痕造成的150%倍率的伤害，如果末位部件来自巨斧，则E技能产生的裂痕数量增加100％，效果持续10秒。";
                    default:
                        return "按Q可释放技能，效果为消耗10点技力，使一闪伤害增加50%，持续10秒。";
                }
            }

            if (slot == PartSlot.Head)
            {
                switch (type)
                {
                    case WeaponType.Spear:
                        return "普通攻击：前两段向前戳刺，第三段横扫，每段造成70%攻击力的伤害。";
                    case WeaponType.Axe:
                        return "普通攻击：挥砍周身敌人，共三段，每段造成70%攻击力的伤害。";
                    default:
                        return "普通攻击：短按左键挥砍，可连续三段，每段造成70%攻击力的伤害。";
                }
            }

            if (slot == PartSlot.Mid)
            {
                switch (type)
                {
                    case WeaponType.Spear:
                        return "点按右键横扫前方，造成150%攻击力的伤害；长按右键蓄力后可释放至多四次冲锋突刺，每次造成70%攻击力的伤害。";
                    case WeaponType.Axe:
                        return "点按右键横扫周身敌人，造成150攻击力的伤害，长按右键蓄力后砸向地面，最多对前方的敌人造成200%攻击力的伤害，并生成一条150％伤害的裂痕。";
                    case WeaponType.Katana:
                        return "重击：短按右键格挡，按下后的0.4秒内无敌并触发完美格挡；长按右键招架，松手后的0.4秒内也可完美格挡。普通格挡可挡下伤害；完美格挡后1秒内按左键可释放一闪。";
                    default:
                        return "重击：点按右键横扫前方，造成150%攻击力的伤害；长按右键蓄力后斩出月牙剑气，最多造成250%攻击力的伤害。";
                }
            }

            // 末部 E
            switch (type)
            {
                case WeaponType.Spear:
                    return "按e消耗10点技力进入圣枪形态，普通攻击替换为能够免疫伤害的圣枪冲锋，一次冲锋造成80%的伤害，持续5秒，每有15％的额外攻速增加1秒，重复释放刷新时间。";
                case WeaponType.Axe:
                    return "按E消耗10点技力，向正前方与左右两侧斩出三道裂痕，每道造成150%攻击力的伤害。";
                case WeaponType.Katana:
                    return "按E消耗10点技力，向正前方连续斩出四道斩击，每段造成90%攻击力的伤害；Q持续期间这四段伤害被视为一闪。";
                default:
                    return "按E消耗10点技力，在鼠标位置召唤圣剑，落地时对范围内敌人造成300%攻击力的伤害。";
            }
        }

        /// <summary>背包悬停框中部件的四段式文本：名字 / 属性 / 宝石槽数量 / 换行后的技能描述。</summary>
        public static string PartTooltip(PartInstance part)
        {
            if (part == null) return string.Empty;
            string name = Weapon(part.Weapon) + "·" + Slot(part.Slot);
            string stat;
            switch (part.Slot)
            {
                case PartSlot.Head: stat = "生命 +" + part.StatValue; break;
                case PartSlot.Mid: stat = "攻击 +" + part.StatValue; break;
                case PartSlot.Rear: stat = "防御 +" + part.StatValue + "%"; break;
                default: stat = "攻速 +" + part.StatValue + "%"; break;
            }
            if (part.IsArtifact) return ArtifactTooltip(part);
            string slots = "宝石槽数量：" + part.SocketCount + "/4";
            return name + "\n" + stat + "\n" + slots + "\n"
                + TooltipText.Wrap(PartSkill(part.Weapon, part.Slot));
        }

        /// <summary>
        /// 神器提示：第一行红字「神器·左武器右武器·部位」；第二/三行数值与槽数；之后依次为左侧基底技能、右侧追加技能。
        /// 颜色标签仅用于 TMP richText，其余文字仍为默认深色。
        /// </summary>
        private static string ArtifactTooltip(PartInstance part)
        {
            string name = ArtifactName(part);
            string stat;
            switch (part.Slot)
            {
                case PartSlot.Head: stat = "生命 +" + part.StatValue; break;
                case PartSlot.Mid: stat = "攻击 +" + part.StatValue; break;
                case PartSlot.Rear: stat = "防御 +" + part.StatValue + "%"; break;
                default: stat = "攻速 +" + part.StatValue + "%"; break;
            }
            string slots = "宝石槽数量：" + part.SocketCount + "/4";
            return "<color=#C62828>" + name + "</color>\n" + stat + "\n" + slots + "\n"
                + "[基底] " + TooltipText.Wrap(PartSkill(part.Weapon, part.Slot))
                + "\n[追加] " + TooltipText.Wrap(PartSkill(part.ArtifactRightWeapon, part.Slot));
        }

        public static string ArtifactName(PartInstance part)
        {
            if (part == null || !part.IsArtifact) return part != null ? Weapon(part.Weapon) + "·" + Slot(part.Slot) : string.Empty;
            return "神器·" + Weapon(part.Weapon) + Weapon(part.ArtifactRightWeapon) + "·" + Slot(part.Slot);
        }

        /// <summary>背包里宝石的悬停文本：第一行名字、第二行起为效果或数值；效果文本每 8 个中文字符换行。</summary>
        public static string GemTooltip(GemType gem)
        {
            return Gem(gem) + "\n" + TooltipText.Wrap(GemEffect(gem));
        }
    }
}
