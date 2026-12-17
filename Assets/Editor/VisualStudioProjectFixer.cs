using UnityEditor;

/// <summary>
/// Unity 生成的 .csproj 默认写入 Visual Studio Tools for Unity 专属的项目类型 GUID
/// （E097FAD1-6243-4DAD-9C02-E9B9EFC3FFC1）。未安装「使用 Unity 的游戏开发」工作负载的
/// Visual Studio 打开时会报“找不到此项目类型所基于的应用程序”。
/// 这里在生成工程文件后去掉该 GUID，让普通 C# 环境的 Visual Studio 也能正常打开。
/// </summary>
public class VisualStudioProjectFixer : AssetPostprocessor
{
    private const string UnityProjectTypeGuid = "{E097FAD1-6243-4DAD-9C02-E9B9EFC3FFC1};";

    private static string OnGeneratedCSProject(string path, string content)
    {
        return content.Replace(UnityProjectTypeGuid, string.Empty);
    }
}
