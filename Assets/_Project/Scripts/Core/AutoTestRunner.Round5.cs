// AutoTestRunner.Round5.cs
// 回归：真实移动中受致死攻击 → 1.5秒死亡停顿 → 回初始房复活，必须恢复整张地图与物理位置同步，而不是只剩角色/UI在空背景里。
using System.Collections;
using UnityEngine;
using Kitbash.Combat;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _round5Failures;

        private void Round5Expect(bool ok, string label)
        {
            if (ok) return;
            _round5Failures++;
            Debug.LogError("[Round5Test] FAIL " + label);
        }

        private IEnumerator RunRound5DeathReviveChecks()
        {
            _round5Failures = 0;
            var combat = _boot.Combat;
            var rb = _player.GetComponent<Rigidbody2D>();
            _boot.AddGold(123);
            var lobbyBeforeDeath = GameObject.Find("Lobby");
            int lobbyInstanceBefore = lobbyBeforeDeath != null ? lobbyBeforeDeath.GetInstanceID() : 0;

            // 模拟真实玩家：进入地牢后正在向右跑，被致死的带方向攻击命中（不是无速度的测试直杀）。
            _boot.EnterDungeon();
            yield return new WaitForSeconds(0.85f);
            _player.SetTestInput(Vector2.right);
            yield return new WaitForSeconds(0.32f);
            Vector2 movingVelocity = rb.linearVelocity;
            Vector3 deathPosition = _player.transform.position;
            Vector2 deathPhysics = rb.position;
            float speedAtDeath = movingVelocity.magnitude;
            int hpBefore = combat.Health.Current;
            combat.TakeHit(99999f, (Vector2)deathPosition + Vector2.right * 0.25f);
            yield return null;
            _player.SetTestInput(Vector2.zero);
            bool deathStarted = _boot.IsDying && combat.Health.IsDead;
            float tDeath = Time.time;
            while (_boot.IsDying && Time.time - tDeath < 3f) yield return null;
            // 多等两帧：覆盖 Rigidbody2D 插值/物理同步在复活之后的下一次 FixedUpdate/LateUpdate。
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();

            Vector3 spawn = _boot.LobbySpawnPoint;
            Vector3 visual = _player.transform.position;
            Vector2 physics = rb.position;
            int lobbySprites = _boot.ActiveLobbySpriteCount;
            float visualErr = Vector2.Distance(visual, spawn);
            float physicsErr = Vector2.Distance(physics, spawn);
            float visualPhysicsErr = Vector2.Distance(visual, physics);
            var cam = Camera.main;
            float camFollowErr = cam != null ? Vector2.Distance(cam.transform.position, (Vector2)visual) : 99f;
            bool mapVisible = lobbySprites > 50;
            bool playerInLobby = visualErr < 0.01f && Vector2.Distance(visual, deathPosition) > 1f;
            bool physicsSynced = physicsErr < 0.01f && visualPhysicsErr < 0.01f;
            bool rest = rb.linearVelocity.sqrMagnitude < 0.0001f;
            bool alive = combat.Health.Current > 0 && _boot.Combat.enabled && _player.enabled && !_boot.IsDying;
            bool hudLobby = _boot.Hud.LayerLabelText == "初始房" && _boot.Hud.GoldLabelText == "金币 0";
            bool cameraOnPlayer = camFollowErr < 0.08f;
            var lobbyAfter = GameObject.Find("Lobby");
            bool lobbyRebuilt = lobbyAfter != null && lobbyAfter.GetInstanceID() != lobbyInstanceBefore && lobbyAfter.activeInHierarchy;
            Round5Expect(deathStarted && mapVisible && playerInLobby && physicsSynced && rest && alive && hudLobby && cameraOnPlayer && lobbyRebuilt,
                "致死受击后回初始房：重建并显示整张大厅地图，角色Transform与Rigidbody2D同步到出生点、速度/击飞状态清零、相机跟随且HUD/生命正常");
            Debug.Log(string.Format("[Round5Test] deathRevive deathStarted={0} hpAtDeath {1}->{2} movedBeforeDeath={3:F3}u speed={4:F2}u/s | lobbyRebuilt={5} lobbySprites={6} spawn=({7:F2},{8:F2}) visual=({9:F2},{10:F2}) rb=({11:F2},{12:F2}) err visual={13:F5} physics={14:F5} visualVsPhysics={15:F5} velocity={16:F5} | alive={17} hudLobby={18} cameraErr={19:F4}",
                deathStarted, hpBefore, combat.Health.Current, Vector2.Distance(deathPosition, spawn), speedAtDeath, lobbyRebuilt, lobbySprites,
                spawn.x, spawn.y, visual.x, visual.y, physics.x, physics.y, visualErr, physicsErr, visualPhysicsErr,
                rb.linearVelocity.magnitude, alive, hudLobby, camFollowErr));

            // 复活后不是“卡死的贴图”：在大厅内能正常响应输入移动，然后归位。
            _player.SetTestInput(Vector2.left);
            yield return new WaitForSeconds(0.18f);
            _player.SetTestInput(Vector2.zero);
            float movedAfterRevive = Vector2.Distance(_player.transform.position, spawn);
            bool canMove = movedAfterRevive > 0.08f && lobbySprites > 50 && _boot.ActiveLobbySpriteCount > 50;
            Round5Expect(canMove, "复活后角色应能在大厅正常移动，地图持续可见，不卡死在空白场景");
            Debug.Log(string.Format("[Round5Test] postRevive moveInLobby={0:F3}u lobbySprites={1} hp={2}/{3} gold={4} label={5} result={6}",
                movedAfterRevive, _boot.ActiveLobbySpriteCount, combat.Health.Current, combat.Health.Max,
                _boot.Gold, _boot.Hud.LayerLabelText, canMove ? "PASS" : "FAIL"));
            _player.Teleport(spawn);
            yield return new WaitForSeconds(0.35f);
            Shot("24_death_lobby");
            yield return null;
            Debug.Log("[Round5Test] done failures=" + _round5Failures);
        }
    }
}
