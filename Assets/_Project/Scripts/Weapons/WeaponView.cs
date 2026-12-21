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
            _swingStartAngle = AngleOf(_aim) - 90f - arcDeg * 0.5f;
            _swingArc = arcDeg;
            _swingDuration = Mathf.Max(0.05f, duration);
            _swingTime = 0f;
        }

        /// <summary>突刺：沿方向前后位移。</summary>
        public void PlayThrust(Vector2 direction, float distance, float duration)
        {
            // 打断残留的挥砍进度，避免突刺结束后又莫名其妙接上半次挥砍
            _swingTime = -1f;
            _thrusting = true;
            _thrustTime = 0f;
            _thrustDuration = Mathf.Max(0.05f, duration);
            _thrustDistance = distance;
            _thrustDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : _aim;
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

            if (_thrusting)
            {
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
