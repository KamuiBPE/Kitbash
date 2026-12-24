// ProjectSetup.cs
// 作用：工程初始化——写入 Player Settings、挂上 URP 2D 管线、创建 Main 场景并加入 Build Settings。
// 技巧：用 -executeMethod 在 batchmode 下调用，保证“新建工程后一键得到可构建状态”，不依赖人工点编辑器。
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kitbash.EditorTools
{
    /// <summary>把工程配置收敛到一处，任何机器上重跑都能得到同样的结果。</summary>
    public static class ProjectSetup
    {
        public const string MainScenePath = "Assets/_Project/Scenes/Main.unity";

        [MenuItem("Kitbash/Setup Project")]
        public static void Setup()
        {
            ApplyPlayerSettings();
            ApplyUrp();
            EnsureMainScene();
            UiAssetBuilder.Build();   // TMP 必需资源 + 像素字体资产（uGUI 迁移的前置）
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Kitbash] 工程配置完成：PlayerSettings / URP / Main 场景 / UI 资源已就绪。");
        }

        /// <summary>分辨率、色彩空间、产品名等基础设置；锁定 720p 窗口与 1080p 全屏两种档位。</summary>
        private static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Kitbash";
            PlayerSettings.productName = "Kitbash";

            // 像素画用 Gamma，保证贴图颜色与美术软件里一致（Linear 会做色彩空间转换）
            PlayerSettings.colorSpace = ColorSpace.Gamma;

            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.visibleInBackground = false;
            PlayerSettings.usePlayerLog = true;

            // 本 Demo 的玩法代码仍使用旧版 Input.*，同时安装 Input System 并启用 Both（2）：
            // 保留现有键鼠/UI/自动化测试行为，又不再只依赖已弃用的旧输入后端。
            ApplyActiveInputHandler(2);
        }

        /// <summary>直接改 ProjectSettings.asset 的 activeInputHandler 字段（0 = 旧版，1 = 新 Input System，2 = Both）。</summary>
        private static void ApplyActiveInputHandler(int handler)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;

            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null) return;
            prop.intValue = handler;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>挂上模板自带的 URP 2D 管线资产，并关掉 MSAA（像素画不需要抗锯齿）。</summary>
        private static void ApplyUrp()
        {
            const string urpPath = "Assets/Settings/UniversalRP.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (urp == null)
            {
                Debug.LogError("[Kitbash] 找不到 URP 资产：" + urpPath);
                return;
            }

            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;

            urp.msaaSampleCount = 1;
            urp.renderScale = 1f;
            EditorUtility.SetDirty(urp);
        }

        /// <summary>没有 Main 场景就创建一个只含 Bootstrap 的空场景，并写入 Build Settings。</summary>
        private static void EnsureMainScene()
        {
            if (!File.Exists(MainScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MainScenePath));

                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject("Bootstrap");
                root.AddComponent<GameBootstrap>();
                root.AddComponent<DisplayToggle>();
                EditorSceneManager.SaveScene(scene, MainScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };
        }
    }
}
