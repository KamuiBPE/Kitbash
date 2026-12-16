// EnemyRoom.cs
// 作用：房间级怪物管理——玩家进入房间才激活（10.2），第六轮反馈 #4 改成「分批刷新」：
//       一个房间同时最多 4~6 只，活着的数量 <= 4 时才把剩下的补出来，出生点离玩家至少 4 单位；
//       炸弹预警、箭矢、Boss 也在这个文件里。
// 技巧：怪物在层加载时就创建好但保持 SetActive(false)（不显示贴图、不跑逻辑），轮到它出场时才点亮。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Kitbash.Combat;

namespace Kitbash.Enemies
{
    /// <summary>一个怪物房间的激活器 / 刷新器。</summary>
    public class EnemyRoom : MonoBehaviour
    {
        public Rect Rect;
        public readonly List<EnemyBrain> Enemies = new List<EnemyBrain>();
        public bool Activated;
        public bool IsBossRoom;

        private Transform _player;
        private PlayerCombat _combat;
        private readonly List<EnemyBrain> _spawned = new List<EnemyBrain>();
        private int _spawnIndex;
        private int _spawnCap = 4;
        private float _spawnTimer;

        /// <summary>同时存在的小怪上限（4~6，进房时随机）。</summary>
        public int SpawnCap => _spawnCap;

        /// <summary>已经出场过的小怪数量（调试/验收用）。</summary>
        public int SpawnedCount => _spawnIndex;

        public void Setup(Rect rect, List<EnemyBrain> enemies, Transform player, PlayerCombat combat,
            bool isBossRoom = false)
        {
            Rect = rect;
            Enemies.Clear();
            Enemies.AddRange(enemies);
            _player = player;
            _combat = combat;
            IsBossRoom = isBossRoom;
        }

        private void Update()
        {
            if (_player == null || Time.timeScale == 0f) return;

            if (!Activated)
            {
                if (!Rect.Contains(_player.position)) return;
                Activated = true;

                if (IsBossRoom)
                {
                    // Boss 房：进房即激活（房间里只有 Boss）
                    for (int i = 0; i < Enemies.Count; i++) SpawnOne(i, true);
                    _spawnIndex = Enemies.Count;
                    return;
                }

                // 第六轮反馈 #4：本房间同时上限随机 4~6 只，先出一批
                int seed = Mathf.RoundToInt(Rect.center.x * 73856093f) ^ Mathf.RoundToInt(Rect.center.y * 19349663f);
                _spawnCap = new System.Random(seed).Next(4, 7);
                _spawnTimer = 0.35f;
                Refill(true);
                return;
            }

            if (IsBossRoom) return;

            // 第六轮反馈 #4：只有活着的数量 <= 4 时，才补充刷新剩下的
            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer > 0f) return;
            _spawnTimer = 0.35f;
            if (AliveCount() <= 4) Refill(false);
        }

        private int AliveCount()
        {
            int n = 0;
            for (int i = 0; i < _spawned.Count; i++)
            {
                var e = _spawned[i];
                if (e == null) continue;
                if (e.Health == null || !e.Health.IsDead) n++;
            }
            return n;
        }

        /// <summary>把还没出场的补到上限；补充档（initial=false）只在当前存活 <= 4 时补。</summary>
        private void Refill(bool initial)
        {
            int alive = AliveCount();
            while (_spawnIndex < Enemies.Count && alive < _spawnCap)
            {
                if (!initial && alive > 4) break;
                SpawnOne(_spawnIndex, false);
                _spawnIndex++;
                alive++;
            }
        }

        private void SpawnOne(int index, bool boss)
        {
            var enemy = Enemies[index];
            if (enemy == null) return;

            Vector2 pos = boss ? (Vector2)enemy.transform.position : PickSpawnPosition();
            enemy.transform.position = pos;
            enemy.gameObject.SetActive(true);
            enemy.Activate(_player, _combat);
            _spawned.Add(enemy);

            if (!boss) CombatVisuals.Ring(pos, new Color(1f, 0.45f, 0.35f, 0.85f));
        }

        /// <summary>出生点：房间内随机，离玩家至少 4 单位、离已出场的小怪至少 1 单位。</summary>
        private Vector2 PickSpawnPosition()
        {
            const float margin = 1.2f;
            float xMin = Rect.xMin + margin, xMax = Rect.xMax - margin;
            float yMin = Rect.yMin + margin, yMax = Rect.yMax - margin;
            if (xMax <= xMin || yMax <= yMin) return Rect.center;

            Vector2 playerPos = _player.position;
            Vector2 best = Rect.center;
            float bestDist = -1f;

            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector2 p = new Vector2(Random.Range(xMin, xMax), Random.Range(yMin, yMax));

                bool crowd = false;
                for (int i = 0; i < _spawned.Count; i++)
                {
                    var e = _spawned[i];
                    if (e == null || (e.Health != null && e.Health.IsDead)) continue;
                    if (Vector2.Distance(p, e.transform.position) < 1.0f) { crowd = true; break; }
                }
                if (crowd) continue;

                float d = Vector2.Distance(p, playerPos);
                if (d >= 4f) return p;
                if (d > bestDist) { bestDist = d; best = p; }
            }
            // 实在找不到够远的点（房间很小）就退而求其次取离玩家最远的候选
            return best;
        }
    }

    /// <summary>炸弹落点警告：红色圆形预警，外圈半径 = 实际爆炸半径，2 秒后爆炸。</summary>
    public class BombWarning : MonoBehaviour
    {
        private float _duration = 2f;
        private float _radius = 1.6f;
        private int _damage = 5;
        private PlayerCombat _combat;
        private float _elapsed;

        public static BombWarning Spawn(Vector2 position, float duration, float radius, int damage, PlayerCombat combat)
        {
            var go = new GameObject("BombWarning");
            go.transform.position = position;

            var warning = go.AddComponent<BombWarning>();
            warning._duration = duration;
            warning._radius = radius;
            warning._damage = damage;
            warning._combat = combat;

            // 第六轮反馈 #16：圆形预警与爆炸半径完全一致（外圈 = radius），内部填充随时间长满
            CombatWarnings.Circle(position, radius, duration, new Color(1f, 0.25f, 0.2f, 1f));
            return warning;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed < _duration) return;

            if (_combat != null &&
                Vector2.Distance(transform.position, _combat.transform.position) <= _radius)
            {
                _combat.TakeHit(_damage);
            }

            CombatVisuals.Ring(transform.position, new Color(1f, 0.5f, 0.2f, 1f));
            Destroy(gameObject);
        }
    }

    /// <summary>弓箭飞行物（第六轮反馈 #9：用自绘的 32×32 箭矢贴图）。</summary>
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

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.ArrowSprite();
            sr.color = Color.white;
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
                Vector2.Distance(transform.position, _combat.transform.position) <= 0.4f)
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
            // 第七轮 #7：Boss 弹幕同样用「两条红色平行线 + 红色滤镜」的 10×1 矩形预警
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                Vector2 dir = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
                CombatWarnings.RectDirection(transform.position, dir, 10f, 1f, 0.4f,
                    new Color(1f, 0.25f, 0.9f, 1f));
            }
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
            CombatWarnings.Circle(transform.position, 3f, 0.8f, new Color(1f, 0.25f, 0.25f, 1f));
            yield return new WaitForSeconds(0.8f);
            if (Renderer != null) Renderer.color = Color.white;
            if (Health.IsDead) yield break;

            if (Vector2.Distance(transform.position, Player.position) <= 3f) HitPlayer(AttackDamage);
            CombatVisuals.Ring(transform.position, new Color(1f, 0.5f, 0.2f, 1f));
        }
    }
}
