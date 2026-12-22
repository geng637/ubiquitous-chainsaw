using System.Collections.Generic;
using TMPro;
using UbiquitousChainsaw;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 一键生成「独立排行榜界面」场景：深色榜单面板 + shengyu/排行榜.png 背景。
/// 榜单数据在运行时由 LeaderboardScreen 从本地排行榜读取。
/// 菜单：Tools &gt; 轮回牌局 &gt; 生成独立排行榜场景
/// </summary>
public static class LeaderboardScreenSetup
{
    public const string ScenePath = "Assets/Scenes/LeaderboardScreen.unity";
    private const string BackgroundPath = "Assets/排行榜/排行榜.png";
    private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/SourceHanSansSC-Regular (1) SDF.asset";

    private static readonly Color Gold = new Color32(244, 199, 108, 255);
    private static readonly Color GoldDim = new Color32(198, 157, 84, 255);
    private static readonly Color Grey = new Color32(143, 166, 181, 255);
    private static readonly Color White = new Color32(231, 238, 242, 255);
    private static readonly Color BoardBg = new Color32(7, 16, 24, 240);
    private static readonly Color FooterBg = new Color32(24, 36, 46, 245);
    private static readonly Color ButtonBg = new Color32(18, 32, 43, 240);

    [MenuItem("Tools/轮回牌局/生成独立排行榜场景")]
    public static void CreateScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[排行榜] 请先退出播放模式再生成场景。");
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildSceneObjects();
        EditorSceneManager.SaveScene(scene, ScenePath);
        RegisterScene();

        AssetDatabase.Refresh();
        Debug.Log("[排行榜] 已生成独立排行榜场景：" + ScenePath);
    }

    /// <summary>供自动化调用：不弹任何窗口，直接生成并保存场景。</summary>
    public static void CreateSceneSilently()
    {
        CreateScene();
    }

    private static void BuildSceneObjects()
    {
        TMP_FontAsset font = LoadFont();
        Sprite background = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);

        // 摄像机：排行榜是纯 UI 场景，留一个纯色底避免 Game 视图提示无摄像机
        GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        Camera cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(4, 10, 14, 255);
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);

        // 输入系统
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // 画布
        GameObject canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        LeaderboardScreen screen = canvasGo.AddComponent<LeaderboardScreen>();

        // 背景：shengyu/排行榜.png 铺满全屏
        GameObject bg = CreateImage(canvasGo.transform, "背景", Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image bgImage = bg.GetComponent<Image>();
        bgImage.sprite = background;
        bgImage.preserveAspect = false;
        bgImage.type = Image.Type.Simple;

        // 压暗一层，保证文字可读
        CreateImage(canvasGo.transform, "暗角", new Color(3f / 255f, 9f / 255f, 13f / 255f, 0.42f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        // 左上角说明
        CreateText(canvasGo.transform, "页脚说明", "服务端榜单 · 无限模式历史最高分（全角色、全时期）", font, 15, new Color(0.56f, 0.65f, 0.71f, 0.85f),
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(56f, -62f), new Vector2(560f, 26f));

        // 标题
        CreateText(canvasGo.transform, "标题", "排行榜", font, 58, Gold, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -48f), new Vector2(760f, 84f), true, 8f, FontStyles.Bold);
        CreateText(canvasGo.transform, "副标题", "R A N K I N G", font, 15, Grey, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -136f), new Vector2(760f, 28f), false, 12f, FontStyles.Normal);
        CreateImage(canvasGo.transform, "标题分隔线", new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.45f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -174f), new Vector2(420f, 2f));

        // 返回按钮：与「选择模式」界面同款木牌图片（文字已烘焙在图中）
        Button backButton = CreatePlaqueButton(canvasGo.transform, "返回按钮",
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/模式选择/返回.png"),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-48f, -44f), new Vector2(220f, 110f));
        screen.backButton = backButton;
        UnityEventTools.AddVoidPersistentListener(backButton.onClick, new UnityAction(screen.ReturnToMenu));

        // 榜单面板
        GameObject board = CreateImage(canvasGo.transform, "榜单面板", BoardBg,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -72f), new Vector2(1240f, 716f));
        Outline boardOutline = board.AddComponent<Outline>();
        boardOutline.effectColor = new Color(198f / 255f, 157f / 255f, 84f / 255f, 0.65f);
        boardOutline.effectDistance = new Vector2(1.6f, -1.6f);

        CreateImage(board.transform, "顶部金线", new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.4f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-88f, 3f));

        // 表头
        CreateText(board.transform, "表头-排名", "排名", font, 17, Grey, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -30f), new Vector2(120f, 30f));
        CreateText(board.transform, "表头-玩家", "玩家", font, 17, Grey, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(198f, -30f), new Vector2(560f, 30f));
        CreateText(board.transform, "表头-积分", "积分", font, 17, Grey, TextAlignmentOptions.Right,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-54f, -30f), new Vector2(240f, 30f));
        CreateImage(board.transform, "表头分隔线", new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.28f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(-88f, 1f));

        // 可滚动榜单
        GameObject scrollGo = new GameObject("榜单滚动区", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        scrollGo.transform.SetParent(board.transform, false);
        RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.pivot = new Vector2(0.5f, 0.5f);
        scrollRt.offsetMin = new Vector2(44f, 132f);
        scrollRt.offsetMax = new Vector2(-44f, -84f);
        Image scrollBg = scrollGo.GetComponent<Image>();
        scrollBg.color = new Color(1f, 1f, 1f, 0.02f);
        scrollBg.raycastTarget = true;

        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(scrollGo.transform, false);
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.pivot = new Vector2(0.5f, 0.5f);
        vpRt.offsetMin = new Vector2(4f, 4f);
        vpRt.offsetMax = new Vector2(-16f, -4f);

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 4, 4);
        layout.spacing = 6f;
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
        scroll.scrollSensitivity = 40f;
        scroll.inertia = true;
        scroll.decelerationRate = 0.1f;

        // 行模板（运行时按数据复制）
        GameObject rowTemplate = CreateRow(content.transform, font);
        rowTemplate.name = "行模板";
        LayoutElement le = rowTemplate.AddComponent<LayoutElement>();
        le.minHeight = 62f;
        le.preferredHeight = 62f;
        rowTemplate.SetActive(false);

        // 空榜提示
        GameObject emptyHint = CreateText(scrollGo.transform, "空榜提示", "暂无排名数据\n完成一局后成绩会自动出现在这里",
            font, 24, Grey, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject;
        emptyHint.transform.SetAsLastSibling();

        // 滚动条
        Scrollbar bar = CreateScrollbar(scrollGo.transform);
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        // 底部：我的排名 / 我的最佳
        GameObject footer = CreateImage(board.transform, "我的排名条", FooterBg,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(44f, 26f), new Vector2(-88f, 84f));
        Outline footerOutline = footer.AddComponent<Outline>();
        footerOutline.effectColor = new Color(198f / 255f, 157f / 255f, 84f / 255f, 0.55f);
        footerOutline.effectDistance = new Vector2(1.4f, -1.4f);

        CreateText(footer.transform, "我的排名-标签", "我的排名", font, 19, Grey, TextAlignmentOptions.Left,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 28f), new Vector2(120f, 30f));
        screen.myRankText = CreateText(footer.transform, "我的排名-名次", "未上榜", font, 28, Gold, TextAlignmentOptions.Left,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(152f, 18f), new Vector2(220f, 46f),
            false, 0f, FontStyles.Bold);

        CreateText(footer.transform, "我的最佳-标签", "我的最佳", font, 19, Grey, TextAlignmentOptions.Right,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-264f, 28f), new Vector2(120f, 30f));
        screen.myBestText = CreateText(footer.transform, "我的最佳-积分", "-- 分", font, 28, Gold, TextAlignmentOptions.Right,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 18f), new Vector2(240f, 46f),
            false, 0f, FontStyles.Bold);

        // 绑定引用
        screen.scrollRect = scroll;
        screen.rowsRoot = content.transform;
        screen.rowTemplate = rowTemplate;
        screen.emptyHint = emptyHint;

        EditorUtility.SetDirty(canvasGo);
    }

    private static GameObject CreateRow(Transform parent, TMP_FontAsset font)
    {
        GameObject row = CreateImage(parent, "行", new Color(1f, 1f, 1f, 0.05f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 62f));

        GameObject accent = CreateImage(row.transform, "Accent", Gold,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(4f, 34f));
        accent.SetActive(true);

        CreateText(row.transform, "名次", "-", font, 26, Grey, TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(100f, 44f));
        CreateText(row.transform, "玩家", "-", font, 24, White, TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(156f, 0f), new Vector2(720f, 44f));
        CreateText(row.transform, "积分", "-", font, 24, Grey, TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(240f, 44f));
        return row;
    }

    private static Button CreatePlaqueButton(Transform parent, string name, Sprite sprite,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = CreateImage(parent, name, Color.white, anchorMin, anchorMax, pivot, pos, size);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.raycastTarget = true;

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.1f, 1.06f, 0.94f, 1f);
        colors.pressedColor = new Color(0.82f, 0.78f, 0.7f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        return button;
    }

    private static Button CreateButton(Transform parent, string name, string label, TMP_FontAsset font,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, float fontSize)
    {
        GameObject go = CreateImage(parent, name, ButtonBg, anchorMin, anchorMax, pivot, pos, size);
        Image image = go.GetComponent<Image>();
        image.raycastTarget = true;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Gold;
        outline.effectDistance = new Vector2(1.4f, -1.4f);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.94f, 0.78f);
        colors.pressedColor = new Color(0.82f, 0.72f, 0.52f);
        colors.selectedColor = Color.white;
        button.colors = colors;

        CreateText(go.transform, "文本", label, font, fontSize, Gold, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true, 2f, FontStyles.Bold);
        return button;
    }

    private static Scrollbar CreateScrollbar(Transform parent)
    {
        GameObject go = new GameObject("滚动条", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-2f, 0f);
        rt.sizeDelta = new Vector2(6f, -10f);
        Image bg = go.GetComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0.06f);
        bg.raycastTarget = true;

        GameObject handle = CreateImage(go.transform, "滑块", new Color(198f / 255f, 157f / 255f, 84f / 255f, 0.7f),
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
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size,
        bool raycastTarget = false, float characterSpacing = 0f, FontStyles style = FontStyles.Normal)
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
        text.characterSpacing = characterSpacing;
        text.fontStyle = style;
        return text;
    }

    private static TMP_FontAsset LoadFont()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    private static void RegisterScene()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[排行榜] 已把 " + ScenePath + " 加入 Build Settings。");
        }
    }
}
