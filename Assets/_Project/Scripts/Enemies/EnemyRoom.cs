// EnemyRoom.cs
// 作用：房间级怪物管理——玩家进入房间才激活（10.2 的“先判定、进房才行动”），以及炸弹/箭矢/Boss。
// 技巧：怪物在层加载时就创建好但处于待机；房间触发后统一 Activate，避免全图怪物同时追玩家。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Kitbash.Combat;

namespace Kitbash.Enemies
{
    /// <summary>一个怪物房间的激活器。</summary>
    public class EnemyRoom : MonoBehaviour
    {
        public Rect Rect;
        public readonly List<EnemyBrain> Enemies = new List<EnemyBrain>();
        public bool Activated;

        private Transform _player;
        private PlayerCombat _combat;

        public void Setup(Rect rect, List<EnemyBrain> enemies, Transform player, PlayerCombat combat)
        {
            Rect = rect;
            Enemies.Clear();
            Enemies.AddRange(enemies);
            _player = player;
            _combat = combat;
        }

        private void Update()
        {
            if (Activated || _player == null || Time.timeScale == 0f) return;
            if (!Rect.Contains(_player.position)) return;

            Activated = true;
            for (int i = 0; i < Enemies.Count; i++)
            {
                var enemy = Enemies[i];
                if (enemy == null) continue;
                enemy.Activate(_player, _combat);

                // 防止贴脸生成：离玩家太近就推到 2.5 格外
                Vector2 delta = (Vector2)enemy.transform.position - (Vector2)_player.position;
                if (delta.magnitude < 2.5f)
                {
                    Vector2 dir = delta.sqrMagnitude > 0.001f ? delta.normalized : Vector2.right;
                    enemy.transform.position = (Vector3)((Vector2)_player.position + dir * 2.5f);
                }
            }
        }
    }

    /// <summary>炸弹落点警告：2 秒同心圆，最后一刻爆炸。</summary>
    public class BombWarning : MonoBehaviour
    {
        private float _duration = 2f;
        private float _radius = 1.6f;
        private int _damage = 5;
        private PlayerCombat _combat;
        private float _elapsed;
        private SpriteRenderer _sr;

        public static BombWarning Spawn(Vector2 position, float duration, float radius, int damage, PlayerCombat combat)
        {
            var go = new GameObject("BombWarning");
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.RingSprite();
            sr.color = new Color(1f, 0.3f, 0.25f, 0.8f);
            sr.sortingOrder = 1;

            var warning = go.AddComponent<BombWarning>();
            warning._duration = duration;
            warning._radius = radius;
            warning._damage = damage;
            warning._combat = combat;
            warning._sr = sr;
            return warning;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            transform.localScale = Vector3.one * Mathf.Lerp(0.4f, _radius * 2f, t);
            _sr.color = new Color(1f, 0.3f, 0.25f, Mathf.Lerp(0.4f, 0.95f, t));

            if (t < 1f) return;

            if (_combat != null &&
                Vector2.Distance(transform.position, _combat.transform.position) <= _radius)
            {
                _combat.TakeHit(_damage);
            }

            CombatVisuals.Ring(transform.position, new Color(1f, 0.5f, 0.2f, 1f));
            Destroy(gameObject);
        }
    }

    /// <summary>弓箭飞行物。</summary>
    public class ArrowProjectile : MonoBehaviour
    {
        private Vector2 _direction;
        private float _speed = 9f;
        private int _damage = 5;
        private PlayerCombat _combat;
        private float _life = 3f;

        public static ArrowProjectile Spawn(Vector2 position, Vector2 direction, float speed, int damage, PlayerCombat combat)
        {
            var go = new GameObject("Arrow");
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(0.7f, 0.15f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.LineSprite();
            sr.color = new Color(1f, 0.85f, 0.5f);
            sr.sortingOrder = 12;

            var arrow = go.AddComponent<ArrowProjectile>();
            arrow._direction = direction.normalized;
            arrow._speed = speed;
            arrow._damage = damage;
            arrow._combat = combat;
            return arrow;
        }

        private void Update()
        {
            _life -= Time.deltaTime;
            transform.position += (Vector3)(_direction * (_speed * Time.deltaTime));

            if (_combat != null &&
                Vector2.Distance(transform.position, _combat.transform.position) <= 0.45f)
            {
                _combat.TakeHit(_damage);
                Destroy(gameObject);
                return;
            }
            if (_life <= 0f) Destroy(gameObject);
        }
    }

    /// <summary>第三层 Boss：500 血，追踪 + 范围砸地 + 环形弹幕。</summary>
    public class BossBrain : EnemyBrain
    {
        private float _slamTimer = 3.5f;
        private float _volleyTimer = 6f;

        protected override void Tick()
        {
            float distance = Vector2.Distance(transform.position, Player.position);
            if (distance > 2.2f) MoveToward(Player.position, MoveSpeed);

            _slamTimer -= Time.deltaTime;
            if (_slamTimer <= 0f)
            {
                _slamTimer = 3.6f;
                StartCoroutine(Slam());
            }

            _volleyTimer -= Time.deltaTime;
            if (_volleyTimer <= 0f)
            {
                _volleyTimer = 7f;
                StartCoroutine(Volley());
            }
        }

        private IEnumerator Volley()
        {
            CombatVisuals.Ring(transform.position, new Color(0.9f, 0.4f, 0.9f, 0.9f));
            yield return new WaitForSeconds(0.4f);
            if (Health.IsDead) yield break;

            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                Vector2 dir = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
                ArrowProjectile.Spawn(transform.position, dir, 6f, 10, PlayerCombat);
            }
        }

        private IEnumerator Slam()
        {
            if (Renderer != null) Renderer.color = new Color(1f, 0.3f, 0.3f);
            CombatVisuals.Ring(transform.position, new Color(1f, 0.3f, 0.3f, 0.6f));
            yield return new WaitForSeconds(0.8f);
            if (Renderer != null) Renderer.color = Color.white;
            if (Health.IsDead) yield break;

            if (Vector2.Distance(transform.position, Player.position) <= 3f) HitPlayer(AttackDamage);
            CombatVisuals.Ring(transform.position, new Color(1f, 0.5f, 0.2f, 1f));
        }
    }
}
