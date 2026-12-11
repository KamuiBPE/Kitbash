// GameBootstrap.cs
// 作用：M1 的场景自举——运行时用代码搭出相机、全局 2D 光、地板、墙体/柱子、玩家和调试 HUD。
// 技巧：不依赖手工摆场景，所有对象由代码生成，保证 Agent 构建的结果可复现；灯光用 Light2D 全局光，避免 URP 2D 场景全黑。
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Kitbash
{
    /// <summary>
    /// 挂在 Main 场景唯一的 Bootstrap 物体上，负责搭建测试场地。
    /// 后续 M2 起会在此基础上换成“房间/层”的生成器，但相机与玩家构建方式保留。
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Header("测试场地尺寸（单位 = 32px 砖块）")]
        public int floorWidth = 48;
        public int floorHeight = 27;

        private Camera _camera;
        private PlayerController _player;

        private void Awake()
        {
            // 固定 60 帧，手感更稳定；像素画面本身不需要高帧率
            Application.targetFrameRate = 60;

            BuildCameraAndLight();
            BuildFloor();
            BuildWalls();
            BuildPillars();
            BuildPlayer();
            BuildHud();
            TryStartAutoTest();
        }

        /// <summary>命令行带 -autotest 时启动无人值守冒烟测试（构建产物验收用）。</summary>
        private void TryStartAutoTest()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "-autotest") continue;
                var tester = gameObject.AddComponent<AutoTestRunner>();
                tester.Bind(_player);
                Debug.Log("[Kitbash] autotest mode enabled");
                break;
            }
        }

        /// <summary>正交相机 + URP 像素完美相机 + 全局 2D 光 + 跟随脚本。</summary>
        private void BuildCameraAndLight()
        {
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";

            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            // 640×360 参考分辨率、PPU 32 → 半高 = 360 / 2 / 32 = 5.625
            cam.orthographicSize = 360f / 2f / PixelArt.PPU;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(10, 10, 14, 255);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            // 像素完美：内部先渲染 640×360，再整数倍放大到窗口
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

            // URP 2D Renderer 默认使用受光材质，没有 Light2D 会全黑；这里放一盏全局光
            var lightGo = new GameObject("GlobalLight2D");
            lightGo.transform.SetParent(transform, false);
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.color = Color.white;
            light.intensity = 1f;
        }

        /// <summary>用一张 32×32 地板砖平铺出测试场地。</summary>
        private void BuildFloor()
        {
            var go = new GameObject("Floor");
            go.transform.SetParent(transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.FloorTile();
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = new Vector2(floorWidth, floorHeight);
            sr.sortingOrder = -100;
        }

        /// <summary>四边各一面隐形墙，防止玩家走出测试场地。</summary>
        private void BuildWalls()
        {
            float halfW = floorWidth * 0.5f;
            float halfH = floorHeight * 0.5f;

            CreateWall("WallTop", new Vector2(0f, halfH + 0.5f), new Vector2(floorWidth + 2f, 1f));
            CreateWall("WallBottom", new Vector2(0f, -halfH - 0.5f), new Vector2(floorWidth + 2f, 1f));
            CreateWall("WallLeft", new Vector2(-halfW - 0.5f, 0f), new Vector2(1f, floorHeight + 2f));
            CreateWall("WallRight", new Vector2(halfW + 0.5f, 0f), new Vector2(1f, floorHeight + 2f));
        }

        private void CreateWall(string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
        }

        /// <summary>放四根柱子，用来观察遮挡顺序、碰撞和相机滚动的像素稳定性。</summary>
        private void BuildPillars()
        {
            Vector2[] positions =
            {
                new Vector2(-8f, 5f),
                new Vector2(8f, 5f),
                new Vector2(-8f, -5f),
                new Vector2(8f, -5f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                var go = new GameObject("Pillar" + i);
                go.transform.SetParent(transform, false);
                go.transform.position = positions[i];

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PixelArt.PillarTile();
                sr.sortingOrder = 5;

                var col = go.AddComponent<BoxCollider2D>();
                col.size = Vector2.one;
            }
        }

        /// <summary>玩家：动态刚体 + 圆形碰撞 + 控制器；相机跟随目标在生成后绑定。</summary>
        private void BuildPlayer()
        {
            var go = new GameObject("Player");
            go.transform.position = Vector3.zero;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.18f;

            _player = go.AddComponent<PlayerController>();

            var follow = _camera.GetComponent<FollowCamera>();
            if (follow != null) follow.target = go.transform;
        }

        /// <summary>M1 调试 HUD：显示移动/闪避/无敌状态，正式 UI 在 M7 替换。</summary>
        private void BuildHud()
        {
            var hud = gameObject.AddComponent<HudDebug>();
            hud.Bind(_player);

            // F12 截图，方便验收像素完美与美术效果
            gameObject.AddComponent<ScreenshotHotkey>();
        }
    }
}
