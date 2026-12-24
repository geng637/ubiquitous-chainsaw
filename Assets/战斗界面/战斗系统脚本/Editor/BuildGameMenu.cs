#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using System.IO;
using UnityEngine;

/// <summary>
/// 一键打包 Windows 版游戏。菜单：Tools/Build/打包 Windows 版
/// 输出目录：D:\System\单机游戏实训\Build\轮回牌局\
/// </summary>
public static class BuildGameMenu
{
    private const string BuildOutputDir = @"D:\System\单机游戏实训\Build\轮回牌局";
    private const string ExeName = "轮回牌局.exe";

    [MenuItem("Tools/Build/打包 Windows 版")]
    public static void BuildWindows()
    {
        // 收集 EditorBuildSettings 里已勾选的场景
        var scenes = new System.Collections.Generic.List<string>();
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled) scenes.Add(scene.path);
        }

        if (scenes.Count == 0)
        {
            EditorUtility.DisplayDialog("打包失败", "没有可用场景。请先在 File → Build Settings 里把场景加进去。", "知道了");
            return;
        }

        // 确保输出目录存在
        Directory.CreateDirectory(BuildOutputDir);
        string outputPath = Path.Combine(BuildOutputDir, ExeName);

        // 打包选项
        var options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = outputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development | BuildOptions.AllowDebugging
        };

        Debug.Log($"[Build] 开始打包到 {outputPath}，共 {scenes.Count} 个场景");
        var report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            long sizeMb = (long)summary.totalSize / (1024 * 1024);
            Debug.Log($"[Build] 打包成功！输出：{outputPath}（{sizeMb} MB）");
            EditorUtility.DisplayDialog("打包成功",
                $"游戏已打包到：\n{BuildOutputDir}\n\n下一步：打开 cmd 输入：\nset SLAY_SERVER_URL=http://10.159.81.192:8080\nstart \"\" \"{outputPath}\"",
                "打开输出目录");
            EditorUtility.RevealInFinder(BuildOutputDir);
        }
        else
        {
            Debug.LogError($"[Build] 打包失败：{summary.result}，错误数：{summary.totalErrors}");
            EditorUtility.DisplayDialog("打包失败", "请看 Console 窗口的红字，把错误信息发我。", "知道了");
        }
    }
}
#endif
