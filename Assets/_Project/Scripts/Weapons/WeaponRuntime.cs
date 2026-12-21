// WeaponRuntime.cs
// 作用：一把由四个部件组成的武器——负责汇总词条与宝石效果，得到角色面板加成。
// 技巧：宝石分“数值/机制”两类，机制宝石同种只生效一颗；混沌/精纯按四个部件的武器类型分布计算。
using System.Collections.Generic;

namespace Kitbash.Weapons
{
    /// <summary>四部位武器运行时数据与属性结算。</summary>
    public class WeaponRuntime
    {
        public readonly PartInstance[] Parts = new PartInstance[4];

        // 面板加成（由 Recalculate 计算）
        public int BonusHealth;
        public int BonusAttack;
        public int BonusDefensePercent;
        public int BonusAttackSpeedPercent;
        public int BonusLifestealPercent;
        public int AlchemyGoldPerKill;

        public PartInstance Get(PartSlot slot) => Parts[(int)slot];

        /// <summary>
        /// 取某个装备位置上部件的武器类型（只看位置，不看 PartInstance.Slot 字段）。
        /// 第九轮反馈 #3：恢复到策划案 5.1 / 4.1 的原始设计——四个位置各管一个招式。
        /// </summary>
        public WeaponType TypeAt(PartSlot slot)
        {
            var part = Parts[(int)slot];
            return part != null ? part.Weapon : WeaponType.KnightSword;
        }

        /// <summary>首部决定普通攻击的动作模组。</summary>
        public WeaponType NormalAttackType => TypeAt(PartSlot.Head);

        /// <summary>中部决定重击（点按斩击 / 蓄力重击）的动作模组。</summary>
        public WeaponType HeavyAttackType => TypeAt(PartSlot.Mid);

        /// <summary>后部决定 Q 技能。</summary>
        public WeaponType SkillQType => TypeAt(PartSlot.Rear);

        /// <summary>末部决定 E 技能。</summary>
        public WeaponType SkillEType => TypeAt(PartSlot.Tip);

        public void SetPart(PartSlot slot, PartInstance part)
        {
            Parts[(int)slot] = part;
            Recalculate();
        }

        /// <summary>
        /// 第十轮反馈 #3：每个部件只能待在自己的部位格（首件→首格、中件→中格、后件→后格、末件→末格）。
        /// 旧版本允许装备格之间任意互换，可能把错位的武器写进了存档；读档时调用这里把四个部件放回原位。
        /// 只有「四件齐全且四个 Slot 各一个」才整理，返回是否发生了调整。
        /// </summary>
        public bool RestoreSlotOrder()
        {
            var ordered = new PartInstance[4];
            bool changed = false;
            for (int i = 0; i < 4; i++)
            {
                var part = Parts[i];
                if (part == null) return false;
                int own = (int)part.Slot;
                if (own < 0 || own > 3 || ordered[own] != null) return false;
                ordered[own] = part;
                if (own != i) changed = true;
            }
            if (!changed) return false;

            for (int i = 0; i < 4; i++) Parts[i] = ordered[i];
            Recalculate();
            return true;
        }

        /// <summary>是否四个部位齐全（初始武器与正常运行都应为 true）。</summary>
        public bool IsComplete
        {
            get
            {
                for (int i = 0; i < 4; i++)
                {
                    if (Parts[i] == null) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// 每次 Recalculate 自增。表现层（WeaponView）靠它判断「装备变了、该重刷贴图」，
        /// 不需要背包 UI 反向持有视图引用（反馈 #3）。
        /// </summary>
        public int Version { get; private set; }

        /// <summary>重新汇总四部位词条 + 已生效宝石。</summary>
        public void Recalculate()
        {
            Version++;
            BonusHealth = 0;
            BonusAttack = 0;
            BonusDefensePercent = 0;
            BonusAttackSpeedPercent = 0;
            BonusLifestealPercent = 0;
            AlchemyGoldPerKill = 0;

            var effectiveMechanism = new HashSet<GemType>();
            bool hasChaos = false;
            bool hasPurity = false;

            for (int i = 0; i < 4; i++)
            {
                var part = Parts[i];
                if (part == null) continue;

                // 部件词条：首=生命、中=攻击、后=防御、末=攻速
                switch (part.Slot)
                {
                    case PartSlot.Head: BonusHealth += part.StatValue; break;
                    case PartSlot.Mid: BonusAttack += part.StatValue; break;
                    case PartSlot.Rear: BonusDefensePercent += part.StatValue; break;
                    case PartSlot.Tip: BonusAttackSpeedPercent += part.StatValue; break;
                }

                // 宝石：机制宝石同种只生效一颗
                for (int s = 0; s < part.SocketCount && s < 4; s++)
                {
                    if (!part.HasGem(s)) continue;
                    GemType gem = part.GemAt(s);

                    if (GemRules.KindOf(gem) == GemKind.Mechanism)
                    {
                        if (!effectiveMechanism.Add(gem)) continue;
                        if (gem == GemType.Chaos) hasChaos = true;
                        else if (gem == GemType.Purity) hasPurity = true;
                        continue;
                    }

                    switch (gem)
                    {
                        case GemType.Attack: BonusAttack += 3; break;
                        case GemType.Defense: BonusDefensePercent += 10; break;
                        case GemType.Health: BonusHealth += 10; break;
                        case GemType.AttackSpeed: BonusAttackSpeedPercent += 15; break;
                        case GemType.Lifesteal: BonusLifestealPercent += 10; break;
                        case GemType.Alchemy: AlchemyGoldPerKill += 5; break;
                    }
                }
            }

            // 混沌：每有一个部件的武器类型与其他三个都不同，+2 攻击
            if (hasChaos) BonusAttack += CountUniqueTypeParts() * 2;
            // 精纯：每有一个部件与其他部件同类型，+2 攻击
            if (hasPurity) BonusAttack += CountMatchingTypeParts() * 2;
        }

        /// <summary>武器类型只出现一次的部位数量（混沌宝石用）。</summary>
        public int CountUniqueTypeParts()
        {
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                if (Parts[i] == null) continue;
                int same = 0;
                for (int j = 0; j < 4; j++)
                {
                    if (Parts[j] != null && Parts[j].Weapon == Parts[i].Weapon) same++;
                }
                if (same == 1) count++;
            }
            return count;
        }

        /// <summary>同类型至少有另一个同伴的部位数量（精纯宝石用）。</summary>
        public int CountMatchingTypeParts()
        {
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                if (Parts[i] == null) continue;
                int same = 0;
                for (int j = 0; j < 4; j++)
                {
                    if (Parts[j] != null && Parts[j].Weapon == Parts[i].Weapon) same++;
                }
                if (same >= 2) count++;
            }
            return count;
        }
    }
}
