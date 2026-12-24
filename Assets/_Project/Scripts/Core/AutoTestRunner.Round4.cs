// AutoTestRunner.Round4.cs
// 第四轮验收：太刀E飞行剑气、玩家与小怪受击滤镜/击退弧线、Q主题光环与底部液态增益HUD/悬停说明。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Kitbash.Combat;
using Kitbash.Weapons;
using Kitbash.UI;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _round4Failures;

        private void Round4Expect(bool ok, string label)
        {
            if (ok) return;
            _round4Failures++;
            Debug.LogError("[Round4Test] FAIL " + label);
        }

        private static bool Round4ColorNear(Color a, Color b, float eps = 0.002f)
        {
            return Mathf.Abs(a.r - b.r) < eps && Mathf.Abs(a.g - b.g) < eps
                && Mathf.Abs(a.b - b.b) < eps && Mathf.Abs(a.a - b.a) < eps;
        }

        private void Round4Prepare(WeaponType type, CombatTarget dummy, Vector3 dummyHome, Vector3 attackPos)
        {
            var combat = _boot.Combat;
            _boot.SelectWeapon(type);
            var rb = _player.GetComponent<Rigidbody2D>();
            Round2Place(_player, rb, attackPos);
            _player.SetTestInput(Vector2.zero);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            combat.SetTestAim(dummyHome);
            combat.Health.Configure(combat.Health.Max, true);
            combat.TestClearWeaponBuffs();
            combat.RestoreState(combat.MaxTech, combat.HealCharges, combat.HealEnergy);
        }

        private IEnumerator RunRound4Checks(CombatTarget dummy)
        {
            _round4Failures = 0;
            var combat = _boot.Combat;
            var pc = _player.GetComponent<PlayerController>();
            var rb = _player.GetComponent<Rigidbody2D>();
            Vector3 playerHome = _player.transform.position;
            Vector3 dummyHome = dummy.transform.position;
            Vector3 attackPos = dummyHome + new Vector3(-1.8f, 0f, 0f);
            yield return Round3WaitIdle(combat);

            // ============================================================
            // A. 太刀E：从刀尖起飞、半尺寸→正常大小、飞到6单位末端；原节拍/次数/倍率保持不变
            // ============================================================
            Round4Prepare(WeaponType.Katana, dummy, dummyHome, attackPos);
            yield return null;
            combat.SetTestAim((Vector2)dummyHome + Vector2.right * 40f);   // 明确朝正右
            yield return null;
            var viewKatana = _player.transform.Find("Weapon").GetComponent<WeaponView>();
            Vector2 expectedBladeTip = viewKatana.RestBladeTipWorld(Vector2.right);
            int hpWave0 = dummy.Health.Current;
            float tw0 = Time.time;
            combat.TestSkillE();
            var wave0 = GameObject.Find("KatanaSlash_0") != null ? GameObject.Find("KatanaSlash_0").GetComponent<KatanaEWaveProjectile>() : null;
            bool waveObserved = wave0 != null;
            Vector2 launchRearEdge = wave0 != null
                ? wave0.StartCenter + wave0.Direction * (wave0.StartRadius * KatanaRules.EProjectileRearExtentFactor)
                : Vector2.zero;
            bool launch = wave0 != null && Mathf.Abs(wave0.SizeFactor - 0.5f) < 0.01f
                && Vector2.Distance(launchRearEdge, expectedBladeTip) < 0.01f;
            bool noPressDamage = dummy.Health.Current == hpWave0;
            float startRadius = wave0 != null ? wave0.CurrentRadius : 0f;
            float midFlight = -1f, midRadiusFactor = -1f, midMoved = -1f;
            float arrivalTime = -1f, arrivalRadius = -1f, arrivalScale = -1f, arrivalCenterErr = 99f, arrivalApexErr = 99f;
            float maxRadius = 0f, lastProj = -1f;
            bool monotonic = true;
            bool[] waveArrivalShot = new bool[KatanaRules.EHitCount];
            Vector2 actorOrigin = _player.transform.position;
            while (wave0 != null && Time.time - tw0 < 0.32f)
            {
                yield return null;
                for (int wi = 0; wi < KatanaRules.EHitCount; wi++)
                {
                    if (waveArrivalShot[wi]) continue;
                    var go = GameObject.Find("KatanaSlash_" + wi);
                    var pwi = go != null ? go.GetComponent<KatanaEWaveProjectile>() : null;
                    if (pwi == null || !pwi.HasArrived) continue;
                    waveArrivalShot[wi] = true;
                    Shot("46_katana_e_wave_" + (wi + 1) + "_normal_at_range6");
                }
                if (wave0 == null) break;
                float elapsed = wave0.Elapsed;
                maxRadius = Mathf.Max(maxRadius, wave0.CurrentRadius);
                float projected = Vector2.Dot(wave0.CurrentCenter - wave0.StartCenter, wave0.Direction);
                if (projected + 0.0001f < lastProj) monotonic = false;
                lastProj = projected;
                if (midFlight < 0f && wave0.FlightProgress >= 0.42f && wave0.FlightProgress <= 0.8f)
                {
                    midFlight = elapsed;
                    midRadiusFactor = wave0.SizeFactor;
                    midMoved = projected;
                }
                if (arrivalTime < 0f && wave0.HasArrived)
                {
                    arrivalTime = elapsed;
                    arrivalRadius = wave0.CurrentRadius;
                    arrivalScale = wave0.SizeFactor;
                    arrivalCenterErr = Vector2.Distance(wave0.CurrentCenter, wave0.EndCenter);
                    arrivalApexErr = Vector2.Distance(wave0.ApexWorld, actorOrigin + wave0.Direction * KatanaRules.ERadius);
                }
            }
            bool flightOk = waveObserved && launch && noPressDamage && monotonic && midFlight > 0f
                && midRadiusFactor > 0.5f && midRadiusFactor < 1f && midMoved > 0f
                && arrivalTime > 0f && Mathf.Abs(arrivalScale - 1f) < 0.005f && arrivalCenterErr < 0.005f && arrivalApexErr < 0.02f
                && arrivalTime < KatanaRules.EProjectileLifetime;
            Round4Expect(flightOk, "太刀E第一道剑气应从静止刀尖以1/2尺寸出发，飞行途中持续变大前移，到末端达到正常大小且外顶点正好到6单位");
            Debug.Log(string.Format("[Round4Test] A katanaWave startsAtBlade={0} startRadius={1:F3} halfSizeFactor={2:F3} noPressDamage={3} | mid t={4:F3}s moved={5:F3} size={6:F3} | arrival t={7:F3}s radius={8:F3} size={9:F3} centerErr={10:F4} apexToRange6Err={11:F4} monotonic={12} | maxRadius={13:F3}",
                launch, startRadius, startRadius / Mathf.Max(0.0001f, KatanaRules.EWaveFinalRadii[0]), noPressDamage,
                midFlight, midMoved, midRadiusFactor, arrivalTime, arrivalRadius, arrivalScale, arrivalCenterErr, arrivalApexErr, monotonic, maxRadius));
            // 等整套E按原节拍收完，验证四次逐拍命中与总时长仍为原来的约0.72s。
            while (combat.IsKatanaESkillActive && Time.time - tw0 < 2f)
            {
                yield return null;
                for (int wi = 0; wi < KatanaRules.EHitCount; wi++)
                {
                    if (waveArrivalShot[wi]) continue;
                    var go = GameObject.Find("KatanaSlash_" + wi);
                    var pwi = go != null ? go.GetComponent<KatanaEWaveProjectile>() : null;
                    if (pwi == null || !pwi.HasArrived) continue;
                    waveArrivalShot[wi] = true;
                    Shot("46_katana_e_wave_" + (wi + 1) + "_normal_at_range6");
                }
            }
            float waveSkillElapsed = Time.time - tw0;
            int waveDrops = hpWave0 - dummy.Health.Current;
            Round4Expect(waveDrops > 0 && waveSkillElapsed >= 0.68f && waveSkillElapsed <= 0.95f,
                "太刀E仍应在原0.72s节奏里完成四刀，刀刃突刺不移动角色");
            yield return Round3WaitIdle(combat);

            // ============================================================
            // B. 玩家受击：红.2→白.1→红.2，总.5s；敌人从右侧打来→向左10px并向上抛物线峰值5px/0.2s
            // ============================================================
            _boot.SelectWeapon(WeaponType.KnightSword);
            yield return Round3WaitIdle(combat);
            _player.transform.position = playerHome;
            rb.position = playerHome;
            rb.linearVelocity = Vector2.zero;
            _player.SetTestInput(Vector2.zero);
            combat.Health.Configure(combat.Health.Max, true);
            combat.TestClearWeaponBuffs();
            yield return new WaitForSeconds(0.15f);   // 让先前冲刺/技能残留无敌全部过期
            Vector2 p0 = _player.transform.position;
            int php0 = combat.Health.Current;
            Vector2 sourceRight = p0 + Vector2.right * 2f;
            float th = Time.time;
            combat.TakeHit(6f, sourceRight);
            bool pStarted = pc.IsHitKnocked && combat.IsInvulnerable && combat.IsHitFlashActive;
            Color pc0 = combat.CurrentHitFilter;
            bool pStartsRed = pc0.r > 1.5f && pc0.g < 0.5f;
            int hpAfterHit1 = combat.Health.Current;
            bool firstHitLanded = php0 - hpAfterHit1 == 6;
            float pFirstWhite = -1f, pSecondRed = -1f, pRestored = -1f, pKnockEnded = -1f;
            float pMaxBack = 0f, pMaxUp = 0f;
            bool sawPWhite = false, secondBlocked = false, wasPKnocked = true;
            Vector2 pBeforeThird = p0;
            while (Time.time - th < 0.525f)
            {
                yield return null;
                float e = Time.time - th;
                Color c = combat.CurrentHitFilter;
                Vector2 p = _player.transform.position;
                pMaxBack = Mathf.Max(pMaxBack, p0.x - p.x);
                pMaxUp = Mathf.Max(pMaxUp, p.y - p0.y);
                if (wasPKnocked && !pc.IsHitKnocked) { wasPKnocked = false; pKnockEnded = e; }
                if (!sawPWhite && c.g > 1.5f) { sawPWhite = true; pFirstWhite = e; }
                else if (sawPWhite && pSecondRed < 0f && c.r > 1.5f && c.g < 0.5f) { pSecondRed = e; }
                else if (pSecondRed >= 0f && pRestored < 0f && c.r > 0.95f && c.r < 1.2f && c.g > 0.95f && c.b > 0.95f) { pRestored = e; }
                if (!secondBlocked && e >= 0.23f)
                {
                    int hpBeforeSecond = combat.Health.Current;
                    combat.TakeHit(6f, sourceRight);
                    secondBlocked = combat.Health.Current == hpBeforeSecond;
                }
                pBeforeThird = p;
            }
            float pFinalBack = p0.x - pBeforeThird.x;
            float pFinalUp = pBeforeThird.y - p0.y;
            bool pSequenceOk = pStarted && pStartsRed && firstHitLanded
                && pFirstWhite >= 0.17f && pFirstWhite <= 0.27f
                && pSecondRed >= 0.27f && pSecondRed <= 0.37f
                && pRestored >= 0.47f && pRestored <= 0.60f;
            bool pArcOk = pMaxBack >= 0.29f && pMaxBack <= 0.32f && pFinalBack >= 0.29f && pFinalBack <= 0.33f
                && Mathf.Abs(pFinalUp) < 0.018f && pMaxUp >= 0.115f && pMaxUp <= 0.17f
                && pKnockEnded >= 0.17f && pKnockEnded <= 0.25f;
            Round4Expect(pSequenceOk && secondBlocked && pArcOk,
                "玩家受击应红0.2→白0.1→红0.2并全程无敌0.5s；从右受击向左10px并向上5px弧线/0.2s落地");
            Debug.Log(string.Format("[Round4Test] B playerHit startRed={0} hp{1}->{2}(-6 expected) phases red→white at {3:F3}s →red at {4:F3}s →restore at {5:F3}s | iFrame midHitBlockedAt0.23s={6} | knock ended≈{7:F3}s maxBack={8:F3}u ({9:F1}px) maxUp={10:F3}u ({11:F1}px) landedBack={12:F3}u landedUp={13:F4}u",
                pStartsRed, php0, hpAfterHit1, pFirstWhite, pSecondRed, pRestored, secondBlocked, pKnockEnded,
                pMaxBack, pMaxBack * PixelArt.PPU, pMaxUp, pMaxUp * PixelArt.PPU, pFinalBack, pFinalUp));
            // i-frame超过0.5s后确实结束：再受击应重新扣血并再次从红色开始。
            int hpBeforeThird = combat.Health.Current;
            combat.TakeHit(6f, sourceRight);
            bool thirdLanded = combat.Health.Current < hpBeforeThird && pc.IsHitKnocked;
            Round4Expect(thirdLanded, "玩家受击无敌应从受击开始算0.5s；超过后再次受击应正常结算");
            yield return new WaitForSeconds(0.58f);
            combat.Health.Configure(combat.Health.Max, true);
            _player.transform.position = playerHome;
            rb.position = playerHome;
            rb.linearVelocity = Vector2.zero;
            yield return null;

            // ============================================================
            // C. 小怪类可受击目标：同样红白红0.5s + 远离攻击者的10px/5px弧线0.2s
            // ============================================================
            Round4Prepare(WeaponType.KnightSword, dummy, dummyHome, attackPos);
            yield return null;
            Vector2 d0 = dummy.transform.position;
            int dhp0 = dummy.Health.Current;
            float td = Time.time;
            combat.HitTargetDirect(dummy, 0.7f, false);
            Color dc0 = dummy.Renderer.color;
            bool dStarted = dummy.IsFlashing && dummy.IsKnockbackActive && dc0.r > 1.5f && dc0.g < 0.5f;
            float dFirstWhite = -1f, dSecondRed = -1f, dRestored = -1f, dKnockEnd = -1f;
            float dMaxX = 0f, dMaxY = 0f;
            bool sawDWhite = false, wasDKnock = true;
            while (Time.time - td < 0.58f)
            {
                yield return null;
                float e = Time.time - td;
                Color c = dummy.Renderer.color;
                Vector2 p = dummy.transform.position;
                dMaxX = Mathf.Max(dMaxX, p.x - d0.x);
                dMaxY = Mathf.Max(dMaxY, p.y - d0.y);
                if (wasDKnock && !dummy.IsKnockbackActive) { wasDKnock = false; dKnockEnd = e; }
                if (!sawDWhite && c.g > 1.5f) { sawDWhite = true; dFirstWhite = e; }
                else if (sawDWhite && dSecondRed < 0f && c.r > 1.5f && c.g < 0.5f) { dSecondRed = e; }
                else if (dSecondRed >= 0f && dRestored < 0f && c.r > 0.95f && c.r < 1.2f && c.g > 0.95f && c.b > 0.95f) { dRestored = e; }
            }
            Vector2 dFinal = (Vector2)dummy.transform.position - d0;
            bool dOk = dStarted && dFirstWhite >= 0.17f && dFirstWhite <= 0.27f && dSecondRed >= 0.27f && dSecondRed <= 0.37f
                && dRestored >= 0.47f && dRestored <= 0.61f
                && dMaxX >= 0.29f && dMaxX <= 0.32f && Mathf.Abs(dFinal.x - 0.3125f) < 0.02f
                && Mathf.Abs(dFinal.y) < 0.018f && dMaxY >= 0.115f && dMaxY <= 0.17f
                && dKnockEnd >= 0.17f && dKnockEnd <= 0.25f && dummy.Health.Current < dhp0;
            Round4Expect(dOk, "小怪类目标受击应红0.2→白0.1→红0.2/0.5s，沿受击方向被击退10px并向上5px弧线/0.2s落地");
            Debug.Log(string.Format("[Round4Test] C enemyHit redStart={0} whiteAt={1:F3}s redAgainAt={2:F3}s restoredAt={3:F3}s | knock ended≈{4:F3}s maxBack={5:F3}u ({6:F1}px) maxUp={7:F3}u ({8:F1}px) landedDelta=({9:F3},{10:F4}) hp{11}->{12}",
                dStarted, dFirstWhite, dSecondRed, dRestored, dKnockEnd, dMaxX, dMaxX * PixelArt.PPU, dMaxY, dMaxY * PixelArt.PPU,
                dFinal.x, dFinal.y, dhp0, dummy.Health.Current));
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            Round2Place(_player, rb, attackPos);

            // ============================================================
            // D. 四把Q：高对比半透明主题色光环×1.3；底部16px居中图标、液面下沉、悬停自适应说明
            // ============================================================
            WeaponType[] order = { WeaponType.KnightSword, WeaponType.Spear, WeaponType.Axe, WeaponType.Katana };
            var buff = _boot.Hud.QBuffHud;
            bool allQHudOk = buff != null;
            for (int qi = 0; qi < order.Length && buff != null; qi++)
            {
                WeaponType type = order[qi];
                Round4Prepare(type, dummy, dummyHome, attackPos);
                yield return null;
                yield return null;
                // 清掉上一把Q正在淡出的旧光环（它已alpha=0，等待帧末销毁），确保验收找到的是本次释放新生成的光环。
                foreach (var oldSr in GameObject.FindObjectsOfType<SpriteRenderer>())
                    if (oldSr != null && oldSr.gameObject.name == "Ring") Destroy(oldSr.gameObject);
                yield return null;
                bool hiddenBefore = buff.ActiveCount == 0 && !buff.IsIconVisible(type);
                int tech0 = combat.Tech;
                Color ringColor = WeaponTheme.QRingColor(type);
                combat.TestSkillQ();
                bool spent = combat.Tech == tech0 - PlayerCombat.QSkillCost;
                var ringObj = GameObject.Find("Ring");
                var ringSr = ringObj != null ? ringObj.GetComponent<SpriteRenderer>() : null;
                bool ringOk = ringSr != null && Round4ColorNear(ringSr.color, ringColor) && ringSr.color.a > 0.5f && ringSr.color.a < 0.8f
                    && Mathf.Abs(ringObj.transform.localScale.x - 1.3f) < 0.001f;
                float ringScale = ringSr != null ? ringObj.transform.localScale.x : 0f;
                Color measuredRing = ringSr != null ? ringSr.color : Color.clear;
                yield return null;
                yield return new WaitForEndOfFrame();
                yield return null;
                float rem0 = type == WeaponType.Katana ? combat.IaiBuffRemaining : (type == WeaponType.KnightSword ? combat.KnightQRemaining : type == WeaponType.Spear ? combat.SpearQRemaining : combat.AxeQRemaining);
                var icon = buff.IconRect(type);
                var liquid = buff.LiquidRect(type);
                var white = buff.WhiteIcon(type);
                Color theme = WeaponTheme.QColor(type);
                Color fill0 = buff.FillColor(type);
                float ratio0 = buff.FillAmount(type);
                bool iconOk = buff.ActiveCount == 1 && buff.IsIconVisible(type) && icon != null && white != null && liquid != null
                    && Mathf.Abs(icon.anchoredPosition.x) < 0.01f && Mathf.Abs(icon.anchoredPosition.y - 16f) < 0.01f
                    && Mathf.Abs(icon.sizeDelta.x - 16f) < 0.01f && Mathf.Abs(icon.sizeDelta.y - 16f) < 0.01f
                    && Round4ColorNear(fill0, theme, 0.01f) && white.texture != null && white.color == Color.white
                    && liquid.GetSiblingIndex() < white.transform.GetSiblingIndex()
                    && Mathf.Abs(ratio0 - rem0 / 10f) < 0.025f && ratio0 > 0.95f && ratio0 <= 1.001f
                    && Mathf.Abs(liquid.sizeDelta.y - 16f * ratio0) < 0.05f && Mathf.Abs(liquid.anchoredPosition.y) < 0.01f;
                Shot("44_q_aura_icon_" + type);
                yield return null;
                yield return new WaitForSeconds(0.30f);
                float ratio1 = buff.FillAmount(type);
                float rem1 = type == WeaponType.Katana ? combat.IaiBuffRemaining : (type == WeaponType.KnightSword ? combat.KnightQRemaining : type == WeaponType.Spear ? combat.SpearQRemaining : combat.AxeQRemaining);
                bool descends = ratio1 < ratio0 - 0.015f && ratio1 > 0.85f && Mathf.Abs(ratio1 - rem1 / 10f) < 0.03f
                    && Mathf.Abs(liquid.sizeDelta.y - 16f * ratio1) < 0.07f;

                Vector2 pointer = new Vector2(UIRoot.DesignWidth * 0.5f, UIRoot.DesignHeight - 24f); // 单图标中心
                buff.TestHover(type, pointer);
                yield return null;
                var tipRt = buff.TooltipRectTransform;
                float tipW = tipRt != null ? tipRt.sizeDelta.x : 0f, tipH = tipRt != null ? tipRt.sizeDelta.y : 0f;
                float tipLeft = tipRt != null ? tipRt.anchoredPosition.x : -1f, tipTop = tipRt != null ? -tipRt.anchoredPosition.y : -1f;
                float expectedTop = Mathf.Max(6f, Mathf.Min(pointer.y, 360f - tipH - 6f));
                string content = buff.TooltipContent;
                string[] lines = content.Split('\n');
                string descriptionFlat = lines.Length > 1 ? string.Join("", lines, 1, lines.Length - 1) : string.Empty;
                bool tooltipText = buff.TooltipVisible && lines.Length > 1 && lines[0] == WeaponText.Weapon(type) + "·Q"
                    && descriptionFlat == WeaponText.PartSkill(type, PartSlot.Rear);
                bool tooltipBounds = tipRt != null && Mathf.Abs(tipLeft - (pointer.x + 12f)) < 0.05f
                    && Mathf.Abs(tipTop - expectedTop) < 0.05f && tipTop < pointer.y
                    && tipTop >= 5.99f && tipTop + tipH <= 354.02f && tipLeft + tipW <= 634.02f && tipLeft >= 5.99f;
                if (type == WeaponType.Axe)
                {
                    Shot("45_q_buff_tooltip_axe");
                    yield return null;
                }
                Round4Expect(hiddenBefore && spent && iconOk && ringOk && descends && tooltipText && tooltipBounds,
                    "Q=" + type + " 主题光环应×1.3半透明高饱和；图标底部居中出现且主题色液面下降；悬停说明与Q文本一致且不上/右/下出画");
                Debug.Log(string.Format("[Round4Test] D {0}: hiddenBefore={1} spent={2} iconVisible={3} pos=({4:F1},{5:F1}) size={6:F1} themeColor=({7:F2},{8:F2},{9:F2}) fill {10:F3}->{11:F3} liquidH {12:F2}->{13:F2} whiteAboveLiquid={14} | ringScale={15:F2} ringColor=({16:F2},{17:F2},{18:F2},a={19:F2}) | tooltip lines={20} rect=({21:F1},{22:F1},{23:F1}x{24:F1}) pointer=({25:F1},{26:F1}) raisedBy={27:F1}px textMatchesQ={28} boundsOk={29}",
                    type, hiddenBefore, spent, buff.IsIconVisible(type), icon.anchoredPosition.x, icon.anchoredPosition.y, icon.sizeDelta.x,
                    theme.r, theme.g, theme.b, ratio0, ratio1, 16f * ratio0, 16f * ratio1, liquid.GetSiblingIndex() < white.transform.GetSiblingIndex(),
                    ringScale, measuredRing.r, measuredRing.g, measuredRing.b, measuredRing.a,
                    lines.Length, tipLeft, tipTop, tipW, tipH, pointer.x, pointer.y, pointer.y - tipTop, tooltipText, tooltipBounds));
                allQHudOk &= hiddenBefore && spent && iconOk && ringOk && descends && tooltipText && tooltipBounds;
                buff.TestExitHover();
                combat.TestClearWeaponBuffs();
                yield return null;
                bool hiddenAfter = !buff.IsIconVisible(type) && !buff.TooltipVisible && buff.ActiveCount == 0 && buff.FillAmount(type) == 0f;
                Round4Expect(hiddenAfter, "Q增益到期/清除后对应图标与说明应消失，液面归零");
                allQHudOk &= hiddenAfter;
                Debug.Log(string.Format("[Round4Test] D {0}: afterExpire iconHidden={1} tooltipHidden={2} fill={3:F3}", type, !buff.IsIconVisible(type), !buff.TooltipVisible, buff.FillAmount(type)));
            }
            Round4Expect(allQHudOk, "四把Q主题呈现、液态时间提示与悬停文本框应全部通过");

            // ============================================================
            // E. 长枪蓄力重击：0.3s起蓄，1/2/3/4连戳随蓄力递增；原地、每条V气浪朝指针并在枪尖前16px（存活期间跟随枪尖）
            // ============================================================
            float[] holdSeconds = { 0.36f, 0.78f, 1.18f, 1.55f };
            int[] expectThrusts = { 1, 2, 3, 4 };
            var viewSpear = _player.transform.Find("Weapon").GetComponent<WeaponView>();
            bool allSpearCharges = true;
            for (int sc = 0; sc < holdSeconds.Length; sc++)
            {
                Round4Prepare(WeaponType.Spear, dummy, dummyHome, attackPos);
                Vector2 aimRight = (Vector2)attackPos + Vector2.right * 40f;
                combat.SetTestAim(aimRight);
                Vector2 nearTarget = (Vector2)attackPos + Vector2.right * 1.05f;
                dummy.transform.position = nearTarget;
                dummy.Health.Configure(dummy.Health.Max, true);
                yield return null;
                yield return null;
                int hp0 = dummy.Health.Current;
                int sfxThrust0 = Round2SfxCount("spear_thrust");
                float tPress = Time.time;
                bool chargeBegan = combat.TestBeginHeavyCharge() && combat.IsCharging;
                while (Time.time - tPress < holdSeconds[sc]) yield return null;
                float releaseAt = Time.time;
                float heldActual = releaseAt - tPress;
                float ratioActual = (heldActual - PlayerCombat.ChargeStartTime) / PlayerCombat.ChargeFullSpan;
                int expectedCount = SpearRules.ThrustCountForCharge(ratioActual);
                bool released = combat.TestReleaseHeavyCharge();
                bool heavyStarted = released && combat.IsHeavyAttacking && combat.LastChargedHeavyThrustCount > 0;
                int trackedCount = combat.LastChargedHeavyThrustCount;
                Vector2 playerAtRelease = _player.transform.position;
                Vector2 restTipSpear = viewSpear.RestBladeTipWorld(Vector2.right);
                float maxPlayerDrift = 0f;
                int effectsSeen = 0, lastEffectId = 0;
                var waves = new List<SpearAirWaveInfo>();
                bool shotTaken = false;
                while (combat.IsHeavyAttacking && Time.time - releaseAt < 1.6f)
                {
                    yield return null;
                    maxPlayerDrift = Mathf.Max(maxPlayerDrift, Vector2.Distance(_player.transform.position, playerAtRelease));
                    var vgo = GameObject.Find("SpearAirWave");
                    int vid = vgo != null ? vgo.GetInstanceID() : 0;
                    if (vid != 0 && vid != lastEffectId)
                    {
                        var info = vgo.GetComponent<SpearAirWaveInfo>();
                        if (info != null) { effectsSeen++; waves.Add(info); }
                        if (sc == 3 && effectsSeen == 4 && !shotTaken)
                        {
                            shotTaken = true;
                            Shot("47_spear_heavy_fourth_v_wave");
                            yield return null;
                        }
                    }
                    lastEffectId = vid;
                }
                float activeElapsed = Time.time - releaseAt;
                bool recoveringAfter = combat.IsHeavyRecovering && combat.HeavyRecoveryRemaining > 0.18f;
                while (combat.IsBusy && Time.time - releaseAt < 2.5f) yield return null;
                float cycleElapsed = Time.time - releaseAt;
                int drop = hp0 - dummy.Health.Current;
                int perThrust = DamageMath.RollDamage(combat.PanelAttack, SpearRules.HeavyPerThrustMultiplier);
                int spearSfxDelta = Round2SfxCount("spear_thrust") - sfxThrust0;
                bool directionOk = waves.Count == effectsSeen;
                for (int i = 0; i < waves.Count; i++)
                {
                    var w = waves[i];
                    directionOk &= Vector2.Dot(w.Direction, Vector2.right) > 0.9999f
                        && Mathf.Abs(w.GapPixels - SpearRules.AirWaveGapPixels) < 0.02f
                        && w.SpearTipWorld.x > restTipSpear.x + 0.85f
                        && Mathf.Abs(w.SpearTipWorld.y - restTipSpear.y) < 0.01f
                        && Mathf.Abs(w.AnchorWorld.y - restTipSpear.y) < 0.01f;
                }
                bool ok = chargeBegan && heavyStarted && trackedCount == expectThrusts[sc] && expectedCount == expectThrusts[sc]
                    && effectsSeen == expectThrusts[sc] && directionOk && spearSfxDelta == expectThrusts[sc]
                    && drop == perThrust * expectThrusts[sc] && maxPlayerDrift < 0.001f
                    && Mathf.Abs(activeElapsed - expectThrusts[sc] * SpearRules.HeavyThrustBeat) < 0.065f
                    && recoveringAfter && Mathf.Abs(cycleElapsed - (expectThrusts[sc] * SpearRules.HeavyThrustBeat + 0.3f)) < 0.07f;
                allSpearCharges &= ok;
                Round4Expect(ok, "长枪蓄力重击" + expectThrusts[sc] + "连戳：原地/次数/V气浪/定向/每枪60%/节奏与独立后摇应正确");
                Debug.Log(string.Format("[Round4Test] E spearCharge{0}: held={1:F3}s ratio={2:F3}→thrusts={3} expected={4} | Vwaves={5} gap16px={6} aimRight={7} sfxThrust+{8} | damage={9} expected {10}x{11} | active={12:F3}s expected~{13:F3}s recoveryAfterActive={14} totalCycle={15:F3}s | playerDrift={16:F5}u",
                    expectThrusts[sc], heldActual, ratioActual, trackedCount, expectedCount, effectsSeen, directionOk, directionOk,
                    spearSfxDelta, drop, expectThrusts[sc], perThrust, activeElapsed, expectThrusts[sc] * SpearRules.HeavyThrustBeat,
                    recoveringAfter, cycleElapsed, maxPlayerDrift));
            }
            Round4Expect(allSpearCharges, "长枪蓄力重击应随蓄力时长从1连续增加到4连戳，四档全部通过");

            // 右键不到0.3s的快速点按重击同样是长枪新模组：原地一记直线点戳 + 一份枪尖V气浪。
            Round4Prepare(WeaponType.Spear, dummy, dummyHome, attackPos);
            combat.SetTestAim((Vector2)attackPos + Vector2.right * 40f);
            dummy.transform.position = (Vector2)attackPos + Vector2.right * 1.05f;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            yield return null;
            int hpTap0 = dummy.Health.Current;
            int sfxTap0 = Round2SfxCount("spear_thrust");
            Vector2 tapPlayerStart = _player.transform.position;
            float ttap = Time.time;
            combat.TestHeavyTap();
            bool tapStarted = combat.IsHeavyAttacking;
            int tapWaves = 0, tapLastId = 0;
            bool tapGapDir = true;
            float tapDrift = 0f;
            while (combat.IsHeavyAttacking && Time.time - ttap < 1f)
            {
                yield return null;
                tapDrift = Mathf.Max(tapDrift, Vector2.Distance(_player.transform.position, tapPlayerStart));
                var vgo = GameObject.Find("SpearAirWave");
                int vid = vgo != null ? vgo.GetInstanceID() : 0;
                if (vid != 0 && vid != tapLastId)
                {
                    var info = vgo.GetComponent<SpearAirWaveInfo>();
                    if (info != null)
                    {
                        tapWaves++;
                        tapGapDir &= Mathf.Abs(info.GapPixels - SpearRules.AirWaveGapPixels) < 0.02f && Vector2.Dot(info.Direction, Vector2.right) > 0.9999f;
                    }
                }
                tapLastId = vid;
            }
            float tapActive = Time.time - ttap;
            bool tapRecovering = combat.IsHeavyRecovering;
            int tapDrop = hpTap0 - dummy.Health.Current;
            int tapExpected = DamageMath.RollDamage(combat.PanelAttack, SpearRules.HeavyPerThrustMultiplier);
            int tapSfxDelta = Round2SfxCount("spear_thrust") - sfxTap0;
            bool tapOk = tapStarted && tapWaves == 1 && tapGapDir && tapDrop == tapExpected && tapSfxDelta == 1
                && tapDrift < 0.001f && tapActive >= 0.17f && tapActive <= 0.24f && tapRecovering;
            Round4Expect(tapOk, "长枪右键快速点按重击也应为一记原地直线点戳，并在枪尖前16px生成V气浪");
            Debug.Log(string.Format("[Round4Test] E spearQuickTap: active={0} Vwaves={1} gap16pxAndDirection={2} sfxThrust+{3} damage={4} expected={5} playerDrift={6:F5}u duration={7:F3}s recoveringAfter={8}",
                tapStarted, tapWaves, tapGapDir, tapSfxDelta, tapDrop, tapExpected, tapDrift, tapActive, tapRecovering));
            yield return Round3WaitIdle(combat);

            // 普攻前两段也是直线戳刺：每一枪同样在枪尖前16px生成V气浪，不是旧黄色细条。
            Round4Prepare(WeaponType.Spear, dummy, dummyHome, attackPos);
            combat.SetTestAim((Vector2)attackPos + Vector2.right * 40f);
            dummy.transform.position = (Vector2)attackPos + Vector2.right * 1.05f;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            yield return null;
            float tn = Time.time;
            combat.TestNormalAttack();
            int normalWaves = 0, normLastId = 0;
            bool normalGapOk = true;
            while (combat.IsNormalAttacking && Time.time - tn < 1f)
            {
                yield return null;
                var vgo = GameObject.Find("SpearAirWave");
                int vid = vgo != null ? vgo.GetInstanceID() : 0;
                if (vid != 0 && vid != normLastId)
                {
                    var info = vgo.GetComponent<SpearAirWaveInfo>();
                    if (info != null)
                    {
                        normalWaves++;
                        normalGapOk &= Mathf.Abs(info.GapPixels - SpearRules.AirWaveGapPixels) < 0.02f && Vector2.Dot(info.Direction, Vector2.right) > 0.9999f;
                    }
                }
                normLastId = vid;
            }
            Round4Expect(normalWaves == 1 && normalGapOk, "长枪普攻戳刺应在枪尖前方16px生成朝鼠标的V形气浪");
            Debug.Log(string.Format("[Round4Test] E spearNormalThrust: Vwaves={0} gap16pxAndDirection={1}", normalWaves, normalGapOk));
            yield return Round3WaitIdle(combat);

            // 圣枪形态冲刺攻击：同样只生成新的枪尖V气浪，旧的黄色细长Wave不再出现。
            Round4Prepare(WeaponType.Spear, dummy, dummyHome, attackPos);
            combat.SetTestAim((Vector2)attackPos + Vector2.right * 40f);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            yield return null;
            yield return null;
            combat.TestSkillE();
            bool holyOn = combat.HolyStance;
            float thd = Time.time;
            int dashWaves = 0, dashLastId = 0;
            bool dashGapOk = true, oldYellowWaveSeen = false;
            combat.TestNormalAttack();
            while (combat.IsNormalAttacking && Time.time - thd < 1f)
            {
                yield return null;
                if (GameObject.Find("Wave") != null) oldYellowWaveSeen = true;
                var vgo = GameObject.Find("SpearAirWave");
                int vid = vgo != null ? vgo.GetInstanceID() : 0;
                if (vid != 0 && vid != dashLastId)
                {
                    var info = vgo.GetComponent<SpearAirWaveInfo>();
                    if (info != null)
                    {
                        dashWaves++;
                        dashGapOk &= Mathf.Abs(info.GapPixels - SpearRules.AirWaveGapPixels) < 0.02f && Vector2.Dot(info.Direction, Vector2.right) > 0.9999f;
                    }
                }
                dashLastId = vid;
            }
            Round4Expect(holyOn && dashWaves == 1 && dashGapOk && !oldYellowWaveSeen,
                "圣枪形态冲刺攻击应替换为枪尖前16px的V形气浪，不再出现旧黄色细长条");
            Debug.Log(string.Format("[Round4Test] E holyDashThrust: holyStance={0} Vwaves={1} gap16pxAndDirection={2} oldYellowWaveSeen={3}", holyOn, dashWaves, dashGapOk, oldYellowWaveSeen));
            yield return Round3WaitIdle(combat);

            // 还原现场，后续掉落/Boss原流程不受影响
            Round4Prepare(WeaponType.KnightSword, dummy, dummyHome, attackPos);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            Round2Place(_player, rb, playerHome);
            rb.linearVelocity = Vector2.zero;
            _player.SetTestInput(Vector2.zero);
            yield return new WaitForSeconds(0.35f);
            Debug.Log("[Round4Test] done failures=" + _round4Failures);
        }
    }
}
