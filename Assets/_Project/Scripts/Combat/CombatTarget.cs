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

        private void Awake()
        {
            if (Health == null) Health = GetComponent<Health>();
            if (Renderer == null) Renderer = GetComponent<SpriteRenderer>();
            if (Renderer != null) _baseColor = Renderer.color;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>受击：扣血 + 短暂变红。</summary>
        public void Hurt(int damage, Color flashColor)
        {
            if (Health == null || Health.IsDead) return;
            Health.Take(damage);
            if (Renderer != null)
            {
                Renderer.color = flashColor;
                _flashTimer = 0.12f;
            }
        }

        private void Update()
        {
            if (_flashTimer <= 0f) return;
            _flashTimer -= Time.deltaTime;
            if (_flashTimer <= 0f && Renderer != null) Renderer.color = _baseColor;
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
