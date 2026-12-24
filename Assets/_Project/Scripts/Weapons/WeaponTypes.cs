// WeaponTypes.cs
// 作用：定义武器类型、部位、宝石类型与部件实例数据结构。
// 技巧：部件实例只放“随机结果”（词条值/槽数/镶嵌），定义与表现分离，方便存档与后续锻造系统扩展。
namespace Kitbash.Weapons
{
    /// <summary>武器类型。前三个编号沿用原策划案的存档值，新增类型只能追加在末尾。</summary>
    public enum WeaponType
    {
        KnightSword = 0,
        Spear = 1,
        Axe = 2,
        Katana = 3
    }

    /// <summary>首/中/后/末四个部位。</summary>
    public enum PartSlot
    {
        Head = 0, // 首：生命 + 普攻
        Mid = 1,  // 中：攻击 + 重击
        Rear = 2, // 后：防御 + Q
        Tip = 3   // 末：攻速 + E
    }

    /// <summary>八种宝石（策划案 5.8）。</summary>
    public enum GemType
    {
        Attack = 0,
        Defense = 1,
        Health = 2,
        AttackSpeed = 3,
        Lifesteal = 4,
        Alchemy = 5,
        Chaos = 6,
        Purity = 7
    }

    public enum GemKind
    {
        Numeric,
        Mechanism
    }

    public static class GemRules
    {
        public const int SocketCapacity = 4;

        /// <summary>混沌/精纯是机制宝石，其余（含炼金）是数值宝石。</summary>
        public static GemKind KindOf(GemType type)
        {
            return type == GemType.Chaos || type == GemType.Purity
                ? GemKind.Mechanism
                : GemKind.Numeric;
        }

        /// <summary>宝石槽解锁顺序：左上、左下、右上、右下；未解锁的槽位从后往前锁（对应 6.3）。</summary>
        public static bool IsUnlocked(int socketIndex, int socketCount)
        {
            return socketIndex >= 0 && socketIndex < socketCount;
        }
    }

    /// <summary>一次掉落得到的具体部件：所属武器、部位、词条值、槽数与镶嵌结果。</summary>
    public class PartInstance
    {
        public WeaponType Weapon;
        public PartSlot Slot;
        /// <summary>词条数值：生命/攻击为点数，防御/攻速为百分数（35 表示 35%）。</summary>
        public int StatValue;
        /// <summary>宝石槽数量 0~4。</summary>
        public int SocketCount;
        /// <summary>四个槽位的宝石；-1 表示空。</summary>
        public int[] GemSlots = new[] { -1, -1, -1, -1 };
        /// <summary>初始武器：无词条、无宝石槽。</summary>
        public bool IsInitial;
        /// <summary>第四轮神器：左上基底为 Weapon/Slot/贴图，右侧武器提供追加技能组；数值已取左右最大、槽数已求和。</summary>
        public bool IsArtifact;
        public WeaponType ArtifactRightWeapon;

        /// <summary>神器图标/动作模组永远继承左边基底 Weapon，右边只追加技能；普通部件返回自身。</summary>
        public WeaponType SecondarySkillWeapon => IsArtifact ? ArtifactRightWeapon : Weapon;

        public bool HasGem(int socketIndex)
        {
            return socketIndex >= 0 && socketIndex < 4 && GemSlots[socketIndex] >= 0;
        }

        public GemType GemAt(int socketIndex)
        {
            return (GemType)GemSlots[socketIndex];
        }
    }
}
