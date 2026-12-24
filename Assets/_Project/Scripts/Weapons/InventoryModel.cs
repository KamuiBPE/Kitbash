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

        // 新获得标记：只记录「上一次打开背包之后、本次打开之前」进包的物品。
        // 和物品同槽位保存，整理/丢弃/镶嵌时随物品移动或清除；关闭背包界面时由 UI 消费清空。
        private readonly bool[] _newPartFlags = new bool[BagSize];
        private readonly bool[] _newGemFlags = new bool[BagSize];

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
        public bool TryAddPart(PartInstance part, bool markNew = true)
        {
            for (int i = 0; i < BagSize; i++)
            {
                if (PartsBag[i] != null) continue;
                PartsBag[i] = part;
                _newPartFlags[i] = markNew;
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
                _newGemFlags[i] = true;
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
            _newPartFlags[bagIndex] = false;   // 旧装备回填不算新获得；被装上的新部件离开背包格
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
            _newGemFlags[bagIndex] = false;   // 换上的是原装备宝石/空位，不保留新获得标记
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
                _newGemFlags[i] = false;   // 拆下的旧宝石重新回包不算新获得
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
            _newPartFlags[bagIndex] = false;
            return true;
        }

        /// <summary>销毁背包中的宝石。</summary>
        public bool DestroyGem(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= BagSize) return false;
            if (GemsBag[bagIndex] < 0) return false;
            GemsBag[bagIndex] = -1;
            _newGemFlags[bagIndex] = false;
            return true;
        }

        /// <summary>
        /// 神器锻造的原子扣料：仅接受背包中两件同部位、不同武器且非神器的部件；消耗两件，返回新神器。
        /// 先完整验证再改动，失败不会吞材料或宝石。新神器先由锻造界面放进成品格，玩家点击成品后才通过
        /// <see cref="ClaimForgedArtifact"/> 写入背包（追加在已有部件之后），避免界面关闭/重复锻造时丢失成品。
        /// </summary>
        public PartInstance ForgeParts(int leftIndex, int rightIndex)
        {
            if (leftIndex == rightIndex || leftIndex < 0 || rightIndex < 0 || leftIndex >= BagSize || rightIndex >= BagSize) return null;
            var left = PartsBag[leftIndex];
            var right = PartsBag[rightIndex];
            if (!ArtifactForgeRules.Compatible(left, right)) return null;
            var artifact = ArtifactForgeRules.Preview(left, right);
            if (artifact == null) return null;
            var overflow = ArtifactForgeRules.OverflowGems(left, right);
            int gemRoom = 0;
            for (int i = 0; i < BagSize; i++) if (GemsBag[i] < 0) gemRoom++;
            if (overflow.Count > gemRoom) return null;

            PartsBag[leftIndex] = null;
            PartsBag[rightIndex] = null;
            _newPartFlags[leftIndex] = false;
            _newPartFlags[rightIndex] = false;
            for (int g = 0; g < overflow.Count; g++)
            {
                for (int i = 0; i < BagSize; i++)
                {
                    if (GemsBag[i] >= 0) continue;
                    GemsBag[i] = overflow[g];
                    _newGemFlags[i] = false;
                    break;
                }
            }
            return artifact;
        }

        /// <summary>
        /// 领取锻造成品：先按原顺序把背包里已有的部件向索引 0 压紧，再把神器接在最后一件已有部件后面
        /// （不标记“新获得”金框，由常驻红色神器滤镜标识）。返回写入的背包索引；
        /// 神器为空、不是神器、已经领取过或背包已满时返回 -1，且不改动背包。
        /// </summary>
        public int ClaimForgedArtifact(PartInstance artifact)
        {
            if (artifact == null || !artifact.IsArtifact) return -1;
            for (int i = 0; i < BagSize; i++)
                if (ReferenceEquals(PartsBag[i], artifact)) return -1;   // 同一件神器不能重复领取
            CompactPartsBag();
            for (int i = 0; i < BagSize; i++)
            {
                if (PartsBag[i] != null) continue;
                PartsBag[i] = artifact;
                _newPartFlags[i] = false;
                return i;
            }
            return -1;
        }

        /// <summary>指定背包格里的部件是否是本次打开时要高亮的“新获得”物品。</summary>
        public bool IsNewPart(int index)
        {
            return index >= 0 && index < BagSize && PartsBag[index] != null && _newPartFlags[index];
        }

        /// <summary>指定背包格里的宝石是否是本次打开时要高亮的“新获得”物品。</summary>
        public bool IsNewGem(int index)
        {
            return index >= 0 && index < BagSize && GemsBag[index] >= 0 && _newGemFlags[index];
        }

        public int NewPartCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < BagSize; i++) if (IsNewPart(i)) n++;
                return n;
            }
        }

        public int NewGemCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < BagSize; i++) if (IsNewGem(i)) n++;
                return n;
            }
        }

        /// <summary>关闭背包界面时消费本次高亮；下次打开只显示那之后新捡到的物品。</summary>
        public void ClearNewFlags()
        {
            System.Array.Clear(_newPartFlags, 0, _newPartFlags.Length);
            System.Array.Clear(_newGemFlags, 0, _newGemFlags.Length);
        }

        /// <summary>玩家用鼠标查看过这个新部件：只消费该格的“新获得”提醒，不影响其他新物品。</summary>
        public void MarkPartSeen(int index)
        {
            if (index >= 0 && index < BagSize) _newPartFlags[index] = false;
        }

        /// <summary>玩家用鼠标查看过这颗新宝石：只消费该格的“新获得”提醒。</summary>
        public void MarkGemSeen(int index)
        {
            if (index >= 0 && index < BagSize) _newGemFlags[index] = false;
        }

        /// <summary>
        /// 整理背包：部件包与宝石包都按「从上到下、从左到右」的现有顺序向索引 0 压紧，
        /// 只填补空格、不改变任意两件物品的先后顺序；新获得标记跟随原物品移动。
        /// </summary>
        public bool SortBags()
        {
            bool changed = CompactPartsBag();
            changed |= CompactGemBag();
            return changed;
        }

        private bool CompactPartsBag()
        {
            bool changed = false;
            int write = 0;
            for (int read = 0; read < BagSize; read++)
            {
                var part = PartsBag[read];
                bool isNew = _newPartFlags[read];
                if (part == null) continue;
                if (write != read)
                {
                    PartsBag[write] = part;
                    PartsBag[read] = null;
                    _newPartFlags[write] = isNew;
                    _newPartFlags[read] = false;
                    changed = true;
                }
                else _newPartFlags[write] = isNew;
                write++;
            }
            while (write < BagSize)
            {
                if (PartsBag[write] != null || _newPartFlags[write]) changed = true;
                PartsBag[write] = null;
                _newPartFlags[write] = false;
                write++;
            }
            return changed;
        }

        private bool CompactGemBag()
        {
            bool changed = false;
            int write = 0;
            for (int read = 0; read < BagSize; read++)
            {
                int gem = GemsBag[read];
                bool isNew = _newGemFlags[read];
                if (gem < 0) continue;
                if (write != read)
                {
                    GemsBag[write] = gem;
                    GemsBag[read] = -1;
                    _newGemFlags[write] = isNew;
                    _newGemFlags[read] = false;
                    changed = true;
                }
                else _newGemFlags[write] = isNew;
                write++;
            }
            while (write < BagSize)
            {
                if (GemsBag[write] >= 0 || _newGemFlags[write]) changed = true;
                GemsBag[write] = -1;
                _newGemFlags[write] = false;
                write++;
            }
            return changed;
        }

        /// <summary>测试/调试：把整把武器换成随机组合，并同步引用。</summary>
        public void ReplaceWeapon(WeaponRuntime weapon)
        {
            Weapon = weapon;
            Weapon.Recalculate();
        }
    }
}
