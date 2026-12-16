using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 生成独立的「选择模式」场景：模式选择插画背景 + 木牌按钮（闯关 / 无限 / 排行榜 / 返回）+ 齿轮设置入口。
/// 生成后可单独打开该场景手动微调按钮尺寸，改动直接作用于游戏流程。
/// 菜单：Tools &gt; 轮回牌局 &gt; 生成独立选择模式场景
/// </summary>
public static class ModeSelectSetup
{
    public const string ScenePath = "Assets/Scenes/ModeSelectScreen.unity";

    private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/SourceHanSansSC-Regular (1) SDF.asset";
    private const string BgPath = "Assets/模式选择/背景.png";
    private const string CasualSpritePath = "Assets/模式选择/闯关.png";
    private const string RankedSpritePath = "Assets/模式选择/无限.png";
    private const string RankingSpritePath = "Assets/模式选择/排行榜.png";
    private const string BackSpritePath = "Assets/模式选择/返回.png";
    private const string SettingsSpritePath = "Assets/战斗界面/按钮/设置.png";

    private static readonly Color Gold = new Color32(244, 199, 108, 255);
    private static readonly Color Grey = new Color32(143, 166, 181, 255);

    [MenuItem("Tools/轮回牌局/生成独立选择模式场景")]
    public static void CreateScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[ModeSelect] 请先退出播放模式再生成场景。");
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildSceneObjects();
        EditorSceneManager.SaveScene(scene, ScenePath);
        RegisterScene();

        AssetDatabase.Refresh();
        Debug.Log("[ModeSelect] 已生成独立选择模式场景：" + ScenePath);
    }

    private static void BuildSceneObjects()
    {
        TMP_FontAsset font = LoadAsset<TMP_FontAsset>(FontPath);
        if (font == null) font = TMP_Settings.defaultFontAsset;

        // 摄像机：纯 UI 场景，留一个纯色底避免 Game 视图提示无摄像机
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
        GameObject canvasGo = new GameObject("模式选择", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // 控制器
        GameObject ctrlGo = new GameObject("模式选择控制器", typeof(ModeSelectScreenController));
        ModeSelectScreenController ctrl = ctrlGo.GetComponent<ModeSelectScreenController>();

        // 背景插画（16:9，铺满）
        GameObject bg = CreateImage(canvasGo.transform, "背景", Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image bgImg = bg.GetComponent<Image>();
        bgImg.sprite = LoadAsset<Sprite>(BgPath);
        bgImg.type = Image.Type.Simple;
        bgImg.preserveAspect = false;
        bgImg.raycastTarget = false;

        // 轻微压暗，保证标题与木牌边缘清楚
        CreateImage(canvasGo.transform, "暗化层", new Color(0f, 0f, 0f, 0.18f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        // 标题
        CreateText(canvasGo.transform, "标题", "选择模式", font, 56, Gold, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 372f), new Vector2(900f, 90f));
        CreateText(canvasGo.transform, "副标题", "M O D E   S E L E C T", font, 17, Grey, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 322f), new Vector2(900f, 30f));
        CreateImage(canvasGo.transform, "标题分隔线", new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 296f), new Vector2(360f, 2f));

        // 闯关 / 无限：木牌图片（文字已烘焙在图中）
        GameObject casual = CreatePlaqueButton(canvasGo.transform, "闯关", LoadAsset<Sprite>(CasualSpritePath),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-280f, -290f), new Vector2(420f, 183f));
        UnityEventTools.AddVoidPersistentListener(casual.GetComponent<Button>().onClick, new UnityAction(ctrl.SelectCasual));

        GameObject ranked = CreatePlaqueButton(canvasGo.transform, "无限", LoadAsset<Sprite>(RankedSpritePath),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(280f, -290f), new Vector2(458f, 184f));
        UnityEventTools.AddVoidPersistentListener(ranked.GetComponent<Button>().onClick, new UnityAction(ctrl.SelectRanked));

        // 排行榜入口（右上角）
        GameObject entry = CreatePlaqueButton(canvasGo.transform, "排行榜入口", LoadAsset<Sprite>(RankingSpritePath),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-48f, -44f), new Vector2(240f, 116f));
        UnityEventTools.AddVoidPersistentListener(entry.GetComponent<Button>().onClick, new UnityAction(ctrl.OpenLeaderboard));

        // 设置齿轮（右上角，排行榜左边）
        GameObject settings = CreatePlaqueButton(canvasGo.transform, "设置", LoadAsset<Sprite>(SettingsSpritePath),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-304f, -52f), new Vector2(100f, 100f));
        UnityEventTools.AddVoidPersistentListener(settings.GetComponent<Button>().onClick, new UnityAction(AudioSettingsPanel.Show));

        // 返回（左上角）
        GameObject back = CreatePlaqueButton(canvasGo.transform, "返回", LoadAsset<Sprite>(BackSpritePath),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(48f, -44f), new Vector2(220f, 110f));
        UnityEventTools.AddVoidPersistentListener(back.GetComponent<Button>().onClick, new UnityAction(ctrl.CloseModeSelect));

        EditorUtility.SetDirty(canvasGo);
        EditorUtility.SetDirty(ctrlGo);
    }

    private static GameObject CreatePlaqueButton(Transform parent, string name, Sprite sprite,
        Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = CreateImage(parent, name, Color.white, aMin, aMax, pivot, pos, size);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        img.raycastTarget = true;

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.1f, 1.06f, 0.94f, 1f);
        cb.pressedColor = new Color(0.82f, 0.78f, 0.7f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        return go;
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
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    private static TMP_Text CreateText(Transform parent, string name, string content, TMP_FontAsset font,
        float fontSize, Color color, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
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
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        return text;
    }

    private static T LoadAsset<T>(string path) where T : Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private static void RegisterScene()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[ModeSelect] 已把 " + ScenePath + " 加入 Build Settings。");
        }
    }
}
