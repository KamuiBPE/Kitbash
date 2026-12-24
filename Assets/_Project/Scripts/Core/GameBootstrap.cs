// GameBootstrap.cs
// 作用：M2 的运行入口——搭相机/灯光/玩家，然后按层生成地图、放置传送门、驱动层间切换。
// 技巧：场景仍然只有一个 Bootstrap 物体，地图全部由 RoomGraph + LevelBuilder 在运行时生成，结果可复现。
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Kitbash.Map;
using Kitbash.UI;
using Kitbash.Weapons;
using Kitbash.Combat;
using Kitbash.Loot;
using Kitbash.World;
using Kitbash.Enemies;
using Kitbash.Save;

namespace Kitbash
{
    /// <summary>游戏入口与层流程。</summary>
    public class GameBootstrap : MonoBehaviour
    {
        /// <summary>全局入口（掉落、宝箱、交互都需要它）。</summary>
        public static GameBootstrap Instance { get; private set; }

        /// <summary>游戏阶段：主菜单 / 游玩 / 暂停 / 设置 / 角色面板。</summary>
        public enum GamePhase
        {
            MainMenu,
            Playing,
            Paused,
            Settings,
            CharacterPanel
        }

        public GamePhase Phase { get; private set; } = GamePhase.MainMenu;

        private MenuUI _menuUI;
        private GamePhase _settingsReturn = GamePhase.Paused;

        /// <summary>当前金币。</summary>
        public int Gold { get; private set; }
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
        private ForgeUI _forgeUI;
        private Health _playerHealth;
        private PlayerCombat _combat;
        private ShopDialogUI _shopDialog;
        private VictoryDialogUI _victoryDialog;
        private LoadingScreen _loading;
        private BossBrain _boss;
        private Health _bossHealth;
        private Rect _bossRoomRect;
        private bool _bossRoomRectValid;
        private bool _bossBarShown;
        private bool _dying;
        private float _deathTimer;
        private readonly System.Collections.Generic.List<ShopItem> _shopItems = new System.Collections.Generic.List<ShopItem>();
        /// <summary>本层可战斗房间（Monster/Boss）的 EnemyRoom 引用，按 RoomGraph 房间号索引；非战斗房不在表里。</summary>
        private readonly System.Collections.Generic.Dictionary<int, EnemyRoom> _enemyRooms = new System.Collections.Generic.Dictionary<int, EnemyRoom>();
        private readonly System.Random _debugRng = new System.Random(20261211);
        private System.Random _lootRng = new System.Random(1);

        private int _seed;
        private int _layer = 1;
        private int _merchantCount;
        private int _chestCount;
        private bool _forgeGenerated;

        private void Awake()
        {
            Instance = this;
            Sfx.Ensure(gameObject);   // 最先建立音频实例与 AudioListener，后续 UI/战斗才能随时发声
            Application.targetFrameRate = 60;
            // UIFont.Warmup();

            BuildCameraAndLight();
            BuildPlayer();
            BuildHud();
            SetupWeapon();
            SetupInventory();
            _shopDialog = gameObject.AddComponent<ShopDialogUI>();
            _victoryDialog = gameObject.AddComponent<VictoryDialogUI>();
            _loading = gameObject.AddComponent<LoadingScreen>();

            _minimap = gameObject.AddComponent<MinimapUI>();
            _minimap.Player = _player;
            _minimap.Boot = this;

            _menuUI = gameObject.AddComponent<MenuUI>();
            _menuUI.Bind(this);

            EnterMainMenu();
            TryStartAutoTest();

            if (HasArg("-menutest"))
            {
                StartCoroutine(MenuScreenshot());
            }
            if (HasArg("-uitest"))
            {
                StartCoroutine(UiTest());
            }
            if (HasArg("-loadtest"))
            {
                StartCoroutine(LoadTest());
            }
            if (HasArg("-loadingtest"))
            {
                StartCoroutine(LoadingTest());
            }
        }

        private System.Collections.IEnumerator LoadingTest()
        {
            yield return new WaitForSecondsRealtime(0.3f);
            StartNewGame();
            yield return new WaitForSecondsRealtime(0.3f);
            EnterDungeon();
            yield return new WaitForSecondsRealtime(0.2f);
            ShotUi("07_loading");
            yield return new WaitForSecondsRealtime(0.9f);
            ShotUi("08_dungeon_loaded");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        private System.Collections.IEnumerator LoadTest()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            ContinueGame();
            yield return new WaitForSecondsRealtime(0.8f);
            ShotUi("05_loaded");
            Debug.Log(string.Format("[LoadTest] phase={0} layer={1} gold={2} hp={3}/{4} pos={5}",
                Phase, _layer, Gold, _playerHealth.Current, _playerHealth.Max, _player.transform.position));
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        private System.Collections.IEnumerator UiTest()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            StartNewGame();
            yield return new WaitForSecondsRealtime(0.4f);

            Pause();
            yield return new WaitForSecondsRealtime(0.3f);
            ShotUi("01_pause");
            yield return null;

            OpenSettings();
            yield return new WaitForSecondsRealtime(0.3f);
            ShotUi("02_settings");
            yield return null;

            CloseSettings();
            Resume();
            yield return new WaitForSecondsRealtime(0.2f);

            ToggleCharacterPanel();
            yield return new WaitForSecondsRealtime(0.3f);
            ShotUi("03_character");
            yield return null;
            ToggleCharacterPanel();
            yield return new WaitForSecondsRealtime(0.2f);

            SaveGame();
            yield return new WaitForSecondsRealtime(0.3f);
            ShotUi("04_saved");
            yield return null;

            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        private static void ShotUi(string tag)
        {
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots"));
            System.IO.Directory.CreateDirectory(dir);
            string file = System.IO.Path.Combine(dir, "ui_" + tag + ".png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[UiTest] shot -> " + file);
        }

        private static bool HasArg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == name) return true;
            }
            return false;
        }

        private System.Collections.IEnumerator MenuScreenshot()
        {
            yield return new WaitForSecondsRealtime(1.0f);
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots"));
            System.IO.Directory.CreateDirectory(dir);
            string file = System.IO.Path.Combine(dir, "00_mainmenu.png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[MenuTest] shot -> " + file);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        private void Update()
        {
            if (_player == null) return;

            // 菜单类阶段不响应游戏输入
            if (Phase != GamePhase.Playing)
            {
                if (Phase == GamePhase.Paused && Input.GetKeyDown(KeyCode.Escape)) Resume();
                else if (Phase == GamePhase.Settings && Input.GetKeyDown(KeyCode.Escape)) CloseSettings();
                else if (Phase == GamePhase.CharacterPanel &&
                         (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.C))) ToggleCharacterPanel();
                return;
            }

            // 加载动画期间屏蔽输入
            if (_loading != null && _loading.IsShowing)
            {
                if (_hud != null) _hud.Visible = false;
                return;
            }
            // 反馈 #5：Boss 血条只在玩家踏进 Boss 房之后才显示
            UpdateBossBar();
            if (_hud != null && _inventoryUI != null && !_inventoryUI.IsOpen) _hud.Visible = true;

            // 死亡：短暂停顿后回初始房复活
            if (_dying)
            {
                _deathTimer -= Time.deltaTime;
                if (_deathTimer <= 0f) ReviveAtLobby();
                return;
            }

            // 购买对话框 / 胜利弹窗打开时暂停
            if (_shopDialog != null && _shopDialog.IsOpen) return;
            if (_victoryDialog != null && _victoryDialog.IsOpen) return;

            // Esc 暂停 / C 角色面板（背包打开时交给背包处理）
            if (_inventoryUI == null || !_inventoryUI.IsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) { Pause(); return; }
                if (Input.GetKeyDown(KeyCode.C)) { ToggleCharacterPanel(); return; }
            }

            // 商人房内允许出售
            UpdateSellState();

            // 背包打开时隐藏 HUD 与小地图
            if (_inventoryUI != null)
            {
                bool bagOpen = _inventoryUI.IsOpen;
                if (_hud != null) _hud.Visible = !bagOpen;
                if (bagOpen) return;
            }
            if (_forgeUI != null && _forgeUI.IsOpen)
            {
                if (_hud != null) _hud.Visible = false;
                return;
            }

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

            // 地牢内：站在出口传送门旁按 F 进入下一层；数字键 1/2/3/4 是调试换武器
            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectWeapon(WeaponType.KnightSword);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectWeapon(WeaponType.Spear);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectWeapon(WeaponType.Axe);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SelectWeapon(WeaponType.Katana);
            if (Input.GetKeyDown(KeyCode.F1)) DebugGrantPart();
            if (Input.GetKeyDown(KeyCode.F2)) DebugGrantGem();

            // 背包打开时隐藏小地图，避免盖住 UI
            if (_minimap != null) _minimap.Visible = !_inventoryUI.IsOpen;

            // 交互物（宝箱/商店）优先于传送门
            var interactable = InteractableRegistry.Nearest(_player.transform.position, 1.4f);
            _hud.SetPrompt(interactable != null ? interactable.Prompt : string.Empty);
            if (interactable != null)
            {
                if (Input.GetKeyDown(KeyCode.F)) interactable.Interact();
                return;
            }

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
                if (i < WeaponCatalog.AllWeaponTypes.Length) SelectWeapon(WeaponCatalog.AllWeaponTypes[i]);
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
            _forgeUI = gameObject.AddComponent<ForgeUI>();
            _forgeUI.Bind(_inventory, this);
        }

        public ForgeUI ForgeUI => _forgeUI;
        public void OpenForge()
        {
            if (_forgeUI == null || _dying || Phase != GamePhase.Playing) return;
            _forgeUI.Open();
            if (_hud != null) _hud.Visible = false;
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

                var loot = go.AddComponent<LootOnDeath>();
                loot.Layer = _layer;
                loot.Weapon = _weapon;
            }
        }

        /// <summary>按房间类型放置宝箱/商人。</summary>
        private void SpawnRoomObjects(RoomGraph graph)
        {
            for (int i = 0; i < graph.Rooms.Count; i++)
            {
                var room = graph.Rooms[i];
                if (room.Type == RoomType.Chest) CreateChest(room);
                else if (room.Type == RoomType.Merchant) CreateMerchantCamp(room);
                else if (room.Type == RoomType.Forge) CreateForgeRoom(room);
            }
        }

        private void CreateForgeRoom(RoomNode room)
        {
            var circle = new GameObject("ForgeMagicCircle");
            circle.transform.SetParent(_levelRoot, false);
            circle.transform.position = room.Center;
            var csr = circle.AddComponent<SpriteRenderer>();
            csr.sprite = ForgeVisuals.MagicCircle();
            csr.sortingOrder = -20;

            var anvil = new GameObject("ForgeAnvil");
            anvil.transform.SetParent(_levelRoot, false);
            anvil.transform.position = room.Center + new Vector2(0f, 0.35f);
            var asr = anvil.AddComponent<SpriteRenderer>();
            asr.sprite = ForgeVisuals.Anvil();
            asr.sortingOrder = 3;
            var station = anvil.AddComponent<ForgeStation>();
        }

        private void CreateChest(RoomNode room)
        {
            CreateChestAt(room.Center);
        }

        /// <summary>在指定位置生成宝箱（测试/调试用）。</summary>
        public Chest CreateChestAt(Vector2 center)
        {
            var go = new GameObject("Chest");
            go.transform.SetParent(_levelRoot, false);
            go.transform.position = center;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.ChestSprite(false);
            sr.sortingOrder = 6;

            var chest = go.AddComponent<Chest>();
            chest.Layer = _layer;
            return chest;
        }

        /// <summary>测试接口：在玩家旁边生成一个宝箱。</summary>
        public Chest DebugSpawnChestNearPlayer()
        {
            return CreateChestAt((Vector2)_player.transform.position + new Vector2(2f, 0f));
        }

        /// <summary>商人房：商品台 + 帐篷（商品右边）+ 篝火（帐篷下面）+ 商人（篝火右边）（第六轮反馈 #12/#21）。</summary>
        private void CreateMerchantCamp(RoomNode room)
        {
            CreateMerchantCampAt(room.Center);
        }

        /// <summary>测试用：在玩家上方临时放一套商人营地（帐篷 + 篝火 + 商人 + 商品台）。</summary>
        public void DebugSpawnMerchantCampNearPlayer()
        {
            CreateMerchantCampAt((Vector2)_player.transform.position + new Vector2(0f, 2.5f));
        }

        private void CreateMerchantCampAt(Vector2 c)
        {

            // 帐篷 64×64：在商品台右边
            var tent = new GameObject("Tent");
            tent.transform.SetParent(_levelRoot, false);
            tent.transform.position = c + new Vector2(2.6f, 1.0f);
            var tentSr = tent.AddComponent<SpriteRenderer>();
            tentSr.sprite = PixelArt.TentSprite();
            tentSr.sortingOrder = 4;

            // 篝火 32×32：在帐篷下面，4 帧循环动画 + 暖光
            var fire = new GameObject("MerchantFire");
            fire.transform.SetParent(_levelRoot, false);
            fire.transform.position = c + new Vector2(2.6f, -1.3f);
            var fireSr = fire.AddComponent<SpriteRenderer>();
            fireSr.sprite = PixelArt.CampfireFrame(0);
            fireSr.sortingOrder = 5;
            fire.AddComponent<Kitbash.World.CampfireAnim>().Init(fireSr);

            // 商人 32×32：在篝火右边
            var merchant = new GameObject("Merchant");
            merchant.transform.SetParent(_levelRoot, false);
            merchant.transform.position = c + new Vector2(4.1f, -1.3f);
            var merchantSr = merchant.AddComponent<SpriteRenderer>();
            merchantSr.sprite = PixelArt.MerchantSprite();
            merchantSr.sortingOrder = 6;

            CreateShopAt(c + new Vector2(-1.5f, 0.4f));
        }

        /// <summary>4×2 商品台：上排四个部件（200G）、下排四颗宝石（100G）。</summary>
        private void CreateShopAt(Vector2 center)
        {
            var parts = LootService.RollShopParts(_layer, _lootRng);
            var gems = LootService.RollGems(4, _lootRng);

            for (int i = 0; i < 4; i++)
            {
                CreateShopPedestal(center + new Vector2(-2.4f + i * 1.6f, 1.5f), parts[i], GemType.Attack, 200);
                CreateShopPedestal(center + new Vector2(-2.4f + i * 1.6f, -0.1f), null, gems[i], 100);
            }
        }

        private ShopItem CreateShopPedestal(Vector2 position, PartInstance part, GemType gem, int price)
        {
            var go = new GameObject("ShopItem");
            go.transform.SetParent(_levelRoot, false);
            go.transform.position = position;

            var stand = go.AddComponent<SpriteRenderer>();
            stand.sprite = PixelArt.PedestalSprite();
            stand.sortingOrder = 4;

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(go.transform, false);
            iconGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);

            var icon = iconGo.AddComponent<SpriteRenderer>();
            // 第六轮反馈 #21：掉落/商品图标统一用 16×16 版本（武器用已有 16px 素材，宝石用自绘 16px）
            icon.sprite = part != null
                ? WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 16)
                : PixelArt.GemSprite(gem);
            icon.sortingOrder = 6;

            var item = go.AddComponent<ShopItem>();
            item.Setup(this, _inventory, part, gem, price);
            item.SetIcon(icon);
            _shopItems.Add(item);
            return item;
        }

        /// <summary>测试接口：在玩家旁边生成一组商品。</summary>
        public void DebugSpawnShopNearPlayer()
        {
            CreateShopAt((Vector2)_player.transform.position + new Vector2(0f, 2.5f));
        }

        /// <summary>商人房内每帧同步“可出售”状态给背包。</summary>
        private void UpdateSellState()
        {
            if (_inventoryUI == null) return;
            _inventoryUI.CanSell = IsInMerchantRoom();
            _inventoryUI.SellCallback = SellFromBag;
        }

        private bool IsInMerchantRoom()
        {
            if (_graph == null || _player == null) return false;
            Vector2 p = _player.transform.position;
            for (int i = 0; i < _graph.Rooms.Count; i++)
            {
                var room = _graph.Rooms[i];
                if (room.Type == RoomType.Merchant && room.WorldRect.Contains(p)) return true;
            }
            return false;
        }

        /// <summary>出售背包物品：部件 20 / 宝石 40，仅在商人房内有效（6.4）。</summary>
        public void SellFromBag(int index, bool isGem)
        {
            if (!IsInMerchantRoom()) return;
            SellInternal(index, isGem);
        }

        /// <summary>测试用：跳过商人房判定执行出售（验证金币与移除）。</summary>
        public void DebugSell(int index, bool isGem)
        {
            SellInternal(index, isGem);
        }

        private void SellInternal(int index, bool isGem)
        {
            int price = isGem ? 40 : 20;
            bool removed = isGem ? _inventory.DestroyGem(index) : _inventory.DestroyPart(index);
            if (!removed) return;
            AddGold(price);
            Debug.Log("[Shop] sold " + (isGem ? "gem" : "part") + " for " + price);
        }

        /// <summary>每层按房间类型生成小怪与 Boss（10.2：先生成、进房才激活）。</summary>
        private void SpawnEnemies(RoomGraph graph)
        {
            _enemyRooms.Clear();
            _boss = null;
            _bossHealth = null;
            _bossRoomRectValid = false;
            _bossBarShown = false;
            if (_hud != null) _hud.SetBoss(null);

            int hp = _layer <= 1 ? 20 : (_layer == 2 ? 30 : 40);
            int damage = _layer <= 1 ? 5 : (_layer == 2 ? 8 : 11);
            int perRoom = _layer <= 1 ? _lootRng.Next(8, 13) : (_layer == 2 ? _lootRng.Next(12, 17) : _lootRng.Next(16, 21));

            for (int r = 0; r < graph.Rooms.Count; r++)
            {
                var room = graph.Rooms[r];
                if (room.Type != RoomType.Monster && room.Type != RoomType.Boss) continue;

                var roomGo = new GameObject("EnemyRoom_" + room.Id);
                roomGo.transform.SetParent(_levelRoot, false);
                roomGo.transform.position = room.Center;
                var enemyRoom = roomGo.AddComponent<EnemyRoom>();

                var list = new System.Collections.Generic.List<EnemyBrain>();

                if (room.Type == RoomType.Boss)
                {
                    var boss = CreateBoss(room.Center, 500, 15);
                    boss.Room = enemyRoom;
                    list.Add(boss);
                    _boss = boss;
                    _bossHealth = boss.Health;
                    _bossHealth.OnDied += OnBossDefeated;
                    // 反馈 #5：只记房间范围，等玩家真的走进 Boss 房再挂 HUD 血条
                    _bossRoomRect = room.WorldRect;
                    _bossRoomRectValid = true;
                }
                else
                {
                    Rect rect = room.WorldRect;
                    for (int i = 0; i < perRoom; i++)
                    {
                        Vector2 pos = new Vector2(
                            Random.Range(rect.xMin + 2f, rect.xMax - 2f),
                            Random.Range(rect.yMin + 2f, rect.yMax - 2f));
                        var enemy = CreateEnemy(i % 4, pos, hp, damage);
                        enemy.Room = enemyRoom;
                        list.Add(enemy);
                    }
                }

                enemyRoom.Setup(room.WorldRect, list, _player.transform, _combat, room.Type == RoomType.Boss, graph, room.Id);
                _enemyRooms[room.Id] = enemyRoom;
            }
        }

        private EnemyBrain CreateEnemy(int kind, Vector2 position, int hp, int damage)
        {
            var go = new GameObject("Enemy_" + kind);
            go.transform.SetParent(_levelRoot, false);
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.EnemySprite(kind);
            sr.sortingOrder = 9;

            var health = go.AddComponent<Health>();
            health.Configure(hp, true);

            go.AddComponent<CombatTarget>();

            EnemyBrain brain;
            switch (kind)
            {
                case 1: brain = go.AddComponent<ShieldEnemy>(); break;
                case 2: brain = go.AddComponent<BomberEnemy>(); break;
                case 3: brain = go.AddComponent<ArcherEnemy>(); break;
                default: brain = go.AddComponent<MeleeEnemy>(); break;
            }
            brain.AttackDamage = damage;
            brain.MoveSpeed = 1.6f + _layer * 0.15f;

            var loot = go.AddComponent<LootOnDeath>();
            loot.Layer = _layer;
            loot.Weapon = _weapon;

            // 第六轮反馈 #4：先生成但保持隐藏，等 EnemyRoom 分批刷新时才 SetActive(true) 出场
            go.SetActive(false);
            return brain;
        }

        private BossBrain CreateBoss(Vector2 position, int hp, int damage)
        {
            var go = new GameObject("Boss");
            go.transform.SetParent(_levelRoot, false);
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.BossSpriteBig();
            sr.sortingOrder = 9;

            var health = go.AddComponent<Health>();
            health.Configure(hp, true);
            go.AddComponent<CombatTarget>();

            var brain = go.AddComponent<BossBrain>();
            brain.AttackDamage = damage;
            brain.MoveSpeed = 1.2f;

            var loot = go.AddComponent<LootOnDeath>();
            loot.Layer = _layer;
            loot.Weapon = _weapon;

            // 第六轮反馈 #4：先生成但保持隐藏，等 EnemyRoom 分批刷新时才 SetActive(true) 出场
            go.SetActive(false);
            return brain;
        }

        private void OnBossDefeated()
        {
            if (_victoryDialog != null) _victoryDialog.Open(this);
        }

        /// <summary>Boss 战后“继续游玩”：回初始房重生。</summary>
        public void ContinueAfterBoss()
        {
            EnterLobby();
        }

        /// <summary>Boss 战后“返回主菜单”：当前用重开一局代替。</summary>
        public void RestartToLobby()
        {
            StartRun();
            EnterLobby();
        }

        /// <summary>Boss 血量（测试用）。</summary>
        public Health BossHealth => _bossHealth;
        /// <summary>当前 Boss 控制器（测试用；未生成时为 null）。</summary>
        public BossBrain Boss => _boss;

        /// <summary>HUD（测试用）。</summary>
        public HudDebug Hud => _hud;
        public MenuUI Menu => _menuUI;

        /// <summary>初始房复活/切层瞬移的验收状态：显隐、真实可见的精灵数、重生点与死亡停顿。</summary>
        public Vector3 LobbySpawnPoint => _lobbySpawn;
        public bool IsDying => _dying;
        public int ActiveLobbySpriteCount
        {
            get
            {
                if (_lobbyRoot == null || !_lobbyRoot.gameObject.activeInHierarchy) return 0;
                int count = 0;
                foreach (var sr in _lobbyRoot.GetComponentsInChildren<SpriteRenderer>(false))
                    if (sr != null && sr.enabled && sr.gameObject.activeInHierarchy && sr.sprite != null) count++;
                return count;
            }
        }

        /// <summary>测试用：直接让玩家死亡，验证金币归零与层数回到初始房（第五轮反馈 #4）。</summary>
        public void DebugKillPlayer()
        {
            OnPlayerDied();
        }

        /// <summary>反馈 #5：Boss 血条只在 Boss 房内显示，离开/未进入都隐藏。</summary>
        private void UpdateBossBar()
        {
            if (_hud == null) return;
            bool alive = _boss != null && _bossHealth != null && !_bossHealth.IsDead;
            bool inside = alive && _bossRoomRectValid && _player != null &&
                          _bossRoomRect.Contains((Vector2)_player.transform.position);
            if (inside == _bossBarShown) return;
            _bossBarShown = inside;
            _hud.SetBoss(inside ? _bossHealth : null);
        }

        /// <summary>玩家死亡：停止控制，1.5 秒后回初始房复活。</summary>
        public void OnPlayerDied()
        {
            if (_dying) return;
            _dying = true;
            _deathTimer = 1.5f;
            if (_player != null) _player.enabled = false;
            if (_player != null) _player.FreezeMotion();
            if (_combat != null) _combat.enabled = false;
            // 反馈 #4：死亡金币归零，右上角层数回初始房（HUD 文本由 _inLobby 决定）
            Gold = 0;
            _bossBarShown = false;
            if (_hud != null)
            {
                _hud.SetDying(true);
                _hud.SetGold(0);
                _hud.SetBoss(null);
            }
            if (_levelRoot != null)
            {
                Destroy(_levelRoot.gameObject);
                _levelRoot = null;
                _portal = null;
            }
            foreach (var bomb in Object.FindObjectsOfType<BombWarning>()) Destroy(bomb.gameObject);
            foreach (var arrow in Object.FindObjectsOfType<ArrowProjectile>()) Destroy(arrow.gameObject);
            foreach (var enemy in Object.FindObjectsOfType<EnemyBrain>()) if (enemy != null) enemy.gameObject.SetActive(false);

            Debug.Log("[Combat] player died");
        }

        private void ReviveAtLobby()
        {
            _dying = false;
            if (_player != null) _player.enabled = true;
            if (_combat != null) _combat.enabled = true;
            if (_hud != null) _hud.SetDying(false);
            // 死亡会销毁地牢层根节点；复活时不复用可能已失活/失步的旧大厅节点，而是立即重建一张干净的大厅。
            EnterLobby(true);
            _combat.SetWeapon(_weapon);
        }

        /// <summary>胜利弹窗（测试用）。</summary>
        public VictoryDialogUI VictoryDialog => _victoryDialog;

        /// <summary>金币入账。</summary>
        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            if (_hud != null) _hud.SetGold(Gold);
        }

        /// <summary>尝试消费金币。</summary>
        public bool TrySpendGold(int amount)
        {
            if (amount < 0 || Gold < amount) return false;
            Gold -= amount;
            if (_hud != null) _hud.SetGold(Gold);
            return true;
        }

        /// <summary>购买对话框（测试用）。</summary>
        public ShopDialogUI ShopDialog => _shopDialog;

        /// <summary>商店商品列表（测试用）。</summary>
        public System.Collections.Generic.List<ShopItem> ShopItems => _shopItems;

        /// <summary>打开宝箱：按 5.7 产出部件与宝石。</summary>
        public void OpenChest(Chest chest)
        {
            int layer = Mathf.Clamp(chest.Layer, 1, 4);
            int partCount = LootService.RollChestPartCount(_lootRng);
            int gemCount = LootService.RollChestGemCount(_lootRng);

            SpawnPartDrops(chest.Position, LootService.RollParts(layer, partCount, _lootRng));
            SpawnGemDrops(chest.Position, LootService.RollGems(gemCount, _lootRng));

            Debug.Log(string.Format("[Loot] chest opened parts={0} gems={1}", partCount, gemCount));
        }

        /// <summary>击杀掉落：金币 + 部件 + 宝石（5.3）。</summary>
        public void SpawnKillLoot(Vector2 position, int layer, WeaponRuntime weapon)
        {
            layer = Mathf.Clamp(layer, 1, 4);
            int alchemy = weapon != null ? weapon.AlchemyGoldPerKill : 0;
            int gold = LootService.RollGold(layer, _lootRng, alchemy);
            SpawnGoldCoins(position, gold);

            int partCount = LootService.RollPartCount(_lootRng);
            if (_lootRng.NextDouble() > 0.5) partCount = 0;
            partCount /= 2;
            var parts = LootService.RollParts(layer, partCount, _lootRng);
            SpawnPartDrops(position, parts);

            int gemCount = LootService.RollGemCount(_lootRng);
            if (_lootRng.NextDouble() > 0.5) gemCount = 0;
            gemCount /= 2;
            var gems = LootService.RollGems(gemCount, _lootRng);
            SpawnGemDrops(position, gems);

            Debug.Log(string.Format("[Loot] kill drop gold={0} parts={1} gems={2}", gold, parts.Count, gems.Count));
        }

        private void SpawnPartDrops(Vector2 position, System.Collections.Generic.List<PartInstance> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                SpawnGround(position, LootKind.Part, parts[i], GemType.Attack, 0);
            }
        }

        private void SpawnGemDrops(Vector2 position, System.Collections.Generic.List<GemType> gems)
        {
            for (int i = 0; i < gems.Count; i++)
            {
                SpawnGround(position, LootKind.Gem, null, gems[i], 0);
            }
        }

        private void SpawnGoldCoins(Vector2 position, int totalGold)
        {
            int sprites = LootService.RollGoldSpriteCount(_lootRng);
            int remaining = totalGold;
            for (int i = 0; i < sprites && remaining > 0; i++)
            {
                int share = i == sprites - 1 ? remaining : Mathf.Max(1, totalGold / sprites + _lootRng.Next(-2, 3));
                share = Mathf.Clamp(share, 1, remaining);
                remaining -= share;
                SpawnGround(position, LootKind.Gold, null, GemType.Attack, share);
            }
        }

        private void SpawnGround(Vector2 position, LootKind kind, PartInstance part, GemType gem, int gold)
        {
            var go = new GameObject("Loot_" + kind);
            go.transform.SetParent(_levelRoot, false);
            go.transform.position = position + Random.insideUnitCircle * 0.8f;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 5;
            switch (kind)
            {
                case LootKind.Part:
                    // 第六轮反馈 #21：掉落物统一 16×16
                    sr.sprite = WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 16);
                    break;
                case LootKind.Gem:
                    sr.sprite = PixelArt.GemSprite(gem);
                    break;
                default:
                    sr.sprite = Resources.Load<Sprite>("Art/Weapons/gold_10");
                    break;
            }

            var item = go.AddComponent<GroundItem>();
            item.Kind = kind;
            item.Part = part;
            item.Gem = gem;
            item.Gold = gold;
            item.Init(this, _player.transform, _inventory);
        }

        /// <summary>调试：给背包一颗随机部件（F1）。</summary>
        public void DebugGrantPart()
        {
            var part = WeaponFactory.CreateRandomPart(Mathf.Clamp(_layer, 1, 4), _debugRng);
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
        private void EnterLobby(bool rebuild = false)
        {
            if (rebuild && _lobbyRoot != null)
            {
                // 先立刻隐藏，再销毁旧根；避免延迟销毁的这一帧与新大厅重叠，也确保没有任何旧状态被复用。
                _lobbyRoot.gameObject.SetActive(false);
                Destroy(_lobbyRoot.gameObject);
                _lobbyRoot = null;
                _lobbyPortal = null;
            }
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
            // 必须同时同步Rigidbody2D位置/速度并重置插值；只改Transform在插值刚体上会回弹到旧死亡坐标（空白地图）。
            if (_player != null) _player.Teleport(_lobbySpawn);
            _minimap.Visible = false;
            _hud.SetLobby(true);
            // 第七轮 #3：初始房内所有武器技能不消耗技力
            if (_combat != null) _combat.FreeSkills = true;
        }

        /// <summary>从初始房进入第一层。</summary>
        public void EnterDungeon()
        {
            _inLobby = false;
            if (_lobbyRoot != null) _lobbyRoot.gameObject.SetActive(false);
            _minimap.Visible = true;
            _hud.SetLobby(false);
            if (_loading != null) _loading.Show(0.7f);
            StartRun();
        }

        /// <summary>新开一局：随机种子、回到第一层。</summary>
        public void StartRun()
        {
            _seed = useFixedSeed ? fixedSeed : System.Environment.TickCount;
            _lootRng = new System.Random(_seed);
            _layer = 1;
            _merchantCount = 0;
            _chestCount = 0;
            _forgeGenerated = false;
            LoadLayer();
        }

        /// <summary>生成当前层的地图，把玩家放到出生点，重置小地图。</summary>
        private void LoadLayer()
        {
            if (_levelRoot != null) Destroy(_levelRoot.gameObject);

            // 第七轮 #3：进了地牢就恢复正常的技力消耗
            if (_combat != null) _combat.FreeSkills = false;

            _graph = MapGenerator.Generate(_layer, _seed, _merchantCount, _chestCount, _forgeGenerated);
            LevelBuilder.BuiltLevel built = LevelBuilder.Build(_graph, transform);
            _levelRoot = built.Root;
            _portal = built.Portal;

            SpawnRoomObjects(_graph);
            SpawnEnemies(_graph);

            if (_player != null) _player.Teleport(_graph.Get(_graph.SpawnId).Center);

            _combat.SetLayer(_layer);
            if (HasArg("-autotest")) SpawnTrainingDummies(_graph.Get(_graph.SpawnId));

            _minimap.SetGraph(_graph);
            _hud.SetInfo(_layer, _seed, _graph);
            _hud.SetGold(Gold);

            Debug.Log(string.Format("[Map] layer={0} seed={1} rooms={2} boss={3}",
                _layer, _seed, _graph.Rooms.Count, _graph.BossId));
        }

        /// <summary>进入下一层；第三层打完回到第一层并换种子（完整流程在 M6 接 Boss）。</summary>
        public void NextLayer()
        {
            _merchantCount += HasType(RoomType.Merchant) ? 1 : 0;
            _chestCount += HasType(RoomType.Chest) ? 1 : 0;
            _forgeGenerated |= HasType(RoomType.Forge);

            _layer++;
            if (_layer > 4)
            {
                _seed = System.Environment.TickCount;
                _layer = 1;
                _merchantCount = 0;
                _chestCount = 0;
                _forgeGenerated = false;
            }
            if (_loading != null) _loading.Show(0.7f);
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
        public Transform Portal => _portal;
        public bool InDungeon => !_inLobby;

        /// <summary>本层某房间的 EnemyRoom（非战斗房返回 null）。</summary>
        public EnemyRoom GetEnemyRoom(int roomId)
        {
            return _enemyRooms.TryGetValue(roomId, out EnemyRoom room) ? room : null;
        }

        /// <summary>
        /// 是否处于战斗中：本层任意一个已触发的怪物房/Boss 房还没把全部波次清干净。
        /// 全部清场（或从未触发）时为脱战；普通房间（出生/商人/宝箱/锻造/出口）不产生战斗状态。
        /// </summary>
        public bool IsInCombat
        {
            get
            {
                foreach (var kv in _enemyRooms)
                {
                    var enemyRoom = kv.Value;
                    if (enemyRoom != null && enemyRoom.Activated && !enemyRoom.IsRoomCleared) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// 可作为大地图传送目标的战斗状态判定：普通房间不看战斗（进入过即可）；
        /// 怪物/Boss 房必须已激活过且已经清场。是否「进入过」由 MinimapUI 的探索记录负责。
        /// </summary>
        public bool IsRoomClearedForTeleport(int roomId)
        {
            if (_enemyRooms.TryGetValue(roomId, out EnemyRoom enemyRoom) && enemyRoom != null)
                return enemyRoom.IsRoomCleared;
            return true;
        }

        /// <summary>
        /// 大地图点击已通关房间后的传送：只允许传送到房间正中央，拒绝通道/未清场房间/战斗中/非游玩阶段。
        /// 调用方（MinimapUI）已校验该房间是玩家进入过的。
        /// </summary>
        public bool TryTeleportToRoom(int roomId)
        {
            if (_inLobby || _dying || Phase != GamePhase.Playing) return false;
            if (_graph == null || roomId < 0 || roomId >= _graph.Rooms.Count || _player == null) return false;
            if (IsInCombat) return false;
            if (!IsRoomClearedForTeleport(roomId)) return false;
            var room = _graph.Get(roomId);
            _player.Teleport(room.Center);
            Debug.Log("[Map] teleport room=" + roomId + " type=" + room.Type + " to=(" + room.Center.x.ToString("F2") + "," + room.Center.y.ToString("F2") + ")");
            return true;
        }

        /// <summary>调试/测试：直接跳到指定层（不结算跨层状态）。</summary>
        public void DebugLoadLayer(int layer)
        {
            _layer = Mathf.Clamp(layer, 1, 4);
            if (_loading != null) _loading.Show(0.5f);
            LoadLayer();
        }

        // ---------------- 菜单 / 存档 / 暂停 ----------------

        /// <summary>进入主菜单：暂停世界、隐藏 HUD、回到大厅。</summary>
        private void EnterMainMenu()
        {
            Phase = GamePhase.MainMenu;
            Time.timeScale = 0f;
            if (_hud != null) _hud.Visible = false;
            if (_minimap != null) _minimap.Visible = false;
            if (_player != null) _player.enabled = false;
            if (_combat != null) _combat.enabled = false;

            if (_levelRoot != null)
            {
                Destroy(_levelRoot.gameObject);
                _levelRoot = null;
                _portal = null;
            }
            EnterLobby();
        }

        public bool HasSave => SaveSystem.Exists();

        /// <summary>开始新游戏：清空金币与背包，拿初始骑士剑，回到大厅。</summary>
        public void StartNewGame()
        {
            Gold = 0;
            _seed = useFixedSeed ? fixedSeed : System.Environment.TickCount;
            _lootRng = new System.Random(_seed);
            _layer = 1;
            _merchantCount = 0;
            _chestCount = 0;
            _forgeGenerated = false;

            for (int i = 0; i < InventoryModel.BagSize; i++)
            {
                _inventory.PartsBag[i] = null;
                _inventory.GemsBag[i] = -1;
            }
            _inventory.ClearNewFlags();

            SelectWeapon(WeaponType.KnightSword);

            Phase = GamePhase.Playing;
            Time.timeScale = 1f;
            if (_player != null) _player.enabled = true;
            if (_combat != null) _combat.enabled = true;
            if (_hud != null) _hud.Visible = true;

            EnterLobby();
            _hud.SetLobby(true);
        }

        /// <summary>继续游戏：读取存档并恢复武器/背包/金币/层数/位置。</summary>
        public void ContinueGame()
        {
            var save = SaveSystem.Load();
            if (save == null)
            {
                StartNewGame();
                return;
            }

            ApplySave(save);
            if (_loading != null) _loading.Show(0.7f);

            Phase = GamePhase.Playing;
            Time.timeScale = 1f;
            if (_player != null) _player.enabled = true;
            if (_combat != null) _combat.enabled = true;
            if (_hud != null) _hud.Visible = true;
            if (_minimap != null) _minimap.Visible = true;
            _hud.SetLobby(false);
        }

        private void ApplySave(RunSave save)
        {
            _seed = save.seed;
            _layer = Mathf.Clamp(save.layer, 1, 4);
            _merchantCount = save.merchantCount > 0 ? save.merchantCount : (save.merchantSeen ? 1 : 0);
            _chestCount = save.chestCount > 0 ? save.chestCount : (save.chestSeen ? 1 : 0);
            _forgeGenerated = save.forgeGenerated;
            Gold = save.gold;
            _lootRng = new System.Random(_seed + _layer * 97);

            // 武器四部位
            var weapon = new WeaponRuntime();
            for (int i = 0; i < 4; i++)
            {
                weapon.Parts[i] = FromPartSave(save.weapon[i]);
            }
            weapon.Recalculate();
            // 第十轮反馈 #3：旧版本曾允许装备格跨部位互换，读档时把部件放回各自部位格
            weapon.RestoreSlotOrder();
            _weapon = weapon;
            _weaponView.SetWeapon(_weapon);
            _inventory.ReplaceWeapon(_weapon);

            // 背包
            for (int i = 0; i < InventoryModel.BagSize; i++)
            {
                _inventory.PartsBag[i] = null;
                _inventory.GemsBag[i] = -1;
            }
            _inventory.ClearNewFlags();
            for (int i = 0; i < save.partsBag.Count; i++)
            {
                int index = save.partsBagIndex[i];
                if (index < 0 || index >= InventoryModel.BagSize) continue;
                _inventory.PartsBag[index] = FromPartSave(save.partsBag[i]);
            }
            for (int i = 0; i < save.gemsBag.Count; i++)
            {
                int index = save.gemsBagIndex[i];
                if (index < 0 || index >= InventoryModel.BagSize) continue;
                _inventory.GemsBag[index] = save.gemsBag[i];
            }

            if (save.inLobby)
            {
                _inLobby = true;
                if (_lobbyRoot != null) _lobbyRoot.gameObject.SetActive(true);
                _hud.SetLobby(true);
                if (_minimap != null) _minimap.Visible = false;
                _combat.SetWeapon(_weapon);
                _combat.SetLayer(_layer);
                _combat.FreeSkills = true;   // 第七轮 #3：读档回到初始房同样免技力
                _combat.RestoreState(save.tech, save.healCharges, save.healEnergy);
                _playerHealth.Configure(save.maxHp, true);
                _playerHealth.SetCurrent(save.hp);
                if (_player != null) _player.Teleport(new Vector2(save.px, save.py));
                _hud.SetGold(Gold);
                return;
            }

            _inLobby = false;
            if (_lobbyRoot != null) _lobbyRoot.gameObject.SetActive(false);

            LoadLayer();
            _combat.SetWeapon(_weapon);
            _combat.SetLayer(_layer);
            _combat.RestoreState(save.tech, save.healCharges, save.healEnergy);
            _playerHealth.Configure(save.maxHp, true);
            _playerHealth.SetCurrent(save.hp);
            if (_player != null) _player.Teleport(new Vector2(save.px, save.py));
            _hud.SetGold(Gold);
        }

        /// <summary>手动保存（暂停菜单的“保存”）。</summary>
        public void SaveGame()
        {
            var save = BuildSave();
            SaveSystem.Save(save);
            if (_menuUI != null) _menuUI.Toast("已保存");
        }

        private RunSave BuildSave()
        {
            var save = new RunSave
            {
                seed = _seed,
                layer = _layer,
                gold = Gold,
                merchantSeen = _merchantCount > 0,
                chestSeen = _chestCount > 0,
                merchantCount = _merchantCount,
                chestCount = _chestCount,
                forgeGenerated = _forgeGenerated,
                tech = _combat.Tech,
                healCharges = _combat.HealCharges,
                healEnergy = _combat.HealEnergy,
                hp = _playerHealth.Current,
                maxHp = _playerHealth.Max,
                px = _player.transform.position.x,
                py = _player.transform.position.y,
                inLobby = _inLobby
            };

            for (int i = 0; i < 4; i++) save.weapon[i] = ToPartSave(_weapon.Parts[i]);

            var partIndices = new System.Collections.Generic.List<int>();
            for (int i = 0; i < InventoryModel.BagSize; i++)
            {
                if (_inventory.PartsBag[i] == null) continue;
                save.partsBag.Add(ToPartSave(_inventory.PartsBag[i]));
                partIndices.Add(i);
            }
            save.partsBagIndex = partIndices.ToArray();

            var gemIndices = new System.Collections.Generic.List<int>();
            for (int i = 0; i < InventoryModel.BagSize; i++)
            {
                if (_inventory.GemsBag[i] < 0) continue;
                save.gemsBag.Add(_inventory.GemsBag[i]);
                gemIndices.Add(i);
            }
            save.gemsBagIndex = gemIndices.ToArray();
            return save;
        }

        private static PartSave ToPartSave(PartInstance part)
        {
            var data = new PartSave
            {
                weapon = (int)part.Weapon,
                slot = (int)part.Slot,
                stat = part.StatValue,
                sockets = part.SocketCount,
                gems = new int[4],
                isArtifact = part.IsArtifact,
                artifactRightWeapon = (int)part.ArtifactRightWeapon
            };
            for (int i = 0; i < 4; i++) data.gems[i] = part.GemSlots[i];
            return data;
        }

        private static PartInstance FromPartSave(PartSave data)
        {
            var part = new PartInstance
            {
                Weapon = (WeaponType)data.weapon,
                Slot = (PartSlot)data.slot,
                StatValue = data.stat,
                SocketCount = data.sockets,
                GemSlots = new int[4],
                IsArtifact = data.isArtifact,
                ArtifactRightWeapon = (WeaponType)data.artifactRightWeapon
            };
            for (int i = 0; i < 4; i++)
            {
                part.GemSlots[i] = data.gems != null && i < data.gems.Length ? data.gems[i] : -1;
            }
            return part;
        }

        public void Pause()
        {
            if (Phase != GamePhase.Playing) return;
            Phase = GamePhase.Paused;
            Time.timeScale = 0f;
            if (_hud != null) _hud.Visible = false;
        }

        public void Resume()
        {
            if (Phase != GamePhase.Paused) return;
            Phase = GamePhase.Playing;
            Time.timeScale = 1f;
            if (_hud != null) _hud.Visible = true;
        }

        public void OpenSettings()
        {
            _settingsReturn = Phase;
            Phase = GamePhase.Settings;
            Time.timeScale = 0f;
            if (_hud != null) _hud.Visible = false;
        }

        public void CloseSettings()
        {
            Phase = _settingsReturn;
            Time.timeScale = Phase == GamePhase.Playing ? 1f : 0f;
            if (_hud != null) _hud.Visible = Phase == GamePhase.Playing;
        }

        public void ToggleCharacterPanel()
        {
            if (Phase == GamePhase.CharacterPanel)
            {
                Phase = GamePhase.Playing;
                Time.timeScale = 1f;
                if (_hud != null) _hud.Visible = true;
            }
            else if (Phase == GamePhase.Playing)
            {
                Phase = GamePhase.CharacterPanel;
                Time.timeScale = 0f;
                if (_hud != null) _hud.Visible = false;
            }
        }

        /// <summary>返回主菜单：按策划案回退到上次手动保存的进度。</summary>
        public void ReturnToMainMenu()
        {
            EnterMainMenu();
            _hud.SetLobby(true);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------- 构建 ----------------

        /// <summary>测试用：在玩家周围摆一套小怪攻击预警（扇形 / 圆形 / 瞄准线），给 -autotest 截图。</summary>
        public void DebugSpawnWarningsNearPlayer()
        {
            Vector2 p = _player.transform.position;
            CombatWarnings.Sector(p + new Vector2(-3.5f, 0.5f), Vector2.right, 1.62f, 90f, 2.5f,
                new Color(1f, 0.2f, 0.2f, 1f));
            CombatWarnings.Circle(p + new Vector2(0.5f, 2.6f), 1.44f, 2.5f, new Color(1f, 0.25f, 0.2f, 1f));

            var src = new GameObject("AimSrc").transform;
            src.position = p + new Vector2(3f, -0.5f);
            var dst = new GameObject("AimDst").transform;
            dst.position = p + new Vector2(5.5f, 1.2f);
            CombatWarnings.RectTrack(src, dst, 10f, 1f, 2.5f, new Color(1f, 0.22f, 0.2f, 1f));
        }

        private void BuildCameraAndLight()
        {
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";

            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 360f / 2f / PixelArt.PPU;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(24, 26, 34, 255);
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
            light.intensity = 1.15f;
        }

        private void BuildPlayer()
        {
            var go = new GameObject("Player");

            // 人物贴图放在独立的 Body 子节点里：闪避翻滚只转 Body，挂在根节点上的武器不跟着转（反馈 #8）
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            var sr = body.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CircleCollider2D>();
            // 反馈 #8：玩家觉得太容易被怪打到，碰撞体积收到原来的 80%（0.28 → 0.224）
            col.radius = 0.224f;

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
            // 反馈 #4：挂点必须落在整数像素上（32 PPU），否则整把武器在旋转时抖/出缝。
            // 第六轮反馈 #10：挂点往左移 6 像素 → 0.5625 - 6/32 = 0.375（12/32），y = 3/32
            // 第十轮反馈 #1：再往左 2 像素（12/32 → 10/32）、往下 3 像素（3/32 → 0/32）
            // 本轮：局内手持武器整体再下移 3 像素 → (10/32, -3/32)。
            go.transform.localPosition = new Vector3(10f / 32f, -3f / 32f, 0f);

            _weaponView = go.AddComponent<WeaponView>();
            _weaponView.Build();
            if (_combat != null) _combat.View = _weaponView;

            SelectWeapon(WeaponType.KnightSword);
        }

        private void TryStartAutoTest()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                // 轻量专项入口：-forgetest（第八轮锻造）/-round10test（第十轮 HUD+地图+音效）/-footsteptest（第十一轮脚步）/-spearvtest（第十六轮长枪V气浪）；-autotest 仍为全量回归。
                if (args[i] != "-autotest" && args[i] != "-forgetest" && args[i] != "-round10test" && args[i] != "-footsteptest" && args[i] != "-spearvtest") continue;

                StartNewGame();
                var tester = gameObject.AddComponent<AutoTestRunner>();
                tester.Bind(_player, this, _minimap);
                Debug.Log("[Kitbash] " + (args[i] == "-forgetest" ? "forge-focus" : args[i] == "-round10test" ? "round10-focus" : args[i] == "-footsteptest" ? "footstep-focus" : args[i] == "-spearvtest" ? "spear-v-focus" : "autotest") + " test mode enabled");
                break;
            }
        }
    }
}
