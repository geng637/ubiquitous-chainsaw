using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UbiquitousChainsaw;

/// <summary>
/// 战斗界面控制器：把 BattleSession 的状态画到 UI 上，并接收玩家操作。
/// 场景每次加载都会重新创建 BattleSession，因此二次进入战斗会完全重置。
/// </summary>
public class BattleScreen : MonoBehaviour
{
    [Header("素材与画面")]
    public BattleContent content;
    public Image backgroundImage;
    public Image playerImage;
    public Image enemyImage;

    [Header("数值文本")]
    public TMP_Text playerHpText;
    public TMP_Text playerHpTextTop;
    public TMP_Text enemyHpText;
    public TMP_Text energyText;
    public TMP_Text coinText;
    public TMP_Text deckCountText;
    public TMP_Text drawCountText;
    public TMP_Text discardCountText;
    public TMP_Text turnText;
    public TMP_Text keyText;
    public TMP_Text intentText;
    public TMP_Text logText;
    public TMP_Text hintText;
    public TMP_Text resultTitle;

    [Header("血条与图标")]
    public Image playerHpFill;
    public Image enemyHpFill;
    public Image energyIconImage;
    public Image coinIconImage;
    public Image drawIconImage;
    public Image discardIconImage;
    public Image deckIconImage;
    public Image intentIcon;
    public Image settingsIconImage;

    [Header("容器")]
    public RectTransform handRoot;
    public RectTransform playerStatusRoot;
    public RectTransform enemyStatusRoot;

    [Header("按钮与面板")]
    public Button endTurnButton;
    public Button settingsButton;
    public Button resultReturnButton;
    public Button settingsReturnButton;
    public Button settingsCloseButton;
    public GameObject resultPanel;
    public GameObject settingsPanel;
    public GameObject swapHint;

    [Header("牌堆查看")]
    public Button deckButton;
    public Button drawPileButton;
    public Button discardPileButton;
    public GameObject pilePanel;
    public Button pileCloseButton;
    public TMP_Text pileTitleText;
    public RectTransform pileCardRoot;
    public Sprite pileFrameSprite;

    private BattleSession _session;
    private bool _isFinalVictory;
    private bool _isEndlessLoop;
    /// <summary>本场战斗是否以失败告终：失败后点「返回主界面」要清掉自动存档（本局已结束）。</summary>
    private bool _runEndedByDefeat;
    private GameObject _rewardOverlay;
    private readonly List<CardDefinition> _rewardPicked = new List<CardDefinition>();
    private readonly List<Image> _rewardCardImages = new List<Image>();
    private CardDefinition _rewardSelected;
    private Button _rewardConfirm;
    private GameObject _defeatPanel;
    private int _battleStartHp;
    private GameObject _blockPanel;
    private Image _blockIcon;
    private TMP_Text _blockText;
    private TMP_Text _intentStatusText;
    private TextMeshProUGUI _clearSummary;
    private TextMeshProUGUI _endlessSummary;
    private readonly List<string> _logLines = new List<string>();
    private readonly List<GameObject> _handViews = new List<GameObject>();
    private readonly List<GameObject> _pileViews = new List<GameObject>();
    private readonly List<GameObject> _playerStatusIcons = new List<GameObject>();
    private readonly List<GameObject> _enemyStatusIcons = new List<GameObject>();

    private RectTransform _pileFrame;
    private Image _pileBackdrop;
    private Coroutine _pileSlideRoutine;

    private const float CardWidth = 240f;
    private const float CardHeight = 360f;

    private static Sprite _hpFillSprite;

    private void Start()
    {
        if (content == null)
        {
            Debug.LogError("[BattleScreen] 未配置 BattleContent，无法开始战斗。");
            return;
        }

        // 双人合作 PVE：由 CoopBattleScreen 接管，渲染 2 玩家 vs 1 怪物战斗
        if (BattleRunState.CoopMode)
        {
            Debug.Log("[BattleScreen] 双人合作模式，启动 2v1 战斗界面");
            CoopBattleScreen.StartCoopBattle(content);
            return;
        }

        BattleRunState.EnsureRun();
        BattleRunState.EnsureDeck(
            content.GetCards(BattleRunState.Character),
            content.GetUpgradedCards(BattleRunState.Character));

        EnemyConfig enemyConfig = CardDatabase.CreateEnemy(BattleRunState.PendingNode, content.monsterArts);

        // 读档或放弃战斗后再次进入该节点时，取回战斗快照接着打，而不是重新开始
        BattleSnapshot snapshot = SaveSystem.TakePendingBattleSnapshot(
            BattleRunState.PendingNode, BattleRunState.CurrentNodeId);
        BattleSession restored = snapshot != null
            ? BattleSession.RestoreSnapshot(
                BattleRunState.Character,
                BattleRunState.PendingNode,
                enemyConfig,
                snapshot,
                BattleRunState.Deck)
            : null;
        if (restored != null)
        {
            _session = restored;
            _battleStartHp = snapshot.battleStartHp > 0 ? snapshot.battleStartHp : BattleRunState.Hp;
        }
        else
        {
            _session = new BattleSession(
                BattleRunState.Character,
                BattleRunState.PendingNode,
                BattleRunState.Deck,
                enemyConfig,
                BattleRunState.Hp);
            _battleStartHp = BattleRunState.Hp;
        }

        _session.OnChanged += RefreshAll;
        _session.OnEnded += HandleBattleEnded;
        _session.OnLog += AppendLog;

        EnsurePilePanel();
        EnsurePileButtons();
        ApplyStaticArt(enemyConfig);
        WireButtons();
        EnsureBlockHud();

        if (resultPanel != null) resultPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (pilePanel != null) pilePanel.SetActive(false);

        AppendLog("遭遇 " + enemyConfig.Name + "！");
        RefreshAll();
    }

    private void ApplyStaticArt(EnemyConfig enemyConfig)
    {
        if (backgroundImage != null) backgroundImage.sprite = content.GetBackground(BattleRunState.PendingNode);
        if (playerImage != null) playerImage.sprite = content.GetCharacterArt(BattleRunState.Character);
        if (enemyImage != null) enemyImage.sprite = enemyConfig.Art;
        ApplyPlayerLayout();
        ApplyEnemyLayout();

        // Image 的 Filled 模式必须依赖 Sprite 才会按 fillAmount 裁切，这里补一个纯白 Sprite 给血条填充
        if (enemyHpFill != null && enemyHpFill.sprite == null) enemyHpFill.sprite = GetHpFillSprite();

        if (energyIconImage != null) energyIconImage.sprite = content.energyIcon;
        if (coinIconImage != null) coinIconImage.sprite = content.coinIcon;
        if (drawIconImage != null) drawIconImage.sprite = content.drawPileIcon;
        if (discardIconImage != null) discardIconImage.sprite = content.discardPileIcon;
        if (deckIconImage != null) deckIconImage.sprite = content.deckIcon;
        if (settingsIconImage != null) settingsIconImage.sprite = content.settingsIcon;
    }

    /// <summary>两位角色的立绘统一成相同视觉高度，避免缇亚比钥鸦明显偏大。</summary>
    private void ApplyPlayerLayout()
    {
        if (playerImage == null) return;

        Sprite sprite = playerImage.sprite;
        if (sprite == null) return;

        RectTransform rt = playerImage.rectTransform;
        float aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
        float targetHeight = 620f;
        float targetWidth = targetHeight * aspect;

        // pivot 在脚底，调整尺寸时保持底边位置不变
        float oldHeight = rt.sizeDelta.y;
        float bottom = rt.anchoredPosition.y - rt.pivot.y * oldHeight;
        rt.sizeDelta = new Vector2(targetWidth, targetHeight);
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, bottom + rt.pivot.y * targetHeight);
    }

    /// <summary>普通怪物缩小到与角色相仿的体型，并把状态/意图图标行放到怪物头顶。</summary>
    private void ApplyEnemyLayout()
    {
        if (enemyImage == null) return;

        RectTransform enemyRt = enemyImage.rectTransform;

        if (BattleRunState.PendingNode == BattleNodeType.Normal)
        {
            Vector2 target = new Vector2(460f, 620f);
            float oldHeight = enemyRt.sizeDelta.y;
            float bottom = enemyRt.anchoredPosition.y - enemyRt.pivot.y * oldHeight;
            enemyRt.sizeDelta = target;
            enemyRt.anchoredPosition = new Vector2(enemyRt.anchoredPosition.x, bottom + enemyRt.pivot.y * target.y);
        }

        PlaceStatusRowAboveHead();
    }

    /// <summary>把敌人状态/意图图标整行贴到怪物立绘头顶中央。</summary>
    private void PlaceStatusRowAboveHead()
    {
        if (enemyImage == null || enemyStatusRoot == null) return;

        RectTransform enemyRt = enemyImage.rectTransform;

        Vector3[] corners = new Vector3[4];
        enemyRt.GetWorldCorners(corners);
        float worldWidth = corners[2].x - corners[0].x;
        float worldHeight = corners[1].y - corners[0].y;

        Sprite sprite = enemyImage.sprite;
        if (enemyImage.preserveAspect && sprite != null && worldHeight > 0.01f)
        {
            float spriteAspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
            float rectAspect = worldWidth / worldHeight;
            if (spriteAspect > rectAspect) worldHeight = worldWidth / spriteAspect;
        }

        float worldTop = corners[0].y + worldHeight;
        float worldCenterX = (corners[0].x + corners[2].x) * 0.5f;
        enemyStatusRoot.position = new Vector3(worldCenterX, worldTop + 48f, enemyRt.position.z);
    }

    private void WireButtons()
    {
        if (endTurnButton != null) endTurnButton.onClick.AddListener(OnEndTurnClicked);
        if (settingsButton != null) settingsButton.onClick.AddListener(ToggleSettings);
        if (resultReturnButton != null) resultReturnButton.onClick.AddListener(ReturnToMap);
        if (settingsReturnButton != null)
        {
            settingsReturnButton.onClick.AddListener(QuitGame);
            // 按钮文字改成「退出」
            TextMeshProUGUI label = settingsReturnButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = "退出";
        }
        if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(ToggleSettings);
        if (deckButton != null) deckButton.onClick.AddListener(OpenDeckPile);
        if (drawPileButton != null) drawPileButton.onClick.AddListener(OpenDrawPile);
        if (discardPileButton != null) discardPileButton.onClick.AddListener(OpenDiscardPile);
        if (pileCloseButton != null) pileCloseButton.onClick.AddListener(ClosePilePanel);
    }

    /// <summary>右上角总卡组：整局拥有的全部卡牌（抽牌堆 + 手牌 + 弃牌堆）。</summary>
    public void OpenDeckPile()
    {
        if (_session == null) return;
        var all = new List<CardInstance>(_session.DrawPile);
        all.AddRange(_session.Hand);
        all.AddRange(_session.DiscardPile);
        ShowPile("总卡组", all);
    }

    /// <summary>左下角抽牌堆：当前还能抽到的卡牌。</summary>
    public void OpenDrawPile()
    {
        if (_session == null) return;
        ShowPile("剩余卡牌", _session.DrawPile);
    }

    /// <summary>右下角弃牌堆：本回合已经打出（丢弃）的卡牌。</summary>
    public void OpenDiscardPile()
    {
        if (_session == null) return;
        ShowPile("已打出卡牌", _session.DiscardPile);
    }

    /// <summary>牌堆面板缺失时运行时兜底创建：选项框背景 + 可滚动卡牌区 + 关闭按钮。</summary>
    private void EnsurePilePanel()
    {
        if (pilePanel != null && pileCardRoot != null) return;

        Transform root = resultPanel != null ? resultPanel.transform.parent : transform;

        var panelGo = new GameObject("PilePanel", typeof(RectTransform));
        panelGo.transform.SetParent(root, false);
        var panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;

        // 遮罩：点击空白处关闭
        var backdropGo = new GameObject("遮罩", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        backdropGo.transform.SetParent(panelGo.transform, false);
        var backdropRt = backdropGo.GetComponent<RectTransform>();
        backdropRt.anchorMin = Vector2.zero;
        backdropRt.anchorMax = Vector2.one;
        backdropRt.offsetMin = Vector2.zero;
        backdropRt.offsetMax = Vector2.zero;

        Image backdrop = backdropGo.GetComponent<Image>();
        backdrop.color = new Color(0f, 0f, 0f, 0.62f);
        backdrop.raycastTarget = true;

        Button backdropButton = backdropGo.GetComponent<Button>();
        backdropButton.transition = Selectable.Transition.None;
        backdropButton.onClick.AddListener(ClosePilePanel);

        // 选项框背景
        var frameGo = new GameObject("选项框", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        frameGo.transform.SetParent(panelGo.transform, false);
        var frameRt = frameGo.GetComponent<RectTransform>();
        SetCenteredRect(frameRt, Vector2.zero, new Vector2(1500f, 740f));

        Image frameImage = frameGo.GetComponent<Image>();
        frameImage.sprite = pileFrameSprite;
        frameImage.color = pileFrameSprite != null ? Color.white : new Color(0.18f, 0.13f, 0.09f, 0.98f);
        frameImage.raycastTarget = true;

        TMP_FontAsset font = resultTitle != null ? resultTitle.font : null;

        pileTitleText = CreateRewardText(frameGo.transform, "标题", "卡牌", font,
            new Vector2(-60f, 250f), new Vector2(800f, 60f), 40f,
            new Color(1f, 0.90f, 0.62f), FontStyles.Bold);

        var closeGo = new GameObject("关闭", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        closeGo.transform.SetParent(frameGo.transform, false);
        SetCenteredRect(closeGo.GetComponent<RectTransform>(), new Vector2(556f, 250f), new Vector2(130f, 64f));

        Image closeImage = closeGo.GetComponent<Image>();
        closeImage.color = new Color(0.52f, 0.20f, 0.16f, 1f);

        pileCloseButton = closeGo.GetComponent<Button>();
        pileCloseButton.targetGraphic = closeImage;
        pileCloseButton.onClick.AddListener(ClosePilePanel);

        CreateRewardText(closeGo.transform, "Label", "关闭", font,
            Vector2.zero, new Vector2(120f, 52f), 30f, Color.white, FontStyles.Bold);

        // 可滚动卡牌区
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(frameGo.transform, false);
        var scrollRt = scrollGo.GetComponent<RectTransform>();
        SetCenteredRect(scrollRt, new Vector2(0f, -40f), new Vector2(1280f, 520f));

        ScrollRect scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewportGo.transform.SetParent(scrollGo.transform, false);
        var viewportRt = viewportGo.GetComponent<RectTransform>();
        viewportRt.anchorMin = Vector2.zero;
        viewportRt.anchorMax = Vector2.one;
        viewportRt.offsetMin = Vector2.zero;
        viewportRt.offsetMax = Vector2.zero;
        viewportRt.pivot = new Vector2(0f, 1f);

        Image viewportImage = viewportGo.GetComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.10f);
        scroll.viewport = viewportRt;

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(viewportGo.transform, false);
        var contentRt = contentGo.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = Vector2.zero;

        GridLayoutGroup grid = contentGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(190f, 262f);
        grid.spacing = new Vector2(16f, 16f);
        grid.padding = new RectOffset(20, 20, 20, 20);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 6;
        grid.childAlignment = TextAnchor.UpperLeft;

        ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.content = contentRt;

        pilePanel = panelGo;
        pileCardRoot = contentRt;
        panelGo.SetActive(false);
    }

    /// <summary>三个牌堆入口若在场景里丢了 Button 组件，按名字兜底补上，保证点击能打开面板。</summary>
    private void EnsurePileButtons()
    {
        if (deckButton == null) deckButton = EnsureButtonOn("卡组图标");
        if (drawPileButton == null) drawPileButton = EnsureButtonOn("抽牌堆");
        if (discardPileButton == null) discardPileButton = EnsureButtonOn("弃牌堆");
    }

    /// <summary>找到指定名字的 UI 对象，没有 Button 就补一个，返回可绑定事件的 Button。</summary>
    private Button EnsureButtonOn(string objectName)
    {
        Transform target = FindInScene(objectName);
        if (target == null) return null;

        Button button = target.GetComponent<Button>();
        if (button == null) button = target.gameObject.AddComponent<Button>();

        Image graphic = target.GetComponent<Image>();
        if (graphic != null) button.targetGraphic = graphic;

        button.transition = Selectable.Transition.None;
        return button;
    }

    private static Transform FindInScene(string name)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            Transform found = FindDeep(root.transform, name);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindDeep(parent.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    public void ClosePilePanel()
    {
        if (pilePanel == null || !pilePanel.activeSelf) return;
        PlayPileSlide(false);
    }

    private void ShowPile(string title, List<CardInstance> cards)
    {
        if (pilePanel == null) return;

        EnsurePileRefs();
        RebuildPileCards(cards);
        if (pileTitleText != null)
        {
            pileTitleText.text = title + "（" + cards.Count + " 张）";
            pileTitleText.gameObject.SetActive(true);
        }
        pilePanel.SetActive(true);
        pilePanel.transform.SetAsLastSibling();
        PlayPileSlide(true);
    }

    private void EnsurePileRefs()
    {
        if (_pileFrame == null && pilePanel != null)
        {
            var frame = pilePanel.transform.Find("选项框");
            if (frame != null) _pileFrame = frame as RectTransform;
            var backdrop = pilePanel.transform.Find("遮罩");
            if (backdrop != null) _pileBackdrop = backdrop.GetComponent<Image>();
        }
    }

    private void PlayPileSlide(bool show)
    {
        EnsurePileRefs();
        if (_pileSlideRoutine != null) StopCoroutine(_pileSlideRoutine);
        _pileSlideRoutine = StartCoroutine(PileSlideRoutine(show));
    }

    /// <summary>选项框从屏幕上方滑入 / 向上滑出，遮罩同步淡入淡出。</summary>
    private IEnumerator PileSlideRoutine(bool show)
    {
        const float duration = 0.32f;
        const float offscreenY = 1180f;
        float fromY = show ? offscreenY : 0f;
        float toY = show ? 0f : offscreenY;

        if (_pileFrame != null) _pileFrame.anchoredPosition = new Vector2(0f, fromY);
        if (_pileBackdrop != null)
        {
            var c = _pileBackdrop.color;
            c.a = show ? 0f : 0.62f;
            _pileBackdrop.color = c;
        }

        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float ease = show ? (1f - Mathf.Pow(1f - k, 3f)) : (k * k);
            if (_pileFrame != null)
                _pileFrame.anchoredPosition = new Vector2(0f, Mathf.Lerp(fromY, toY, ease));
            if (_pileBackdrop != null)
            {
                var c = _pileBackdrop.color;
                c.a = Mathf.Lerp(show ? 0f : 0.62f, show ? 0.62f : 0f, ease);
                _pileBackdrop.color = c;
            }
            yield return null;
        }

        if (_pileFrame != null) _pileFrame.anchoredPosition = new Vector2(0f, toY);
        if (!show && pilePanel != null) pilePanel.SetActive(false);
        _pileSlideRoutine = null;
    }

    private void RebuildPileCards(List<CardInstance> cards)
    {
        for (int i = 0; i < _pileViews.Count; i++)
        {
            if (_pileViews[i] == null) continue;
            // 先摘出网格再销毁，避免同一帧内新旧卡牌同时占位
            _pileViews[i].SetActive(false);
            _pileViews[i].transform.SetParent(null, false);
            Destroy(_pileViews[i]);
        }
        _pileViews.Clear();

        if (pileCardRoot == null || cards == null) return;

        for (int i = 0; i < cards.Count; i++)
        {
            var go = new GameObject("牌堆卡牌_" + (i + 1),
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = pileCardRoot.gameObject.layer;
            go.transform.SetParent(pileCardRoot, false);

            var image = go.GetComponent<Image>();
            image.sprite = cards[i].Def.Art;
            image.preserveAspect = true;
            image.raycastTarget = false;

            _pileViews.Add(go);
        }

        if (pileCardRoot != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(pileCardRoot);
            var sr = pileCardRoot.GetComponentInParent<ScrollRect>();
            if (sr != null) sr.verticalNormalizedPosition = 1f;
        }
    }

    /// <summary>当前战斗中的玩家生命值，供存读档在战斗内保存时取实时血量。</summary>
    public int CurrentPlayerHp
    {
        get { return _session != null ? _session.Player.Hp : BattleRunState.Hp; }
    }

    /// <summary>当前战斗会话，供存档记录整场战斗的进度快照。</summary>
    public BattleSession Session
    {
        get { return _session; }
    }

    private void Update()
    {
        if (_session == null) return;

        // Esc 键：无论面板是否打开，都弹出/关闭暂停面板（最先判断，避免被下面的 return 拦截）
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ToggleSettings();
            return;
        }

        // 牌堆面板打开时屏蔽快捷键，避免查看卡组时误出牌或结束回合
        if (pilePanel != null && pilePanel.activeSelf) return;

        // 设置、音量与存档弹窗打开时同样屏蔽战斗快捷键，避免在看不到战斗的状态下操作。
        if (settingsPanel != null && settingsPanel.activeSelf) return;
        if (AudioSettingsPanel.IsOpen) return;

        if (Input.GetKeyDown(KeyCode.Space)) OnEndTurnClicked();

        for (int i = 0; i < 9; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
            {
                if (i < _session.Hand.Count) OnCardClicked(_session.Hand[i]);
            }
        }
    }

    public void OnCardClicked(BattleCardView view)
    {
        if (view == null || _session == null) return;
        OnCardClicked(view.Card);
    }

    private void OnCardClicked(CardInstance card)
    {
        if (_session.BattleEnded) return;

        if (_session.SelectionMode)
        {
            _session.SwapSelect(card);
            return;
        }

        if (!_session.CanPlay(card))
        {
            AppendLog("能量不足，无法打出【" + card.Def.DisplayName + "】。");
            return;
        }

        _session.PlayCard(card);
    }

    private void OnEndTurnClicked()
    {
        if (_session == null || _session.BattleEnded || _session.SelectionMode) return;
        _session.EndTurn();
    }

    private void ToggleSettings()
    {
        if (settingsPanel == null) return;
        settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    /// <summary>右上角血量与金币旁边加一个防御值显示。</summary>
    private void EnsureBlockHud()
    {
        if (_blockPanel != null || playerHpTextTop == null) return;

        Transform parent = playerHpTextTop.transform.parent.parent;
        if (parent == null) return;

        var panelGo = new GameObject("防御面板", typeof(RectTransform));
        panelGo.transform.SetParent(parent, false);
        var panelRt = (RectTransform)panelGo.transform;
        panelRt.anchorMin = new Vector2(0f, 1f);
        panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot = new Vector2(0f, 1f);
        panelRt.anchoredPosition = new Vector2(440f, -30f);
        panelRt.sizeDelta = new Vector2(200f, 60f);

        var iconGo = new GameObject("防御图标", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconGo.transform.SetParent(panelGo.transform, false);
        var iconRt = (RectTransform)iconGo.transform;
        iconRt.anchorMin = new Vector2(0f, 0.5f);
        iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.pivot = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(2f, 0f);
        iconRt.sizeDelta = new Vector2(60f, 60f);

        _blockIcon = iconGo.GetComponent<Image>();
        _blockIcon.sprite = Resources.Load<Sprite>("UI/防御");
        _blockIcon.preserveAspect = true;
        _blockIcon.raycastTarget = false;

        var textGo = new GameObject("防御值", typeof(RectTransform));
        textGo.transform.SetParent(panelGo.transform, false);
        var textRt = (RectTransform)textGo.transform;
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(66f, 4f);
        textRt.offsetMax = new Vector2(-4f, -4f);

        _blockText = textGo.AddComponent<TextMeshProUGUI>();
        _blockText.font = playerHpTextTop.font;
        _blockText.fontSize = playerHpTextTop.fontSize;
        _blockText.color = playerHpTextTop.color;
        _blockText.alignment = TextAlignmentOptions.MidlineLeft;
        _blockText.text = "0";
        _blockText.raycastTarget = false;

        _blockPanel = panelGo;
    }

    /// <summary>防御图标始终显示，只有防御值大于 0 时在旁边显示数字。</summary>
    private void UpdateBlockHud()
    {
        if (_blockPanel == null) return;

        if (!_blockPanel.activeSelf) _blockPanel.SetActive(true);

        int block = _session != null ? _session.Player.Block : 0;
        if (_blockText != null) _blockText.text = block > 0 ? block.ToString() : string.Empty;
    }

    private void RefreshAll()
    {
        if (_session == null) return;

        Combatant player = _session.Player;
        Combatant enemy = _session.Enemy;

        if (playerHpText != null) playerHpText.text = player.Hp + "/" + player.MaxHp;
        if (playerHpTextTop != null) playerHpTextTop.text = player.Hp + "/" + player.MaxHp;
        if (enemyHpText != null) enemyHpText.text = enemy.Hp + "/" + enemy.MaxHp;
        if (playerHpFill != null) playerHpFill.fillAmount = player.MaxHp > 0 ? (float)player.Hp / player.MaxHp : 0f;
        if (enemyHpFill != null) enemyHpFill.fillAmount = enemy.MaxHp > 0 ? (float)enemy.Hp / enemy.MaxHp : 0f;

        if (energyText != null) energyText.text = _session.Energy + "/" + _session.MaxEnergy;
        if (coinText != null) coinText.text = BattleRunState.Coins.ToString();
        UpdateBlockHud();
        if (drawCountText != null) drawCountText.text = _session.DrawPile.Count.ToString();
        if (discardCountText != null) discardCountText.text = _session.DiscardPile.Count.ToString();
        if (deckCountText != null) deckCountText.text = (_session.DrawPile.Count + _session.Hand.Count + _session.DiscardPile.Count).ToString();
        if (turnText != null)
        {
            if (BattleRunState.IsEndless)
                turnText.text = $"第 {BattleRunState.LoopCount} 层 · 第 {_session.Turn} 回合";
            else
                turnText.text = "第 " + _session.Turn + " 回合";
        }

        if (keyText != null)
        {
            bool showKeys = _session.Character == BattleCharacter.YaYa;
            keyText.gameObject.SetActive(showKeys);
            if (showKeys) keyText.text = "钥匙 " + _session.Keys + "/" + BattleSession.KeyLimit;
        }

        UpdateIntent();
        UpdateIntentStatuses();
        RebuildHand();
        RebuildStatusIcons(playerStatusRoot, player, _playerStatusIcons, null);
        RebuildStatusIcons(enemyStatusRoot, enemy, _enemyStatusIcons, intentIcon);

        if (hintText != null)
        {
            if (_session.SelectionMode)
            {
                hintText.gameObject.SetActive(true);
                hintText.text = "换手：请选择 " + _session.SelectionRemaining + " 张手牌替换";
            }
            else
            {
                hintText.gameObject.SetActive(false);
            }
        }

        if (swapHint != null) swapHint.SetActive(_session.SelectionMode);
        if (endTurnButton != null) endTurnButton.interactable = !_session.BattleEnded && !_session.SelectionMode;

        if (logText != null) logText.text = string.Join("\n", _logLines);
    }

    private void UpdateIntent()
    {
        if (intentIcon == null && intentText == null) return;

        if (_session.IntentIsAttack)
        {
            if (intentIcon != null)
            {
                intentIcon.gameObject.SetActive(true);
                intentIcon.sprite = content.attackIcon;
            }
            if (intentText != null) intentText.text = _session.IncomingDamage.ToString();
        }
        else if (_session.IntentIsBuff)
        {
            if (intentIcon != null)
            {
                intentIcon.gameObject.SetActive(true);
                intentIcon.sprite = content.defendIcon;
            }
            // 本回合只会获得力量，不会对角色造成伤害；只保留图标，不显示“强力”文字
            if (intentText != null) intentText.text = string.Empty;
        }
        else
        {
            if (intentIcon != null)
            {
                intentIcon.gameObject.SetActive(true);
                intentIcon.sprite = content.defendIcon;
            }
            if (intentText != null)
            {
                // 防御意图只保留图标和格挡数字，不再显示“防御”文字
                int block = _session.Enemy.Block;
                intentText.text = block > 0 ? block.ToString() : string.Empty;
            }
        }
    }

    /// <summary>
    /// 在攻击意图下方列出怪物身上的效果（力量/易伤/虚弱/灼烧），
    /// 说明意图数字为什么和基础伤害不一样（这些效果已经算进数字里了）。
    /// </summary>
    private void UpdateIntentStatuses()
    {
        if (intentIcon == null) return;

        if (_intentStatusText == null)
        {
            var go = new GameObject("意图减益", typeof(RectTransform));
            go.layer = intentIcon.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(intentIcon.transform, false);
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -4f);
            rect.sizeDelta = new Vector2(420f, 30f);

            _intentStatusText = go.AddComponent<TextMeshProUGUI>();
            if (intentText != null && intentText.font != null) _intentStatusText.font = intentText.font;
            _intentStatusText.fontSize = 24f;
            _intentStatusText.color = new Color(0.98f, 0.86f, 0.58f);
            _intentStatusText.alignment = TextAlignmentOptions.Center;
            _intentStatusText.raycastTarget = false;
            _intentStatusText.outlineWidth = 0.2f;
            _intentStatusText.outlineColor = new Color(0f, 0f, 0f, 0.9f);
        }

        int vulnerable = _session.Enemy.GetStatus(BattleStatus.Vulnerable);
        int weak = _session.Enemy.GetStatus(BattleStatus.Weak);
        int burn = _session.Enemy.GetStatus(BattleStatus.Burn);
        int strength = _session.EnemyStrength;

        int count = 0;
        string text = string.Empty;
        if (strength > 0) { text += "强力+" + strength; count++; }
        if (vulnerable > 0) { text += (count > 0 ? " " : "") + "易伤" + vulnerable; count++; }
        if (weak > 0) { text += (count > 0 ? " " : "") + "虚弱" + weak; count++; }
        if (burn > 0) { text += (count > 0 ? " " : "") + "灼烧" + burn; count++; }

        _intentStatusText.text = text;
        _intentStatusText.gameObject.SetActive(count > 0);
    }

    private void RebuildHand()
    {
        if (handRoot == null || _session == null) return;

        int count = _session.Hand.Count;
        int oldCount = _handViews.Count;

        // ============ 快路径 1：手牌数量没变 → 逐卡比身份 ============
        if (count == oldCount && count > 0)
        {
            float spread = Mathf.Min(190f, 1450f / Mathf.Max(1, count));

            for (int i = 0; i < count; i++)
            {
                CardInstance card = _session.Hand[i];
                var view = _handViews[i].GetComponent<BattleCardView>();

                if (view.Card != card)
                {
                    // 位置没变但卡牌身份变了（换手/抽牌插到中间）→ 全量刷新这一张
                    float t = count <= 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
                    float x = (i - (count - 1) * 0.5f) * spread;
                    float y = -26f - Mathf.Abs(t) * 26f;
                    float rotation = t * 8f;
                    view.Initialize(card, card.Def.Art, this, new Vector2(x, y), rotation, _session.CanPlay(card));
                }
                else
                {
                    // 同一张卡原地没变 → 只刷 playable 灰显
                    view.RefreshPlayable(_session.CanPlay(card));
                }
            }
            return;
        }

        // ============ 快路径 2：手牌为空 ============
        if (count == 0)
        {
            for (int i = oldCount - 1; i >= 0; i--)
            {
                if (_handViews[i] != null)
                {
                    _handViews[i].transform.SetParent(null, false);
                    Destroy(_handViews[i]);
                }
            }
            _handViews.Clear();
            return;
        }

        // ============ 增量路径：手牌数量变了 ============

        // 先 Destroy 尾部多余的旧 View（旧手牌比新手牌多的场景：出牌/弃牌）
        if (oldCount > count)
        {
            for (int i = oldCount - 1; i >= count; i--)
            {
                if (_handViews[i] != null)
                {
                    _handViews[i].transform.SetParent(null, false);
                    Destroy(_handViews[i]);
                }
            }
            _handViews.RemoveRange(count, oldCount - count);
        }

        float spread2 = Mathf.Min(190f, 1450f / Mathf.Max(1, count));

        for (int i = 0; i < count; i++)
        {
            CardInstance card = _session.Hand[i];

            float t = count <= 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
            float x = (i - (count - 1) * 0.5f) * spread2;
            float y = -26f - Mathf.Abs(t) * 26f;
            float rotation = t * 8f;

            if (i < _handViews.Count)
            {
                var view = _handViews[i].GetComponent<BattleCardView>();

                if (view.Card == card)
                {
                    // 位置/卡牌都没变 → 只刷 playable + 位置（spread 可能因 count 变了）
                    view.RefreshPlayable(_session.CanPlay(card));
                    // 增量路径 count 变化会导致 spread 变化，位置/旋转必须同步
                    view.SetBaseRotation(rotation);
                    // 用 SetBasePosition 同步更新基准位置：避免悬停时重排导致 _basePosition 过期，
                    // 鼠标移出后牌"跳"到旧位置
                    view.SetBasePosition(new Vector2(x, y));
                    if (!view.IsHovered) ((RectTransform)_handViews[i].transform).localEulerAngles = new Vector3(0f, 0f, rotation);
                }
                else
                {
                    // 复用旧 View 但卡牌身份变了 → 全量刷新
                    view.Initialize(card, card.Def.Art, this, new Vector2(x, y), rotation, _session.CanPlay(card));
                }
            }
            else
            {
                // 旧列表不够长：补新的
                var go = CreateHandCardObject(card, x, y, rotation, _session.CanPlay(card));
                _handViews.Add(go);
            }
        }
    }

    /// <summary>抽一张全新的手牌 GameObject 出来，补进 _handViews。</summary>
    private GameObject CreateHandCardObject(CardInstance card, float x, float y, float rotation, bool playable)
    {
        var go = new GameObject("Card_" + card.Def.DisplayName, typeof(RectTransform));
        go.layer = handRoot.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(handRoot, false);
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(CardWidth, CardHeight);

        var image = go.AddComponent<Image>();
        image.preserveAspect = true;

        var view = go.AddComponent<BattleCardView>();
        view.Initialize(card, card.Def.Art, this, new Vector2(x, y), rotation, playable);
        view.SetBaseRotation(rotation);
        return go;
    }

    private void RebuildStatusIcons(RectTransform root, Combatant combatant, List<GameObject> cache, Image leading)
    {
        if (root == null) return;

        // 先统计有效状态数（意图图标算行首一个），整行在头顶容器里居中排列
        int statusCount = 0;
        var validStatuses = new List<KeyValuePair<BattleStatus, int>>();
        foreach (var pair in combatant.Statuses)
        {
            if (pair.Value <= 0) continue;
            if (content.GetStatusIcon(pair.Key) == null) continue;
            statusCount++;
            validStatuses.Add(pair);
        }

        bool hasLeading = leading != null && leading.gameObject.activeSelf;
        int totalCount = statusCount + (hasLeading ? 1 : 0);

        // ============ 快路径：状态图标数量没变，只刷 sprite/位置/count ============
        if (cache.Count == statusCount)
        {
            const float iconSize = 56f;
            const float iconStep = 64f;
            float x = -(totalCount - 1) * iconStep * 0.5f;

            if (hasLeading)
            {
                var leadRect = leading.rectTransform;
                leadRect.SetParent(root, false);
                leadRect.anchorMin = new Vector2(0.5f, 0.5f);
                leadRect.anchorMax = new Vector2(0.5f, 0.5f);
                leadRect.pivot = new Vector2(0.5f, 0.5f);
                leadRect.sizeDelta = new Vector2(iconSize, iconSize);
                leadRect.anchoredPosition = new Vector2(x, 0f);
                x += iconStep;
            }

            for (int i = 0; i < statusCount; i++)
            {
                var pair = validStatuses[i];
                var go = cache[i];
                if (go == null) continue;

                Sprite icon = content.GetStatusIcon(pair.Key);
                var rect = (RectTransform)go.transform;
                rect.SetParent(root, false);
                rect.anchoredPosition = new Vector2(x, 0f);
                x += iconStep;

                var image = go.GetComponent<Image>();
                if (image != null && icon != null) image.sprite = icon;

                var countText = go.GetComponentInChildren<TextMeshProUGUI>();
                if (countText != null) countText.text = pair.Value.ToString();
            }
            return;
        }

        // ============ 慢路径：数量变了，全 Destroy + 重建 ============
        for (int i = 0; i < cache.Count; i++)
        {
            if (cache[i] != null)
            {
                cache[i].transform.SetParent(null, false);
                Destroy(cache[i]);
            }
        }
        cache.Clear();

        const float iconSize2 = 56f;
        const float iconStep2 = 64f;
        bool hasLeading2 = leading != null && leading.gameObject.activeSelf;
        int totalCount2 = statusCount + (hasLeading2 ? 1 : 0);
        float x2 = -(totalCount2 - 1) * iconStep2 * 0.5f;

        if (hasLeading2)
        {
            var leadRect = leading.rectTransform;
            leadRect.SetParent(root, false);
            leadRect.anchorMin = new Vector2(0.5f, 0.5f);
            leadRect.anchorMax = new Vector2(0.5f, 0.5f);
            leadRect.pivot = new Vector2(0.5f, 0.5f);
            leadRect.sizeDelta = new Vector2(iconSize2, iconSize2);
            leadRect.anchoredPosition = new Vector2(x2, 0f);
            x2 += iconStep2;
        }

        foreach (var pair in validStatuses)
        {
            Sprite icon = content.GetStatusIcon(pair.Key);
            if (icon == null) continue;

            var go = new GameObject("Status_" + pair.Key, typeof(RectTransform));
            go.layer = root.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(root, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(iconSize2, iconSize2);
            rect.anchoredPosition = new Vector2(x2, 0f);

            var image = go.AddComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;

            var countGo = new GameObject("Count", typeof(RectTransform));
            countGo.layer = root.gameObject.layer;
            var countRect = (RectTransform)countGo.transform;
            countRect.SetParent(rect, false);
            countRect.anchorMin = new Vector2(1f, 0f);
            countRect.anchorMax = new Vector2(1f, 0f);
            countRect.pivot = new Vector2(1f, 0f);
            countRect.sizeDelta = new Vector2(34f, 30f);
            countRect.anchoredPosition = new Vector2(8f, -6f);

            var text = countGo.AddComponent<TextMeshProUGUI>();
            text.text = pair.Value.ToString();
            text.fontSize = 22f;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.BottomRight;
            text.raycastTarget = false;
            text.outlineWidth = 0.25f;
            text.outlineColor = new Color(0f, 0f, 0f, 0.9f);

            cache.Add(go);
            x2 += iconStep2;
        }
    }

    private void AppendLog(string message)
    {
        _logLines.Add(message);
        while (_logLines.Count > 7) _logLines.RemoveAt(0);
        if (logText != null) logText.text = string.Join("\n", _logLines);
    }

    private void HandleBattleEnded(bool victory)
    {
        // 失败：不改动生命值，交给失败面板选择「再来一次」或「返回主界面」
        if (!victory)
        {
            _runEndedByDefeat = true;
            ShowDefeatPanel();
            RefreshAll();
            return;
        }

        // 胜利保留剩余生命
        BattleRunState.ApplyBattleResult(_session.Player.Hp);

        // 无限模式：按节点类型累计积分（普通 +10 / 精英 +20 / BOSS +30），整局结束才结算上榜
        int scoreGain = BattleRunState.IsEndless ? AddEndlessScore() : 0;

        // 最终 BOSS 胜利
        if (BattleRunState.PendingNode == BattleNodeType.Boss)
        {
            if (BattleRunState.IsEndless)
            {
                // 无限模式：不结束本局，弹「本轮通过」面板，玩家可继续下一轮或主动返回
                // 立即记录 BOSS 已通过、积分与金币；读档恢复时由 SaveSystem 推进到下一轮。
                BattleRunState.NodeCleared = true;
                SaveSystem.AutoSave();
                // 每轮通过就把累计积分提交到排行榜（只在更高分时更新）
                string acc = PlayerPrefs.GetString(LeaderboardScreen.LastAccountKey, string.Empty);
                int cleared = Mathf.Max(0, BattleRunState.LoopCount - 1);
                if (!string.IsNullOrEmpty(acc))
                    LeaderboardStore.Submit(acc, BattleRunState.Score, cleared);
                ApiClient.Instance.SubmitEndlessFinalScore(BattleRunState.Score);
                ShowEndlessLoopPanel();
            }
            else
            {
                // 闯关模式：在现有结果面板上换成通关结算
                SubmitTimeRunVictory();
                ShowFinalVictoryPanel();
            }
            RefreshAll();
            return;
        }

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
            if (resultTitle != null)
            {
                resultTitle.text = scoreGain > 0 ? ("战斗胜利  +" + scoreGain + " 积分") : "战斗胜利";
                resultTitle.color = new Color(0.95f, 0.82f, 0.35f);
            }
        }

        // 无限模式：本场已胜，标记节点通过。自动存档放到选牌完成之后，
        // 避免在奖励界面退出时出现“节点已通过但奖励没拿到”的状态。
        if (BattleRunState.IsEndless)
        {
            BattleRunState.NodeCleared = true;
        }

        // 通过怪物关卡后，从该角色剩余的 5 张卡里随机抽 3 张供玩家挑选
        ShowCardReward();

        RefreshAll();
    }

    /// <summary>无限模式下按当前节点类型累加积分；只有整局结束才结算到积分榜。</summary>
    private int AddEndlessScore()
    {
        int gain;
        switch (BattleRunState.PendingNode)
        {
            case BattleNodeType.Elite: gain = 20; break;
            case BattleNodeType.Boss:  gain = 30; break;
            default:                    gain = 10; break; // 普通怪
        }

        BattleRunState.Score += gain;
        return gain;
    }

    /// <summary>闯关模式最终 BOSS 胜利：把 VICTORY 结果放入服务端用时榜上传队列。</summary>
    private void SubmitTimeRunVictory()
    {
        SubmitTimeRunResult("VICTORY", true);
    }

    /// <summary>把当前闯关计时局的最终结果提交（或持久化后重试），然后清空在线局标识。</summary>
    private void SubmitTimeRunResult(string result, bool bossDefeated)
    {
        string runId = BattleRunState.TimeRunId;
        if (string.IsNullOrEmpty(runId)) return;

        int floorReached = Mathf.Max(1, BattleRunState.CurrentLayer + 1);
        ApiClient.Instance.SubmitTimeRunResult(runId, result, floorReached, bossDefeated);
        ClearTimeRunContext();
    }

    private static void ClearTimeRunContext()
    {
        BattleRunState.TimeRunId = string.Empty;
        BattleRunState.TimeRunStartedAtMs = 0;
        BattleRunState.TimeRunSeasonId = string.Empty;
    }

    /// <summary>
    /// 无限模式整局结算：只在战败后不再重试、准备退出本局时调用一次。
    /// 本地离线榜与服务器积分榜都只在“最终分数严格高于历史最高分”时更新。
    /// </summary>
    private void SettleEndlessRun()
    {
        string account = PlayerPrefs.GetString(LeaderboardScreen.LastAccountKey, string.Empty);
        int clearedFloors = Mathf.Max(0, BattleRunState.LoopCount - 1);
        if (!string.IsNullOrEmpty(account))
            LeaderboardStore.Submit(account, BattleRunState.Score, clearedFloors);
        ApiClient.Instance.SubmitEndlessFinalScore(BattleRunState.Score);
    }

    /// <summary>战斗失败弹窗：选项框背景，提供「再来一次」和「返回主界面」。</summary>
    private void ShowDefeatPanel()
    {
        if (_defeatPanel != null) return;

        Transform root = resultPanel != null ? resultPanel.transform.parent : transform;
        TMP_FontAsset font = resultTitle != null ? resultTitle.font : null;

        var panelGo = new GameObject("DefeatPanel", typeof(RectTransform));
        panelGo.transform.SetParent(root, false);
        var panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;

        var backdropGo = new GameObject("遮罩", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        backdropGo.transform.SetParent(panelGo.transform, false);
        var backdropRt = backdropGo.GetComponent<RectTransform>();
        backdropRt.anchorMin = Vector2.zero;
        backdropRt.anchorMax = Vector2.one;
        backdropRt.offsetMin = Vector2.zero;
        backdropRt.offsetMax = Vector2.zero;
        backdropGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

        var frameGo = new GameObject("选项框", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        frameGo.transform.SetParent(panelGo.transform, false);
        Image frameImage = frameGo.GetComponent<Image>();
        frameImage.sprite = pileFrameSprite != null ? pileFrameSprite : Resources.Load<Sprite>("UI/选项框");
        frameImage.color = frameImage.sprite != null ? Color.white : new Color(0.18f, 0.13f, 0.09f, 0.98f);
        SetCenteredRect((RectTransform)frameGo.transform, Vector2.zero, new Vector2(1100f, 640f));

        CreateRewardText(frameGo.transform, "标题", "战斗失败", font,
            new Vector2(0f, 180f), new Vector2(800f, 90f), 56f,
            new Color(0.86f, 0.28f, 0.24f), FontStyles.Bold);
        CreateRewardText(frameGo.transform, "副标题", "你被怪物击败了", font,
            new Vector2(0f, 90f), new Vector2(800f, 60f), 30f,
            new Color(0.88f, 0.82f, 0.72f), FontStyles.Normal);

        CreatePanelButton(frameGo.transform, "再来一次", "再来一次", new Vector2(0f, -30f),
            new Vector2(380f, 92f), new Color(0.55f, 0.34f, 0.14f), RetryBattle, font);
        CreatePanelButton(frameGo.transform, "返回主界面", "返回主界面", new Vector2(0f, -160f),
            new Vector2(380f, 92f), new Color(0.34f, 0.26f, 0.18f), ReturnToModeSelect, font);

        panelGo.transform.SetAsLastSibling();
        _defeatPanel = panelGo;
    }

    private Button CreatePanelButton(Transform parent, string name, string label, Vector2 position,
        Vector2 size, Color color, UnityEngine.Events.UnityAction onClick, TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        SetCenteredRect((RectTransform)go.transform, position, size);

        Image image = go.GetComponent<Image>();
        image.color = color;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        CreateRewardText(go.transform, "Label", label, font, Vector2.zero, new Vector2(size.x - 20f, size.y - 16f),
            34f, Color.white, FontStyles.Bold);
        return button;
    }

    /// <summary>再来一次：用本场战斗开始时的生命值重新开始这场战斗。</summary>
    private void RetryBattle()
    {
        _runEndedByDefeat = false; // 选择「再来一次」，本局仍在继续，不清自动存档
        BattleRunState.Hp = Mathf.Max(1, _battleStartHp);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>
    /// 离开战斗前的存档处理：战败放弃清掉自动存档；主动退出（含击败 BOSS 后推进下一轮）保存进度。
    /// </summary>
    private void SaveBeforeLeavingBattle()
    {
        if (BattleRunState.IsEndless)
        {
            if (_runEndedByDefeat)
            {
                // 战败后放弃：本局结束，不再保留续玩记录
                SettleEndlessRun();
                SaveSystem.DeleteAutoSave();
            }
            else
            {
                if (_isEndlessLoop)
                {
                    // BOSS 已击败：推进到下一轮的起点再存，保证下次续玩有地图可走
                    BattleRunState.ResetForEndlessLoop();
                    _session = null; // 战斗已结束：清空会话，避免 AutoSave 用残余血量覆盖刚回满的生命
                }
                SaveSystem.AutoSave();
            }
        }
        else if (_runEndedByDefeat)
        {
            SubmitTimeRunResult("DEFEAT", false);
        }
        else if (!string.IsNullOrEmpty(BattleRunState.TimeRunId))
        {
            // 没有最终胜利就离开主流程：结束这条服务端计时局，避免留下永远 RUNNING 的记录。
            ApiClient.Instance.AbandonTimeRun(BattleRunState.TimeRunId);
            ClearTimeRunContext();
        }
    }

    /// <summary>
    /// 返回主界面：回到开始场景。
    /// </summary>
    private void ReturnToMainMenu()
    {
        SaveBeforeLeavingBattle();
        SceneManager.LoadScene("SampleScene");
    }

    /// <summary>
    /// 返回模式选择界面（不回主界面）：用于「本轮通过」面板的返回按钮。
    /// </summary>
    private void ReturnToModeSelect()
    {
        SaveBeforeLeavingBattle();
        SceneManager.LoadScene("ModeSelectScreen");
    }

    /// <summary>胜利后弹出卡牌奖励选项框：随机 3 张（可重复），选中一张后按「选择」加入牌组。</summary>
    private void ShowCardReward()
    {
        if (content == null) return;

        List<CardDefinition> pool = CardDatabase.BuildRewardPool(BattleRunState.Character,
            content.GetCards(BattleRunState.Character));
        if (pool.Count == 0)
        {
            if (BattleRunState.IsEndless) SaveSystem.AutoSave();
            return;
        }

        _rewardPicked.Clear();
        _rewardCardImages.Clear();
        _rewardSelected = null;
        for (int i = 0; i < 3; i++) _rewardPicked.Add(pool[UnityEngine.Random.Range(0, pool.Count)]);

        Transform root = resultPanel != null ? resultPanel.transform.parent : transform;

        _rewardOverlay = new GameObject("CardRewardOverlay", typeof(RectTransform), typeof(Image));
        _rewardOverlay.transform.SetParent(root, false);

        RectTransform overlayRt = _rewardOverlay.GetComponent<RectTransform>();
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero;
        overlayRt.offsetMax = Vector2.zero;

        Image dim = _rewardOverlay.GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.86f);
        dim.raycastTarget = true;
        _rewardOverlay.transform.SetAsLastSibling();

        var panel = new GameObject("RewardPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
        panel.transform.SetParent(_rewardOverlay.transform, false);
        SetCenteredRect(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1320f, 750f));

        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = new Color(0.15f, 0.11f, 0.08f, 0.98f);

        Outline panelOutline = panel.GetComponent<Outline>();
        panelOutline.effectColor = new Color(0.86f, 0.70f, 0.42f, 0.55f);
        panelOutline.effectDistance = new Vector2(3f, -3f);

        TMP_FontAsset font = resultTitle != null ? resultTitle.font : null;

        CreateRewardText(panel.transform, "RewardTitle", "战斗胜利 · 选择一张卡牌", font,
            new Vector2(0f, 300f), new Vector2(1100f, 64f), 44f,
            new Color(1f, 0.88f, 0.55f), FontStyles.Bold);

        for (int i = 0; i < _rewardPicked.Count; i++)
        {
            CardDefinition card = _rewardPicked[i];
            float x = (i - 1) * 380f;

            var cardGo = new GameObject("RewardCard" + i, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button));
            cardGo.transform.SetParent(panel.transform, false);
            SetCenteredRect(cardGo.GetComponent<RectTransform>(), new Vector2(x, 55f), new Vector2(270f, 372f));

            Image cardImage = cardGo.GetComponent<Image>();
            cardImage.sprite = card.Art;
            cardImage.preserveAspect = true;
            cardImage.raycastTarget = true;
            _rewardCardImages.Add(cardImage);

            Button button = cardGo.GetComponent<Button>();
            button.targetGraphic = cardImage;
            button.transition = Selectable.Transition.None;

            int index = i;
            button.onClick.AddListener(() => SelectRewardCard(index));

            CreateRewardText(panel.transform, "RewardName" + i, card.DisplayName, font,
                new Vector2(x, -175f), new Vector2(360f, 46f), 30f,
                new Color(1f, 0.93f, 0.78f), FontStyles.Bold);
        }

        var confirmGo = new GameObject("RewardConfirm", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Outline), typeof(Button));
        confirmGo.transform.SetParent(panel.transform, false);
        SetCenteredRect(confirmGo.GetComponent<RectTransform>(), new Vector2(0f, -300f), new Vector2(320f, 84f));

        Image confirmImage = confirmGo.GetComponent<Image>();
        confirmImage.color = new Color(0.36f, 0.26f, 0.20f, 1f);

        Outline confirmOutline = confirmGo.GetComponent<Outline>();
        confirmOutline.effectColor = new Color(0f, 0f, 0f, 0.55f);
        confirmOutline.effectDistance = new Vector2(2f, -2f);

        _rewardConfirm = confirmGo.GetComponent<Button>();
        _rewardConfirm.targetGraphic = confirmImage;
        _rewardConfirm.transition = Selectable.Transition.None;
        _rewardConfirm.interactable = false;
        _rewardConfirm.onClick.AddListener(ConfirmReward);

        CreateRewardText(confirmGo.transform, "ConfirmLabel", "选择", font,
            Vector2.zero, new Vector2(300f, 70f), 38f,
            new Color(1f, 0.94f, 0.82f), FontStyles.Bold);

        // 默认把第一张作为高亮前的“未选中”状态
        for (int i = 0; i < _rewardCardImages.Count; i++)
            _rewardCardImages[i].color = new Color(1f, 1f, 1f, 0.5f);
    }

    /// <summary>点卡牌只是选中（高亮），不直接加入牌组。</summary>
    private void SelectRewardCard(int index)
    {
        if (index < 0 || index >= _rewardPicked.Count) return;

        _rewardSelected = _rewardPicked[index];

        for (int i = 0; i < _rewardCardImages.Count; i++)
        {
            bool on = i == index;
            _rewardCardImages[i].color = on ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            _rewardCardImages[i].rectTransform.localScale = on ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
        }

        if (_rewardConfirm != null)
        {
            _rewardConfirm.interactable = true;
            Image img = _rewardConfirm.targetGraphic as Image;
            if (img != null) img.color = new Color(0.70f, 0.40f, 0.16f, 1f);
        }
    }

    private void ConfirmReward()
    {
        if (_rewardSelected == null) return;
        PickRewardCard(_rewardSelected);
    }

    private void PickRewardCard(CardDefinition card)
    {
        if (card == null) return;

        BattleRunState.Deck.Add(card);
        AppendLog("获得卡牌：" + card.DisplayName);

        if (BattleRunState.IsEndless) SaveSystem.AutoSave();

        if (_rewardOverlay != null)
        {
            Destroy(_rewardOverlay);
            _rewardOverlay = null;
        }

        _rewardSelected = null;
        _rewardConfirm = null;
        _rewardPicked.Clear();
        _rewardCardImages.Clear();
    }

    private TextMeshProUGUI CreateRewardText(Transform parent, string name, string content, TMP_FontAsset font,
        Vector2 position, Vector2 size, float fontSize, Color color, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        SetCenteredRect(text.rectTransform, position, size);
        return text;
    }

    /// <summary>最终 BOSS 胜利：复用现有结果面板，改成通关结算。</summary>
    private void ShowFinalVictoryPanel()
    {
        _isFinalVictory = true;
        if (resultPanel == null) return;

        resultPanel.SetActive(true);

        TMP_FontAsset font = resultTitle != null ? resultTitle.font : null;

        if (resultTitle != null)
        {
            resultTitle.text = "恭喜通关";
            resultTitle.color = new Color(1f, 0.88f, 0.55f);
            SetCenteredRect(resultTitle.rectTransform, new Vector2(0f, 170f), new Vector2(900f, 100f));
        }

        if (resultReturnButton != null)
        {
            SetCenteredRect((RectTransform)resultReturnButton.transform,
                new Vector2(-150f, -110f), new Vector2(260f, 76f));
            TextMeshProUGUI label = resultReturnButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = "重玩游戏";
        }

        if (_clearSummary == null)
        {
            CreateClearText("通关副标题", "轮回的尽头，钥匙终于转动", font,
                new Vector2(0f, 100f), new Vector2(900f, 40f), 28f,
                new Color(0.92f, 0.86f, 0.74f), FontStyles.Normal);

            _clearSummary = CreateClearText("通关摘要", "", font,
                new Vector2(0f, 10f), new Vector2(720f, 160f), 26f,
                new Color(0.95f, 0.91f, 0.82f), FontStyles.Normal);
            _clearSummary.lineSpacing = 12f;

            Button menuButton = CreateClearButton("返回主菜单按钮", "返回主菜单", font,
                new Vector2(150f, -110f), new Vector2(260f, 76f),
                new Color(0.52f, 0.22f, 0.18f, 1f));
            menuButton.onClick.AddListener(ReturnToMainMenu);
        }

        string character = CardDatabase.GetCharacterName(BattleRunState.Character);
        if (_clearSummary != null)
        {
            _clearSummary.text = "角色　" + character + "\n" +
                                 "剩余生命　" + BattleRunState.Hp + " / " + BattleRunState.MaxHp + "\n" +
                                 "金币　" + BattleRunState.Coins + "　　牌组　" + BattleRunState.Deck.Count + " 张";
        }
    }

    /// <summary>无限模式击败 BOSS：复用结果面板，改成「本轮通过」，可继续下一轮或返回主菜单。</summary>
    private void ShowEndlessLoopPanel()
    {
        _isEndlessLoop = true;
        if (resultPanel == null) return;

        resultPanel.SetActive(true);

        TMP_FontAsset font = resultTitle != null ? resultTitle.font : null;

        if (resultTitle != null)
        {
            resultTitle.text = "第 " + BattleRunState.LoopCount + " 轮通过";
            resultTitle.color = new Color(1f, 0.88f, 0.55f);
            SetCenteredRect(resultTitle.rectTransform, new Vector2(0f, 190f), new Vector2(900f, 100f));
        }

        if (resultReturnButton != null)
        {
            SetCenteredRect((RectTransform)resultReturnButton.transform,
                new Vector2(-150f, -170f), new Vector2(260f, 76f));
            TextMeshProUGUI label = resultReturnButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = "继续下一轮";
        }

        if (_endlessSummary == null)
        {
            CreateClearText("无限副标题", "轮回未止，继续前行", font,
                new Vector2(0f, 115f), new Vector2(900f, 44f), 28f,
                new Color(0.92f, 0.86f, 0.74f), FontStyles.Normal);

            _endlessSummary = CreateClearText("无限摘要", "", font,
                new Vector2(0f, -15f), new Vector2(760f, 210f), 26f,
                new Color(0.95f, 0.91f, 0.82f), FontStyles.Normal);
            _endlessSummary.lineSpacing = 12f;

            Button menuButton = CreateClearButton("返回按钮", "返回", font,
                new Vector2(150f, -170f), new Vector2(260f, 76f),
                new Color(0.52f, 0.22f, 0.18f, 1f));
            menuButton.onClick.AddListener(ReturnToModeSelect);
        }

        string character = CardDatabase.GetCharacterName(BattleRunState.Character);
        if (_endlessSummary != null)
        {
            _endlessSummary.text = "角色　" + character + "\n" +
                                   "当前轮数　第 " + BattleRunState.LoopCount + " 轮\n" +
                                   "排位积分　" + BattleRunState.Score + " 分\n" +
                                   "剩余生命　" + BattleRunState.Hp + " / " + BattleRunState.MaxHp + "\n" +
                                   "金币　" + BattleRunState.Coins + "　　牌组　" + BattleRunState.Deck.Count + " 张";
        }
    }

    private static void SetCenteredRect(RectTransform rt, Vector2 position, Vector2 size)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private TextMeshProUGUI CreateClearText(string name, string content, TMP_FontAsset font,
        Vector2 position, Vector2 size, float fontSize, Color color, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(resultPanel.transform, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        SetCenteredRect(text.rectTransform, position, size);
        return text;
    }

    private Button CreateClearButton(string name, string label, TMP_FontAsset font,
        Vector2 position, Vector2 size, Color background)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Button));
        go.transform.SetParent(resultPanel.transform, false);

        Image image = go.GetComponent<Image>();
        image.color = background;
        image.raycastTarget = true;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.86f, 0.70f, 0.42f, 0.5f);
        outline.effectDistance = new Vector2(2f, -2f);

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.93f, 0.80f, 1f);
        colors.pressedColor = new Color(0.82f, 0.76f, 0.66f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.45f);
        button.colors = colors;

        var textGo = new GameObject(name + "Label", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        TextMeshProUGUI text = textGo.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = label;
        text.fontSize = 30f;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color(1f, 0.94f, 0.82f, 1f);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        RectTransform textRt = text.rectTransform;
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        SetCenteredRect((RectTransform)go.transform, position, size);
        return button;
    }

    private static Sprite GetHpFillSprite()
    {
        if (_hpFillSprite != null) return _hpFillSprite;
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        _hpFillSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
        return _hpFillSprite;
    }

    /// <summary>战斗胜利后点「返回地图」：本节点通过，地图解锁下一个节点。</summary>
    private void ReturnToMap()
    {
        if (_isEndlessLoop)
        {
            ContinueToNextLoop();
            return;
        }

        if (_isFinalVictory)
        {
            SceneManager.LoadScene("CharacterSelect");
            return;
        }

        BattleRunState.ApplyBattleResult(_session != null ? _session.Player.Hp : BattleRunState.Hp);
        BattleRunState.NodeCleared = true;
        SaveSystem.ClearPendingBattleSnapshot();
        SceneManager.LoadScene("MapScreen");
    }

    /// <summary>无限模式「继续下一轮」：保留角色/金币/卡组，生命回满，仅重置地图进度，生成新地图。</summary>
    private void ContinueToNextLoop()
    {
        BattleRunState.ResetForEndlessLoop();
        _session = null; // 战斗已结束：清空会话，避免 AutoSave 用残余血量覆盖刚回满的生命
        SaveSystem.AutoSave(); // 存下下一轮的起点，返回后也能从这一轮继续
        SceneManager.LoadScene("MapScreen");
    }

    /// <summary>退出按钮：先自动存档（无限模式），再直接关闭游戏。</summary>
    private void QuitGame()
    {
        // 战斗进行中：先保存战斗快照，再自动存档
        if (_session != null && !_session.BattleEnded)
        {
            BattleRunState.Hp = Mathf.Max(1, _session.Player.Hp);
            SaveSystem.PendingBattleSnapshot = _session.CaptureSnapshot();
            BattleRunState.NodeCleared = false;
        }
        if (BattleRunState.IsEndless) SaveSystem.AutoSave();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>
    /// 设置面板里的「放弃并返回地图」：战斗没有打赢，角色仍停在当前节点。
    /// 保留本场战斗的进度快照，回到地图后再次进入该节点可以接着打。
    /// </summary>
    private void AbandonBattle()
    {
        // 战斗已经结束（胜利结算面板已出现）时，按正常返回处理
        if (_session == null || _session.BattleEnded)
        {
            ReturnToMap();
            return;
        }

        BattleRunState.Hp = Mathf.Max(1, _session.Player.Hp);
        SaveSystem.PendingBattleSnapshot = _session.CaptureSnapshot();
        BattleRunState.NodeCleared = false;
        // 无限模式：先自动存档，再返回模式选择界面，下次可续玩
        if (BattleRunState.IsEndless) SaveSystem.AutoSave();
        SceneManager.LoadScene("ModeSelectScreen");
    }
}
