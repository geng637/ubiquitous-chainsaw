using System.Collections.Generic;
using TMPro;
using UbiquitousChainsaw;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 一键在当前场景的 Canvas 上生成「轮回牌局」风格的排行榜面板。
/// 榜单区域为 ScrollView，行数随成绩数量增长，可滚动查看。
/// 菜单：Tools &gt; 轮回牌局 &gt; 添加排行榜面板
/// </summary>
public static class LeaderboardSetup
{
    private const string RootName = "排行榜面板";
    private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/SourceHanSansSC-Regular (1) SDF.asset";

    private static readonly Color Gold = new Color32(244, 199, 108, 255);
    private static readonly Color GoldDim = new Color32(198, 157, 84, 255);
    private static readonly Color Grey = new Color32(143, 166, 181, 255);
    private static readonly Color White = new Color32(231, 238, 242, 255);
    private static readonly Color PanelBg = new Color32(12, 25, 36, 235);
    private static readonly Color TabBg = new Color32(38, 52, 63, 255);

    [MenuItem("Tools/轮回牌局/添加排行榜面板")]
    public static void AddLeaderboard()
    {
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
        }

        Transform existing = canvas.transform.Find(RootName);
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        TMP_FontAsset font = LoadFont();

        GameObject root = new GameObject(RootName, typeof(RectTransform), typeof(Image), typeof(LeaderboardPanel));
        root.transform.SetParent(canvas.transform, false);

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.02f, 0.5f);
        rt.anchorMax = new Vector2(0.02f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(24f, 0f);
        rt.sizeDelta = new Vector2(470f, 842f);

        Image panelImage = root.GetComponent<Image>();
        panelImage.color = PanelBg;
        panelImage.raycastTarget = true;

        // 金色边框（用四条细线实现，避免 Outline 在半透明背景上透出底色）
        CreateImage(root.transform, "边框-上", GoldDim, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 2));
        CreateImage(root.transform, "边框-下", GoldDim, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 2));
        CreateImage(root.transform, "边框-左", GoldDim, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(2, 0));
        CreateImage(root.transform, "边框-右", GoldDim, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(2, 0));

        LeaderboardPanel panel = root.GetComponent<LeaderboardPanel>();
        panel.panelRoot = root;

        CreateText(root.transform, "标题", "排行榜", font, 40, Gold, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(400, 56));
        CreateText(root.transform, "副标题", "R A N K I N G", font, 14, Grey, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -76), new Vector2(400, 22));

        CreateImage(root.transform, "标题分隔线", new Color32(244, 199, 108, 90),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -106), new Vector2(-48, 2));

        GameObject rankedTab = CreateTab(root.transform, "排位榜标签", font, "排位榜", new Vector2(26, -120), new Vector2(284, 42));
        panel.rankedTabBg = rankedTab.GetComponent<Image>();
        panel.rankedTabLabel = rankedTab.GetComponentInChildren<TMP_Text>();
        Button rankedButton = rankedTab.GetComponent<Button>();
        UnityEventTools.AddVoidPersistentListener(rankedButton.onClick, new UnityAction(panel.SelectRankedTab));

        CreateText(root.transform, "表头-排名", "排名", font, 15, Grey, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -182), new Vector2(60, 26));
        CreateText(root.transform, "表头-玩家", "玩家", font, 15, Grey, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(120, -182), new Vector2(160, 26));
        CreateText(root.transform, "表头-积分", "积分", font, 15, Grey, TextAlignmentOptions.Right,
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -182), new Vector2(100, 26));
        CreateImage(root.transform, "表头分隔线", new Color32(244, 199, 108, 55),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -212), new Vector2(-48, 1));

        // 可滚动榜单区域
        RebuildBoard(root, font);

        // 底部我的排名
        GameObject footer = CreateImage(root.transform, "我的排名条", TabBg,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(20, 20), new Vector2(-40, 58));
        Outline footerOutline = footer.AddComponent<Outline>();
        footerOutline.effectColor = GoldDim;
        footerOutline.effectDistance = new Vector2(1.5f, -1.5f);

        CreateText(footer.transform, "我的排名-标签", "我的排名", font, 20, Grey, TextAlignmentOptions.Left,
            new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 12), new Vector2(96, 34), true);
        panel.myRankText = CreateText(footer.transform, "我的排名-名次", "未上榜", font, 20, Gold, TextAlignmentOptions.Left,
            new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(112, 12), new Vector2(110, 34), true);
        panel.myScoreText = CreateText(footer.transform, "我的排名-积分", "-- 分", font, 14, GoldDim, TextAlignmentOptions.Right,
            new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-18, 15), new Vector2(110, 28), true);

        // 关闭按钮（按 L 也可开关）
        GameObject close = CreateTab(root.transform, "关闭按钮", font, "×", new Vector2(0, 0), new Vector2(34, 34));
        RectTransform closeRt = close.GetComponent<RectTransform>();
        closeRt.anchorMin = new Vector2(1, 1);
        closeRt.anchorMax = new Vector2(1, 1);
        closeRt.pivot = new Vector2(1, 1);
        closeRt.anchoredPosition = new Vector2(-18, -18);
        Button closeButton = close.GetComponent<Button>();
        UnityEventTools.AddVoidPersistentListener(closeButton.onClick, new UnityAction(panel.Close));

        panel.ClearAll();

        Selection.activeGameObject = root;
        EditorUtility.SetDirty(root);
        MarkSceneDirty();
        Debug.Log("[排行榜] 已生成「" + RootName + "」：榜单初始为空、可滚动，成绩写入后自动排榜。");
    }

    /// <summary>
    /// 就地重建已有面板的榜单区域为 ScrollView，并清空全部示例数据。
    /// 供 Tools/轮回牌局/调整布局：按钮间距与滑动榜单 调用，不破坏面板其余部分。
    /// </summary>
    public static void RebuildBoard(GameObject root, TMP_FontAsset font = null)
    {
        if (root == null) return;
        if (font == null) font = LoadFont();

        LeaderboardPanel panel = root.GetComponent<LeaderboardPanel>();
        if (panel == null) return;

        // 移除旧的固定行容器（含旧滚动区）
        RemoveChild(root.transform, "榜单滚动区");
        RemoveChild(root.transform, "榜单");

        GameObject scrollGo = new GameObject("榜单滚动区", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        scrollGo.transform.SetParent(root.transform, false);
        RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = new Vector2(0, 0);
        scrollRt.anchorMax = new Vector2(1, 1);
        scrollRt.pivot = new Vector2(0.5f, 0.5f);
        scrollRt.offsetMin = new Vector2(24, 88);
        scrollRt.offsetMax = new Vector2(-24, -224);
        Image scrollBg = scrollGo.GetComponent<Image>();
        scrollBg.color = new Color(1f, 1f, 1f, 0.025f);
        scrollBg.raycastTarget = true;

        // Viewport：负责裁剪超出可视区的内容
        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(scrollGo.transform, false);
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.pivot = new Vector2(0.5f, 0.5f);
        vpRt.offsetMin = new Vector2(5, 4);
        vpRt.offsetMax = new Vector2(-12, -4);

        // Content：高度由子项自动撑开，行数不限
        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0, 1);
        contentRt.anchorMax = new Vector2(1, 1);
        contentRt.pivot = new Vector2(0.5f, 1);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = new Vector2(0, 0);

        VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 2, 2);
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.viewport = vpRt;
        scroll.content = contentRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35f;
        scroll.inertia = true;
        scroll.decelerationRate = 0.1f;

        // 行模板（默认隐藏，运行时按成绩数量复制）
        GameObject template = CreateRow(content.transform, 0, font);
        template.name = "行模板";
        LayoutElement le = template.AddComponent<LayoutElement>();
        le.minHeight = 46f;
        le.preferredHeight = 46f;
        template.SetActive(false);

        // 空榜提示
        GameObject empty = CreateText(scrollGo.transform, "空榜提示", "暂无排名数据\n完成排位后自动更新", font, 22, Grey,
            TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject;
        empty.transform.SetAsLastSibling();

        // 细滚动条
        Scrollbar bar = CreateScrollbar(scrollGo.transform);
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        panel.panelRoot = root;
        panel.scrollRect = scroll;
        panel.rowsRoot = content.transform;
        panel.rowTemplate = template;
        panel.emptyHint = empty;

        panel.rankedEntries = new List<LeaderboardEntry>();
        panel.casualEntries = new List<LeaderboardEntry>();
        panel.myRank = 0;
        panel.myScore = 0;

        Canvas.ForceUpdateCanvases();
        panel.SelectRankedTab();
        EditorUtility.SetDirty(root);
        MarkSceneDirty();
    }

    private static TMP_FontAsset LoadFont()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    private static void RemoveChild(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t != null) Object.DestroyImmediate(t.gameObject);
    }

    private static Scrollbar CreateScrollbar(Transform parent)
    {
        GameObject go = new GameObject("滚动条", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1, 0);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(1, 0.5f);
        rt.anchoredPosition = new Vector2(-2, 0);
        rt.sizeDelta = new Vector2(5, -10);
        Image bg = go.GetComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0.06f);
        bg.raycastTarget = true;

        GameObject handle = CreateImage(go.transform, "滑块", new Color32(198, 157, 84, 165),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image handleImg = handle.GetComponent<Image>();
        handleImg.raycastTarget = true;

        Scrollbar bar = go.GetComponent<Scrollbar>();
        bar.targetGraphic = handleImg;
        bar.handleRect = handle.GetComponent<RectTransform>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.numberOfSteps = 0;
        return bar;
    }

    private static void MarkSceneDirty()
    {
        if (EditorApplication.isPlaying) return;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
    }

    private static GameObject CreateTab(Transform parent, string name, TMP_FontAsset font, string label, Vector2 pos, Vector2 size)
    {
        GameObject go = CreateImage(parent, name, TabBg,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), pos, size);
        go.GetComponent<Image>().raycastTarget = true;
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Gold;
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();

        CreateText(go.transform, "文本", label, font, 20, Gold, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        return go;
    }

    private static GameObject CreateRow(Transform parent, int index, TMP_FontAsset font)
    {
        GameObject row = CreateImage(parent, "行_" + (index + 1), new Color(1f, 1f, 1f, 0.05f),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -index * 50f), new Vector2(0, 46));
        Image rowImage = row.GetComponent<Image>();

        GameObject accent = CreateImage(row.transform, "Accent", Gold,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(3, 42));
        accent.SetActive(index < 3);

        CreateText(row.transform, "名次", (index + 1).ToString(), font, 17, Grey, TextAlignmentOptions.Left,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(40, 30), true);
        CreateText(row.transform, "玩家", "-", font, 17, White, TextAlignmentOptions.Left,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(62, 0), new Vector2(180, 30), true);
        CreateText(row.transform, "积分", "-", font, 17, Grey, TextAlignmentOptions.Right,
            new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(100, 30), true);
        return row;
    }

    private static GameObject CreateImage(Transform parent, string name, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return go;
    }

    private static TMP_Text CreateText(Transform parent, string name, string content, TMP_FontAsset font,
        float fontSize, Color color, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool raycastTarget = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = raycastTarget;
        text.enableWordWrapping = false;
        return text;
    }
}
