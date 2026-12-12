// CrescentWave.cs
// 作用：骑士剑蓄力重击的飞行道具——向鼠标方向发射一道月牙剑气，有飞行速度，
//       沿途碰到的每个敌人各结算一次伤害，飞满设定距离后消失（反馈 #7）。
// 技巧：每个目标只结算一次（HashSet 去重），避免高速飞行时同一帧多次命中；
//       射程用「像素」配置（160 px / PPU 32 = 5 世界单位），方便按你的手感再调。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>月牙剑气：直线飞行 + 路径伤害。</summary>
    public class CrescentWave : MonoBehaviour
    {
        /// <summary>飞行速度（世界单位/秒）。</summary>
        public const float Speed = 16f;

        /// <summary>命中半径（世界单位）。月牙贴图 32×32 = 1 单位，取 0.9 略微宽松。</summary>
        private const float HitRadius = 0.9f;

        private Vector2 _dir;
        private float _range;
        private float _travelled;
        private float _mult;
        private PlayerCombat _owner;
        private SpriteRenderer _sr;
        private readonly HashSet<CombatTarget> _hit = new HashSet<CombatTarget>();

        /// <summary>发射一道剑气。range 用世界单位（调用方把像素换算好）。</summary>
        public static CrescentWave Spawn(Vector2 origin, Vector2 direction, float range, float mult, PlayerCombat owner)
        {
            var go = new GameObject("CrescentWave");
            go.transform.position = origin;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.CrescentSprite();
            sr.sortingOrder = 22;
            sr.color = new Color(0.8f, 0.92f, 1f, 1f);

            var wave = go.AddComponent<CrescentWave>();
            wave._dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            wave._range = Mathf.Max(0.5f, range);
            wave._mult = mult;
            wave._owner = owner;
            wave._sr = sr;

            // 月牙开口朝右，转到飞行方向
            float angle = Mathf.Atan2(wave._dir.y, wave._dir.x) * Mathf.Rad2Deg;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            return wave;
        }

        private void Update()
        {
            float step = Speed * Time.deltaTime;
            step = Mathf.Min(step, _range - _travelled);
            if (step <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            transform.position += (Vector3)(_dir * step);
            _travelled += step;

            HitAlongPath();

            // 越远越淡，飞行结束自然消失
            Color c = _sr.color;
            c.a = Mathf.Clamp01(1f - _travelled / _range);
            _sr.color = c;

            if (_travelled >= _range - 1e-4f) Destroy(gameObject);
        }

        private void HitAlongPath()
        {
            Vector2 pos = transform.position;
            var snapshot = new List<CombatTarget>(CombatTarget.All);

            for (int i = 0; i < snapshot.Count; i++)
            {
                var target = snapshot[i];
                if (target == null || _hit.Contains(target)) continue;
                if (target.Health == null || target.Health.IsDead) continue;
                if (Vector2.Distance(target.transform.position, pos) > HitRadius) continue;

                _hit.Add(target);
                if (_owner != null) _owner.HitTargetDirect(target, _mult, true);
            }
        }
    }
}
