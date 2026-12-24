// AutoTestRunner.Katana.cs
// 太刀专项运行时验收：由 RunKatanaChecks() 在 -autotest 进入地牢、训练木桩生成后调用。
// 只走真实输入同一套入口（TestLeftClick / TestKatanaGuardDown/Up / TestSkillQ/E）和真实 TakeHit，
// 结果写 [KatanaTest] 日志；失败项用 Debug.LogError，随 Player.log 一起检查。
using System.Collections;
using UnityEngine;
using Kitbash.Weapons;
using Kitbash.Combat;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _katanaTestFailures;

        private void KatanaExpect(bool ok, string label)
        {
            if (ok) return;
            _katanaTestFailures++;
            Debug.LogError("[KatanaTest] FAIL " + label);
        }

        private static int CountActiveKatanaSlashes()
        {
            int n = 0;
            for (int i = 0; i < KatanaRules.EHitCount; i++)
            {
                if (GameObject.Find("KatanaSlash_" + i) != null) n++;
            }
            return n;
        }

        private void PlaceKatanaTester(Rigidbody2D rb, Vector3 position)
        {
            _player.transform.position = position;
            if (rb != null)
            {
                rb.position = position;
                rb.linearVelocity = Vector2.zero;
            }
        }

        private IEnumerator RunKatanaChecks()
        {
            var combat = _boot.Combat;
            var view = _player.transform.Find("Weapon").GetComponent<WeaponView>();
            var rb = _player.GetComponent<Rigidbody2D>();
            var pc = _player.GetComponent<PlayerController>();
            _katanaTestFailures = 0;
            Vector3 playerHome = _player.transform.position;
            if (combat == null || view == null || CombatTarget.All.Count < 1)
            {
                KatanaExpect(false, "缺少玩家战斗/武器视图/训练木桩");
                Debug.Log("[KatanaTest] done failures=" + _katanaTestFailures);
                yield break;
            }

            var dummy = CombatTarget.All[0];
            Vector3 dummyHome = dummy.transform.position;
            Vector3 attackPos = dummyHome + new Vector3(-1.8f, 0f, 0f);

            // ---------------- 0) 新武器资源：手持/掉落/背包 16×16，装备格 34×34（沿用其他武器规格） ----------------
            _boot.SelectWeapon(WeaponType.Katana);
            yield return null;
            bool art16 = true, art34 = true, heldOk = true;
            for (int i = 0; i < 4; i++)
            {
                var slot = (PartSlot)i;
                var s16 = WeaponCatalog.LoadSprite(WeaponType.Katana, slot, 16);
                var s34 = WeaponCatalog.LoadSprite(WeaponType.Katana, slot, 34);
                art16 &= s16 != null && s16.texture.width == 16 && s16.texture.height == 16;
                art34 &= s34 != null && s34.texture.width == 34 && s34.texture.height == 34;
                var held = view.transform.GetChild(i).GetComponent<SpriteRenderer>().sprite;
                heldOk &= held != null && held == s16;
            }
            KatanaExpect(art16 && art34 && heldOk, "太刀四部位贴图规格或手持贴图引用错误");
            Debug.Log(string.Format("[KatanaTest] art name={0} held16={1} bag16={2} equip34={3}",
                WeaponText.Weapon(WeaponType.Katana), heldOk, art16, art34));

            // 背包截图借用 4 个真实太刀部件放入左侧部件背包，截完恢复，不污染后续随机背包测试。
            var inv = _boot.Inventory;
            var oldBag = new PartInstance[4];
            for (int i = 0; i < 4; i++)
            {
                oldBag[i] = inv.PartsBag[i];
                inv.PartsBag[i] = new PartInstance
                {
                    Weapon = WeaponType.Katana,
                    Slot = (PartSlot)i,
                    StatValue = 0,
                    SocketCount = 0,
                    GemSlots = new[] { -1, -1, -1, -1 }
                };
            }
            _boot.InventoryUI.SetOpen(true);
            yield return new WaitForSecondsRealtime(0.28f);
            Shot("16b_katana_inventory");
            yield return null;
            _boot.InventoryUI.SetOpen(false);
            yield return new WaitForSecondsRealtime(0.12f);
            for (int i = 0; i < 4; i++) inv.PartsBag[i] = oldBag[i];

            // ---------------- 1) 首部普攻：三次分开点击，每次 70%，节奏与后摇同骑士剑 ----------------
            PlaceKatanaTester(rb, attackPos);
            combat.SetTestAim(dummyHome);
            combat.Health.Configure(20, true);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            int normalExpected = DamageMath.RollDamage(combat.PanelAttack, KatanaRules.NormalDamageMultiplier);
            string normalDrops = string.Empty;
            bool normalOk = !combat.IsIaiReady && !combat.IaiBuffActive;
            float normalBusyMax = 0f;
            for (int i = 0; i < KatanaRules.NormalHitCount; i++)
            {
                int before = dummy.Health.Current;
                float t = Time.time;
                combat.TestLeftClick();
                while (combat.IsBusy && Time.time - t < 1.5f) yield return null;
                float busy = Time.time - t;
                normalBusyMax = Mathf.Max(normalBusyMax, busy);
                int drop = before - dummy.Health.Current;
                normalDrops += (i == 0 ? string.Empty : ",") + drop;
                normalOk &= drop == normalExpected && !combat.IsKatanaIaiActive;
                yield return new WaitForSeconds(0.08f);
            }
            KatanaExpect(normalOk, "太刀普攻应三次分开命中且每次恰好 70%");
            Debug.Log(string.Format("[KatanaTest] normal head=Katana panelAtk={0} hits=3 drops=[{1}] expectedEach={2} total={3} busy~{4:F3}s",
                combat.PanelAttack, normalDrops, normalExpected, 3 * normalExpected, normalBusyMax));
            yield return new WaitForSeconds(0.55f);   // 让 0.5s 连招窗口自然过期

            // ---------------- 2) 短按格挡：横刀表现0.3s、判定仍持续到0.4s；命中后1s内左键优先一闪 ----------------
            PlaceKatanaTester(rb, attackPos);
            combat.SetTestAim(dummyHome);
            combat.Health.Configure(20, true);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            float tGuard = Time.time;
            combat.TestKatanaGuardDown();
            bool guardStarted = combat.IsKatanaGuarding && view.IsGuardPose && combat.IsInvulnerable;
            float guardAngle = Mathf.DeltaAngle(view.transform.localEulerAngles.z, 90f);
            KatanaExpect(guardStarted && Mathf.Abs(guardAngle) < 0.2f, "短按格挡应横刀并有无敌帧");
            combat.TestKatanaGuardUp();   // 真实短按：按下后随即松开；0.3s收回表演，0.4s判定窗仍独立存在
            yield return null;
            Shot("32_katana_guard");
            yield return null;
            while (Time.time - tGuard < 0.34f) yield return null;
            if (view.IsGuardPose) yield return null;   // 等本帧PlayerCombat.Update执行Tick收回横刀；此时距按下约0.35s，仍<0.4s判定窗
            bool previewEndedButParryWindowAlive = !view.IsGuardPose && combat.IsInvulnerable;
            bool poseEndedDbg = !view.IsGuardPose, stanceDbg = combat.IsKatanaGuarding, invDbg = combat.IsInvulnerable, kinvDbg = combat.IsKatanaInvulnerable;
            float grinvDbg = combat.KatanaGuardInvulnRemaining;
            int hpBeforeParry = combat.Health.Current;
            float elapsedBeforeParry = Time.time - tGuard;
            combat.TakeHit(6f);
            bool perfectShort = combat.Health.Current == hpBeforeParry && combat.IsIaiReady
                && !combat.IsKatanaGuarding && !view.IsGuardPose;
            float readyAfterPerfect = combat.IaiReadyRemaining;
            KatanaExpect(previewEndedButParryWindowAlive && perfectShort && readyAfterPerfect > 0.9f,
                "短按格挡动画应在0.3s收起，0.4s判定窗内仍免伤并进入完美格挡");
            Debug.Log(string.Format("[KatanaTest] shortGuard poseAngle={0:F1} invulnerableAtStart={1} time={2:F3}s [poseEnded={3} stance={4} invuln={5} katanaInvuln={6} guardInvulnRemain={7:F3}s] parryStillActive={8} hp={9}->{10} perfect={11} iaiReady={12} counterRemain={13:F3}s",
                guardAngle, guardStarted, elapsedBeforeParry, poseEndedDbg, stanceDbg, invDbg, kinvDbg, grinvDbg, previewEndedButParryWindowAlive, hpBeforeParry, combat.Health.Current,
                perfectShort, combat.IsIaiReady, readyAfterPerfect));

            int hpTargetBeforeIai = dummy.Health.Current;
            int techBeforeIai = combat.Tech;
            Vector3 iaiStart = _player.transform.position;
            Vector2 iaiDir = ((Vector2)dummyHome - (Vector2)iaiStart).normalized;
            float tIai = Time.time;
            combat.TestLeftClick();
            bool iaiStarted = combat.IsKatanaIaiActive && combat.IsBusy && !combat.IsIaiReady;
            bool iaiShot = false, iaiMidChecked = false, iaiInvulnMid = false, iaiBlockedMid = false;
            float iaiMidSinceGuard = 0f;
            while (combat.IsKatanaIaiActive && Time.time - tIai < 1f)
            {
                yield return null;
                float e = Time.time - tIai;
                if (!iaiShot && e >= 0.07f)
                {
                    iaiShot = true;
                    Shot("33_katana_iai");
                }
                if (!iaiMidChecked && e >= 0.16f)
                {
                    iaiMidChecked = true;
                    // 此刻早已超过短按格挡最初的 0.5s 窗口，仍能挡伤只能是一闪自己的无敌帧。
                    iaiMidSinceGuard = Time.time - tGuard;
                    int hpMid = combat.Health.Current;
                    iaiInvulnMid = combat.IsKatanaInvulnerable;
                    combat.TakeHit(6f);
                    iaiBlockedMid = combat.Health.Current == hpMid;
                }
            }
            float iaiElapsed = Time.time - tIai;
            yield return null;
            float iaiMoved = Vector3.Distance(iaiStart, _player.transform.position);
            float iaiDodgeDistance = pc != null ? pc.dodgeSpeed * pc.dodgeDuration : 2.8f;
            float iaiDirDot = Vector3.Dot((_player.transform.position - iaiStart).normalized, (Vector3)iaiDir);
            int iaiDrop = hpTargetBeforeIai - dummy.Health.Current;
            int iaiExpected = DamageMath.RollDamage(combat.PanelAttack, KatanaRules.EffectiveIaiMultiplier(false));
            bool iaiConfirmed = iaiStarted && iaiMidChecked && iaiInvulnMid && iaiBlockedMid && iaiMidSinceGuard > 0.455f;
            bool iaiDone = !combat.IsKatanaIaiActive && !combat.IsBusy;
            float speed = iaiElapsed > 0.0001f ? iaiMoved / iaiElapsed : 0f;
            KatanaExpect(iaiConfirmed && iaiDone && iaiDrop == iaiExpected && Mathf.Abs(iaiMoved - iaiDodgeDistance) < 0.08f && iaiDirDot > 0.995f && combat.Tech == techBeforeIai,
                "完美格挡后左键应优先一闪：0.3s、全程无敌、一次闪避距离、朝鼠标、单次150%且不耗技力");
            Debug.Log(string.Format("[KatanaTest] iai(unbuffed) startedByLeftClick={0} active={1:F3}s moved={2:F3} expectedDodgeDist={3:F3} dirDot={4:F4} targetDrop={5} expected={6} tech={7}->{8} midInvulnAtSinceGuard={9:F3}s blocked={10} done={11}",
                iaiStarted, iaiElapsed, iaiMoved, iaiDodgeDistance, iaiDirDot, iaiDrop, iaiExpected,
                techBeforeIai, combat.Tech, iaiMidSinceGuard, iaiInvulnMid && iaiBlockedMid, iaiDone));
            yield return new WaitForSeconds(0.15f);

            // ---------------- 3) 长按招架：按住期间不是无敌；>0.5s 后松手开启完美窗口；窗口过期不再一闪 ----------------
            PlaceKatanaTester(rb, playerHome);
            combat.Health.Configure(20, true);
            yield return null;
            float tHold = Time.time;
            combat.TestKatanaGuardDown();
            while (Time.time - tHold < 0.58f) yield return null;
            bool stillStance = combat.IsKatanaGuarding && view.IsGuardPose;
            bool invulnWhileOnlyHolding = combat.IsKatanaInvulnerable;
            int normalBlocksBefore = combat.KatanaNormalBlockCount;
            int perfectGuardsBefore = combat.KatanaPerfectGuardCount;
            int dullSfxBefore = Sfx.Instance != null ? Sfx.Instance.GetPlayCount("guard_dull") : 0;
            int hpBeforeHeldHit = combat.Health.Current;
            combat.TakeHit(6f);
            int hpAfterHeldHit = combat.Health.Current;
            bool heldOrdinaryBlock = hpAfterHeldHit == hpBeforeHeldHit && !combat.IsIaiReady && combat.IsKatanaGuarding
                && combat.KatanaNormalBlockCount == normalBlocksBefore + 1
                && combat.KatanaPerfectGuardCount == perfectGuardsBefore
                && (Sfx.Instance == null || Sfx.Instance.GetPlayCount("guard_dull") == dullSfxBefore + 1);
            yield return new WaitForSeconds(0.32f);
            combat.TestKatanaGuardUp();
            bool releaseWindowOpen = combat.IsKatanaGuarding && combat.IsInvulnerable && !combat.IsIaiReady;
            int hpBeforeReleaseParry = combat.Health.Current;
            combat.TakeHit(6f);
            bool perfectOnRelease = combat.Health.Current == hpBeforeReleaseParry && combat.IsIaiReady && !combat.IsKatanaGuarding
                && combat.KatanaPerfectGuardCount == perfectGuardsBefore + 1;
            KatanaExpect(stillStance && !invulnWhileOnlyHolding && heldOrdinaryBlock && releaseWindowOpen && perfectOnRelease,
                "长按招架在完美窗口外应普通格挡（沉闷声、免伤、不给一闪）；松手后0.5s内才完美格挡（清脆声）");
            Debug.Log(string.Format("[KatanaTest] longHold poseAt0.58s={0} invulnWhileHolding={1} heldThenHit hp={2}->{3} ordinaryBlock={4} normalBlocks={5} | releaseWindow={6} perfectOnRelease={7} hpAfterPerfect={8} iaiReady={9} perfectGuards={10}",
                stillStance, invulnWhileOnlyHolding, hpBeforeHeldHit, hpAfterHeldHit, heldOrdinaryBlock,
                combat.KatanaNormalBlockCount,
                releaseWindowOpen, perfectOnRelease, combat.Health.Current, combat.IsIaiReady, combat.KatanaPerfectGuardCount));

            yield return new WaitForSeconds(1.05f);
            bool counterExpired = !combat.IsIaiReady && !combat.IsKatanaGuarding && !combat.IsBusy && !combat.IsInvulnerable;
            PlaceKatanaTester(rb, attackPos);
            combat.SetTestAim(dummyHome);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            int hpAfterExpired = dummy.Health.Current;
            combat.TestLeftClick();
            bool expiredFallsBackToNormal = !combat.IsKatanaIaiActive && combat.IsBusy;
            while (combat.IsBusy && Time.time - tHold < 5f) yield return null;
            int expiredDrop = hpAfterExpired - dummy.Health.Current;
            KatanaExpect(counterExpired && expiredFallsBackToNormal && expiredDrop == normalExpected,
                "完美格挡1秒后未按左键应过期，再点击只能普攻");
            Debug.Log(string.Format("[KatanaTest] counterWindow expired={0} nextLeftClick=normal:{1} drop={2} expected={3}",
                counterExpired, expiredFallsBackToNormal, expiredDrop, normalExpected));

            // ---------------- 4) 末部 E（无 Q）：按键瞬间不出刀光/不伤害，四次前伸才出四刀，每刀 90% ----------------
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            PlaceKatanaTester(rb, attackPos);
            combat.SetTestAim(dummyHome);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            int eExpectedPlain = DamageMath.RollDamage(combat.PanelAttack, KatanaRules.EBaseMultiplier);
            int eTechBefore = combat.Tech;
            int eHpBefore = dummy.Health.Current;
            Vector3 ePlayerStart = _player.transform.position;
            Vector3 weaponRest = view.transform.localPosition;
            float te = Time.time;
            combat.TestSkillE();
            bool eStarted = combat.IsKatanaESkillActive && combat.IsBusy;
            int eSlashOnPress = CountActiveKatanaSlashes();
            var firstEWave = GameObject.Find("KatanaSlash_0") != null ? GameObject.Find("KatanaSlash_0").GetComponent<KatanaEWaveProjectile>() : null;
            bool eStartsAtBladeHalfSize = firstEWave != null && Mathf.Abs(firstEWave.SizeFactor - 0.5f) < 0.02f
                && Vector2.Distance(firstEWave.CurrentCenter, firstEWave.StartCenter) < 0.001f;
            int eHpOnPress = dummy.Health.Current;
            int eTechOnPress = combat.Tech;
            bool[] eSeen = new bool[KatanaRules.EHitCount];
            int eShots = 0, eDropCount = 0, eMaxConcurrent = 0;
            int eLastHp = eHpOnPress;
            float eMaxWeaponOffset = 0f, eFirstFx = -1f, eLastFx = -1f;
            bool eEachOk = true;
            while (combat.IsKatanaESkillActive && Time.time - te < 2.5f)
            {
                yield return null;
                int hp = dummy.Health.Current;
                if (hp < eLastHp)
                {
                    int drop = eLastHp - hp;
                    eDropCount++;
                    eEachOk &= drop == eExpectedPlain;
                    eLastHp = hp;
                }
                eMaxWeaponOffset = Mathf.Max(eMaxWeaponOffset, Vector3.Distance(view.transform.localPosition, weaponRest));
                eMaxConcurrent = Mathf.Max(eMaxConcurrent, CountActiveKatanaSlashes());
                for (int i = 0; i < eSeen.Length; i++)
                {
                    if (eSeen[i] || GameObject.Find("KatanaSlash_" + i) == null) continue;
                    eSeen[i] = true;
                    if (eFirstFx < 0f) eFirstFx = Time.time - te;
                    eLastFx = Time.time - te;
                    if (eShots < eSeen.Length)
                    {
                        Shot("34_katana_e_" + (eShots + 1) + "_of_4");
                        eShots++;
                    }
                }
            }
            float eElapsed = Time.time - te;
            yield return null;
            float eMoved = Vector3.Distance(ePlayerStart, _player.transform.position);
            bool eSeenAll = eSeen[0] && eSeen[1] && eSeen[2] && eSeen[3];
            bool eLaunchOk = eSlashOnPress == 1 && eStartsAtBladeHalfSize && eHpOnPress == eHpBefore;
            bool eCostOk = eTechOnPress == eTechBefore - KatanaRules.ESkillCost;
            bool eWeaponPulsed = eMaxWeaponOffset > KatanaRules.EWeaponLunge * 0.72f && eMaxWeaponOffset <= KatanaRules.EWeaponLunge + 0.03f;
            bool eNoCharacterMove = eMoved < 0.002f;
            KatanaExpect(eStarted && eLaunchOk && eCostOk && eDropCount == KatanaRules.EHitCount && eEachOk
                && eSeenAll && eMaxConcurrent <= 1 && eFirstFx >= 0f && eWeaponPulsed && eNoCharacterMove
                && eElapsed >= 0.68f && eElapsed <= 0.95f && !combat.IsKatanaESkillActive && !combat.IsBusy,
                "E四连斩：刀尖半尺寸起飞、逐拍命中/成长/收回、倍率/节奏/技力消耗均正确");
            Debug.Log(string.Format("[KatanaTest] E(plain) started={0} cost={1}->{2} onPressFx={3} startsAtBladeHalfSize={4} onPressHpDrop={5} | 4 hits={6} eachDrop={7} expectedEach={8} seenFx=[{9},{10},{11},{12}] firstFx={13:F3}s lastFx={14:F3}s maxConcurrent={15} | duration={16:F3}s weaponMaxOffset={17:F3} expectedPulse={18:F2} characterMoved={19:F4}",
                eStarted, eTechBefore, eTechOnPress, eSlashOnPress, eStartsAtBladeHalfSize, eHpBefore - eHpOnPress,
                eDropCount, eEachOk ? eExpectedPlain : -1, eExpectedPlain,
                eSeen[0], eSeen[1], eSeen[2], eSeen[3], eFirstFx, eLastFx, eMaxConcurrent,
                eElapsed, eMaxWeaponOffset, KatanaRules.EWeaponLunge, eMoved));
            yield return new WaitForSeconds(0.1f);

            // ---------------- 5) 后部 Q：消耗10技力，10秒；一闪150%×1.5=225%，E每段90%×1.5=135% ----------------
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            bool buffBeforeQ = combat.IaiBuffActive;
            int techBeforeQ = combat.Tech;
            int katanaBuffSfxBefore = Sfx.Instance != null ? Sfx.Instance.GetPlayCount("buff_q") : 0;
            combat.TestSkillQ();
            int techAfterQ = combat.Tech;
            bool qBuffOn = combat.IaiBuffActive;
            float qRemain = combat.IaiBuffRemaining;
            float qIaiMult = combat.KatanaIaiMultiplier;
            float qEMult = combat.KatanaESlashMultiplier;
            KatanaExpect(!buffBeforeQ && qBuffOn && techAfterQ == techBeforeQ - KatanaRules.QSkillCost
                && qRemain > 9.75f && qRemain <= 10.001f   // float 减法可能比写入的10s多一个舍入末位
                && Mathf.Abs(qIaiMult - 2.25f) < 1e-4f && Mathf.Abs(qEMult - 1.35f) < 1e-4f
                && (Sfx.Instance == null || Sfx.Instance.GetPlayCount("buff_q") == katanaBuffSfxBefore + 1),
                "Q应消耗10技力、持续10秒，并使一闪从150%乘算至225%、E每段从90%乘算至135%");
            Debug.Log(string.Format("[KatanaTest] Q cost={0}->{1} buff={2} remain={3:F3}s iaiMult={4:F3} (additive would 2.000) ePerHitMult={5:F3} (additive would 1.400)",
                techBeforeQ, techAfterQ, qBuffOn, qRemain, qIaiMult, qEMult));

            // Q 不改变普攻：一次普攻仍应是 70%。
            PlaceKatanaTester(rb, attackPos);
            combat.SetTestAim(dummyHome);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            int qNormalHp = dummy.Health.Current;
            combat.TestLeftClick();
            while (combat.IsBusy && Time.time - tHold < 6f) yield return null;
            int qNormalDrop = qNormalHp - dummy.Health.Current;
            KatanaExpect(qNormalDrop == normalExpected, "Q增伤不应作用于普攻");
            Debug.Log("[KatanaTest] Q does not boost normal: drop=" + qNormalDrop + " expected=" + normalExpected);
            yield return new WaitForSeconds(0.08f);

            // Q 期间 E 四段都按一闪类吃 ×1.5：每段 135%。
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            combat.TestSkillQ();   // 重开一次，保证整段 E 都在 10 秒内
            bool qBeforeE = combat.IaiBuffActive && combat.IaiBuffRemaining > 9.7f;
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            int eBuffExpected = DamageMath.RollDamage(combat.PanelAttack, KatanaRules.EffectiveESlashMultiplier(true));
            int eBuffTechBefore = combat.Tech;
            int eBuffLastHp = dummy.Health.Current;
            int eBuffDrops = 0;
            bool eBuffEachOk = qBeforeE;
            float teb = Time.time;
            combat.TestSkillE();
            bool eBuffStarted = combat.IsKatanaESkillActive;
            int eBuffTechOnPress = combat.Tech;
            while (combat.IsKatanaESkillActive && Time.time - teb < 2.5f)
            {
                yield return null;
                int hp = dummy.Health.Current;
                if (hp < eBuffLastHp)
                {
                    int drop = eBuffLastHp - hp;
                    eBuffDrops++;
                    eBuffEachOk &= drop == eBuffExpected;
                    eBuffLastHp = hp;
                }
            }
            float eBuffElapsed = Time.time - teb;
            KatanaExpect(eBuffStarted && eBuffDrops == 4 && eBuffEachOk && combat.IaiBuffActive
                && eBuffTechOnPress == eBuffTechBefore - KatanaRules.ESkillCost
                && eBuffElapsed >= 0.68f && eBuffElapsed <= 0.95f,
                "Q期间E四段都应被视作一闪并吃到乘算增伤，四段仍是分开结算");
            Debug.Log(string.Format("[KatanaTest] E(with Q) buffActive={0} iaiClass=true perHitExpected={1} actualDrops={2} total={3} vs plainTotal={4} duration={5:F3}s cost={6}->{7}",
                qBeforeE, eBuffExpected, eBuffDrops == 4 && eBuffEachOk ? eBuffExpected.ToString() : "mismatch",
                eBuffDrops == 4 && eBuffEachOk ? (4 * eBuffExpected).ToString() : "mismatch",
                4 * eExpectedPlain, eBuffElapsed, eBuffTechBefore, eBuffTechOnPress));
            yield return new WaitForSeconds(0.1f);

            // Q 期间一闪：150% × 150% = 225%，与加算 200% 用实际伤害区分（5攻：11 vs 10）。
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            combat.TestSkillQ();   // 再刷满10秒，先完美格挡再左键一闪
            bool qBeforeIai = combat.IaiBuffActive && combat.IaiBuffRemaining > 9.65f;
            PlaceKatanaTester(rb, attackPos);
            combat.SetTestAim(dummyHome);
            combat.Health.Configure(20, true);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            combat.TestKatanaGuardDown();
            yield return null;
            int hpBeforeQGuard = combat.Health.Current;
            combat.TakeHit(6f);
            bool qPerfect = combat.Health.Current == hpBeforeQGuard && combat.IsIaiReady;
            int hpBeforeQIai = dummy.Health.Current;
            int techBeforeQIaiClick = combat.Tech;
            float tqi = Time.time;
            combat.TestLeftClick();
            bool qIaiStarted = combat.IsKatanaIaiActive;
            while (combat.IsKatanaIaiActive && Time.time - tqi < 1f) yield return null;
            float qIaiElapsed = Time.time - tqi;
            yield return null;
            int qIaiDrop = hpBeforeQIai - dummy.Health.Current;
            int qIaiExpected = DamageMath.RollDamage(combat.PanelAttack, KatanaRules.EffectiveIaiMultiplier(true));
            int additiveWouldBe = DamageMath.RollDamage(combat.PanelAttack, KatanaRules.IaiBaseMultiplier + 0.5f);
            bool qIaiRegenOnly = combat.Tech == Mathf.Min(combat.MaxTech, techBeforeQIaiClick + 1);   // 命中回1技力，不是额外消耗
            KatanaExpect(qBeforeIai && qPerfect && qIaiStarted && qIaiDrop == qIaiExpected && qIaiDrop != additiveWouldBe
                && qIaiRegenOnly && qIaiElapsed >= 0.28f && qIaiElapsed <= 0.38f,
                "Q期间一闪应按乘算225%结算（实际伤害须区别于加算200%）");
            Debug.Log(string.Format("[KatanaTest] Iai(with Q) buffActive={0} perfectGuard={1} started={2} targetDrop={3} multiplicativeExpected={4} additiveWouldBe={5} duration={6:F3}s techOnlyHitRegen={7} tech={8}->{9} finalMultiplier={10:F3}",
                qBeforeIai, qPerfect, qIaiStarted, qIaiDrop, qIaiExpected, additiveWouldBe, qIaiElapsed,
                qIaiRegenOnly, techBeforeQIaiClick, combat.Tech, KatanaRules.EffectiveIaiMultiplier(true)));
            yield return new WaitForSeconds(0.15f);

            // ---------------- 还原测试现场，后续原有 36 个冒烟流程不受影响 ----------------
            combat.Health.Configure(20, true);
            dummy.Health.Configure(dummy.Health.Max, true);
            dummy.transform.position = dummyHome;
            PlaceKatanaTester(rb, playerHome);
            _boot.SelectWeapon(WeaponType.KnightSword);
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
            yield return new WaitForSeconds(0.35f);
            Debug.Log("[KatanaTest] done failures=" + _katanaTestFailures);
        }
    }
}
