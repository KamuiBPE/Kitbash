// BuildScript.cs
// 作用：命令行一键“配置工程 + 构建 Windows x64”，供 Agent 在 batchmode 下反复使用。
// 技巧：-executeMethod 调用静态方法；构建结果用 BuildReport 判定，失败时返回非 0 退出码，方便脚本判断。
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Kitbash.EditorTools
{
    /// <summary>构建入口。命令行示例见 README.md。</summary>
    public static class BuildScript
    {
        private const string WindowsExePath = "Build/Windows/Kitbash.exe";

        [MenuItem("Kitbash/Build Windows")]
        public static void BuildWindows()
        {
            // 先确保工程配置与场景是最新的
            ProjectSetup.Setup();

            bool ok = BuildInternal();
            Debug.Log("[Kitbash] 构建" + (ok ? "成功" : "失败") + "：" + WindowsExePath);

            // batchmode 下用退出码表达结果
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool BuildInternal()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.MainScenePath },
                locationPathName = WindowsExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log(string.Format(
                "[Kitbash] BuildResult={0} errors={1} size={2} bytes time={3}",
                summary.result, summary.totalErrors, summary.totalSize, summary.totalTime));

            return summary.result == BuildResult.Succeeded;
        }
    }
}
