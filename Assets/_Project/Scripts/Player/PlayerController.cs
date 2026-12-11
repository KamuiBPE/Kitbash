// PlayerController.cs
// 作用：M1 的玩家控制——八向移动、鼠标四象限朝向、0.8 秒全程无敌的闪避（可二连，二连后 1 秒冷却）。
// 技巧：Rigidbody2D 负责与墙体碰撞；朝向只切两套贴图 + flipX，得到策划案 4.4 的四个形象；计时全部用 deltaTime。
using UnityEngine;

namespace Kitbash
{
    /// <summary>
    /// 玩家移动与闪避。所有参数默认值取自策划案 4.1 / 4.4 / 4.5。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("移动")]
        [Tooltip("常规移动速度（单位/秒，1 单位=32px）")]
        public float moveSpeed = 3.5f;

        [Header("闪避（策划案 4.1）")]
        [Tooltip("闪避动作持续时间，全程无敌")]
        public float dodgeDuration = 0.8f;
        [Tooltip("闪避位移速度")]
        public float dodgeSpeed = 9f;
        [Tooltip("可连续闪避次数")]
        public int maxDodgeCharges = 2;
        [Tooltip("两次闪避用尽后的内置冷却")]
        public float dodgeRechargeDelay = 1f;

        // 运行时状态
        private Rigidbody2D _rb;
        private SpriteRenderer _sr;
        private Camera _cam;
        private Sprite _frontSprite;
        private Sprite _backSprite;

        private Vector2 _input;
        private bool _dodging;
        private float _dodgeTimer;
        private Vector2 _dodgeDir;
        private int _charges;
        private float _rechargeTimer;
        private bool _facingFront = true;

        // 自动化测试用：允许外部直接注入移动/瞄准，避免依赖窗口焦点与真实键鼠
        private bool _useTestInput;
        private Vector2 _testInput;
        private bool _useTestAim;
        private Vector2 _testAimWorld;

        /// <summary>闪避中 = 全程无敌（后续受击判定直接读这个属性）。</summary>
        public bool IsInvulnerable => _dodging;
        /// <summary>剩余闪避次数，HUD 与后续 UI 使用。</summary>
        public int DodgeCharges => _charges;
        public bool IsDodging => _dodging;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _sr = GetComponentInChildren<SpriteRenderer>();
            _cam = Camera.main;
            _frontSprite = PixelArt.PlayerSprite(true);
            _backSprite = PixelArt.PlayerSprite(false);
            _sr.sprite = _frontSprite;
            _charges = maxDodgeCharges;
        }

        private void Update()
        {
            ReadMoveInput();
            UpdateFacing();
            UpdateDodge();
        }

        private void FixedUpdate()
        {
            // 闪避时沿锁定方向冲刺，否则按输入移动
            _rb.linearVelocity = _dodging ? _dodgeDir * dodgeSpeed : _input * moveSpeed;
        }

        /// <summary>读取 WASD / 方向键，归一化，避免斜向速度更快。</summary>
        private void ReadMoveInput()
        {
            // 自动化测试模式：直接使用注入的方向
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

        /// <summary>
        /// 鼠标四象限决定朝向（策划案 4.4）：
        /// 指针在角色上方 = 背对，下方 = 正对；右侧则水平翻转贴图。
        /// </summary>
        private void UpdateFacing()
        {
            Vector2 mouseWorld;
            if (_useTestAim)
            {
                mouseWorld = _testAimWorld;
            }
            else
            {
                if (_cam == null) _cam = Camera.main;
                if (_cam == null) return;
                mouseWorld = _cam.ScreenToWorldPoint(Input.mousePosition);
            }

            bool front = mouseWorld.y < transform.position.y;
            bool lookRight = mouseWorld.x > transform.position.x;

            if (front != _facingFront)
            {
                _facingFront = front;
                _sr.sprite = front ? _frontSprite : _backSprite;
            }
            // 贴图默认朝左，因此朝右时翻转
            _sr.flipX = lookRight;
        }

        /// <summary>Shift 触发闪避：有次数且不在闪避中才生效；次数用尽后开始 1 秒冷却。</summary>
        private void UpdateDodge()
        {
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            {
                TryDodge();
            }

            if (_dodging)
            {
                _dodgeTimer -= Time.deltaTime;
                if (_dodgeTimer <= 0f)
                {
                    _dodging = false;
                    if (_charges <= 0) _rechargeTimer = dodgeRechargeDelay;
                }
            }
            else if (_rechargeTimer > 0f)
            {
                _rechargeTimer -= Time.deltaTime;
                if (_rechargeTimer <= 0f) _charges = maxDodgeCharges;
            }
        }

        public void TryDodge()
        {
            if (_dodging || _charges <= 0) return;

            // 有输入就朝输入方向闪，否则朝当前朝向
            Vector2 dir = _input.sqrMagnitude > 0.01f ? _input : new Vector2(_sr.flipX ? 1f : -1f, 0f);
            _dodgeDir = dir.normalized;
            _dodging = true;
            _dodgeTimer = dodgeDuration;
            _charges--;
        }

        /// <summary>自动化测试：注入移动方向（Vector2.zero 表示停下）。</summary>
        public void SetTestInput(Vector2 direction)
        {
            _useTestInput = true;
            _testInput = direction;
        }

        /// <summary>自动化测试：注入瞄准点，直接决定四向朝向。</summary>
        public void SetTestAimWorld(Vector2 worldPoint)
        {
            _useTestAim = true;
            _testAimWorld = worldPoint;
        }
    }
}
