// PlayerController.cs
// 作用：玩家的移动手感与表现——加速度/减速度、0.4 秒翻滚（全程无敌 + 贴图转一圈）、正面踏步动画。
// 技巧：速度用 MoveTowards 逼近目标速度，起步与急停都有缓冲；翻滚期间锁定方向与速度，结束时复位旋转。
using UnityEngine;

namespace Kitbash
{
    /// <summary>玩家移动、翻滚与动画。</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("移动手感")]
        [Tooltip("最大移动速度（单位/秒）")]
        public float moveSpeed = 5f;
        [Tooltip("起步加速度（越大越跟手）")]
        public float acceleration = 40f;
        [Tooltip("松开按键后的减速度")]
        public float deceleration = 55f;

        [Header("翻滚（4.1）")]
        [Tooltip("翻滚持续时间，全程无敌")]
        public float dodgeDuration = 0.4f;
        [Tooltip("翻滚速度")]
        public float dodgeSpeed = 10f;
        [Tooltip("可连续翻滚次数")]
        public int maxDodgeCharges = 2;
        [Tooltip("两次翻滚用尽后的冷却")]
        public float dodgeRechargeDelay = 1f;

        private Rigidbody2D _rb;
        private SpriteRenderer _sr;
        /// <summary>人物贴图所在的节点：翻滚只转它，武器不跟随（反馈 #8）。</summary>
        private Transform _visual;
        private Sprite _idle;
        private Sprite[] _walkFrames;

        private Vector2 _input;
        private Vector2 _velocity;
        private bool _dodging;
        private float _dodgeTimer;
        private Vector2 _dodgeDir;
        private int _charges;
        private float _rechargeTimer;
        private float _animTime;

        // 自动化测试注入
        private bool _useTestInput;
        private Vector2 _testInput;

        public bool IsInvulnerable => _dodging;
        public int DodgeCharges => _charges;
        public bool IsDodging => _dodging;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _sr = GetComponentInChildren<SpriteRenderer>();
            _visual = _sr != null ? _sr.transform : null;

            _walkFrames = new[]
            {
                PixelArt.PlayerFront(0),
                PixelArt.PlayerFront(1),
                PixelArt.PlayerFront(2),
                PixelArt.PlayerFront(3)
            };
            _idle = _walkFrames[0];
            _sr.sprite = _idle;
            _sr.flipX = false;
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
                float t = 1f - Mathf.Clamp01(_dodgeTimer / dodgeDuration);
                // 翻滚：只转人物贴图（Body 子节点），武器挂在根节点上因此不跟着滚动（反馈 #8）
                if (_visual != null && _visual != transform)
                {
                    _visual.localRotation = Quaternion.Euler(0f, 0f, -360f * t);
                }
                else
                {
                    transform.rotation = Quaternion.Euler(0f, 0f, -360f * t);
                }

                if (_dodgeTimer <= 0f)
                {
                    _dodging = false;
                    ResetVisualRotation();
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

            Vector2 dir = _input.sqrMagnitude > 0.01f ? _input : Vector2.right;
            _dodgeDir = dir.normalized;
            _dodging = true;
            _dodgeTimer = dodgeDuration;
            _charges--;
            ResetVisualRotation();
        }

        /// <summary>把翻滚旋转复位（只动人物贴图节点，不碰根节点朝向）。</summary>
        private void ResetVisualRotation()
        {
            if (_visual != null && _visual != transform) _visual.localRotation = Quaternion.identity;
            transform.rotation = Quaternion.identity;
        }

        private void UpdateAnimation()
        {
            if (_dodging) return;

            if (_input.sqrMagnitude > 0.01f)
            {
                _animTime += Time.deltaTime * 10f;
                int frame = Mathf.Abs(Mathf.FloorToInt(_animTime)) % 4;
                _sr.sprite = _walkFrames[frame];
            }
            else
            {
                _animTime = 0f;
                _sr.sprite = _idle;
            }
            _sr.flipX = false;
        }

        /// <summary>自动化测试：注入移动方向。</summary>
        public void SetTestInput(Vector2 direction)
        {
            _useTestInput = true;
            _testInput = direction;
        }

        /// <summary>自动化测试：触发一次翻滚。</summary>
        public void TestDodge()
        {
            TryDodge();
        }
    }
}

