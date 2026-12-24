// PlayerController.cs
// 作用：玩家的移动手感与表现——加速度/减速度、0.4 秒冲刺（全程无敌）。
// 第六轮（v1.13）：
//   #17 翻滚改成「冲刺」：冲刺期间显示对应方向的自绘冲刺贴图，结束后才恢复跑动/站立；
//   #18 站立时播放 8 帧呼吸动画，朝向沿用上一次移动/松手时的朝向；
//   #19 奔跑改为四向 8 帧动画，斜向移动优先按左右方向。
// 技巧：速度用 MoveTowards 逼近目标速度，起步与急停都有缓冲；冲刺期间锁定方向与速度。
using UnityEngine;
using Kitbash.Combat;

namespace Kitbash
{
    /// <summary>玩家移动、冲刺与四向动画。</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("移动手感")]
        [Tooltip("最大移动速度（单位/秒）")]
        public float moveSpeed = 5f;
        [Tooltip("起步加速度（越大越跟手）")]
        public float acceleration = 60f;
        [Tooltip("松开按键后的减速度")]
        public float deceleration = 80f;

        [Header("冲刺（4.1）")]
        /// <summary>第十轮反馈 #5：Shift 冲刺无敌帧固定为 0.5s（此前实际没有接入受击判定）。</summary>
        public const float DodgeInvincibleDuration = 0.5f;
        public const float FootstepInterval = 0.22f;
        [Tooltip("冲刺位移持续时间。第七轮 #6：0.4 → 0.28（滑行时间 -30%）")]
        public float dodgeDuration = 0.28f;
        [Tooltip("Shift 冲刺赋予的无敌帧时长（秒）。第十轮反馈 #5：原实现没有把冲刺接入受击判定（实际无无敌），现设为 0.5s，可持续到冲刺动作结束后 0.22s")]
        public float dodgeInvincibleDuration = DodgeInvincibleDuration;
        [Tooltip("冲刺速度")]
        public float dodgeSpeed = 10f;
        [Tooltip("可连续冲刺次数")]
        public int maxDodgeCharges = 2;
        [Tooltip("两次冲刺用尽后的冷却")]
        public float dodgeRechargeDelay = 1f;

        // 朝向索引：0 左 / 1 右 / 2 上 / 3 下（和 PixelArt.PlayerRunFrame 的 dir 一致）
        private const int DirLeft = 0, DirRight = 1, DirUp = 2, DirDown = 3;

        private Rigidbody2D _rb;
        private SpriteRenderer _sr;
        private Sprite[][] _runFrames;
        private Sprite[][] _idleFrames;
        private Sprite[] _dashFrames;

        private Vector2 _input;
        private Vector2 _velocity;
        private bool _dodging;
        private float _dodgeTimer;
        private Vector2 _dodgeDir;
        /// <summary>Shift 冲刺无敌帧的截止时刻。TryDodge 成功时写入；只对真正的冲刺生效，PlayDashPose（技能贴图）不碰它。</summary>
        private float _dodgeInvulnUntil;
        private int _charges;
        private float _rechargeTimer;
        private float _animTime;
        private float _idleTime;
        private float _dashPoseUntil;
        private float _footstepCooldown;
        private int _facing = DirDown;

        // 受击弧线击飞：沿受击反方向线性位移，同时叠加向上的抛物线，末帧落地。仅覆盖0.2s的短位移。
        private bool _hitKnockActive;
        private float _hitKnockElapsed;
        private float _hitKnockDuration;
        private Vector2 _hitKnockDir;
        private float _hitKnockDistance;
        private float _hitKnockHeight;
        private Vector2 _hitKnockOffset;
        private bool _restoreInterpolationAfterTeleport;
        private RigidbodyInterpolation2D _interpolationBeforeTeleport;
        public bool IsHitKnocked => _hitKnockActive;
        public Vector2 HitKnockOffset => _hitKnockOffset;
        public float HitKnockElapsed => _hitKnockElapsed;
        public Vector2 PhysicsPosition => _rb != null ? _rb.position : (Vector2)transform.position;

        // 自动化测试注入
        private bool _useTestInput;
        private Vector2 _testInput;

        /// <summary>当前是否处于 Shift 冲刺赋予的无敌帧内（0.5s，比 0.28s 的冲刺位移更长）。</summary>
        public bool IsInvulnerable => Time.time < _dodgeInvulnUntil;
        public int DodgeCharges => _charges;
        public bool IsDodging => _dodging;
        public int Facing => _facing;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _sr = GetComponentInChildren<SpriteRenderer>();

            // 第六轮反馈 #17/#18/#19：四向 8 帧奔跑 + 8 帧站立呼吸 + 四向冲刺
            _runFrames = new Sprite[4][];
            _idleFrames = new Sprite[4][];
            _dashFrames = new Sprite[4];
            for (int d = 0; d < 4; d++)
            {
                _runFrames[d] = new Sprite[8];
                _idleFrames[d] = new Sprite[8];
                for (int f = 0; f < 8; f++)
                {
                    _runFrames[d][f] = PixelArt.PlayerRunFrame(d, f);
                    _idleFrames[d][f] = PixelArt.PlayerIdleFrame(d, f);
                }
                _dashFrames[d] = PixelArt.PlayerDashSprite(d);
            }

            if (_sr != null)
            {
                _sr.sprite = _idleFrames[_facing][0];
                _sr.flipX = false;
            }
            _charges = maxDodgeCharges;
        }

        private void Update()
        {
            ReadMoveInput();
            UpdateDodge();
            UpdateAnimation();
        }

        private void FixedUpdate()
        {
            if (_restoreInterpolationAfterTeleport)
            {
                _restoreInterpolationAfterTeleport = false;
                _rb.interpolation = _interpolationBeforeTeleport;
            }
            if (_hitKnockActive)
            {
                float dt = Mathf.Min(Time.fixedDeltaTime, _hitKnockDuration - _hitKnockElapsed);
                _hitKnockElapsed += dt;
                float t = Mathf.Clamp01(_hitKnockElapsed / _hitKnockDuration);
                Vector2 next = _hitKnockDir * (_hitKnockDistance * t)
                    + Vector2.up * (_hitKnockHeight * HitFeedbackRules.Arc(t));
                Vector2 position = _rb.position + (next - _hitKnockOffset);
                _rb.position = position;
                transform.position = position;
                _hitKnockOffset = next;
                _velocity = Vector2.zero;
                _rb.linearVelocity = Vector2.zero;
                if (t >= 1f)
                {
                    _hitKnockActive = false;
                    _hitKnockOffset = Vector2.zero;
                    transform.position = _rb.position;
                }
                return;
            }
            if (_dodging)
            {
                _velocity = _dodgeDir * dodgeSpeed;
            }
            else
            {
                Vector2 target = _input * moveSpeed;
                float rate = _input.sqrMagnitude > 0.001f ? acceleration : deceleration;
                _velocity = Vector2.MoveTowards(_velocity, target, rate * Time.fixedDeltaTime);
            }

            _rb.linearVelocity = _velocity;
        }

        private void ReadMoveInput()
        {
            if (_useTestInput)
            {
                _input = _testInput.sqrMagnitude > 0.0001f ? _testInput.normalized : Vector2.zero;
                return;
            }

            float x = 0f;
            float y = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
            _input = new Vector2(x, y).normalized;
        }

        private void UpdateDodge()
        {
            if ((Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) && !_useTestInput)
            {
                TryDodge();
            }

            if (_dodging)
            {
                _dodgeTimer -= Time.deltaTime;
                // 第六轮反馈 #17：冲刺期间保持对应方向的冲刺贴图（不再旋转翻滚）
                if (_sr != null)
                {
                    _sr.sprite = _dashFrames[_facing];
                    _sr.flipX = false;
                }

                if (_dodgeTimer <= 0f)
                {
                    _dodging = false;
                    _animTime = 0f;
                    _idleTime = 0f;
                    if (_charges <= 0) _rechargeTimer = dodgeRechargeDelay;
                }
            }
            else if (_rechargeTimer > 0f)
            {
                _rechargeTimer -= Time.deltaTime;
                if (_rechargeTimer <= 0f) _charges = maxDodgeCharges;
            }
        }

        private void TryDodge()
        {
            if (_dodging || _hitKnockActive || _charges <= 0) return;

            Vector2 dir = _input.sqrMagnitude > 0.01f ? _input : DirectionOf(_facing);
            _dodgeDir = dir.normalized;
            _dodging = true;
            _dodgeTimer = dodgeDuration;
            _dodgeInvulnUntil = Time.time + dodgeInvincibleDuration;
            Sfx.PlayDodge();   // 迎风快速掠过的闪避气流声；仅实际开始的 Shift 冲刺播放
            _charges--;
            _facing = DirectionIndex(_dodgeDir);
            if (_sr != null)
            {
                _sr.sprite = _dashFrames[_facing];
                _sr.flipX = false;
            }
        }

        private void UpdateAnimation()
        {
            if (_sr == null) return;
            if (_hitKnockActive)
            {
                // 被击飞时角色短暂离地失控：保持受击方向的站立贴图，位置由上面的抛物线移动表现。
                _sr.sprite = _idleFrames[_facing][0];
                _sr.flipX = false;
                return;
            }
            if (_dodging) return;   // 冲刺期间不改贴图
            // 第七轮 #2：长枪 E 的冲刺式突刺也用冲刺贴图（不改无敌、不消耗冲刺次数）
            if (Time.time < _dashPoseUntil)
            {
                _sr.sprite = _dashFrames[_facing];
                _sr.flipX = false;
                return;
            }

            if (_input.sqrMagnitude > 0.01f)
            {
                // 反馈 #19：移动决定朝向；斜向优先左右
                _facing = DirectionIndex(_input);
                _animTime += Time.deltaTime * 14f;
                int frame = Mathf.Abs(Mathf.FloorToInt(_animTime)) % 8;
                _sr.sprite = _runFrames[_facing][frame];
                _idleTime = 0f;
                // 跑动时按步频播放脚步声：五段 CC0 木质脚步素材随机轮换，略随机音高避免机械重复。
                _footstepCooldown -= Time.deltaTime;
                if (_footstepCooldown <= 0f)
                {
                    Sfx.PlayFootstep();
                    _footstepCooldown = FootstepInterval;   // 第六轮：更急促，5u/s跑动约4.5步/秒，契合角色移速。
                }
            }
            else
            {
                // 反馈 #18：站立呼吸，朝向沿用最后移动时的朝向
                _animTime = 0f;
                _idleTime += Time.deltaTime * 7f;
                int frame = Mathf.Abs(Mathf.FloorToInt(_idleTime)) % 8;
                _sr.sprite = _idleFrames[_facing][frame];
                if (_footstepCooldown > 0.08f) _footstepCooldown = 0.08f;
            }
            _sr.flipX = false;
        }

        /// <summary>方向索引：斜向移动时以左右为优先（|x| >= |y| 就走左右）。</summary>
        private static int DirectionIndex(Vector2 v)
        {
            if (Mathf.Abs(v.x) >= Mathf.Abs(v.y))
                return v.x >= 0f ? DirRight : DirLeft;
            return v.y >= 0f ? DirUp : DirDown;
        }

        private static Vector2 DirectionOf(int dir)
        {
            switch (dir)
            {
                case DirLeft: return Vector2.left;
                case DirRight: return Vector2.right;
                case DirUp: return Vector2.up;
                default: return Vector2.down;
            }
        }

        /// <summary>自动化测试：注入移动方向。</summary>
        public void SetTestInput(Vector2 direction)
        {
            _useTestInput = true;
            _testInput = direction;
        }

        /// <summary>自动化测试：触发一次冲刺。</summary>
        public void TestDodge()
        {
            TryDodge();
        }

        /// <summary>受击时由 PlayerCombat 调用：沿方向 direction（攻击者→玩家）击退并向上击飞。</summary>
        public void BeginHitKnockback(Vector2 direction, float distance, float duration, float height)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            _hitKnockActive = true;
            _hitKnockElapsed = 0f;
            _hitKnockDuration = Mathf.Max(0.02f, duration);
            _hitKnockDir = direction.normalized;
            _hitKnockDistance = distance;
            _hitKnockHeight = height;
            _hitKnockOffset = Vector2.zero;
            _velocity = Vector2.zero;
            if (_rb != null) _rb.linearVelocity = Vector2.zero;
            if (_dodging) _dodging = false;
        }

        /// <summary>死亡停顿期间冻结刚体速度并取消失控动作；不改变位置，等待复活时统一Teleport。</summary>
        public void FreezeMotion()
        {
            _hitKnockActive = false;
            _hitKnockOffset = Vector2.zero;
            _dodging = false;
            _velocity = Vector2.zero;
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
                _rb.angularVelocity = 0f;
            }
        }

        /// <summary>
        /// 原子化传送（回初始房复活/切层/读档）：同时写Rigidbody2D.position与Transform.position，
        /// 清除速度、残留击飞/冲刺与受击颜色，并临时关闭插值同步物理，下一FixedUpdate再恢复。
        /// 只改Transform会让带插值的Rigidbody在后续帧把视觉位置插值回旧的死亡地点，造成“HUD显示初始房但人站在空地图里”。
        /// </summary>
        public void Teleport(Vector2 position)
        {
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            _dodging = false;
            _dodgeTimer = 0f;
            _dodgeInvulnUntil = 0f;
            _hitKnockActive = false;
            _hitKnockElapsed = 0f;
            _hitKnockOffset = Vector2.zero;
            _velocity = Vector2.zero;
            _input = Vector2.zero;
            if (_useTestInput) _testInput = Vector2.zero;
            _animTime = 0f;
            _idleTime = 0f;
            _dashPoseUntil = 0f;
            _footstepCooldown = 0f;
            if (_sr != null) _sr.color = Color.white;
            if (_rb == null)
            {
                transform.position = new Vector3(position.x, position.y, transform.position.z);
                return;
            }
            if (!_restoreInterpolationAfterTeleport)
            {
                _interpolationBeforeTeleport = _rb.interpolation;
                _restoreInterpolationAfterTeleport = true;
            }
            _rb.interpolation = RigidbodyInterpolation2D.None;
            _rb.linearVelocity = Vector2.zero;
            _rb.angularVelocity = 0f;
            _rb.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            Physics2D.SyncTransforms();
        }

        /// <summary>
        /// 第七轮 #2：让角色临时摆出冲刺贴图（给长枪 E 的冲刺式突刺用）。
        /// 不给无敌、不消耗冲刺次数，只是表现层。
        /// </summary>
        public void PlayDashPose(Vector2 dir, float duration)
        {
            _facing = DirectionIndex(dir);
            _dashPoseUntil = Time.time + Mathf.Max(0.01f, duration);
            if (_sr != null)
            {
                _sr.sprite = _dashFrames[_facing];
                _sr.flipX = false;
            }
        }
    }
}
