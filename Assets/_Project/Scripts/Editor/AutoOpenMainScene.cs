// AutoOpenMainScene.cs
// 作用：打开工程时如果编辑器停在空白 Untitled 场景，自动打开 Assets/_Project/Scenes/Main.unity。
// 技巧：工程是纯代码驱动的——场景里只有一个 Bootstrap，玩家/地图/UI 全部由 GameBootstrap 在运行时生成，
//       所以「没打开 Main.unity」或「没按 Play」看起来就是一片空白，很容易被误判成工程是空的。
//       Library/ 被 .gitignore 排除，新克隆的工程没有「上次打开的场景」记录（LastSceneManagerSetup.txt 为
//       sceneSetups: []），必然落到空白场景，因此这里补一个兜底。
// 自检：batchmode -executeMethod Kitbash.EditorTools.AutoOpenMainScene.SelfCheck
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kitbash.EditorTools
{
    /// <summary>工程打开时自动进入 Main 场景，避免新环境看到空白编辑器。</summary>
    [InitializeOnLoad]
    public static class AutoOpenMainScene
    {
        /// <summary>空白场景通常自带 Main Camera + Directional Light 两个根物体，超过这个数就认为用户动过。</summary>
        private const int EmptySceneRootLimit = 2;

        static AutoOpenMainScene()
        {
            // 域加载阶段不能改场景，等编辑器空闲下来再做
            EditorApplication.delayCall += TryOpenMainScene;
        }

        private static void TryOpenMainScene()
        {
            // 批处理构建/命令行构建时绝不插手，否则会抢掉 BuildScript 自己的场景流程
            if (Application.isBatchMode) return;
            if (BuildPipeline.isBuildingPlayer) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!ShouldAutoOpen(EditorSceneManager.GetActiveScene())) return;

            OpenMain();
        }

        /// <summary>判断当前场景是不是「该被替换掉的空白场景」。独立出来是为了能在 batchmode 里自检。</summary>
        internal static bool ShouldAutoOpen(Scene active)
        {
            // 已经有真实场景（上次打开过、或用户自己开的）就不打扰
            if (!string.IsNullOrEmpty(active.path)) return false;

            // 用户动过的场景不抢
            if (active.isDirty) return false;
            if (active.rootCount > EmptySceneRootLimit) return false;

            return File.Exists(ProjectSetup.MainScenePath);
        }

        internal static void OpenMain()
        {
            EditorSceneManager.OpenScene(ProjectSetup.MainScenePath, OpenSceneMode.Single);
            Debug.Log("[Kitbash] 已自动打开 " + ProjectSetup.MainScenePath +
                      "（工程是纯代码驱动：按 Play 才会生成玩家/地图/UI）");
        }

        /// <summary>
        /// batchmode 自检：造一个空白场景 → 断言 ShouldAutoOpen 为真 → 真的打开 Main → 断言场景路径正确。
        /// 这样不用拉起 GUI 编辑器也能验证逻辑（GUI 编辑器在本机容易被外部因素提前杀掉，不适合做验证）。
        /// </summary>
        public static void SelfCheck()
        {
            bool pass = true;

            Scene empty = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            bool should = ShouldAutoOpen(empty);
            Debug.Log("[SelfCheck] 空白场景(path='" + empty.path + "', roots=" + empty.rootCount +
                      ") -> ShouldAutoOpen=" + should);
            if (!should) pass = false;

            // 已经打开真实场景时不应再抢
            EditorSceneManager.OpenScene(ProjectSetup.MainScenePath, OpenSceneMode.Single);
            bool shouldAgain = ShouldAutoOpen(EditorSceneManager.GetActiveScene());
            Debug.Log("[SelfCheck] 已打开 Main 后 ShouldAutoOpen=" + shouldAgain + "（应为 False）");
            if (shouldAgain) pass = false;

            // 回到空白场景，走真实的一次自动打开
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (ShouldAutoOpen(EditorSceneManager.GetActiveScene())) OpenMain();

            string after = EditorSceneManager.GetActiveScene().path.Replace('\\', '/');
            bool opened = after.EndsWith("Assets/_Project/Scenes/Main.unity");
            Debug.Log("[SelfCheck] 自动打开后场景 = '" + after + "' -> " + (opened ? "OK" : "WRONG"));
            if (!opened) pass = false;

            Debug.Log("[SelfCheck] 结果 = " + (pass ? "PASS" : "FAIL"));
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
