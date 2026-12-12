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

        /// <summary>命中半径（世界单位）。第五轮反馈 #1：贴图放大到 64×64 = 2 单位，判定同步放宽。</summary>
        private const float HitRadius = 1.5f;

        private Vector2 _dir;
        private float _range;
        private float _travelled;
        private float _mult;
        private PlayerCombat _owner;
        private readonly HashSet<CombatTarget> _hit = new HashSet<CombatTarget>();

        /// <summary>发射一道剑气。range 用世界单位（调用方把像素换算好）。</summary>
        public static CrescentWave Spawn(Vector2 origin, Vector2 direction, float range, float mult, PlayerCombat owner)
        {
            var go = new GameObject("CrescentWave");
            go.transform.position = origin;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.CrescentSprite();
            sr.sortingOrder = 22;
            // 反馈 #1：实色，不做半透明（贴图本身也已改成全不透明）
            sr.color = Color.white;

            var wave = go.AddComponent<CrescentWave>();
            wave._dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            wave._range = Mathf.Max(0.5f, range);
            wave._mult = mult;
            wave._owner = owner;

            // 贴图凸面朝 +X，转到飞行方向 → 凸面对准鼠标指针（反馈 #1）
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

            // 反馈 #1：不在半路淡出、碰到怪也不消失，一直飞到终点才销毁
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
