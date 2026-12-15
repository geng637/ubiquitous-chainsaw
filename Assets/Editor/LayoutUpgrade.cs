using UbiquitousChainsaw;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 在现有场景基础上就地调整：拉开娱乐/排位按钮间距，清空榜单并重建为可滚动列表。
/// 菜单：Tools &gt; 轮回牌局 &gt; 调整布局：按钮间距与滑动榜单
/// </summary>
public static class LayoutUpgrade
{
    [MenuItem("Tools/轮回牌局/调整布局：按钮间距与滑动榜单")]
    public static void Run()
    {
        Canvas mode = null;
        foreach (Canvas c in Object.FindObjectsOfType<Canvas>(true))
        {
            if (c.name == "模式选择") { mode = c; break; }
        }

        int moved = 0;
        if (mode != null)
        {
            // 「轮回牌局」四个大字：「轮」中心约在画面 32.4% 处，「局」约在 69.2% 处
            moved += SetButtonAnchor(mode.transform, "娱乐", 0.324f);
            moved += SetButtonAnchor(mode.transform, "排位", 0.692f);
        }
        else Debug.LogWarning("[LayoutUpgrade] 未找到「模式选择」Canvas，跳过按钮调整。");

        LeaderboardPanel panel = Object.FindFirstObjectByType<LeaderboardPanel>(FindObjectsInactive.Include);
        if (panel == null)
        {
            Debug.LogError("[LayoutUpgrade] 场景中找不到排行榜面板，请先用 Tools > 轮回牌局 > 添加排行榜面板。");
            return;
        }

        LeaderboardSetup.RebuildBoard(panel.gameObject);

        EditorUtility.SetDirty(panel.gameObject);
        if (mode != null) EditorUtility.SetDirty(mode.gameObject);
        if (!EditorApplication.isPlaying)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log("[LayoutUpgrade] 完成：娱乐/排位按钮中心改为 ±215，榜单已清空并重建为可滚动列表（调整按钮 " + moved + " 个）。");
    }

    private static int SetButtonAnchor(Transform parent, string name, float anchorX)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            Debug.LogWarning("[LayoutUpgrade] 未找到按钮：" + name);
            return 0;
        }
        RectTransform rt = t as RectTransform;
        if (rt == null) return 0;

        // 用锚点对准标题文字的水平位置，不随分辨率漂移
        rt.anchorMin = new Vector2(anchorX, 0.5f);
        rt.anchorMax = new Vector2(anchorX, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -75f);
        EditorUtility.SetDirty(t.gameObject);
        return 1;
    }
}
