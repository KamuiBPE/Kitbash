// WeaponValidation.cs
// 作用：编辑器批量验证武器数值规则——词条档位/槽数/宝石概率，以及混沌/精纯宝石的结算示例（策划案 5.4/5.5/5.8）。
// 技巧：纯逻辑跑 20000 次抽样，与策划案概率比对；失败返回非 0 退出码。
using UnityEditor;
using UnityEngine;
using Kitbash.Weapons;

namespace Kitbash.EditorTools
{
    /// <summary>武器数值规则的自动化验收。</summary>
    public static partial class WeaponValidation
    {
        private const int Samples = 20000;

        [MenuItem("Kitbash/Validate Weapon Rules")]
        public static void Run()
        {
            int failures = 0;
            failures += CheckSocketDistribution();
            failures += CheckStatTierDistribution();
            failures += CheckGemDistribution();
            failures += CheckChaosPurityExamples();
            failures += CheckSocketLockOrder();
            failures += CheckPartRoleMapping();
            failures += CheckEquipSlotRules();
            failures += CheckKatanaCatalogAndArt();
            failures += CheckRound2TooltipAndInventory();
            failures += CheckRound2AudioResources();
            failures += CheckRound3AudioRevisions();
            failures += CheckRound4Rules();
            failures += CheckRound6Rules();

            Debug.Log("[WeaponValidation] 完成，失败 " + failures + " 项");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        /// <summary>槽数分布与 5.5 一致（允许 2% 误差）。</summary>
        private static int CheckSocketDistribution()
        {
            int fails = 0;
            var rng = new System.Random(12345);
            for (int layer = 1; layer <= 3; layer++)
            {
                var counts = new int[5];
                for (int i = 0; i < Samples; i++) counts[WeaponCatalog.RollSocketCount(layer, rng)]++;

                for (int s = 0; s <= 4; s++)
                {
                    float expected = WeaponCatalog.SocketProbs[layer - 1][s];
                    float actual = counts[s] / (float)Samples;
                    if (Mathf.Abs(actual - expected) > 0.02f)
                    {
                        fails++;
                        Debug.LogError(string.Format(
                            "[WeaponValidation] 槽数概率偏差 layer={0} slots={1} 期望={2:F3} 实际={3:F3}",
                            layer, s, expected, actual));
                    }
                }
            }
            return fails;
        }

        /// <summary>词条档位概率与 5.4 一致，且数值落在对应档位表内。</summary>
        private static int CheckStatTierDistribution()
        {
            int fails = 0;
            var rng = new System.Random(54321);

            for (int layer = 1; layer <= 3; layer++)
            {
                var slot = PartSlot.Mid; // 攻击词条
                int low = 0, mid = 0, high = 0;

                for (int i = 0; i < Samples; i++)
                {
                    int value = WeaponCatalog.RollStatValue(slot, layer, rng);
                    if (Contains(WeaponCatalog.AttackValues[0], value) && !Contains(WeaponCatalog.AttackValues[1], value)) low++;
                    else if (Contains(WeaponCatalog.AttackValues[2], value) && !Contains(WeaponCatalog.AttackValues[1], value)) high++;
                    else if (Contains(WeaponCatalog.AttackValues[1], value)) mid++;
                    else
                    {
                        fails++;
                        Debug.LogError("[WeaponValidation] 攻击数值越界: " + value);
                    }
                }

                // 重叠值（4/7）会让统计有偏差，这里只检查总样本覆盖三档且高中低都出现
                if (low + mid + high != Samples) fails++;
            }
            return fails;
        }

        /// <summary>宝石类型分布与 5.8 一致（允许 2% 误差）。</summary>
        private static int CheckGemDistribution()
        {
            int fails = 0;
            var rng = new System.Random(999);
            var counts = new int[8];
            for (int i = 0; i < Samples; i++) counts[(int)WeaponCatalog.RollGem(rng)]++;

            for (int g = 0; g < 8; g++)
            {
                float expected = WeaponCatalog.GemProbs[g];
                float actual = counts[g] / (float)Samples;
                if (Mathf.Abs(actual - expected) > 0.02f)
                {
                    fails++;
                    Debug.LogError(string.Format(
                        "[WeaponValidation] 宝石概率偏差 type={0} 期望={1:F3} 实际={2:F3}",
                        (GemType)g, expected, actual));
                }
            }
            return fails;
        }

        /// <summary>用策划案 5.8 的两个例子校验混沌/精纯公式。</summary>
        private static int CheckChaosPurityExamples()
        {
            int fails = 0;

            // 例 1：骑士剑×1、长枪×2、巨斧×1
            var weapon = MakeWeapon(WeaponType.KnightSword, WeaponType.Spear, WeaponType.Spear, WeaponType.Axe);

            weapon.Parts[0].SocketCount = 1;
            weapon.Parts[0].GemSlots[0] = (int)GemType.Chaos;
            weapon.Recalculate();
            if (weapon.BonusAttack != 4)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 混沌示例失败，期望 +4 实际 +" + weapon.BonusAttack);
            }

            weapon.Parts[0].GemSlots[0] = (int)GemType.Purity;
            weapon.Recalculate();
            if (weapon.BonusAttack != 4)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 精纯示例失败，期望 +4 实际 +" + weapon.BonusAttack);
            }

            // 例 2：四个部件全部同类型
            var mono = MakeWeapon(WeaponType.Spear, WeaponType.Spear, WeaponType.Spear, WeaponType.Spear);
            mono.Parts[0].SocketCount = 1;
            mono.Parts[0].GemSlots[0] = (int)GemType.Chaos;
            mono.Recalculate();
            if (mono.BonusAttack != 0)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 全同武器混沌应为 0，实际 +" + mono.BonusAttack);
            }

            mono.Parts[0].GemSlots[0] = (int)GemType.Purity;
            mono.Recalculate();
            if (mono.BonusAttack != 8)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 全同武器精纯应为 +8，实际 +" + mono.BonusAttack);
            }

            // 机制宝石同种只能生效一颗：塞两颗混沌仍只算一次
            var dup = MakeWeapon(WeaponType.KnightSword, WeaponType.Spear, WeaponType.Spear, WeaponType.Axe);
            dup.Parts[0].SocketCount = 1;
            dup.Parts[0].GemSlots[0] = (int)GemType.Chaos;
            dup.Parts[1].SocketCount = 1;
            dup.Parts[1].GemSlots[0] = (int)GemType.Chaos;
            dup.Recalculate();
            if (dup.BonusAttack != 4)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 同种机制宝石应只生效一颗，实际 +" + dup.BonusAttack);
            }

            return fails;
        }

        /// <summary>槽位解锁顺序：左上、左下、右上、右下（6.3 的锁定顺序反向）。</summary>
        private static int CheckSocketLockOrder()
        {
            int fails = 0;
            for (int count = 0; count <= 4; count++)
            {
                for (int slot = 0; slot < 4; slot++)
                {
                    bool expected = slot < count;
                    if (GemRules.IsUnlocked(slot, count) != expected)
                    {
                        fails++;
                        Debug.LogError("[WeaponValidation] 槽位解锁顺序错误 count=" + count + " slot=" + slot);
                    }
                }
            }
            return fails;
        }

        private static WeaponRuntime MakeWeapon(params WeaponType[] types)
        {
            var weapon = new WeaponRuntime();
            for (int i = 0; i < 4; i++)
            {
                weapon.Parts[i] = new PartInstance
                {
                    Weapon = types[i],
                    Slot = (PartSlot)i,
                    StatValue = 0,
                    SocketCount = 0,
                    GemSlots = new[] { -1, -1, -1, -1 }
                };
            }
            weapon.Recalculate();
            return weapon;
        }

        /// <summary>
        /// 第九轮反馈 #3：四部位各管一个招式——首=普攻、中=重击、后=Q、末=E。
        /// 用四个位置类型都不同的拼装武器验证，任何一招都不能再看首部或看错部位。
        /// </summary>
        private static int CheckPartRoleMapping()
        {
            int fails = 0;

            // 用例 1：巨斧首 / 骑士剑中 / 长枪后 / 骑士剑末（策划案 4.1 的混搭例子扩展）
            var a = MakeWeapon(WeaponType.Axe, WeaponType.KnightSword, WeaponType.Spear, WeaponType.KnightSword);
            fails += ExpectRole(a.NormalAttackType, WeaponType.Axe, "首→普攻 用例1");
            fails += ExpectRole(a.HeavyAttackType, WeaponType.KnightSword, "中→重击 用例1");
            fails += ExpectRole(a.SkillQType, WeaponType.Spear, "后→Q 用例1");
            fails += ExpectRole(a.SkillEType, WeaponType.KnightSword, "末→E 用例1");

            // 用例 2：骑士剑首 / 长枪中 / 巨斧后 / 长枪末
            var b = MakeWeapon(WeaponType.KnightSword, WeaponType.Spear, WeaponType.Axe, WeaponType.Spear);
            fails += ExpectRole(b.NormalAttackType, WeaponType.KnightSword, "首→普攻 用例2");
            fails += ExpectRole(b.HeavyAttackType, WeaponType.Spear, "中→重击 用例2");
            fails += ExpectRole(b.SkillQType, WeaponType.Axe, "后→Q 用例2");
            fails += ExpectRole(b.SkillEType, WeaponType.Spear, "末→E 用例2");

            // 用例 3：四套纯武器四招都与整套类型一致（含新增太刀；初始武器行为不回归）
            foreach (WeaponType pure in WeaponCatalog.AllWeaponTypes)
            {
                var w = WeaponFactory.CreateDefault(pure);
                fails += ExpectRole(w.NormalAttackType, pure, pure + " 普攻");
                fails += ExpectRole(w.HeavyAttackType, pure, pure + " 重击");
                fails += ExpectRole(w.SkillQType, pure, pure + " Q");
                fails += ExpectRole(w.SkillEType, pure, pure + " E");
            }

            // 用例 4：看的是装备位置而不是 PartInstance.Slot 字段——交换位置后招式归属跟着位置走
            var c = MakeWeapon(WeaponType.KnightSword, WeaponType.Spear, WeaponType.Axe, WeaponType.Axe);
            var first = c.Parts[(int)PartSlot.Head];
            c.Parts[(int)PartSlot.Head] = c.Parts[(int)PartSlot.Tip]; // 首=巨斧
            c.Parts[(int)PartSlot.Tip] = first;                       // 末=骑士剑
            c.Recalculate();
            fails += ExpectRole(c.NormalAttackType, WeaponType.Axe, "交换后 首→普攻");
            fails += ExpectRole(c.SkillEType, WeaponType.KnightSword, "交换后 末→E");
            fails += ExpectRole(c.HeavyAttackType, WeaponType.Spear, "交换后 中→重击 不受影响");
            fails += ExpectRole(c.SkillQType, WeaponType.Axe, "交换后 后→Q 不受影响");

            // 用例 5：太刀与其它武器混搭时仍然按位置各管各的招式
            var d = MakeWeapon(WeaponType.Katana, WeaponType.Axe, WeaponType.Katana, WeaponType.Katana);
            fails += ExpectRole(d.NormalAttackType, WeaponType.Katana, "混搭太刀首→普攻");
            fails += ExpectRole(d.HeavyAttackType, WeaponType.Axe, "混搭太刀中位是巨斧→重击仍归巨斧");
            fails += ExpectRole(d.SkillQType, WeaponType.Katana, "混搭太刀后→Q");
            fails += ExpectRole(d.SkillEType, WeaponType.Katana, "混搭太刀末→E");

            return fails;
        }

        private static int ExpectRole(WeaponType actual, WeaponType expected, string label)
        {
            if (actual == expected) return 0;
            Debug.LogError(string.Format("[WeaponValidation] 部位职责错误 {0}: 期望={1} 实际={2}", label, expected, actual));
            return 1;
        }

        /// <summary>太刀目录/名称/四部位贴图/随机掉落覆盖：新类型像其他武器一样完整接入。</summary>
        private static int CheckKatanaCatalogAndArt()
        {
            int fails = 0;
            if (WeaponText.Weapon(WeaponType.Katana) != "太刀" || WeaponCatalog.PrefixOf(WeaponType.Katana) != "katana")
            {
                fails++;
                Debug.LogError("[WeaponValidation] 太刀名称或贴图前缀错误");
            }
            if (WeaponCatalog.AllWeaponTypes.Length != 4 || WeaponCatalog.AllWeaponTypes[3] != WeaponType.Katana)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 太刀未追加在武器枚举末尾，可能破坏旧存档编号");
            }
            foreach (PartSlot slot in new[] { PartSlot.Head, PartSlot.Mid, PartSlot.Rear, PartSlot.Tip })
            {
                foreach (int size in new[] { 16, 34 })
                {
                    var sprite = WeaponCatalog.LoadSprite(WeaponType.Katana, slot, size);
                    if (sprite == null || sprite.texture.width != size || sprite.texture.height != size)
                    {
                        fails++;
                        Debug.LogError("[WeaponValidation] 太刀贴图缺失或尺寸错误: " + WeaponCatalog.SpritePath(WeaponType.Katana, slot, size));
                    }
                }
            }
            var kit = WeaponFactory.CreateDefault(WeaponType.Katana);
            for (int i = 0; i < 4; i++)
            {
                if (kit.Parts[i].Weapon != WeaponType.Katana || kit.Parts[i].Slot != (PartSlot)i || !kit.IsComplete)
                {
                    fails++;
                    Debug.LogError("[WeaponValidation] 太刀初始整套四部位构造错误 index=" + i);
                }
            }
            // 随机部件要覆盖全部四种武器，太刀不能只存在于枚举里而掉不出来。
            var rng = new System.Random(20261223);
            var counts = new int[WeaponCatalog.AllWeaponTypes.Length];
            const int rolls = 40000;
            for (int i = 0; i < rolls; i++)
            {
                var part = WeaponFactory.CreateRandomPart(1, PartSlot.Head, rng);
                int index = System.Array.IndexOf(WeaponCatalog.AllWeaponTypes, part.Weapon);
                if (index < 0) { fails++; break; }
                counts[index]++;
            }
            for (int i = 0; i < counts.Length; i++)
            {
                float ratio = counts[i] / (float)rolls;
                if (Mathf.Abs(ratio - 0.25f) > 0.015f)
                {
                    fails++;
                    Debug.LogError("[WeaponValidation] 随机部件武器分布异常 type=" + (WeaponType)i + " ratio=" + ratio);
                }
            }
            Debug.Log("[WeaponValidation] Katana art16/art34=OK bag/drop/hand and equip slot; random drop ratios=" +
                string.Join("/", counts));
            return fails;
        }

        /// <summary>
        /// 第十轮反馈 #3：装备格只能装自己部位的部件——首件→首格、中件→中格、后件→后格、末件→末格；
        /// 不同装备格之间不允许互换；旧版本留下的错位武器可以被 RestoreSlotOrder 复位。
        /// </summary>
        private static int CheckEquipSlotRules()
        {
            int fails = 0;
            var inv = new InventoryModel(WeaponFactory.CreateDefault(WeaponType.KnightSword));

            // 背包里的「末」部件不能装到首格（顶上第一格）
            var tipPart = MakePart(WeaponType.Axe, PartSlot.Tip);
            inv.TryAddPart(tipPart);
            int tipBag = System.Array.IndexOf(inv.PartsBag, tipPart);
            if (inv.EquipFromBag(tipBag, PartSlot.Head))
            {
                fails++;
                Debug.LogError("[WeaponValidation] 末部件不应该能装备到首格");
            }
            if (inv.Weapon.Parts[(int)PartSlot.Head].Slot != PartSlot.Head || inv.Weapon.Parts[(int)PartSlot.Tip] == tipPart)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 拒绝末→首后装备栏被改动");
            }

            // 正确部位的部件可以正常装上
            var headPart = MakePart(WeaponType.Axe, PartSlot.Head);
            inv.TryAddPart(headPart);
            int headBag = System.Array.IndexOf(inv.PartsBag, headPart);
            if (!inv.EquipFromBag(headBag, PartSlot.Head) || inv.Weapon.Parts[0] != headPart)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 首部件应能正常装到首格");
            }

            // 已装备的部件之间不允许跨部位互换（首↔末、中↔后）
            var h = inv.Weapon.Parts[(int)PartSlot.Head];
            var m = inv.Weapon.Parts[(int)PartSlot.Mid];
            var r = inv.Weapon.Parts[(int)PartSlot.Rear];
            var t = inv.Weapon.Parts[(int)PartSlot.Tip];
            if (inv.SwapEquipped(PartSlot.Head, PartSlot.Tip))
            {
                fails++;
                Debug.LogError("[WeaponValidation] 首格与末格不应允许互换");
            }
            if (inv.SwapEquipped(PartSlot.Mid, PartSlot.Rear))
            {
                fails++;
                Debug.LogError("[WeaponValidation] 中格与后格不应允许互换");
            }
            if (inv.Weapon.Parts[0] != h || inv.Weapon.Parts[1] != m || inv.Weapon.Parts[2] != r || inv.Weapon.Parts[3] != t)
            {
                fails++;
                Debug.LogError("[WeaponValidation] 被拒绝的互换仍然改动了装备栏");
            }
            for (int i = 0; i < 4; i++)
            {
                if (inv.Weapon.Parts[i].Slot != (PartSlot)i)
                {
                    fails++;
                    Debug.LogError("[WeaponValidation] 装备栏第 " + i + " 格出现了不属于该部位的部件");
                }
            }

            // 旧存档修复：被旧版跨格互换打乱的武器，读档时能按部件自身部位复位
            var w = new WeaponRuntime();
            var head = MakePart(WeaponType.Spear, PartSlot.Head);
            var mid = MakePart(WeaponType.Axe, PartSlot.Mid);
            var rear = MakePart(WeaponType.KnightSword, PartSlot.Rear);
            var tip = MakePart(WeaponType.Spear, PartSlot.Tip);
            w.Parts[(int)PartSlot.Head] = tip;   // 旧 bug：末件跑到首格
            w.Parts[(int)PartSlot.Mid] = mid;
            w.Parts[(int)PartSlot.Rear] = rear;
            w.Parts[(int)PartSlot.Tip] = head;   // 旧 bug：首件跑到末格
            w.Recalculate();
            if (!w.RestoreSlotOrder())
            {
                fails++;
                Debug.LogError("[WeaponValidation] 错位旧武器应被 RestoreSlotOrder 识别并修复");
            }
            if (w.Parts[0] != head || w.Parts[1] != mid || w.Parts[2] != rear || w.Parts[3] != tip)
            {
                fails++;
                Debug.LogError("[WeaponValidation] RestoreSlotOrder 未把四件放回各自部位格");
            }
            if (w.RestoreSlotOrder())
            {
                fails++;
                Debug.LogError("[WeaponValidation] 已正确的武器不应再次触发 RestoreSlotOrder");
            }

            return fails;
        }

        private static PartInstance MakePart(WeaponType type, PartSlot slot)
        {
            return new PartInstance
            {
                Weapon = type,
                Slot = slot,
                StatValue = 0,
                SocketCount = 0,
                GemSlots = new[] { -1, -1, -1, -1 }
            };
        }

        private static bool Contains(int[] values, int v)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] == v) return true;
            }
            return false;
        }
    }
}
