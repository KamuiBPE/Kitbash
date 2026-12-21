// CombatTarget.cs
// 作用：可被攻击的目标注册表与受击反馈；练习木桩用于 M4 在没有小怪时验证战斗数值。
// 技巧：静态列表让近战/技能不必依赖物理层即可遍历目标；木桩死亡后定时复活，方便反复测试。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>可受击目标（敌人/木桩）。</summary>
    public class CombatTarget : MonoBehaviour
    {
        public static readonly List<CombatTarget> All = new List<CombatTarget>();

        public Health Health;
        public SpriteRenderer Renderer;

        private float _flashTimer;
        private Color _baseColor = Color.white;

        // 击退（反馈 #9）：敌人没有 Rigidbody2D，靠一个短时间的速度衰减来位移
        private Vector2 _knockVelocity;
        private float _knockTime;

        private void Awake()
        {
            if (Health == null) Health = GetComponent<Health>();
            if (Renderer == null) Renderer = GetComponent<SpriteRenderer>();
            if (Renderer != null) _baseColor = Renderer.color;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>受击：扣血 + 短暂闪白（flashColor 允许 &gt;1，靠 SpriteRenderer 的颜色乘法提亮成白色）。</summary>
        public void Hurt(int damage, Color flashColor)
        {
            if (Health == null || Health.IsDead) return;
            Health.Take(damage);
            if (Renderer != null)
            {
                Renderer.color = flashColor;
                _flashTimer = FlashDuration;
            }
        }

        /// <summary>闪白持续时长。第十轮反馈 #7：原 0.1s → 延长 0.2s = 0.3s。</summary>
        public const float FlashDuration = 0.3f;

        /// <summary>施加击退：direction 为从攻击者指向自己的方向。</summary>
        public void ApplyKnockback(Vector2 direction, float distance, float duration = 0.12f)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            _knockVelocity = direction.normalized * (distance / Mathf.Max(0.02f, duration));
            _knockTime = Mathf.Max(_knockTime, duration);
        }

        private void Update()
        {
            // 闪白恢复
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f && Renderer != null) Renderer.color = _baseColor;
            }

            // 击退位移
            if (_knockTime > 0f)
            {
                float dt = Mathf.Min(Time.deltaTime, _knockTime);
                _knockTime -= Time.deltaTime;
                transform.position += (Vector3)(_knockVelocity * dt);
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
