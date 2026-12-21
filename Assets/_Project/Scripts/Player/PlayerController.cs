// PlayerController.cs
// 作用：玩家的移动手感与表现——加速度/减速度、0.4 秒冲刺（全程无敌）。
// 第六轮（v1.13）：
//   #17 翻滚改成「冲刺」：冲刺期间显示对应方向的自绘冲刺贴图，结束后才恢复跑动/站立；
//   #18 站立时播放 8 帧呼吸动画，朝向沿用上一次移动/松手时的朝向；
//   #19 奔跑改为四向 8 帧动画，斜向移动优先按左右方向。
// 技巧：速度用 MoveTowards 逼近目标速度，起步与急停都有缓冲；冲刺期间锁定方向与速度。
using UnityEngine;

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
        private int _facing = DirDown;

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
            if (_dodging || _charges <= 0) return;

            Vector2 dir = _input.sqrMagnitude > 0.01f ? _input : DirectionOf(_facing);
            _dodgeDir = dir.normalized;
            _dodging = true;
            _dodgeTimer = dodgeDuration;
            _dodgeInvulnUntil = Time.time + dodgeInvincibleDuration;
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
            }
            else
            {
                // 反馈 #18：站立呼吸，朝向沿用最后移动时的朝向
                _animTime = 0f;
                _idleTime += Time.deltaTime * 7f;
                int frame = Mathf.Abs(Mathf.FloorToInt(_idleTime)) % 8;
                _sr.sprite = _idleFrames[_facing][frame];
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
