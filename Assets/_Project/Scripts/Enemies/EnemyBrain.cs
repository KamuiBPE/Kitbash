// EnemyBrain.cs
// 作用：M6 的四种小怪——近战、持盾、投弹、弓箭，含前摇提示、持盾正面免伤、冲撞摔倒。
// 技巧：没有刚体，直接改 transform 并夹在房间矩形内，符合策划案“怪物可与玩家重叠”；伤害统一走 PlayerCombat.TakeHit。
using System.Collections;
using UnityEngine;
using Kitbash.Combat;

namespace Kitbash.Enemies
{
    /// <summary>怪物基类：激活、移动、朝向、房间夹取。</summary>
    public abstract class EnemyBrain : MonoBehaviour
    {
        public Health Health;
        public SpriteRenderer Renderer;
        public EnemyRoom Room;
        public int AttackDamage = 5;
        public float MoveSpeed = 2f;

        protected Transform Player;
        protected PlayerCombat PlayerCombat;
        protected bool Activated;

        protected virtual void Awake()
        {
            if (Health == null) Health = GetComponent<Health>();
            if (Renderer == null) Renderer = GetComponent<SpriteRenderer>();
            Health.OnDied += OnDied;
        }

        protected virtual void OnDied()
        {
            StopAllCoroutines();
            if (Renderer != null) Renderer.enabled = false;
        }

        public void Activate(Transform player, PlayerCombat combat)
        {
            Player = player;
            PlayerCombat = combat;
            Activated = true;
        }

        protected virtual void Update()
        {
            if (!Activated || Health == null || Health.IsDead || Player == null) return;
            if (Time.timeScale == 0f) return;

            Tick();
            ClampToRoom();
        }

        protected abstract void Tick();

        protected void MoveToward(Vector2 target, float speed)
        {
            Vector2 delta = target - (Vector2)transform.position;
            if (delta.sqrMagnitude < 0.0001f) return;
            transform.position += (Vector3)(delta.normalized * (speed * Time.deltaTime));
            Face(delta.x);
        }

        protected void Face(float dx)
        {
            if (Renderer != null && Mathf.Abs(dx) > 0.01f) Renderer.flipX = dx > 0f;
        }

        protected void ClampToRoom()
        {
            if (Room == null) return;
            Rect r = Room.Rect;
            Vector3 p = transform.position;
            p.x = Mathf.Clamp(p.x, r.xMin + 0.8f, r.xMax - 0.8f);
            p.y = Mathf.Clamp(p.y, r.yMin + 0.8f, r.yMax - 0.8f);
            transform.position = p;
        }

        protected bool PlayerInRange(float range)
        {
            return Player != null && Vector2.Distance(transform.position, Player.position) <= range;
        }

        protected void HitPlayer(int damage)
        {
            if (PlayerCombat != null) PlayerCombat.TakeHit(damage);
        }

        protected IEnumerator FlashThen(System.Action action, float windup, Color color)
        {
            if (Renderer != null) Renderer.color = color;
            yield return new WaitForSeconds(windup);
            if (Renderer != null) Renderer.color = Color.white;
            if (!Health.IsDead) action?.Invoke();
        }
    }

    /// <summary>近战：走到玩家身边，红光前摇后劈砍。</summary>
    public class MeleeEnemy : EnemyBrain
    {
        private float _attackTimer;

        protected override void Tick()
        {
            float distance = Vector2.Distance(transform.position, Player.position);
            if (distance > 1.3f) MoveToward(Player.position, MoveSpeed);

            _attackTimer -= Time.deltaTime;
            if (distance <= 1.5f && _attackTimer <= 0f)
            {
                _attackTimer = 1.2f;
                StartCoroutine(FlashThen(() =>
                {
                    if (PlayerInRange(1.8f)) HitPlayer(AttackDamage);
                }, 0.35f, new Color(1f, 0.35f, 0.35f)));
            }
        }
    }

    /// <summary>持盾：正面免伤；定期红路径提示后冲撞，未命中会摔倒 1 秒。</summary>
    public class ShieldEnemy : EnemyBrain, IBlocksAttack
    {
        private float _chargeTimer = 2.5f;
        private float _stunTimer;

        public bool BlocksFrom(Vector2 attackerPosition)
        {
            if (_stunTimer > 0f) return false;
            Vector2 facing = Renderer != null && Renderer.flipX ? Vector2.right : Vector2.left;
            Vector2 toAttacker = ((Vector2)transform.position - attackerPosition).normalized;
            return Vector2.Angle(facing, toAttacker) <= 60f;
        }

        protected override void Tick()
        {
            if (_stunTimer > 0f)
            {
                _stunTimer -= Time.deltaTime;
                return;
            }

            float distance = Vector2.Distance(transform.position, Player.position);
            if (distance > 1.4f) MoveToward(Player.position, MoveSpeed * 0.8f);

            _chargeTimer -= Time.deltaTime;
            if (_chargeTimer <= 0f)
            {
                _chargeTimer = 4f;
                StartCoroutine(Charge());
            }
        }

        private IEnumerator Charge()
        {
            Vector2 direction = ((Vector2)Player.position - (Vector2)transform.position).normalized;
            Face(direction.x);

            if (Renderer != null) Renderer.color = new Color(1f, 0.4f, 0.4f);
            CombatVisuals.Telegraph(transform.position, direction, 4f, 1.4f, 0.5f, new Color(1f, 0.25f, 0.25f, 1f));
            yield return new WaitForSeconds(0.5f);
            if (Renderer != null) Renderer.color = Color.white;
            if (Health.IsDead) yield break;

            bool hit = false;
            float elapsed = 0f;
            while (elapsed < 0.35f)
            {
                elapsed += Time.deltaTime;
                transform.position += (Vector3)(direction * (9f * Time.deltaTime));
                if (!hit && Vector2.Distance(transform.position, Player.position) <= 1.1f)
                {
                    hit = true;
                    HitPlayer(AttackDamage);
                }
                yield return null;
            }

            if (!hit)
            {
                _stunTimer = 1f;
                if (Renderer != null) Renderer.color = new Color(0.6f, 0.6f, 0.6f);
                yield return new WaitForSeconds(1f);
                if (Renderer != null) Renderer.color = Color.white;
            }
        }
    }

    /// <summary>投弹：保持距离，向玩家位置投放炸弹（2 秒同心圆警告后爆炸）。</summary>
    public class BomberEnemy : EnemyBrain
    {
        private float _throwTimer = 2f;

        protected override void Tick()
        {
            float distance = Vector2.Distance(transform.position, Player.position);
            if (distance < 3f)
            {
                Vector2 away = ((Vector2)transform.position - (Vector2)Player.position).normalized;
                transform.position += (Vector3)(away * (MoveSpeed * Time.deltaTime));
            }
            else if (distance > 5.5f)
            {
                MoveToward(Player.position, MoveSpeed);
            }

            _throwTimer -= Time.deltaTime;
            if (_throwTimer <= 0f && distance <= 7f)
            {
                _throwTimer = 2.8f;
                BombWarning.Spawn(Player.position, 2f, 1.6f, AttackDamage, PlayerCombat);
            }
        }
    }

    /// <summary>弓箭：保持距离，红色瞄准线后射击。</summary>
    public class ArcherEnemy : EnemyBrain
    {
        private float _shootTimer = 2.2f;

        protected override void Tick()
        {
            float distance = Vector2.Distance(transform.position, Player.position);
            if (distance < 3.5f)
            {
                Vector2 away = ((Vector2)transform.position - (Vector2)Player.position).normalized;
                transform.position += (Vector3)(away * (MoveSpeed * Time.deltaTime));
            }

            _shootTimer -= Time.deltaTime;
            if (_shootTimer <= 0f)
            {
                _shootTimer = 2.6f;
                StartCoroutine(Shoot());
            }
        }

        private IEnumerator Shoot()
        {
            Vector2 direction = ((Vector2)Player.position - (Vector2)transform.position).normalized;
            Face(direction.x);

            CombatVisuals.Telegraph(transform.position, direction, 6f, 1.2f, 0.5f, new Color(1f, 0.25f, 0.25f, 1f));
            yield return new WaitForSeconds(0.5f);
            if (Health.IsDead) yield break;

            ArrowProjectile.Spawn(transform.position, direction, 9f, AttackDamage, PlayerCombat);
        }
    }

    /// <summary>可被正面格挡的接口（持盾怪实现）。</summary>
    public interface IBlocksAttack
    {
        bool BlocksFrom(Vector2 attackerPosition);
    }
}


