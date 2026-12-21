// InventoryModel.cs
// 作用：背包数据层——四个装备部位、5×10 部件背包、5×10 宝石背包，以及装备/镶嵌/销毁等操作。
// 技巧：装备栏永远保持四个部位非空（策划案 3.7），所以“装备”本质是交换，不产生空位；宝石可自由拆卸。
using System;

namespace Kitbash.Weapons
{
    /// <summary>背包与装备数据（不依赖 UI）。</summary>
    public class InventoryModel
    {
        // 第六轮反馈 #22：作者新的背包底板是 6 列 × 10 行（内框 16px + 4px 间距），从 5×10 扩到 6×10
        public const int BagWidth = 6;
        public const int BagHeight = 10;
        public const int BagSize = BagWidth * BagHeight;

        public WeaponRuntime Weapon { get; private set; }

        /// <summary>部件背包，按从左到右、从上到下填充；null 表示空。</summary>
        public readonly PartInstance[] PartsBag = new PartInstance[BagSize];

        /// <summary>宝石背包，-1 表示空。</summary>
        public readonly int[] GemsBag = new int[BagSize];

        public InventoryModel(WeaponRuntime weapon)
        {
            Weapon = weapon;
            for (int i = 0; i < BagSize; i++) GemsBag[i] = -1;
        }

        /// <summary>整把武器被替换（初始房选武器）时同步引用。</summary>
        public void SetWeapon(WeaponRuntime weapon)
        {
            Weapon = weapon;
        }

        public bool PartsBagFull
        {
            get
            {
                for (int i = 0; i < BagSize; i++) if (PartsBag[i] == null) return false;
                return true;
            }
        }

        public bool GemsBagFull
        {
            get
            {
                for (int i = 0; i < BagSize; i++) if (GemsBag[i] < 0) return false;
                return true;
            }
        }

        /// <summary>放入部件；背包满返回 false（6.4 的吸附逻辑会用到）。</summary>
        public bool TryAddPart(PartInstance part)
        {
            for (int i = 0; i < BagSize; i++)
            {
                if (PartsBag[i] != null) continue;
                PartsBag[i] = part;
                return true;
            }
            return false;
        }

        public bool TryAddGem(GemType gem)
        {
            for (int i = 0; i < BagSize; i++)
            {
                if (GemsBag[i] >= 0) continue;
                GemsBag[i] = (int)gem;
                return true;
            }
            return false;
        }

        /// <summary>把背包第 index 格的部件装到指定部位；原装备回填到该格（交换，保证四部位不空）。</summary>
        public bool EquipFromBag(int bagIndex, PartSlot slot)
        {
            if (bagIndex < 0 || bagIndex >= BagSize) return false;
            var incoming = PartsBag[bagIndex];
            if (incoming == null) return false;

            // 部位必须与槽位一致（首部件只能放首部）
            if (incoming.Slot != slot) return false;

            var previous = Weapon.Parts[(int)slot];
            Weapon.Parts[(int)slot] = incoming;
            PartsBag[bagIndex] = previous;
            Weapon.Recalculate();
            return true;
        }

        /// <summary>
        /// 两个装备部位互换（保持四部位非空）。
        /// 第十轮反馈 #3：装备格不是自由摆放的背包——首件只能进首格、中件只能进中格、后件只能进后格、末件只能进末格，
        /// 所以正常数据下不同部位之间一律拒绝互换。仅当旧存档已经把两件放反时，才允许这次交换把两者换回各自的位置。
        /// </summary>
        public bool SwapEquipped(PartSlot a, PartSlot b)
        {
            if (a == b) return false;
            var pa = Weapon.Parts[(int)a];
            var pb = Weapon.Parts[(int)b];
            if (pa == null || pb == null) return false;
            // 交换后必须各自回到自己的部位格，否则拒绝（正常武器 a≠b 时必然不满足 → 不允许跨部位互换）
            if (pa.Slot != b || pb.Slot != a) return false;
            Weapon.Parts[(int)a] = pb;
            Weapon.Parts[(int)b] = pa;
            Weapon.Recalculate();
            return true;
        }

        /// <summary>宝石装进槽位；若槽里已有宝石则回填背包同一格。</summary>
        public bool SocketGemFromBag(int bagIndex, PartSlot slot, int socketIndex)
        {
            if (bagIndex < 0 || bagIndex >= BagSize) return false;
            if (GemsBag[bagIndex] < 0) return false;

            var part = Weapon.Parts[(int)slot];
            if (part == null) return false;
            if (!GemRules.IsUnlocked(socketIndex, part.SocketCount)) return false;

            int incoming = GemsBag[bagIndex];
            int previous = part.GemSlots[socketIndex];
            part.GemSlots[socketIndex] = incoming;
            GemsBag[bagIndex] = previous;
            Weapon.Recalculate();
            return true;
        }

        /// <summary>拆下槽位宝石放回背包；背包满则不拆。</summary>
        public bool UnsocketGem(PartSlot slot, int socketIndex)
        {
            var part = Weapon.Parts[(int)slot];
            if (part == null) return false;
            if (!GemRules.IsUnlocked(socketIndex, part.SocketCount)) return false;
            if (!part.HasGem(socketIndex)) return false;
            if (GemsBagFull) return false;

            int gem = part.GemSlots[socketIndex];
            for (int i = 0; i < BagSize; i++)
            {
                if (GemsBag[i] >= 0) continue;
                GemsBag[i] = gem;
                part.GemSlots[socketIndex] = -1;
                Weapon.Recalculate();
                return true;
            }
            return false;
        }

        /// <summary>销毁背包中的部件。</summary>
        public bool DestroyPart(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= BagSize) return false;
            if (PartsBag[bagIndex] == null) return false;
            PartsBag[bagIndex] = null;
            return true;
        }

        /// <summary>销毁背包中的宝石。</summary>
        public bool DestroyGem(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= BagSize) return false;
            if (GemsBag[bagIndex] < 0) return false;
            GemsBag[bagIndex] = -1;
            return true;
        }

        /// <summary>测试/调试：把整把武器换成随机组合，并同步引用。</summary>
        public void ReplaceWeapon(WeaponRuntime weapon)
        {
            Weapon = weapon;
            Weapon.Recalculate();
        }
    }
}
