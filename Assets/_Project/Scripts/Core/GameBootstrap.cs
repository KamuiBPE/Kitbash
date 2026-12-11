// GameBootstrap.cs
// 作用：M2 的运行入口——搭相机/灯光/玩家，然后按层生成地图、放置传送门、驱动层间切换。
// 技巧：场景仍然只有一个 Bootstrap 物体，地图全部由 RoomGraph + LevelBuilder 在运行时生成，结果可复现。
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Kitbash.Map;
using Kitbash.UI;
using Kitbash.Weapons;
using Kitbash.Combat;

namespace Kitbash
{
    /// <summary>游戏入口与层流程。</summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Header("调试")]
        [Tooltip("勾选后使用固定种子，方便复现同一张地图")]
        public bool useFixedSeed;
        public int fixedSeed = 20261211;

        private Camera _camera;
        private PlayerController _player;
        private MinimapUI _minimap;
        private HudDebug _hud;

        private Transform _levelRoot;
        private Transform _portal;
        private RoomGraph _graph;

        private Transform _lobbyRoot;
        private Transform _lobbyPortal;
        private Vector3 _lobbySpawn;
        private Vector3[] _rackPositions;
        private bool _inLobby = true;

        private WeaponRuntime _weapon;
        private WeaponView _weaponView;
        private InventoryModel _inventory;
        private InventoryUI _inventoryUI;
        private Health _playerHealth;
        private PlayerCombat _combat;
        private readonly System.Random _debugRng = new System.Random(20261211);

        private int _seed;
        private int _layer = 1;
        private bool _merchantSeen;
        private bool _chestSeen;

        private void Awake()
        {
            Application.targetFrameRate = 60;

            BuildCameraAndLight();
            BuildPlayer();
            BuildHud();
            SetupWeapon();
            SetupInventory();

            _minimap = gameObject.AddComponent<MinimapUI>();
            _minimap.Player = _player;

            EnterLobby();
            TryStartAutoTest();
        }

        private void Update()
        {
            if (_player == null) return;

            // 初始房：走到武器架旁按 F 选武器；走到入口门旁按 F 进入地牢
            if (_inLobby)
            {
                if (Input.GetKeyDown(KeyCode.F))
                {
                    if (TryPickRack()) return;
                    if (_lobbyPortal != null &&
                        Vector2.Distance(_player.transform.position, _lobbyPortal.position) <= 1.4f)
                    {
                        EnterDungeon();
                        return;
                    }
                }
                return;
            }

            // 地牢内：站在出口传送门旁按 F 进入下一层；数字键 1/2/3 是调试换武器
            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectWeapon(WeaponType.KnightSword);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectWeapon(WeaponType.Spear);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectWeapon(WeaponType.Axe);
            if (Input.GetKeyDown(KeyCode.F1)) DebugGrantPart();
            if (Input.GetKeyDown(KeyCode.F2)) DebugGrantGem();

            // 背包打开时隐藏小地图，避免盖住 UI
            if (_minimap != null) _minimap.Visible = !_inventoryUI.IsOpen;

            if (_portal == null) return;
            if (Vector2.Distance(_player.transform.position, _portal.position) > 1.3f) return;
            if (Input.GetKeyDown(KeyCode.F)) NextLayer();
        }

        /// <summary>站在武器架旁按 F：把整套武器换成该类型（策划案 3.7）。</summary>
        private bool TryPickRack()
        {
            if (_rackPositions == null) return false;
            for (int i = 0; i < _rackPositions.Length; i++)
            {
                if (Vector2.Distance(_player.transform.position, _rackPositions[i]) > 0.9f) continue;
                SelectWeapon((WeaponType)i);
                return true;
            }
            return false;
        }

        /// <summary>换武器：整套四个部位都换成同一种武器类型，外观立即刷新。</summary>
        public void SelectWeapon(WeaponType type)
        {
            _weapon = WeaponFactory.CreateDefault(type);
            if (_weaponView != null) _weaponView.SetWeapon(_weapon);
            if (_inventory != null) _inventory.ReplaceWeapon(_weapon);
            if (_combat != null) _combat.SetWeapon(_weapon);
            if (_hud != null) _hud.SetWeapon(_weapon, type);
            Debug.Log("[Weapon] selected " + type);
        }

        public WeaponRuntime Weapon => _weapon;

        /// <summary>背包数据（自动化测试与 M4 掉落使用）。</summary>
        public InventoryModel Inventory => _inventory;

        /// <summary>背包界面（测试用）。</summary>
        public InventoryUI InventoryUI => _inventoryUI;

        /// <summary>战斗控制器（测试用）。</summary>
        public PlayerCombat Combat => _combat;

        private void SetupInventory()
        {
            _inventory = new InventoryModel(_weapon);
            _inventoryUI = gameObject.AddComponent<InventoryUI>();
            _inventoryUI.Model = _inventory;
        }

        /// <summary>在出生点周围放三个练习木桩，M4 用于验证战斗数值（M6 换成真正小怪）。</summary>
        private void SpawnTrainingDummies(RoomNode spawnRoom)
        {
            Vector2[] offsets =
            {
                new Vector2(3f, 1.6f),
                new Vector2(3f, -1.6f),
                new Vector2(-3f, 1.6f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                var go = new GameObject("TrainingDummy_" + i);
                go.transform.SetParent(_levelRoot, false);
                go.transform.position = spawnRoom.Center + offsets[i];

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PixelArt.DummySprite();
                sr.sortingOrder = 9;

                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.8f, 1.2f);

                var health = go.AddComponent<Health>();
                health.Configure(120, true);

                go.AddComponent<CombatTarget>();
                go.AddComponent<TrainingDummy>();
            }
        }

        /// <summary>调试：给背包一颗随机部件（F1）。</summary>
        public void DebugGrantPart()
        {
            var part = WeaponFactory.CreateRandomPart(Mathf.Clamp(_layer, 1, 3), _debugRng);
            bool ok = _inventory.TryAddPart(part);
            Debug.Log("[Inventory] grant part " + part.Weapon + " " + part.Slot + " ok=" + ok);
        }

        /// <summary>调试：给背包一颗随机宝石（F2）。</summary>
        public void DebugGrantGem()
        {
            var gem = WeaponFactory.CreateRandomGem(_debugRng);
            bool ok = _inventory.TryAddGem(gem);
            Debug.Log("[Inventory] grant gem " + gem + " ok=" + ok);
        }

        /// <summary>测试用：给玩家换一把随机武器（验证不同贴图组合）。</summary>
        public void DebugRandomWeapon()
        {
            _weapon = WeaponFactory.CreateRandomWeapon(_layer, new System.Random(System.Environment.TickCount));
            _weaponView.SetWeapon(_weapon);
            _hud.SetWeapon(_weapon, _weapon.Parts[0].Weapon);
        }

        /// <summary>进入初始房（大厅）：建筑一次后常驻，进入地牢时隐藏。</summary>
        private void EnterLobby()
        {
            if (_lobbyRoot == null)
            {
                LevelBuilder.BuiltLobby lobby = LevelBuilder.BuildLobby(transform);
                _lobbyRoot = lobby.Root;
                _lobbyPortal = lobby.Portal;
                _lobbySpawn = lobby.Spawn;
                _rackPositions = lobby.RackPositions;
            }

            _lobbyRoot.gameObject.SetActive(true);
            _inLobby = true;
            _player.transform.position = _lobbySpawn;
            _minimap.Visible = false;
            _hud.SetLobby(true);
        }

        /// <summary>从初始房进入第一层。</summary>
        public void EnterDungeon()
        {
            _inLobby = false;
            if (_lobbyRoot != null) _lobbyRoot.gameObject.SetActive(false);
            _minimap.Visible = true;
            _hud.SetLobby(false);
            StartRun();
        }

        /// <summary>新开一局：随机种子、回到第一层。</summary>
        public void StartRun()
        {
            _seed = useFixedSeed ? fixedSeed : System.Environment.TickCount;
            _layer = 1;
            _merchantSeen = false;
            _chestSeen = false;
            LoadLayer();
        }

        /// <summary>生成当前层的地图，把玩家放到出生点，重置小地图。</summary>
        private void LoadLayer()
        {
            if (_levelRoot != null) Destroy(_levelRoot.gameObject);

            _graph = MapGenerator.Generate(_layer, _seed, _merchantSeen, _chestSeen);
            LevelBuilder.BuiltLevel built = LevelBuilder.Build(_graph, transform);
            _levelRoot = built.Root;
            _portal = built.Portal;

            _player.transform.position = _graph.Get(_graph.SpawnId).Center;

            _combat.SetLayer(_layer);
            SpawnTrainingDummies(_graph.Get(_graph.SpawnId));

            _minimap.SetGraph(_graph);
            _hud.SetInfo(_layer, _seed, _graph);

            Debug.Log(string.Format("[Map] layer={0} seed={1} rooms={2} boss={3}",
                _layer, _seed, _graph.Rooms.Count, _graph.BossId));
        }

        /// <summary>进入下一层；第三层打完回到第一层并换种子（完整流程在 M6 接 Boss）。</summary>
        public void NextLayer()
        {
            _merchantSeen |= HasType(RoomType.Merchant);
            _chestSeen |= HasType(RoomType.Chest);

            _layer++;
            if (_layer > 3)
            {
                _seed = System.Environment.TickCount;
                _layer = 1;
                _merchantSeen = false;
                _chestSeen = false;
            }
            LoadLayer();
        }

        private bool HasType(RoomType type)
        {
            for (int i = 0; i < _graph.Rooms.Count; i++)
            {
                if (_graph.Rooms[i].Type == type) return true;
            }
            return false;
        }

        /// <summary>当前层地图（自动化测试与调试使用）。</summary>
        public RoomGraph Graph => _graph;

        /// <summary>调试/测试：直接跳到指定层（不结算跨层状态）。</summary>
        public void DebugLoadLayer(int layer)
        {
            _layer = Mathf.Clamp(layer, 1, 3);
            LoadLayer();
        }

        // ---------------- 构建 ----------------

        private void BuildCameraAndLight()
        {
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";

            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 360f / 2f / PixelArt.PPU;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(10, 10, 14, 255);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var ppc = camGo.AddComponent<PixelPerfectCamera>();
            ppc.assetsPPU = (int)PixelArt.PPU;
            ppc.refResolutionX = 640;
            ppc.refResolutionY = 360;
            ppc.upscaleRT = true;
            ppc.pixelSnapping = true;
            ppc.cropFrame = PixelPerfectCamera.CropFrame.None;

            var follow = camGo.AddComponent<FollowCamera>();
            follow.depth = -10f;
            _camera = cam;

            var lightGo = new GameObject("GlobalLight2D");
            lightGo.transform.SetParent(transform, false);
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.color = Color.white;
            light.intensity = 1f;
        }

        private void BuildPlayer()
        {
            var go = new GameObject("Player");

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.28f;

            _player = go.AddComponent<PlayerController>();

            // 战斗组件：血量 + 攻击控制器
            _playerHealth = go.AddComponent<Health>();
            _playerHealth.Configure(20, true);
            _combat = go.AddComponent<PlayerCombat>();
            _combat.Controller = _player;
            _combat.Health = _playerHealth;

            var follow = _camera.GetComponent<FollowCamera>();
            if (follow != null) follow.target = go.transform;
        }

        private void BuildHud()
        {
            _hud = gameObject.AddComponent<HudDebug>();
            _hud.Bind(_player);
            _hud.BindCombat(_combat);

            gameObject.AddComponent<ScreenshotHotkey>();
        }

        /// <summary>创建挂在角色右侧的手持武器视图，并给出默认骑士剑（3.7）。</summary>
        private void SetupWeapon()
        {
            var go = new GameObject("Weapon");
            go.transform.SetParent(_player.transform, false);
            go.transform.localPosition = new Vector3(0.55f, 0.1f, 0f);

            _weaponView = go.AddComponent<WeaponView>();
            _weaponView.Build();

            SelectWeapon(WeaponType.KnightSword);
        }

        private void TryStartAutoTest()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "-autotest") continue;
                var tester = gameObject.AddComponent<AutoTestRunner>();
                tester.Bind(_player, this, _minimap);
                Debug.Log("[Kitbash] autotest mode enabled");
                break;
            }
        }
    }
}
