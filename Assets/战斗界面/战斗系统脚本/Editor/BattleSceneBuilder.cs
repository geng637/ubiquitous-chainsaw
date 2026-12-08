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
/// 一键构建战斗场景并接通「选人 → 地图 → 战斗」流程。
/// 菜单：Tools/轮回牌局/构建与接线战斗场景
/// 说明：只创建/修改菜单里声明的内容（NormalStage、选人界面“下一步”、MapScreen 的桥接组件、Build Settings）。
/// </summary>
public static class BattleSceneBuilder
{
    private const string BattleScenePath = "Assets/Scenes/NormalStage.unity";
    private const string CharacterSelectScenePath = "Assets/Scenes/CharacterSelect.unity";
    private const string MapScenePath = "Assets/Scenes/MapScreen.unity";

    private const string FontPath = "Assets/战斗界面/字体/BattleChinese SDF.asset";

    private static TMP_FontAsset _font;

    private static Sprite _whiteSprite;
    private static Sprite WhiteSprite
    {
        get
        {
            if (_whiteSprite == null)
            {
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
            }
            return _whiteSprite;
        }
    }

    [MenuItem("Tools/轮回牌局/构建与接线战斗场景")]
    public static void BuildAll()
    {
        // 静默保存当前已打开场景，避免自动化执行时弹出模态对话框
        EditorSceneManager.SaveOpenScenes();

        EnsureBuildSettings();
        BuildBattleScene();
        PatchCharacterSelect();
        PatchMapScene();
        EnsureBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BattleSceneBuilder] 战斗场景与流程接线完成。");
    }

    // ------------------------------------------------------------------ 构建战斗场景
    private static void BuildBattleScene()
    {
        Scene scene = EditorSceneManager.OpenScene(BattleScenePath, OpenSceneMode.Single);

        // 清理旧的生成物，保证可重复执行
        DestroyIfExists("BattleCanvas");
        DestroyIfExists("BattleController");
        DestroyIfExists("EventSystem");

        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (_font == null)
        {
            Debug.LogWarning("[BattleSceneBuilder] 未找到中文字体，将使用 TMP 默认字体（中文可能显示为方块）。");
        }

        var canvasGo = new GameObject("BattleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var root = (RectTransform)canvasGo.transform;

        // 背景
        var background = CreateImage("背景", root, null, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
        Stretch(background.rectTransform);

        // 背景铺满并保持 16:9（战斗背景运行时赋值，统一按 1536x864 比例，不拉伸变形）
        var bgArf = background.gameObject.AddComponent<AspectRatioFitter>();
        bgArf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        bgArf.aspectRatio = 1536f / 864f;

        // 角色与敌人
        var playerArt = CreateImage("角色立绘", root, null, Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(460f, 120f), new Vector2(520f, 760f), true);

        var enemyArt = CreateImage("敌人立绘", root, null, Color.white,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-470f, 120f), new Vector2(640f, 800f), true);

        // 顶部：金币（玩家血量统一由左上角血条显示，不再单独放生命面板）
        var coinPanel = CreateImage("金币面板", root, null, new Color(0f, 0f, 0f, 0.45f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(36f, -96f), new Vector2(180f, 50f), false);
        var coinIcon = CreateImage("金币图标", coinPanel.rectTransform, null, Color.white,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(8f, 0f), new Vector2(38f, 38f), true);
        var coinText = CreateText("金币文本", coinPanel.rectTransform, "99", 28f,
            new Color(1f, 0.9f, 0.55f), TextAlignmentOptions.MidlineLeft);
        coinText.rectTransform.anchorMin = new Vector2(0f, 0f);
        coinText.rectTransform.anchorMax = new Vector2(1f, 1f);
        coinText.rectTransform.offsetMin = new Vector2(52f, 4f);
        coinText.rectTransform.offsetMax = new Vector2(-8f, -4f);

        // 右上角：设置与卡组
        var settingsButton = CreateButton("设置按钮", root, null, new Color(1f, 1f, 1f, 0f),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-36f, -30f), new Vector2(64f, 64f));
        var settingsIcon = CreateImage("设置图标", settingsButton.GetComponent<RectTransform>(), null, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        Stretch(settingsIcon.rectTransform);

        var deckIcon = CreateImage("卡组图标", root, null, Color.white,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-116f, -30f), new Vector2(60f, 60f), true);
        var deckButton = deckIcon.gameObject.AddComponent<Button>();
        deckButton.targetGraphic = deckIcon;
        deckButton.transition = Selectable.Transition.ColorTint;
        var deckCountText = CreateText("卡组数量", deckIcon.rectTransform, "12", 24f, Color.white,
            TextAlignmentOptions.BottomRight);
        StretchWithPadding(deckCountText.rectTransform, 4f, 2f);

        // 能量球
        var energyImage = CreateImage("能量球", root, null, Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
            new Vector2(112f, 156f), new Vector2(132f, 132f), true);
        var energyText = CreateText("能量文本", energyImage.rectTransform, "3/3", 40f, Color.white,
            TextAlignmentOptions.Center);
        Stretch(energyText.rectTransform);
        energyText.fontStyle = FontStyles.Bold;

        var keyText = CreateText("钥匙文本", root, "", 24f, new Color(0.95f, 0.8f, 0.45f),
            TextAlignmentOptions.Center);
        keyText.rectTransform.anchorMin = new Vector2(0f, 0f);
        keyText.rectTransform.anchorMax = new Vector2(0f, 0f);
        keyText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        keyText.rectTransform.anchoredPosition = new Vector2(112f, 66f);
        keyText.rectTransform.sizeDelta = new Vector2(220f, 36f);

        // 抽牌堆 / 弃牌堆
        var drawIcon = CreateImage("抽牌堆", root, null, Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
            new Vector2(250f, 96f), new Vector2(84f, 84f), true);
        var drawButton = drawIcon.gameObject.AddComponent<Button>();
        drawButton.targetGraphic = drawIcon;
        drawButton.transition = Selectable.Transition.ColorTint;
        var drawCount = CreateText("抽牌堆数量", drawIcon.rectTransform, "5", 24f, Color.white,
            TextAlignmentOptions.BottomRight);
        StretchWithPadding(drawCount.rectTransform, 4f, 2f);

        var discardIcon = CreateImage("弃牌堆", root, null, Color.white,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
            new Vector2(-250f, 96f), new Vector2(84f, 84f), true);
        var discardButton = discardIcon.gameObject.AddComponent<Button>();
        discardButton.targetGraphic = discardIcon;
        discardButton.transition = Selectable.Transition.ColorTint;
        var discardCount = CreateText("弃牌堆数量", discardIcon.rectTransform, "0", 24f, Color.white,
            TextAlignmentOptions.BottomRight);
        StretchWithPadding(discardCount.rectTransform, 4f, 2f);

        // 结束回合按钮
        Sprite forwardSprite = LoadSprite("Assets/战斗界面/按钮/前进.png");
        var endTurnButton = CreateButton("结束回合按钮", root, forwardSprite, Color.white,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.5f),
            new Vector2(-80f, 210f), new Vector2(330f, 96f));
        var endTurnImage = endTurnButton.GetComponent<Image>();
        endTurnImage.preserveAspect = false;

        // 血条：玩家血条放在左上角（替代原生命面板位置，唯一血量显示），敌人血条留在敌人下方
        var playerHpBar = CreateHpBar(root, "玩家血条", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(141f, -50f), new Vector2(210f, 40f), out var playerHpFill, out var playerHpBarText);

        var enemyHpBar = CreateHpBar(root, "敌人血条", new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-300f, 300f), new Vector2(320f, 36f), out var enemyHpFill, out var enemyHpBarText);

        // 回合文本
        var turnText = CreateText("回合文本", root, "第 1 回合", 26f, new Color(0.95f, 0.9f, 0.75f),
            TextAlignmentOptions.Center);
        turnText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        turnText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        turnText.rectTransform.pivot = new Vector2(0.5f, 1f);
        turnText.rectTransform.anchoredPosition = new Vector2(0f, -30f);
        turnText.rectTransform.sizeDelta = new Vector2(320f, 40f);

        // 状态图标容器：挂到角色与怪物的头顶上方，运行时统一横向排成一行。
        var playerStatusRoot = CreateRect("玩家状态", root, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(460f, 900f), new Vector2(420f, 64f));
        var enemyStatusRoot = CreateRect("敌人状态", root, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-470f, 900f), new Vector2(420f, 64f));

        // 敌人意图：作为头顶那一行的第一个图标，尺寸与状态图标一致。
        var intentIcon = CreateImage("意图图标", enemyStatusRoot, null, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(56f, 56f), true);
        var intentText = CreateText("意图数值", intentIcon.rectTransform, "9", 26f, Color.white,
            TextAlignmentOptions.Center);
        Stretch(intentText.rectTransform);
        intentText.fontStyle = FontStyles.Bold;

        // 战斗日志
        var logText = CreateText("战斗日志", root, "", 20f, new Color(0.92f, 0.9f, 0.82f),
            TextAlignmentOptions.BottomLeft);
        logText.rectTransform.anchorMin = new Vector2(0f, 0f);
        logText.rectTransform.anchorMax = new Vector2(0f, 0f);
        logText.rectTransform.pivot = new Vector2(0f, 0f);
        logText.rectTransform.anchoredPosition = new Vector2(34f, 620f);
        logText.rectTransform.sizeDelta = new Vector2(560f, 180f);
        logText.enableWordWrapping = true;

        // 手牌容器
        var handRoot = CreateRect("手牌区", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 30f), new Vector2(1500f, 420f));
        handRoot.pivot = new Vector2(0.5f, 0f);

        var hintText = CreateText("操作提示", root, "", 26f, new Color(0.98f, 0.85f, 0.4f),
            TextAlignmentOptions.Center);
        hintText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        hintText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        hintText.rectTransform.pivot = new Vector2(0.5f, 0f);
        hintText.rectTransform.anchoredPosition = new Vector2(0f, 400f);
        hintText.rectTransform.sizeDelta = new Vector2(700f, 40f);

        // 牌堆查看面板：总卡组 / 抽牌堆 / 弃牌堆共用，标题随查看内容变化
        var pilePanel = CreateOptionPanel(root, "牌堆面板", "卡组", out RectTransform pileFrame,
            out Button pileCloseButton, out TMP_Text pileTitleText);
        // 卡牌用滚动视窗承载，避免牌多时溢出选项框
        var scrollGo = new GameObject("牌堆滚动", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        var scrollRect = (RectTransform)scrollGo.transform;
        scrollRect.SetParent(pileFrame, false);
        scrollRect.anchorMin = new Vector2(0.5f, 1f);
        scrollRect.anchorMax = new Vector2(0.5f, 1f);
        scrollRect.pivot = new Vector2(0.5f, 1f);
        scrollRect.anchoredPosition = new Vector2(0f, -128f);
        scrollRect.sizeDelta = new Vector2(1320f, 560f);
        var scrollImg = scrollGo.GetComponent<Image>();
        scrollImg.sprite = WhiteSprite;
        scrollImg.color = new Color(1f, 1f, 1f, 0.001f);
        scrollImg.raycastTarget = true;
        var scrollSr = scrollGo.GetComponent<ScrollRect>();
        scrollSr.viewport = scrollRect;
        scrollSr.horizontal = false;
        scrollSr.vertical = true;
        scrollSr.movementType = ScrollRect.MovementType.Clamped;
        scrollSr.scrollSensitivity = 40f;

        var pileCardsGo = new GameObject("牌堆卡牌容器", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        var pileCardRoot = (RectTransform)pileCardsGo.transform;
        pileCardRoot.SetParent(scrollRect, false);
        pileCardRoot.anchorMin = new Vector2(0.5f, 1f);
        pileCardRoot.anchorMax = new Vector2(0.5f, 1f);
        pileCardRoot.pivot = new Vector2(0.5f, 1f);
        pileCardRoot.anchoredPosition = Vector2.zero;
        pileCardRoot.sizeDelta = new Vector2(1320f, 0f);
        var pileFitter = pileCardsGo.GetComponent<ContentSizeFitter>();
        pileFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        pileFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var pileGrid = pileCardsGo.GetComponent<GridLayoutGroup>();
        pileGrid.cellSize = new Vector2(240f, 360f);
        pileGrid.spacing = new Vector2(24f, 24f);
        pileGrid.childAlignment = TextAnchor.UpperCenter;
        pileGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        pileGrid.constraintCount = 5;
        scrollSr.content = pileCardRoot;

        // 结果面板
        var resultPanel = CreatePanel("结果面板", root, new Color(0f, 0f, 0f, 0.72f));
        var resultTitle = CreateText("结果标题", resultPanel.transform as RectTransform, "战斗胜利", 64f,
            new Color(0.95f, 0.82f, 0.35f), TextAlignmentOptions.Center);
        resultTitle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        resultTitle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        resultTitle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        resultTitle.rectTransform.anchoredPosition = new Vector2(0f, 120f);
        resultTitle.rectTransform.sizeDelta = new Vector2(900f, 100f);

        var resultReturnButton = CreateButton("返回地图按钮", resultPanel.transform as RectTransform, null,
            new Color(0.16f, 0.32f, 0.18f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -60f), new Vector2(280f, 76f));
        var resultReturnText = CreateText("返回地图文本", resultReturnButton.GetComponent<RectTransform>(), "返回地图", 30f,
            new Color(0.95f, 0.93f, 0.85f), TextAlignmentOptions.Center);
        Stretch(resultReturnText.rectTransform);

        // 设置面板
        var settingsPanel = CreatePanel("设置面板", root, new Color(0f, 0f, 0f, 0.72f));
        var settingsTitle = CreateText("设置标题", settingsPanel.transform as RectTransform, "暂停", 56f,
            new Color(0.95f, 0.9f, 0.8f), TextAlignmentOptions.Center);
        settingsTitle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        settingsTitle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        settingsTitle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        settingsTitle.rectTransform.anchoredPosition = new Vector2(0f, 140f);
        settingsTitle.rectTransform.sizeDelta = new Vector2(600f, 80f);

        var settingsReturnButton = CreateButton("设置返回地图按钮", settingsPanel.transform as RectTransform, null,
            new Color(0.35f, 0.2f, 0.16f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 10f), new Vector2(300f, 72f));
        var settingsReturnText = CreateText("设置返回地图文本", settingsReturnButton.GetComponent<RectTransform>(), "放弃并返回地图", 26f,
            new Color(0.95f, 0.93f, 0.85f), TextAlignmentOptions.Center);
        Stretch(settingsReturnText.rectTransform);

        var settingsCloseButton = CreateButton("继续按钮", settingsPanel.transform as RectTransform, null,
            new Color(0.16f, 0.32f, 0.18f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -80f), new Vector2(300f, 72f));
        var settingsCloseText = CreateText("继续文本", settingsCloseButton.GetComponent<RectTransform>(), "继续战斗", 26f,
            new Color(0.95f, 0.93f, 0.85f), TextAlignmentOptions.Center);
        Stretch(settingsCloseText.rectTransform);

        resultPanel.SetActive(false);
        settingsPanel.SetActive(false);

        // 事件系统
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // 控制器
        var controllerGo = new GameObject("BattleController");
        var content = controllerGo.AddComponent<BattleContent>();
        var screen = controllerGo.AddComponent<BattleScreen>();

        FillContent(content);
        FillScreen(screen, content, background, playerArt, enemyArt,
            playerHpBarText, null, enemyHpBarText,
            energyText, coinText, deckCountText, drawCount, discardCount, turnText, keyText,
            intentText, logText, hintText, resultTitle,
            playerHpFill, enemyHpFill, energyImage, coinIcon, drawIcon, discardIcon, deckIcon,
            intentIcon, settingsIcon,
            handRoot, playerStatusRoot, enemyStatusRoot,
            endTurnButton.GetComponent<Button>(), settingsButton.GetComponent<Button>(),
            resultReturnButton.GetComponent<Button>(), settingsReturnButton.GetComponent<Button>(),
            settingsCloseButton.GetComponent<Button>(),
            resultPanel, settingsPanel, null,
            deckButton, drawButton, discardButton,
            pilePanel, pileCloseButton, pileTitleText, pileCardRoot);

        // 接回战斗动画（角色/怪物的攻击、受击动作与打击反馈），保证重建场景不丢失
        AnimationSetup.SetupAnimations();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BattleSceneBuilder] NormalStage 构建完成。");
    }

    private static void FillContent(BattleContent content)
    {
        content.tiaBattleArt = LoadSprite("Assets/战斗界面/人物/缇亚/缇亚—战斗.png");
        content.yayaBattleArt = LoadSprite("Assets/战斗界面/人物/钥鸦/钥鸦—战斗.png");

        content.tiaCards = LoadSprites("Assets/战斗界面/人物/缇亚/缇亚—卡牌/",
            "燃薪.png", "余温.png", "剪芯.png", "微光.png", "暮色.png", "火种.png", "焚灯.png", "破晓.png", "长明.png");

        content.yayaCards = LoadSprites("Assets/战斗界面/人物/钥鸦/钥鸦—卡牌/",
            "开锁专家.png", "拖门.png", "挡板.png", "换手.png", "真空.png", "铜心.jpg", "铜锈.png", "静默.png", "齿痕.png");

        content.monsterArts = LoadSprites("Assets/战斗界面/人物/怪物/", "普通怪物.png", "精英怪物.png", "boss.png");
        content.backgrounds = LoadSprites("Assets/战斗界面/环境/", "场景_普通关.png", "场景_精英关.png", "场景_Boss关.png");

        content.energyIcon = LoadSprite("Assets/战斗界面/按钮/能量.png");
        content.coinIcon = LoadSprite("Assets/战斗界面/按钮/金币.png");
        content.attackIcon = LoadSprite("Assets/战斗界面/按钮/攻击.png");
        content.defendIcon = LoadSprite("Assets/战斗界面/按钮/防御.png");
        content.vulnerableIcon = LoadSprite("Assets/战斗界面/按钮/易伤.png");
        content.weakIcon = LoadSprite("Assets/战斗界面/按钮/虚弱.png");
        content.burnIcon = LoadSprite("Assets/战斗界面/按钮/灼烧.png");
        content.drawPileIcon = LoadSprite("Assets/战斗界面/按钮/牌堆.png");
        content.discardPileIcon = LoadSprite("Assets/战斗界面/按钮/弃牌堆.png");
        content.deckIcon = LoadSprite("Assets/战斗界面/按钮/卡组.png");
        content.settingsIcon = LoadSprite("Assets/战斗界面/按钮/设置.png");
        content.hpIcon = LoadSprite("Assets/战斗界面/按钮/605738db63a307e56d65e4fde1ee9b38.png");
    }

    private static void FillScreen(BattleScreen screen, BattleContent content,
        Image background, Image playerArt, Image enemyArt,
        TMP_Text playerHpText, TMP_Text playerHpTextTop, TMP_Text enemyHpText,
        TMP_Text energyText, TMP_Text coinText, TMP_Text deckCountText, TMP_Text drawCount,
        TMP_Text discardCount, TMP_Text turnText, TMP_Text keyText, TMP_Text intentText,
        TMP_Text logText, TMP_Text hintText, TMP_Text resultTitle,
        Image playerHpFill, Image enemyHpFill, Image energyIcon, Image coinIcon,
        Image drawIcon, Image discardIcon, Image deckIcon, Image intentIcon, Image settingsIcon,
        RectTransform handRoot, RectTransform playerStatusRoot, RectTransform enemyStatusRoot,
        Button endTurnButton, Button settingsButton, Button resultReturnButton,
        Button settingsReturnButton, Button settingsCloseButton,
        GameObject resultPanel, GameObject settingsPanel, GameObject swapHint,
        Button deckButton, Button drawButton, Button discardButton,
        GameObject pilePanel, Button pileCloseButton, TMP_Text pileTitleText, RectTransform pileCardRoot)
    {
        screen.content = content;
        screen.backgroundImage = background;
        screen.playerImage = playerArt;
        screen.enemyImage = enemyArt;

        screen.playerHpText = playerHpText;
        screen.playerHpTextTop = playerHpTextTop;
        screen.enemyHpText = enemyHpText;
        screen.energyText = energyText;
        screen.coinText = coinText;
        screen.deckCountText = deckCountText;
        screen.drawCountText = drawCount;
        screen.discardCountText = discardCount;
        screen.turnText = turnText;
        screen.keyText = keyText;
        screen.intentText = intentText;
        screen.logText = logText;
        screen.hintText = hintText;
        screen.resultTitle = resultTitle;

        screen.playerHpFill = playerHpFill;
        screen.enemyHpFill = enemyHpFill;
        screen.energyIconImage = energyIcon;
        screen.coinIconImage = coinIcon;
        screen.drawIconImage = drawIcon;
        screen.discardIconImage = discardIcon;
        screen.deckIconImage = deckIcon;
        screen.intentIcon = intentIcon;
        screen.settingsIconImage = settingsIcon;

        screen.handRoot = handRoot;
        screen.playerStatusRoot = playerStatusRoot;
        screen.enemyStatusRoot = enemyStatusRoot;

        screen.endTurnButton = endTurnButton;
        screen.settingsButton = settingsButton;
        screen.resultReturnButton = resultReturnButton;
        screen.settingsReturnButton = settingsReturnButton;
        screen.settingsCloseButton = settingsCloseButton;

        screen.resultPanel = resultPanel;
        screen.settingsPanel = settingsPanel;
        screen.swapHint = swapHint;

        screen.deckButton = deckButton;
        screen.drawPileButton = drawButton;
        screen.discardPileButton = discardButton;
        screen.pilePanel = pilePanel;
        screen.pileCloseButton = pileCloseButton;
        screen.pileTitleText = pileTitleText;
        screen.pileCardRoot = pileCardRoot;
    }

    // ------------------------------------------------------------------ 接线其它场景
    private static void PatchCharacterSelect()
    {
        Scene scene = EditorSceneManager.OpenScene(CharacterSelectScenePath, OpenSceneMode.Single);

        Transform nextButton = FindSceneObject("下一步");
        if (nextButton == null)
        {
            Debug.LogWarning("[BattleSceneBuilder] 选人界面找不到「下一步」按钮，跳过接线。");
            return;
        }

        var old = nextButton.GetComponent<CharacterSelectNextButton>();
        if (old != null) Object.DestroyImmediate(old, true);

        var next = nextButton.gameObject.AddComponent<CharacterSelectNextButton>();
        next.switcher = Object.FindObjectOfType<CharacterSelectSwitcher>(true);
        next.nextSceneName = "MapScreen";

        var button = nextButton.GetComponent<Button>();
        if (button != null)
        {
            button.onClick = new Button.ButtonClickedEvent();
            UnityEventTools.AddPersistentListener(button.onClick, (UnityAction)next.GoNext);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BattleSceneBuilder] 选人界面「下一步」已接线。");
    }

    private static void PatchMapScene()
    {
        Scene scene = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Single);

        MapScreen mapScreen = Object.FindObjectOfType<MapScreen>(true);
        if (mapScreen == null)
        {
            Debug.LogWarning("[BattleSceneBuilder] MapScreen 场景找不到 MapScreen 组件，跳过接线。");
            return;
        }

        var old = mapScreen.GetComponent<MapBattleBridge>();
        if (old != null) Object.DestroyImmediate(old, true);

        var bridge = mapScreen.gameObject.AddComponent<MapBattleBridge>();
        bridge.battleSceneName = "NormalStage";

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BattleSceneBuilder] 地图节点跳转已接线。");
    }

    private static void EnsureBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        AddSceneIfMissing(scenes, BattleScenePath);
        AddSceneIfMissing(scenes, MapScenePath);
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void AddSceneIfMissing(List<EditorBuildSettingsScene> scenes, string path)
    {
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == path) return;
        }
        scenes.Add(new EditorBuildSettingsScene(path, true));
    }

    // ------------------------------------------------------------------ 工具方法
    private static RectTransform CreateRect(string name, Transform parent, Vector2 anchor,
        Vector2 anchor2, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor2;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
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
        rect.pivot = new Vector2(0.5f, 0.5f);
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

    private static Button CreateButton(string name, Transform parent, Sprite sprite, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var image = CreateImage(name, parent, sprite, color, anchorMin, anchorMax, pivot, position, size, true);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        return button;
    }

    /// <summary>创建与营地统一的选项框（遮罩 + 木板框 + 标题 + 关闭按钮），默认隐藏。</summary>
    private static GameObject CreateOptionPanel(Transform parent, string panelName, string title,
        out RectTransform frameRect, out Button closeButton, out TMP_Text titleText)
    {
        var panel = new GameObject(panelName, typeof(RectTransform));
        var panelRect = (RectTransform)panel.transform;
        panelRect.SetParent(parent, false);
        Stretch(panelRect);

        var backdrop = CreateImage("遮罩", panelRect, null, new Color(0f, 0f, 0f, 0.62f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
        Stretch(backdrop.rectTransform);

        var frame = CreateImage("选项框", panelRect, LoadSprite("Assets/营地界面/选项框.png"), Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1560f, 800f), false);
        frameRect = frame.rectTransform;

        titleText = CreateText("选项框标题", frameRect, title, 52f,
            new Color(1f, 0.86f, 0.55f), TextAlignmentOptions.Center);
        var titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        // 名字压在选项框上沿的木边内侧，既不在框内空白区也不出框
        titleRect.offsetMin = new Vector2(0f, -100f);
        titleRect.offsetMax = new Vector2(0f, -30f);
        titleText.fontStyle = FontStyles.Bold;

        var closeImage = CreateImage("关闭按钮", frameRect, null, new Color(0.32f, 0.19f, 0.13f, 0.95f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 54f), new Vector2(360f, 72f), false);
        closeButton = closeImage.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;
        closeButton.transition = Selectable.Transition.ColorTint;

        var closeText = CreateText("关闭文本", closeImage.rectTransform, "关闭", 48f,
            new Color(0.98f, 0.94f, 0.86f), TextAlignmentOptions.Center);
        Stretch(closeText.rectTransform);

        panel.SetActive(false);
        return panel;
    }

    private static Image CreateHpBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 position, Vector2 size, out Image fill, out TMP_Text label)
    {
        var bg = CreateImage(name, parent, null, new Color(0.1f, 0.06f, 0.06f, 0.85f),
            anchorMin, anchorMax, new Vector2(0.5f, 0.5f), position, size, false);

        var fillGo = new GameObject("填充", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var fillRect = (RectTransform)fillGo.transform;
        fillRect.SetParent(bg.rectTransform, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);

        fill = fillGo.GetComponent<Image>();
        fill.color = new Color(0.72f, 0.13f, 0.13f, 1f);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 1f;
        fill.raycastTarget = false;

        label = CreateText("数值", bg.rectTransform, "68/68", 22f, Color.white, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        return bg;
    }

    private static GameObject CreatePanel(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
        return go;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void StretchWithPadding(RectTransform rect, float horizontal, float vertical)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(horizontal, vertical);
        rect.offsetMax = new Vector2(-horizontal, -vertical);
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogWarning("[BattleSceneBuilder] 找不到图片：" + path);
        return sprite;
    }

    private static Sprite[] LoadSprites(string folder, params string[] names)
    {
        var result = new Sprite[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            result[i] = LoadSprite(folder + names[i]);
        }
        return result;
    }

    private static Transform FindSceneObject(string name)
    {
        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].gameObject.scene.IsValid() && all[i].name == name)
            {
                return all[i];
            }
        }
        return null;
    }

    private static void DestroyIfExists(string name)
    {
        GameObject go = GameObject.Find(name);
        if (go != null) Object.DestroyImmediate(go);
    }
}
