// EnemyBrain.cs
// 作用：M6 的四种小怪——近战、持盾、投弹、弓箭，含前摇提示、持盾正面免伤、冲撞摔倒。
// 第六轮（v1.13）：
//   #6 移动时叠加横向摆动、停下时绕玩家侧移，走位不再呆站；
//   #7 伤害判定半径整体 ×0.9；
//   #8 近战攻击不再染红身体，改为「扇形边框 + 由内向外长的红色扇形」，与真实命中扇形完全一致；
//   #16 弓箭改为跟踪玩家的红色瞄准线，炸弹改为与爆炸半径一致的圆形预警。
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

        // 第六轮反馈 #6：每个怪一个随机相位，用来做横向摆动 / 绕行方向
        private float _strafePhase;
        private bool _strafeInit;

        protected virtual void Awake()
        {
            if (Health == null) Health = GetComponent<Health>();
            if (Renderer == null) Renderer = GetComponent<SpriteRenderer>();
            Health.OnDied += OnDied;
        }

        protected void EnsureStrafe()
        {
            if (_strafeInit) return;
            _strafeInit = true;
            _strafePhase = Random.value * 100f;
        }

        protected virtual void OnDied()
        {
            StopAllCoroutines();
            if (Renderer != null) Renderer.enabled = false;
        }

        public virtual void Activate(Transform player, PlayerCombat combat)
        {
            Player = player;
            PlayerCombat = combat;
            Activated = true;
            EnsureStrafe();
        }

        protected virtual void Update()
        {
            if (!Activated || Health == null || Health.IsDead || Player == null) return;
            if (Time.timeScale == 0f) return;
            // 被主角击退/挑起的0.2s弧线期间暂停小怪自身的追击/攻击AI，让净位移真实沿受击反方向飞出，
            // 而不是一边被击退一边又走回玩家身边。Boss免疫该状态，因此完全不影响Boss的走位和攻击节奏。
            var feedback = GetComponent<CombatTarget>();
            if (feedback != null && feedback.IsKnockbackActive) return;

            Tick();
            ClampToRoom();
        }

        protected abstract void Tick();

        /// <summary>
        /// 朝目标移动；叠加一条垂直于目标方向的横向摆动（sin 相位），走位更活。
        /// 速度不变，只是方向在左右偏。
        /// </summary>
        protected void MoveToward(Vector2 target, float speed, float strafe = 0.55f)
        {
            Vector2 delta = target - (Vector2)transform.position;
            if (delta.sqrMagnitude < 0.0001f) return;
            Vector2 dir = delta.normalized;
            if (strafe > 0f)
            {
                EnsureStrafe();
                float sway = Mathf.Sin(Time.time * 2.3f + _strafePhase) * strafe;
                Vector2 side = new Vector2(-dir.y, dir.x);
                dir = (dir + side * sway).normalized;
            }
            transform.position += (Vector3)(dir * (speed * Time.deltaTime));
            Face(dir.x);
        }

        /// <summary>在目标距离合适时不要站桩：绕玩家侧向移动（速度比追击慢一点）。</summary>
        protected void Strafe(float speed)
        {
            if (Player == null) return;
            EnsureStrafe();
            Vector2 radial = ((Vector2)Player.position - (Vector2)transform.position).normalized;
            float sign = Mathf.Sin(Time.time * 0.9f + _strafePhase) >= 0f ? 1f : -1f;
            Vector2 side = new Vector2(-radial.y, radial.x) * sign;
            transform.position += (Vector3)(side * (speed * Time.deltaTime));
            // 侧移时朝向仍然面向玩家
            Face(radial.x);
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
            // 攻击来源取怪物自身位置：玩家会被击往远离怪物的一侧。
            if (PlayerCombat != null) PlayerCombat.TakeHit(damage, transform.position);
        }
    }

    /// <summary>近战：走到玩家身边，扇形预警（0.35 秒）后挥砍。</summary>
    public class MeleeEnemy : EnemyBrain
    {
        private float _attackTimer;

        /// <summary>攻击半径：原 1.8 × 0.9（第六轮反馈 #7）。</summary>
        private const float AttackRadius = 1.8f * 0.9f;
        private const float AttackArc = 90f;
        private const float Windup = 0.35f;

        protected override void Tick()
        {
            float distance = Vector2.Distance(transform.position, Player.position);
            if (distance > 1.3f) MoveToward(Player.position, MoveSpeed);
            else Strafe(MoveSpeed * 0.6f);

            _attackTimer -= Time.deltaTime;
            if (distance <= 1.5f && _attackTimer <= 0f)
            {
                _attackTimer = 1.2f;
                StartCoroutine(Slash());
            }
        }

        private IEnumerator Slash()
        {
            Vector2 dir = (Vector2)Player.position - (Vector2)transform.position;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            Face(dir.x);

            // 第六轮反馈 #8：不染红身体，只画扇形：外框 = 真实攻击范围，内扇形随前摇长满
            var warning = CombatWarnings.Sector(transform.position, dir, AttackRadius, AttackArc, Windup,
                new Color(1f, 0.2f, 0.2f, 1f));
            yield return new WaitForSeconds(Windup);
            if (Health.IsDead) yield break;
            if (warning != null) Destroy(warning.gameObject);

            // 挥出的那一帧：内部扇形已与边框重合，按同一扇形结算伤害
            if (InAttackSector(Player.position, dir))
            {
                HitPlayer(AttackDamage);
                CombatVisuals.Slash(transform.position, dir, AttackArc, AttackRadius, new Color(1f, 0.35f, 0.3f, 0.75f));
            }
        }

        private bool InAttackSector(Vector3 targetPos, Vector2 dir)
        {
            Vector2 to = (Vector2)targetPos - (Vector2)transform.position;
            float d = to.magnitude;
            if (d > AttackRadius) return false;
            if (d < 0.01f) return true;
            return Vector2.Angle(dir, to) <= AttackArc * 0.5f;
        }
    }

    /// <summary>持盾：正面免伤；路径预警后冲撞，未命中会摔倒 1 秒。</summary>
    public class ShieldEnemy : EnemyBrain, IBlocksAttack
    {
        private float _chargeTimer = 2.5f;
        private float _stunTimer;

        /// <summary>冲撞命中半径：原 1.1 × 0.9（第六轮反馈 #7）。</summary>
        private const float ChargeHitRadius = 1.1f * 0.9f;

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
            else Strafe(MoveSpeed * 0.45f);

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

            // 不再染红身体，只保留冲撞路径预警
            CombatVisuals.Telegraph(transform.position, direction, 4f, 1.4f, 0.5f, new Color(1f, 0.25f, 0.25f, 1f));
            yield return new WaitForSeconds(0.5f);
            if (Health.IsDead) yield break;

            bool hit = false;
            float elapsed = 0f;
            while (elapsed < 0.35f)
            {
                elapsed += Time.deltaTime;
                transform.position += (Vector3)(direction * (9f * Time.deltaTime));
                if (!hit && Vector2.Distance(transform.position, Player.position) <= ChargeHitRadius)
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

    /// <summary>投弹：保持距离，向玩家位置投放炸弹（红色圆形预警后爆炸）。</summary>
    public class BomberEnemy : EnemyBrain
    {
        private float _throwTimer = 2f;

        /// <summary>炸弹爆炸半径：原 1.6 × 0.9（第六轮反馈 #7）。</summary>
        public const float BombRadius = 1.6f * 0.9f;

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
            else
            {
                Strafe(MoveSpeed * 0.55f);
            }

            _throwTimer -= Time.deltaTime;
            if (_throwTimer <= 0f && distance <= 7f)
            {
                _throwTimer = 2.8f;
                BombWarning.Spawn(Player.position, 2f, BombRadius, AttackDamage, PlayerCombat, transform.position);
            }
        }
    }

    /// <summary>弓箭：保持距离，红色瞄准线（跟踪玩家）后射击。</summary>
    public class ArcherEnemy : EnemyBrain
    {
        private float _shootTimer = 2.2f;
        private const float Windup = 0.5f;

        protected override void Tick()
        {
            float distance = Vector2.Distance(transform.position, Player.position);
            if (distance < 3.5f)
            {
                Vector2 away = ((Vector2)transform.position - (Vector2)Player.position).normalized;
                transform.position += (Vector3)(away * (MoveSpeed * Time.deltaTime));
            }
            else
            {
                // 站得够远也绕一绕，别定在原地
                Strafe(MoveSpeed * 0.4f);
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
            Vector2 direction = (Vector2)Player.position - (Vector2)transform.position;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;
            direction.Normalize();
            Face(direction.x);

            // 第七轮 #7：两条红色平行线夹住 10×1（320×32px）攻击道，中间红色滤镜逐渐变深，
            // 到最深的同一帧射出箭矢；方向每帧跟踪玩家
            const float AttackLength = 10f;   // 320 px
            const float AttackWidth = 1f;     // 32 px
            CombatWarnings.RectTrack(transform, Player, AttackLength, AttackWidth, Windup,
                new Color(1f, 0.22f, 0.2f, 1f));
            yield return new WaitForSeconds(Windup);
            if (Health.IsDead) yield break;

            Vector2 shootDir = (Vector2)Player.position - (Vector2)transform.position;
            if (shootDir.sqrMagnitude < 0.0001f) shootDir = direction;
            shootDir.Normalize();
            Face(shootDir.x);
            ArrowProjectile.Spawn(transform.position, shootDir, 9f, AttackDamage, PlayerCombat);
        }
    }

    /// <summary>可被正面格挡的接口（持盾怪实现）。</summary>
    public interface IBlocksAttack
    {
        bool BlocksFrom(Vector2 attackerPosition);
    }
}
