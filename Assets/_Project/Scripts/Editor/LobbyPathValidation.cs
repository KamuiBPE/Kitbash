// LobbyPathValidation.cs
// 作用：验证初始房（大厅 → 侧厅 → 传送门）确实走得通。
// 背景：v1.5 重写大厅时把右侧门洞的中心写成了 yMax-1，开口跑到 y=2..4，
//       而侧厅只覆盖 y=-2..1、顶墙正好在 y=2，于是门洞被侧厅顶墙堵死，玩家永远进不去传送门。
//       光靠看截图很难发现，所以这里用程序验证：沿「大厅中心 → 传送门」采样，用玩家真实半径做重叠检测。
// 用法：batchmode -executeMethod Kitbash.EditorTools.LobbyPathValidation.Run
using UnityEditor;
using UnityEngine;
using Kitbash.Map;

namespace Kitbash.EditorTools
{
    /// <summary>初始房连通性校验。</summary>
    public static class LobbyPathValidation
    {
        /// <summary>玩家 CircleCollider2D 的半径，和 GameBootstrap.BuildPlayer 里保持一致。</summary>
        private const float PlayerRadius = 0.28f;

        public static void Run()
        {
            bool pass = true;

            var parent = new GameObject("LobbyPathCheck");
            var lobby = LevelBuilder.BuildLobby(parent.transform);

            // 新建的 Collider2D 需要同步一次，物理查询才看得到
            Physics2D.SyncTransforms();

            Vector2 from = lobby.Spawn;
            Vector2 to = lobby.Portal.position;
            Debug.Log($"[LobbyPath] spawn={from}  portal={to}  dist={Vector2.Distance(from, to):F2}");

            // 沿直线每 0.1 单位采样，用玩家半径做圆重叠
            float dist = Vector2.Distance(from, to);
            int steps = Mathf.CeilToInt(dist / 0.1f);
            int blocked = 0;

            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, steps == 0 ? 0f : (float)i / steps);
                var hits = Physics2D.OverlapCircleAll(p, PlayerRadius);
                foreach (var h in hits)
                {
                    if (h == null) continue;
                    if (!(h is BoxCollider2D)) continue;
                    blocked++;
                    Debug.Log($"[LobbyPath] 被挡住：point={p}  collider={h.name}  bounds={h.bounds.center}");
                    break;
                }
                if (blocked > 0) break;
            }

            if (blocked == 0)
            {
                Debug.Log("[LobbyPath] 大厅 → 传送门 路径畅通");
            }
            else
            {
                Debug.LogError("[LobbyPath] 大厅 → 传送门 被墙体阻断，初始房不可通关");
                pass = false;
            }

            // 反向确认：门洞确实存在——从大厅内贴近门洞中心往侧厅方向探一步应无遮挡
            Vector2 doorProbe = new Vector2(to.x - 1f, to.y);
            bool doorClear = Physics2D.OverlapCircle(doorProbe, PlayerRadius) == null;
            Debug.Log($"[LobbyPath] 门洞位置 {doorProbe} 是否通畅：{doorClear}");
            if (!doorClear) pass = false;

            Debug.Log("[LobbyPath] 结果 = " + (pass ? "PASS" : "FAIL"));
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
