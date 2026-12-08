using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 一键构建营地界面场景（Assets/Scenes/Camp.unity）。
/// 菜单：Tools/轮回牌局/构建营地界面场景
/// 内容：营地背景图（Assets/营地界面/场景_营地.png）+ 标题 + 右侧「前进」按钮（回到地图继续推进）。
/// 可重复执行：每次都会重置为该结构的干净场景。
/// </summary>
public static class CampSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/Camp.unity";
    private const string BackgroundPath = "Assets/营地界面/场景_营地.png";
    private const string FontPath = "Assets/战斗界面/字体/BattleChinese SDF.asset";
    private const string ReturnSceneName = "MapScreen";
    private const float PanelWidth = 1600f;
    private const float PanelHeight = 1050f;

    private static TMP_FontAsset _font;

    [MenuItem("Tools/轮回牌局/构建营地界面场景")]
    public static void Build()
    {
        // 静默保存当前已打开场景，避免自动化执行时弹出模态对话框
        EditorSceneManager.SaveOpenScenes();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (_font == null)
        {
            Debug.LogWarning("[CampSceneBuilder] 未找到中文字体，将使用 TMP 默认字体（中文可能显示为方块）。");
        }

        // ---------------------------------------------------------------- 相机
        var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraGo.tag = "MainCamera";
        cameraGo.transform.position = new Vector3(0f, 0f, -10f);
        var camera = cameraGo.GetComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.06f, 0.05f, 0.04f, 1f);

        // ---------------------------------------------------------------- 画布
        var canvasGo = new GameObject("CampCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)canvasGo.transform;

        // ---------------------------------------------------------------- 营地背景
        Sprite background = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
        if (background == null)
        {
            Debug.LogError("[CampSceneBuilder] 找不到营地背景图：" + BackgroundPath);
        }
        var backgroundImage = CreateImage("营地背景", root, background, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
        Stretch(backgroundImage.rectTransform);

        // 背景铺满并保持原始比例（EnvelopeParent：超出部分裁切，不拉伸变形）
        var bgArf = backgroundImage.gameObject.AddComponent<AspectRatioFitter>();
        bgArf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        if (background != null) bgArf.aspectRatio = background.rect.width / background.rect.height;

        // 顶部渐隐条：让标题在明亮背景上也看得清
        var titleStrip = CreateImage("标题背景", root, null, new Color(0f, 0f, 0f, 0.55f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 130f), false);
        titleStrip.rectTransform.offsetMin = new Vector2(0f, -130f);
        titleStrip.rectTransform.offsetMax = Vector2.zero;

        var title = CreateText("营地标题", titleStrip.rectTransform, "营地", 56f,
            new Color(1f, 0.88f, 0.62f), TextAlignmentOptions.Center);
        Stretch(title.rectTransform);
        title.fontStyle = FontStyles.Bold;

        // ---------------------------------------------------------------- 休息 / 锻造 文字
        // 休息：上方钥匙的正下方
        var restLabel = CreateSpriteLabel("休息文字", root, "Assets/营地界面/文字-休息.png", new Vector2(0.315f, 0.52f), 260f);
        var restButton = restLabel.gameObject.AddComponent<Button>();
        restButton.targetGraphic = restLabel;
        restButton.transition = Selectable.Transition.ColorTint;
        restLabel.raycastTarget = true;

        // 锻造：火堆与桌子之间的空地
        var forgeLabel = CreateSpriteLabel("锻造文字", root, "Assets/营地界面/文字-锻造.png", new Vector2(0.70f, 0.43f), 260f);
        var forgeButton = forgeLabel.gameObject.AddComponent<Button>();
        forgeButton.targetGraphic = forgeLabel;
        forgeButton.transition = Selectable.Transition.ColorTint;
        forgeLabel.raycastTarget = true;

        // ---------------------------------------------------------------- 前进（回到地图的下一节点）
        Sprite forwardSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/战斗界面/按钮/前进.png");
        if (forwardSprite == null)
        {
            Debug.LogWarning("[CampSceneBuilder] 找不到前进按钮图片：Assets/战斗界面/按钮/前进.png");
        }

        var forwardButton = CreateImage("前进按钮", root, forwardSprite, Color.white,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-100f, -240f), new Vector2(220f, 86f), true);
        var button = forwardButton.gameObject.AddComponent<Button>();
        button.targetGraphic = forwardButton;
        button.transition = Selectable.Transition.ColorTint;

        var jump = forwardButton.gameObject.AddComponent<SceneJumpController>();
        jump.TargetSceneName = ReturnSceneName;
        UnityEventTools.AddPersistentListener(button.onClick, (UnityAction)jump.JumpToTargetScene);

        // ---------------------------------------------------------------- 休息选项框（默认隐藏）
        var restPanel = CreateOptionPanel(root, "休息面板", "休息", out RectTransform restFrame, out Button restCloseButton);

        // 休息选项：血量图标 + 回复30%血量
        var healOption = CreateImage("休息选项", restFrame, null, new Color(0.26f, 0.15f, 0.09f, 0.85f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 32f), new Vector2(1100f, 236f), false);
        var healButton = healOption.gameObject.AddComponent<Button>();
        healButton.targetGraphic = healOption;
        healButton.transition = Selectable.Transition.ColorTint;

        Sprite healSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/选人界面/血量.png");
        if (healSprite == null)
        {
            Debug.LogError("[CampSceneBuilder] 找不到血量图标：Assets/选人界面/血量.png");
        }
        CreateImage("血量图标", healOption.rectTransform, healSprite, Color.white,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(60f, 0f), new Vector2(172f, 172f), true);

        var healText = CreateText("休息选项文字", healOption.rectTransform, "回复30%血量", 68f,
            new Color(0.98f, 0.90f, 0.78f), TextAlignmentOptions.Left);
        healText.rectTransform.offsetMin = new Vector2(264f, 0f);
        healText.rectTransform.offsetMax = new Vector2(-64f, 0f);
        healText.enableWordWrapping = false;
        healText.alignment = TextAlignmentOptions.Left;

        // ---------------------------------------------------------------- 锻造选项框（默认隐藏）
        var forgePanel = CreateOptionPanel(root, "锻造面板", "锻造", out RectTransform forgeFrame, out Button forgeCloseButton);
        CreateForgeUpgradeLayout(forgeFrame,
            out Button forgeSourceButton, out Image forgeSourceImage,
            out Image forgeUpgradedImage, out Button forgeUpgradeButton);

        // 卡组选择弹窗：显示当前整局卡组中的每一张牌（包括重复牌）
        var deckPanel = CreateOptionPanel(root, "卡组面板", "卡组", out RectTransform deckFrame, out Button deckCloseButton);
        var deckTitle = deckFrame.Find("选项框标题") as RectTransform;
        if (deckTitle != null)
        {
            deckTitle.offsetMin = new Vector2(0f, -185f);
            deckTitle.offsetMax = new Vector2(0f, -70f);
        }
        ((RectTransform)deckCloseButton.transform).anchoredPosition = new Vector2(0f, 90f);

        var deckCardsGo = new GameObject("卡组卡牌容器", typeof(RectTransform), typeof(GridLayoutGroup));
        var deckCardRoot = (RectTransform)deckCardsGo.transform;
        deckCardRoot.SetParent(deckFrame, false);
        deckCardRoot.anchorMin = new Vector2(0.5f, 0.5f);
        deckCardRoot.anchorMax = new Vector2(0.5f, 0.5f);
        deckCardRoot.pivot = new Vector2(0.5f, 0.5f);
        deckCardRoot.anchoredPosition = new Vector2(0f, 10f);
        deckCardRoot.sizeDelta = new Vector2(1300f, 564f);
        var deckGrid = deckCardsGo.GetComponent<GridLayoutGroup>();
        deckGrid.cellSize = new Vector2(180f, 270f);
        deckGrid.spacing = new Vector2(24f, 24f);
        deckGrid.childAlignment = TextAnchor.MiddleCenter;
        deckGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        deckGrid.constraintCount = 6;

        // 控制器：负责休息、锻造与卡组选择交互
        var controllerGo = new GameObject("CampController");
        var content = controllerGo.AddComponent<BattleContent>();
        FillCampCardContent(content);
        var campScreen = controllerGo.AddComponent<CampScreen>();
        campScreen.restButton = restButton;
        campScreen.restPanel = restPanel;
        campScreen.restCloseButton = restCloseButton;
        campScreen.restHealButton = healButton;
        campScreen.healPercent = 30;
        campScreen.forgeButton = forgeButton;
        campScreen.forgePanel = forgePanel;
        campScreen.forgeCloseButton = forgeCloseButton;
        campScreen.content = content;
        campScreen.forgeSourceButton = forgeSourceButton;
        campScreen.forgeSourceImage = forgeSourceImage;
        campScreen.forgeUpgradedImage = forgeUpgradedImage;
        campScreen.forgeUpgradeButton = forgeUpgradeButton;
        campScreen.deckPanel = deckPanel;
        campScreen.deckCloseButton = deckCloseButton;
        campScreen.deckCardRoot = deckCardRoot;

        // ---------------------------------------------------------------- 事件系统
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddSceneIfMissing(ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[CampSceneBuilder] 营地界面场景构建完成：" + ScenePath);
    }

    // ------------------------------------------------------------------ 工具方法
    /// <summary>创建统一风格的选项框（遮罩 + 木板框 + 标题 + 关闭按钮），默认隐藏。</summary>
    private static GameObject CreateOptionPanel(Transform parent, string panelName, string title,
        out RectTransform frameRect, out Button closeButton)
    {
        var panel = new GameObject(panelName, typeof(RectTransform));
        var panelRect = (RectTransform)panel.transform;
        panelRect.SetParent(parent, false);
        Stretch(panelRect);

        var backdrop = CreateImage("遮罩", panelRect, null, new Color(0f, 0f, 0f, 0.62f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
        Stretch(backdrop.rectTransform);

        Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/营地界面/选项框.png");
        if (frameSprite == null)
        {
            Debug.LogError("[CampSceneBuilder] 找不到选项框图片：Assets/营地界面/选项框.png");
        }

        var frame = CreateImage("选项框", panelRect, frameSprite, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(PanelWidth, PanelHeight), false);
        frameRect = frame.rectTransform;

        var titleText = CreateText("选项框标题", frameRect, title, 72f,
            new Color(1f, 0.86f, 0.55f), TextAlignmentOptions.Center);
        var titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.offsetMin = new Vector2(0f, -305f);
        titleRect.offsetMax = new Vector2(0f, -178f);
        titleText.fontStyle = FontStyles.Bold;

        var closeImage = CreateImage("关闭按钮", frameRect, null, new Color(0.32f, 0.19f, 0.13f, 0.95f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 192f), new Vector2(384f, 116f), false);
        closeButton = closeImage.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;
        closeButton.transition = Selectable.Transition.ColorTint;

        var closeText = CreateText("关闭文本", closeImage.rectTransform, "关闭", 48f,
            new Color(0.98f, 0.94f, 0.86f), TextAlignmentOptions.Center);
        Stretch(closeText.rectTransform);

        panel.SetActive(false);
        return panel;
    }

    /// <summary>锻造界面：左侧选卡，右侧预览强化卡面，中间按钮确认强化。</summary>
    private static void CreateForgeUpgradeLayout(RectTransform parent,
        out Button sourceButton, out Image sourceImage,
        out Image upgradedImage, out Button upgradeButton)
    {
        sourceButton = CreateForgeCardSlot(parent, "卡牌位置_左", new Vector2(-360f, 0f), true, out sourceImage);
        CreateForgeCardSlot(parent, "卡牌位置_右", new Vector2(360f, 0f), false, out upgradedImage);

        var arrowColor = new Color(0.95f, 0.72f, 0.35f, 0.95f);
        var line = CreateImage("强化连接线", parent, null, arrowColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(370f, 8f), false);
        line.raycastTarget = false;

        var upper = CreateImage("强化箭头上", parent, null, arrowColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(160f, 20f), new Vector2(70f, 8f), false);
        upper.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);
        upper.raycastTarget = false;

        var lower = CreateImage("强化箭头下", parent, null, arrowColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(160f, -20f), new Vector2(70f, 8f), false);
        lower.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
        lower.raycastTarget = false;

        var upgradeBackground = CreateImage("强化按钮", parent, null, new Color(0.32f, 0.19f, 0.13f, 0.98f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 100f), new Vector2(250f, 100f), true);
        upgradeButton = upgradeBackground.gameObject.AddComponent<Button>();
        upgradeButton.targetGraphic = upgradeBackground;
        upgradeButton.transition = Selectable.Transition.ColorTint;

        var upgradeText = CreateText("强化文字", upgradeBackground.rectTransform, "强化", 56f,
            new Color(1f, 0.86f, 0.55f), TextAlignmentOptions.Center);
        Stretch(upgradeText.rectTransform);
        upgradeText.fontStyle = FontStyles.Bold;
    }

    private static Button CreateForgeCardSlot(RectTransform parent, string name, Vector2 position,
        bool clickable, out Image cardImage)
    {
        var border = CreateImage(name, parent, null, new Color(0.60f, 0.38f, 0.18f, 0.95f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            position, new Vector2(276f, 406f), false);
        border.raycastTarget = clickable;

        cardImage = CreateImage("空卡位", border.rectTransform, null, new Color(0.13f, 0.08f, 0.05f, 0.80f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(260f, 390f), true);
        cardImage.raycastTarget = clickable;

        if (!clickable) return null;
        var button = border.gameObject.AddComponent<Button>();
        button.targetGraphic = border;
        button.transition = Selectable.Transition.ColorTint;
        return button;
    }

    private static void FillCampCardContent(BattleContent content)
    {
        content.tiaCards = LoadSprites("Assets/战斗界面/人物/缇亚/缇亚—卡牌/",
            "燃薪.png", "余温.png", "剪芯.png", "微光.png", "暮色.png", "火种.png", "焚灯.png", "破晓.png", "长明.png");
        content.tiaUpgradedCards = LoadSprites("Assets/战斗界面/人物/缇亚/缇亚—卡牌/强化/",
            "燃薪强化.png", "余温强化.png", "剪芯强化.png", "微光强化.png", "暮色强化.png", "火种强化.png", "焚灯强化.png", "破晓强化.png", "长明强化.png");
        content.yayaCards = LoadSprites("Assets/战斗界面/人物/钥鸦/钥鸦—卡牌/",
            "开锁专家.png", "拖门.png", "挡板.png", "换手.png", "真空.png", "铜心.jpg", "铜锈.png", "静默.png", "齿痕.png");
        content.yayaUpgradedCards = LoadSprites("Assets/战斗界面/人物/钥鸦/钥鸦—卡牌/强化/",
            "开锁专家强化.png", "拖门强化.png", "挡板强化.png", "换手强化.png", "真空强化.png", "铜心强化.png", "铜锈强化.png", "静默强化.png", "齿痕强化.png");
    }

    private static Sprite[] LoadSprites(string folder, params string[] names)
    {
        var sprites = new Sprite[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            string path = folder + names[i];
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprites[i] == null) Debug.LogError("[CampSceneBuilder] 找不到卡牌图片：" + path);
        }
        return sprites;
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size, bool preserveAspect)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.preserveAspect = preserveAspect;
        return image;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string content, float fontSize,
        Color color, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        if (_font != null) text.font = _font;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>按图片原始比例创建文字标签（不可点，避免挡住其它交互）。</summary>
    private static Image CreateSpriteLabel(string name, Transform parent, string spritePath, Vector2 anchor, float width)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null)
        {
            Debug.LogError("[CampSceneBuilder] 找不到文字图片：" + spritePath);
            return null;
        }

        float height = width * sprite.rect.height / sprite.rect.width;
        var image = CreateImage(name, parent, sprite, Color.white,
            anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height), false);
        image.raycastTarget = false;
        return image;
    }

    private static void AddSceneIfMissing(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == path) return;
        }
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
