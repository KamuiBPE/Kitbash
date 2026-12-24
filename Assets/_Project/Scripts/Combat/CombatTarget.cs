// CombatTarget.cs
// 作用：可被攻击的目标注册表与受击反馈；练习木桩用于 M4 在没有小怪时验证战斗数值。
// 技巧：静态列表让近战/技能不必依赖物理层即可遍历目标；木桩死亡后定时复活，方便反复测试。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>可暂时免疫玩家攻击的目标（Boss 入场降落使用）。</summary>
    public interface IInvulnerableTarget
    {
        bool BlocksIncomingHit { get; }
    }

    /// <summary>可受击目标（敌人/木桩）。</summary>
    public class CombatTarget : MonoBehaviour
    {
        public static readonly List<CombatTarget> All = new List<CombatTarget>();

        public Health Health;
        public SpriteRenderer Renderer;

        private bool _flashActive;
        private float _flashElapsed;
        private Color _baseColor = Color.white;

        // 击退+击飞（第四轮）：敌人没有 Rigidbody2D，用沿受击方向的线性位移叠加向上的抛物线离地。
        private bool _knockActive;
        private float _knockElapsed;
        private float _knockDuration;
        private Vector2 _knockDir;
        private float _knockDistance;
        private float _knockHeight;
        private Vector2 _knockOffset;

        public bool IsFlashing => _flashActive;
        public float FlashElapsed => _flashElapsed;
        public bool IsKnockbackActive => _knockActive;
        public Vector2 CurrentKnockbackOffset => _knockOffset;

        private void Awake()
        {
            if (Health == null) Health = GetComponent<Health>();
            if (Renderer == null) Renderer = GetComponent<SpriteRenderer>();
            if (Renderer != null) _baseColor = Renderer.color;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>受击：扣血 + 红0.2s→白0.1s→红0.2s 滤镜；颜色乘法即现有的受击滤镜。</summary>
        public void Hurt(int damage, Color flashColor)
        {
            if (Health == null || Health.IsDead) return;
            Health.Take(damage);
            if (Renderer != null)
            {
                _flashActive = true;
                _flashElapsed = 0f;
                Renderer.color = HitFeedbackRules.FilterAt(0f);
            }
        }

        /// <summary>整套红白红滤镜时长0.5s。</summary>
        public const float FlashDuration = HitFeedbackRules.TotalDuration;

        /// <summary>
        /// 施加与受击方向相反的击退 + 抛物线击飞。direction 为从攻击者指向自己的方向；
        /// 小怪/测试木桩生效，Boss 拥有 IInvulnerableTarget 标记，完全免疫位移、只在原地闪红白。
        /// </summary>
        public void ApplyKnockback(Vector2 direction, float distance = HitFeedbackRules.KnockbackDistanceWorld,
            float duration = HitFeedbackRules.KnockbackDuration, float height = HitFeedbackRules.KnockbackPeakWorld)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            if (GetComponent<IInvulnerableTarget>() != null) return;   // Boss：巨物不受主角击退/挑飞
            // 若上一段弧线还没落地就再次受击，先归还它尚未落下的位移，避免把腾空高度永久累计。
            if (_knockActive) transform.position -= (Vector3)_knockOffset;
            _knockDir = direction.normalized;
            _knockDistance = distance;
            _knockHeight = height;
            _knockDuration = Mathf.Max(0.02f, duration);
            _knockElapsed = 0f;
            _knockOffset = Vector2.zero;
            _knockActive = true;
        }

        private void Update()
        {
            // 红→白→红滤镜：按受击开始的累计时间判定阶段，结束时恢复原色。
            if (_flashActive)
            {
                _flashElapsed += Time.deltaTime;
                if (_flashElapsed >= HitFeedbackRules.TotalDuration)
                {
                    _flashActive = false;
                    if (Renderer != null) Renderer.color = _baseColor;
                }
                else if (Renderer != null) Renderer.color = HitFeedbackRules.FilterAt(_flashElapsed);
            }

            // 击退位移：横向（受击方向）线性10px + 纵向离地抛物线峰值5px，总时长0.2s，末帧精确落回。
            if (_knockActive)
            {
                _knockElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_knockElapsed / _knockDuration);
                Vector2 next = _knockDir * (_knockDistance * t)
                    + Vector2.up * (_knockHeight * HitFeedbackRules.Arc(t));
                transform.position += (Vector3)(next - _knockOffset);
                _knockOffset = next;
                if (t >= 1f || _knockElapsed >= _knockDuration)
                {
                    _knockActive = false;
                    _knockOffset = Vector2.zero;
                }
            }
        }
    }

    /// <summary>练习木桩：血量归零后隐藏 2 秒再满血复活。</summary>
    public class TrainingDummy : MonoBehaviour
    {
        public Health Health;
        public SpriteRenderer Renderer;
        public BoxCollider2D Collider;

        private float _respawnTimer;

        private void Awake()
        {
            if (Health == null) Health = GetComponent<Health>();
            if (Renderer == null) Renderer = GetComponent<SpriteRenderer>();
            if (Collider == null) Collider = GetComponent<BoxCollider2D>();
            Health.OnDied += OnDied;
        }

        private void OnDied()
        {
            _respawnTimer = 2f;
            if (Renderer != null) Renderer.enabled = false;
            if (Collider != null) Collider.enabled = false;
        }

        private void Update()
        {
            if (_respawnTimer <= 0f) return;
            _respawnTimer -= Time.deltaTime;
            if (_respawnTimer > 0f) return;

            Health.Configure(Health.Max, true);
            if (Renderer != null) Renderer.enabled = true;
            if (Collider != null) Collider.enabled = true;
        }
    }
}
