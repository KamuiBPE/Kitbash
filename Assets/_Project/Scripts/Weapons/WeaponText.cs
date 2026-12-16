// WeaponText.cs
// 作用：武器类型/部位/宝石的中文名，供商店、背包、提示统一使用。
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
    }
}
