// WeaponView.cs
// 作用：四段武器的装配与攻击反馈——以“末”部件中心为旋转圆心，整把武器跟随鼠标；挥砍时扫过扇形，突刺时前后位移。
// 技巧：WeaponView 本身是旋转轴（放在角色手部），末部件放在局部原点，其余部件沿 +Y 依次排开；
//       挥砍用角度插值，突刺用正弦位移，动画结束后回到“指向鼠标”的静止姿态。
using UnityEngine;

namespace Kitbash.Weapons
{
    /// <summary>手持武器表现。</summary>
    public class WeaponView : MonoBehaviour
    {
        private readonly SpriteRenderer[] _parts = new SpriteRenderer[4];
        /// <summary>
        /// 四段的间距（反馈 #4）：部件是 16×16 = 0.5 单位，正好相切时旋转会因为亚像素而开出 1px 缝，
        /// 所以每段收 1 像素（1/32）让它轻微重叠，缝就看不出来了。
        /// </summary>
        private const float PartSpacing = 15f / 32f;
        private readonly float[] _offsets = { PartSpacing * 3f, PartSpacing * 2f, PartSpacing, 0f }; // 首/中/后/末，末在原点
        /// <summary>16×16 贴图在 PPU=32 下的边长。</summary>
        private const float PartSize = 0.5f;
        /// <summary>从握持轴（末件中心）到刀尖的本地长度，用于让刀的判定位与刀光跟着刀尖。</summary>
        public const float BladeLength = PartSpacing * 3f + PartSize * 0.5f;
        private WeaponRuntime _weapon;
        private int _lastVersion = -1;

        private Vector2 _aim = Vector2.up;
        private float _swingTime = -1f;
        private float _swingDuration = 0.16f;
        private float _swingStartAngle;
        private float _swingArc;

        private bool _thrusting;
        private float _thrustTime;
        private float _thrustDuration;
        private float _thrustDistance;
        private Vector2 _thrustDir;
        private Vector3 _basePosition;
        private bool _guardPose;
        private float _guardTwitchTime = -1f;
        private const float GuardTwitchDuration = 0.12f;

        /// <summary>刀尖世界坐标（只读）：按当前武器朝向与前后位移换算。</summary>
        public Vector3 BladeTipWorld => transform.position + transform.up * BladeLength;
        /// <summary>按指定方向计算当前刀/枪尖世界坐标（包含此刻前伸位移，不依赖可能尚未转到位的局部旋转）。</summary>
        public Vector3 BladeTipWorldAlong(Vector2 direction)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : _aim;
            return transform.position + (Vector3)(dir * BladeLength);
        }
        /// <summary>武器挂点（旋转轴=末件中心）在“未突刺/未挥动”时的静止世界坐标（长枪矩形判定的起点基准）。</summary>
        public Vector3 RestPivotWorld => transform.parent != null
            ? transform.parent.TransformPoint(_basePosition)
            : transform.position - (transform.localPosition - _basePosition);
        /// <summary>武器处于静止挂点（没在前后突刺位移）时，沿给定瞄准方向的刀尖世界坐标；太刀E剑气由此出发。</summary>
        public Vector3 RestBladeTipWorld(Vector2 direction)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : _aim;
            Vector3 restPivot = transform.parent != null ? transform.parent.TransformPoint(_basePosition) : transform.position - (_guardPose ? Vector3.zero : transform.localPosition - _basePosition);
            return restPivot + (Vector3)(dir * BladeLength);
        }

        /// <summary>是否正横刀格挡/招架（自动化与表现检查用）。</summary>
        public bool IsGuardPose => _guardPose;
        /// <summary>右键每按一次抖刀计数；没后摇，可无限叠按。</summary>
        public int GuardTwitchCount { get; private set; }
        /// <summary>当前抖刀姿态的瞬时角偏移（度），静态格挡时为0。</summary>
        public float GuardTwitchOffsetDegrees { get; private set; }

        public void Build()
        {
            _basePosition = transform.localPosition;
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Part_" + (PartSlot)i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, _offsets[i], 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 11;
                _parts[i] = sr;
            }
        }

        public void SetWeapon(WeaponRuntime weapon)
        {
            _weapon = weapon;
            Refresh();
        }

        public void Refresh()
        {
            if (_weapon == null) return;
            _lastVersion = _weapon.Version;
            for (int i = 0; i < 4; i++)
            {
                var part = _weapon.Parts[i];
                _parts[i].sprite = part == null ? null : WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 16);
            }
        }

        /// <summary>
        /// 太刀中部格挡/招架：把整把刀横置在角色面前，暂停瞄准旋转、挥砍与突刺。
        /// 解除后下一帧恢复为指向鼠标的常态；刀四段的贴图完全沿用原来的 16×16 部件，不换图。
        /// </summary>
        public void SetGuardPose(bool active)
        {
            if (_guardPose == active) return;
            _guardPose = active;
            _swingTime = -1f;
            _thrusting = false;
            _guardTwitchTime = -1f;
            GuardTwitchOffsetDegrees = 0f;
            transform.localPosition = _basePosition;
            if (active) transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        /// <summary>取消当前普攻挥扫/重击蓄势等普通动作表现，不改格挡姿态；供普攻↔重击互相取消时立刻收刀。</summary>
        public void CancelMotion()
        {
            _swingTime = -1f;
            _thrusting = false;
            if (!_guardPose) transform.localPosition = _basePosition;
        }

        /// <summary>太刀右键“抖刀”：每次按下重新触发一次短促的横刀抖动，没有冷却/后摇。</summary>
        public void PlayGuardTwitch()
        {
            if (!_guardPose) return;
            GuardTwitchCount++;
            _guardTwitchTime = 0f;
        }

        /// <summary>每帧由 PlayerCombat 传入鼠标方向。</summary>
        public void SetAim(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f) _aim = direction.normalized;
        }

        /// <summary>
        /// 挥砍：以瞄准方向为扇形中线，扫过 arcDeg 度（正数逆时针、负数顺时针）。
        /// 第九轮反馈 #1：以前是从瞄准方向单向扫到一侧，和居中的扇形特效对不上；
        /// 现在起手在瞄准方向 - 半弧、挥到一半正好指向瞄准方向、收手在 + 半弧，和 Slash 扇形完全重合。
        /// </summary>
        public void PlaySwing(float arcDeg, float duration)
        {
            if (_thrusting) return;
            if (_guardPose) SetGuardPose(false);
            _swingStartAngle = AngleOf(_aim) - 90f - arcDeg * 0.5f;
            _swingArc = arcDeg;
            _swingDuration = Mathf.Max(0.05f, duration);
            _swingTime = 0f;
        }

        /// <summary>突刺：沿方向前后位移。</summary>
        public void PlayThrust(Vector2 direction, float distance, float duration)
        {
            // 打断残留的挥砍进度，避免突刺结束后又莫名其妙接上半次挥砍
            if (_guardPose) SetGuardPose(false);
            _swingTime = -1f;
            _thrusting = true;
            _thrustTime = 0f;
            _thrustDuration = Mathf.Max(0.05f, duration);
            _thrustDistance = distance;
            _thrustDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : _aim;
            // 突刺方向被锁定的同一帧就让整把武器朝向它，避免仍指向上一招的鼠标方向。
            transform.localRotation = Quaternion.Euler(0f, 0f, AngleOf(_thrustDir) - 90f);
        }

        /// <summary>是否正在播放挥砍（自动化验证特效时机用）。</summary>
        public bool IsSwinging => !_thrusting && _swingTime >= 0f;

        /// <summary>当前挥砍进度 0~1；没在挥砍时返回 -1（自动化验证特效时机用）。</summary>
        public float SwingProgress => IsSwinging ? Mathf.Clamp01(_swingTime) : -1f;

        private void Update()
        {
            // 反馈 #3：背包里换部件/镶嵌宝石后，手上的武器外观要立刻跟着变。
            // 用 WeaponRuntime.Version 做脏标记，任何改动路径（背包装备、交换、宝石、换整把武器）都能覆盖到。
            if (_weapon != null && _weapon.Version != _lastVersion) Refresh();

            if (_guardPose)
            {
                // 刀横放：本地 +Y（刀尖方向）旋到世界 -X，刀身横跨角色面前。
                Vector3 guardPos = _basePosition;
                float twitchAngle = 0f;
                if (_guardTwitchTime >= 0f)
                {
                    _guardTwitchTime += Time.deltaTime / GuardTwitchDuration;
                    float t = Mathf.Clamp01(_guardTwitchTime);
                    float envelope = 1f - t;
                    // 两次快速往返，振幅随进度衰减；每次按下重新从0相位开始，所以连点会连续“抖”。
                    twitchAngle = Mathf.Sin(t * Mathf.PI * 4f) * envelope * 7f;
                    guardPos.y += Mathf.Sin(t * Mathf.PI * 2f) * envelope * 0.035f;
                    if (_guardTwitchTime >= 1f) _guardTwitchTime = -1f;
                }
                GuardTwitchOffsetDegrees = twitchAngle;
                transform.localPosition = guardPos;
                transform.localRotation = Quaternion.Euler(0f, 0f, 90f + twitchAngle);
                return;
            }
            GuardTwitchOffsetDegrees = 0f;

            if (_thrusting)
            {
                transform.localRotation = Quaternion.Euler(0f, 0f, AngleOf(_thrustDir) - 90f);
                _thrustTime += Time.deltaTime / _thrustDuration;
                float k = Mathf.Sin(Mathf.Clamp01(_thrustTime) * Mathf.PI);
                transform.localPosition = _basePosition + (Vector3)(_thrustDir * (_thrustDistance * k));
                if (_thrustTime >= 1f)
                {
                    _thrusting = false;
                    transform.localPosition = _basePosition;
                }
                return;
            }

            float angle;
            if (_swingTime >= 0f)
            {
                _swingTime += Time.deltaTime / _swingDuration;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_swingTime));
                angle = _swingStartAngle + _swingArc * t;
                if (_swingTime >= 1f) _swingTime = -1f;
            }
            else
            {
                angle = AngleOf(_aim) - 90f;
            }

            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static float AngleOf(Vector2 direction)
        {
            return Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }
    }
}
