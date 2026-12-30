using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 双人合作 PVE 战斗界面（2 玩家 vs 1 怪物）。
/// 视觉、卡牌、动画、音效全部与其他战斗模式一致：
/// - 立绘脚底贴地（y=120），按 Sprite 宽高比适配高度 620；
/// - 卡牌复用 BattleCardView（240x360 扇形排布、悬停放大、卡面自带费用/名称，不额外叠加文字）；
/// - 立绘挂 Animator + BattleCharacterAnimator，复用场景中的角色/怪物 Animator Controller 与打击反馈；
/// - 两名玩家血条上下排布都显示（血量/能量/格挡），手牌只显示本机玩家（由 BattleRunState.Character 决定）；
/// - 右上角为总卡组/设置，左下角为抽牌堆，右下角为弃牌堆与结束回合箭头，均有对应的点击事件；
/// - 设置面板与闯关/无限一致，提供音量设置、退出、继续战斗；怪物血条跟随在怪物头顶；
/// - 胜利后结束页提供「继续」（开启下一轮，随机怪物且更强）与「结束」（回到模式选择界面）两个按钮。
/// </summary>
public class CoopBattleScreen : MonoBehaviour
{
    private const float CardWidth = 240f;
    private const float CardHeight = 360f;
    private const float ArtHeight = 620f;
    private const float ArtBottomY = 120f;
    // CharacterController 的 Idle/Attack/Hurt 片段都把锚点 x 写死为 460。
    // 联机双人不能直接把立绘摆在 Canvas 根节点上，否则动画会把两人都拉回 x=460 重叠；
    // 这里用一个零尺寸槽位承担真实站位，子立绘保留动画的原始坐标 460 作为基准。
    private const float CharacterAnimationBaseX = 460f;
    // 两个角色的实际站位中心（参考分辨率 1920×1080 的左下角坐标）。
    private const float Player2CenterX = 320f;
    private const float Player1CenterX = 780f;
    // 角色片段里的前冲/击退位移按此比例保留：0 表示取消水平位移，
    // 只保留起伏、缩放和闪白反馈，保证两人靠拢后攻击、受击也不会互相穿过。
    private const float CoopHorizontalMotionScale = 0f;
    // 怪物片段把 anchoredPosition.x 写死为 -470；用槽位把整只怪物再向右移 80。
    private const float EnemyAnimationBaseX = -470f;
    private const float EnemyShiftRight = 80f;
    // 怪物血条中心到立绘顶部的距离（血条高 44，留 12px 空隙）。
    private const float EnemyHpBarHeadGap = 34f;
    private const float HitFrameDelay = 0.3f;
    private const float HurtDelay = 0.05f;
    private const float EventGap = 0.1f;

    private BattleContent _content;
    private CoopBattleSession _session;
    private TMP_FontAsset _font;
    private BattleHitFeedback _hitFeedback;

    private int _localPlayerIndex; // 0 = 缇亚(Player1), 1 = 钥鸦(Player2)

    private readonly BattleCharacterAnimator[] _playerAnimators = new BattleCharacterAnimator[2];
    private BattleCharacterAnimator _enemyAnimator;

    private Image _p1HpFill, _p2HpFill, _enemyHpFill, _enemyArtImage;
    private TMP_Text _p1HpText, _p2HpText, _enemyHpText;
    private TMP_Text _p1NameText, _p2NameText;
    private TMP_Text _p1EnergyText, _p2EnergyText, _p1BlockText, _p2BlockText;
    private TMP_Text _turnText, _enemyNameText;
    private RectTransform _handRoot;
    private RectTransform _p1Slot, _p2Slot;
    private RectTransform _p1ArtRect, _p2ArtRect;
    private RectTransform _enemyBarRect;
    private TMP_Text _deckCountText, _drawCountText, _discardCountText;
    private GameObject _pilePanel, _settingsPanel;
    private RectTransform _pileCardRoot;
    private TMP_Text _pileTitleText;
    private readonly List<GameObject> _pileViews = new List<GameObject>();
    private GameObject _resultPanel;
    private TMP_Text _resultTitle;
    private Button _continueBtn, _endBtn, _restartBtn;
    private int _round = 1; // 当前轮次，胜利后点「继续」进入下一轮
    private EnemyConfig _currentEnemy; // 当前轮怪物配置，供「重新开始」满血重打本轮
    private List<CardDefinition> _deck1, _deck2;
    private EnemyConfig[] _monsterTemplates; // 三种可选怪物（普通/精英/BOSS），每轮随机抽一只
    private int _lastMonsterIndex = -1; // 上一轮抽到的怪物索引，避免相邻轮次重复
    private readonly List<GameObject> _handViews = new List<GameObject>();

    // ===== 联机同步（服务端动作流 + 确定性种子）=====
    private bool _isSynced; // 联机房间模式：所有操作走服务端动作流，两端回放同一序列
    private int _lastAppliedSeq; // 已回放到的最大服务端动作 seq
    private readonly HashSet<int> _pendingPlayUids = new HashSet<int>(); // 本机已提交、待回放的出牌 UID，防重复点击
    private int _syncSeed; // 由房间号派生的确定性随机种子
    private bool _syncPollStarted;

    private struct AnimEvent
    {
        public int playerIndex;
        public bool enemyAttack;
        public bool targetHurt;
    }
    private readonly Queue<AnimEvent> _animQueue = new Queue<AnimEvent>();
    private bool _isAnimating;

    /// <summary>在 NormalStage 中启动双人战斗界面。</summary>
    public static void StartCoopBattle(BattleContent content)
    {
        var go = new GameObject("[CoopBattleScreen]");
        var screen = go.AddComponent<CoopBattleScreen>();
        screen._content = content;
        screen.Build();
    }

    private void Build()
    {
        if (_content == null)
        {
            Debug.LogError("[CoopBattleScreen] 未配置 BattleContent，无法开始双人战斗。");
            return;
        }

        _font = FindFont();
        _hitFeedback = FindObjectOfType<BattleHitFeedback>();
        _localPlayerIndex = BattleRunState.Character == BattleCharacter.Tia ? 0 : 1;

        // 联机房间模式：走服务端动作流同步；本地双人 PVE 入口（无房间号）保持原逻辑
        _isSynced = !string.IsNullOrEmpty(BattleRunState.CoopRoomId)
                    && ApiClient.Instance != null && ApiClient.Instance.IsLoggedIn;
        _syncSeed = StableSeed(BattleRunState.CoopRoomId);
        _lastAppliedSeq = 0;

        _monsterTemplates = new[]
        {
            CardDatabase.CreateEnemy(BattleNodeType.Normal, _content.monsterArts),
            CardDatabase.CreateEnemy(BattleNodeType.Elite, _content.monsterArts),
            CardDatabase.CreateEnemy(BattleNodeType.Boss, _content.monsterArts)
        };
        _lastMonsterIndex = -1;
        _deck1 = CardDatabase.BuildDeck(BattleCharacter.Tia, _content.GetCards(BattleCharacter.Tia));
        _deck2 = CardDatabase.BuildDeck(BattleCharacter.YaYa, _content.GetCards(BattleCharacter.YaYa));
        EnemyConfig enemyConfig = MakeRoundEnemy(_round);
        _currentEnemy = enemyConfig;
        CreateSession(enemyConfig);

        // 覆盖整个屏幕的独立 Canvas，sortingOrder 高于原有单人 UI
        var canvasGo = new GameObject("CoopCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.transform.SetParent(transform, false);
        var root = (RectTransform)canvasGo.transform;

        // 背景（保持 16:9，不拉伸，与其他模式一致）
        var bg = CreateImage("背景", root, _content.GetBackground(BattleRunState.PendingNode), Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
        Stretch(bg.rectTransform);
        var arf = bg.gameObject.AddComponent<AspectRatioFitter>();
        arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        arf.aspectRatio = 1536f / 864f;

        // 复用场景中角色/敌人立绘的 Animator Controller，保证动画与其他模式一致
        RuntimeAnimatorController charCtrl = FindController("角色立绘");
        RuntimeAnimatorController monsterCtrl = FindController("敌人立绘");

        // 两名玩家立绘：钥鸦在左侧，缇亚在中间偏左，怪物在右侧，三者各自留出空隙。
        // 参考分辨率 1920×1080，Canvas 左下角为原点，立绘脚底统一在 y=120。
        // 每个立绘先放进零尺寸槽位，槽位承担真实站位；立绘本身保持动画片段写死的 x=460，
        // 这样呼吸/攻击/受击动画只会在各自槽位内位移，不会把两个人重新叠到一起。
        // 钥鸦（P2）：中心 x=320、高 560，宽约 472，区间约 84~556。
        _p2Slot = CreateCharacterSlot(root, "玩家2立绘槽位", Player2CenterX);
        var p2Art = CreateImage("玩家2立绘", _p2Slot, _content.GetCharacterArt(BattleCharacter.YaYa), Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(CharacterAnimationBaseX, ArtBottomY), FitArtSize(_content.GetCharacterArt(BattleCharacter.YaYa), 560f), true);
        _p2ArtRect = p2Art.rectTransform;
        _playerAnimators[1] = AttachAnimator(p2Art.gameObject, charCtrl);

        // 缇亚（P1）：中心 x=780、高 560，宽约 382，区间约 589~971。
        // 与钥鸦右侧（约 556）间距约 33，比上一版再靠近 20px。
        // 右侧怪物整体右移 80 后，与缇亚之间仍有约 238 的空隙。
        _p1Slot = CreateCharacterSlot(root, "玩家1立绘槽位", Player1CenterX);
        var p1Art = CreateImage("玩家1立绘", _p1Slot, _content.GetCharacterArt(BattleCharacter.Tia), Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(CharacterAnimationBaseX, ArtBottomY), FitArtSize(_content.GetCharacterArt(BattleCharacter.Tia), 560f), true);
        _p1ArtRect = p1Art.rectTransform;
        _playerAnimators[0] = AttachAnimator(p1Art.gameObject, charCtrl);

        // 怪物立绘（右侧，脚底贴地）。怪物动画把 x 写死为 -470，
        // 所以用向右偏移 80 的拉伸槽位承接真实站位，立绘本身仍保持动画的原始坐标。
        var enemySlot = CreateRect("怪物立绘槽位", root, Vector2.zero, Vector2.one,
            new Vector2(EnemyShiftRight, 0f), Vector2.zero);
        var enemyArt = CreateImage("怪物立绘", enemySlot, enemyConfig.Art, Color.white,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(EnemyAnimationBaseX, ArtBottomY), FitArtSize(enemyConfig.Art), true);
        _enemyArtImage = enemyArt;
        _enemyAnimator = AttachAnimator(enemyArt.gameObject, monsterCtrl);

        // 两名玩家血条上下排布都显示，固定在屏幕左上角同一 x（两端界面一致，不随所选角色左右变化）
        float myX = 280f;
        var p1Bar = CreateHpBar(root, "玩家1血条", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(myX, -70f), new Vector2(280f, 40f), out _p1HpFill, out _p1HpText);
        _p1NameText = CreateLabel(p1Bar.rectTransform, "玩家1名", "玩家1", new Vector2(0f, 30f), new Vector2(260f, 30f), 22f,
            new Color(1f, 0.88f, 0.55f));
        EnableNameAutoSize(_p1NameText);
        _p1EnergyText = CreateLabel(root, "玩家1能量", "", new Vector2(0f, 1f), new Vector2(myX, -125f), new Vector2(260f, 32f), 20f,
            new Color(0.95f, 0.9f, 0.75f));
        _p1BlockText = CreateLabel(root, "玩家1格挡", "", new Vector2(0f, 1f), new Vector2(myX, -155f), new Vector2(260f, 28f), 18f,
            new Color(0.75f, 0.88f, 1f));

        var p2Bar = CreateHpBar(root, "玩家2血条", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(myX, -250f), new Vector2(280f, 40f), out _p2HpFill, out _p2HpText);
        _p2NameText = CreateLabel(p2Bar.rectTransform, "玩家2名", "玩家2", new Vector2(0f, 30f), new Vector2(260f, 30f), 22f,
            new Color(1f, 0.88f, 0.55f));
        EnableNameAutoSize(_p2NameText);
        _p2EnergyText = CreateLabel(root, "玩家2能量", "", new Vector2(0f, 1f), new Vector2(myX, -305f), new Vector2(260f, 32f), 20f,
            new Color(0.95f, 0.9f, 0.75f));
        _p2BlockText = CreateLabel(root, "玩家2格挡", "", new Vector2(0f, 1f), new Vector2(myX, -335f), new Vector2(260f, 28f), 18f,
            new Color(0.75f, 0.88f, 1f));

        // 本机一侧先用登录账号的昵称占位，随后由房间数据刷新为两端真实玩家昵称
        if (_isSynced && ApiClient.Instance != null && ApiClient.Instance.CurrentUser != null)
        {
            string localName = FirstNonEmpty(ApiClient.Instance.CurrentUser.nickname,
                ApiClient.Instance.CurrentUser.username);
            if (!string.IsNullOrEmpty(localName))
            {
                if (_localPlayerIndex == 0 && _p1NameText != null) _p1NameText.text = localName;
                else if (_localPlayerIndex == 1 && _p2NameText != null) _p2NameText.text = localName;
            }
        }

        // 怪物血条与名称：不固定到屏幕顶部，由 LateUpdate 跟着怪物立绘头顶移动
        var enemyBar = CreateHpBar(root, "怪物血条", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(380f, 44f), out _enemyHpFill, out _enemyHpText);
        _enemyBarRect = enemyBar.rectTransform;
        _enemyNameText = CreateLabel(enemyBar.rectTransform, "怪物名", enemyConfig.Name,
            new Vector2(0f, 32f), new Vector2(360f, 32f), 24f, new Color(1f, 0.55f, 0.45f));

        // 回合文本（不显示战斗日志）
        _turnText = CreateLabel(root, "回合文本", "", new Vector2(0f, 1f), new Vector2(1050f, -60f), new Vector2(300f, 44f), 28f,
            new Color(0.95f, 0.9f, 0.75f));

        // 右上角：总卡组 / 设置（与单机闯关布局一致）
        Button deckButton = CreateIconButton(root, "卡组按钮", _content.deckIcon,
            new Vector2(1f, 1f), new Vector2(-132f, -30f), new Vector2(88f, 88f), new Vector2(1f, 1f),
            true, out _deckCountText);
        if (deckButton != null) deckButton.onClick.AddListener(OpenDeckPile);

        Button settingsButton = CreateIconButton(root, "设置按钮", _content.settingsIcon,
            new Vector2(1f, 1f), new Vector2(-30f, -28f), new Vector2(88f, 88f), new Vector2(1f, 1f),
            false, out _);
        if (settingsButton != null) settingsButton.onClick.AddListener(ToggleSettings);

        // 结束回合：复用单机场景的箭头按钮图，找不到时退回文字按钮
        Sprite endTurnSprite = FindSpriteInScene("结束回合按钮");
        Button endTurn;
        if (endTurnSprite != null)
        {
            endTurn = CreateIconButton(root, "联机结束回合按钮", endTurnSprite,
                new Vector2(1f, 0f), new Vector2(-80f, 225f), new Vector2(280f, 110f), new Vector2(1f, 0.5f),
                false, out _);
        }
        else
        {
            endTurn = CreateButton(root, "联机结束回合按钮", "结束回合", new Vector2(1f, 0f),
                new Vector2(-140f, 230f), new Vector2(320f, 104f), new Color(0.55f, 0.34f, 0.14f, 1f));
        }
        if (endTurn != null) endTurn.onClick.AddListener(RequestEndTurn);

        // 左下角抽牌堆 / 右下角弃牌堆（与单机闯关布局一致）
        Button drawPileButton = CreateIconButton(root, "抽牌堆按钮", _content.drawPileIcon,
            new Vector2(0f, 0f), new Vector2(250f, 100f), new Vector2(112f, 112f), new Vector2(0.5f, 0.5f),
            true, out _drawCountText);
        if (drawPileButton != null) drawPileButton.onClick.AddListener(OpenDrawPile);

        Button discardPileButton = CreateIconButton(root, "弃牌堆按钮", _content.discardPileIcon,
            new Vector2(1f, 0f), new Vector2(-250f, 100f), new Vector2(112f, 112f), new Vector2(0.5f, 0.5f),
            true, out _discardCountText);
        if (discardPileButton != null) discardPileButton.onClick.AddListener(OpenDiscardPile);

        // 只显示本机玩家的一行手牌（位置、扇形排布与其他模式一致）
        _handRoot = CreateRect("手牌区", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 30f), new Vector2(1500f, 320f));
        _handRoot.pivot = new Vector2(0.5f, 0f);

        // 牌堆查看面板与暂停设置面板（都建在结果面板之前，结果面板始终最上层）
        CreatePilePanel(root);
        CreateSettingsPanel(root);

        // 结果面板
        _resultPanel = CreateResultPanel(root);

        PositionEnemyBarAboveHead();
        RefreshAll();

        if (_isSynced && !_syncPollStarted)
        {
            _syncPollStarted = true;
            StartCoroutine(PollRoomActionsRoutine());
        }
    }

    /// <summary>
    /// 动画在 Update 之后写入立绘的 anchoredPosition.x，这里在 LateUpdate 反向移动槽位，
    /// 把角色片段里的前冲/击退位移缩放到 CoopHorizontalMotionScale，避免靠近站位时动作期间重叠。
    /// </summary>
    private void LateUpdate()
    {
        ApplyCharacterSlotMotion(_p2Slot, _p2ArtRect, Player2CenterX);
        ApplyCharacterSlotMotion(_p1Slot, _p1ArtRect, Player1CenterX);
        PositionEnemyBarAboveHead();
    }

    /// <summary>把怪物血条和名字固定到怪物立绘当前头顶，攻击/受击缩放时也跟随。</summary>
    private void PositionEnemyBarAboveHead()
    {
        if (_enemyBarRect == null || _enemyArtImage == null) return;
        var parent = _enemyBarRect.parent as RectTransform;
        if (parent == null) return;

        Bounds artBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, _enemyArtImage.rectTransform);
        _enemyBarRect.anchoredPosition = new Vector2(artBounds.center.x, artBounds.max.y + EnemyHpBarHeadGap);
    }

    private void ApplyCharacterSlotMotion(RectTransform slot, RectTransform art, float centerX)
    {
        if (slot == null || art == null) return;

        // art.anchoredPosition.x 是动画片段写入的绝对值（Idle=460，Attack 最高 540，Hurt 最低 410）。
        // 这里只读取、不改写 art.x，所以即使某一帧 Animator 没更新，重复计算也会得到同一个槽位位置。
        float animatedDeltaX = art.anchoredPosition.x - CharacterAnimationBaseX;
        slot.anchoredPosition = new Vector2(
            centerX - CharacterAnimationBaseX - animatedDeltaX * (1f - CoopHorizontalMotionScale), 0f);
    }

    /// <summary>
    /// 联机界面的键盘快捷操作：Esc 关闭牌堆 / 开关设置，空格结束回合。
    /// 面板打开时屏蔽战斗快捷键，避免误操作。
    /// </summary>
    private void Update()
    {
        if (_resultPanel != null && _resultPanel.activeSelf) return;
        if (AudioSettingsPanel.IsOpen) return;

        bool pileOpen = _pilePanel != null && _pilePanel.activeSelf;
        bool settingsOpen = _settingsPanel != null && _settingsPanel.activeSelf;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (pileOpen) ClosePilePanel();
            else if (_settingsPanel != null) ToggleSettings();
            return;
        }

        if (pileOpen || settingsOpen) return;
        if (Input.GetKeyDown(KeyCode.Space)) RequestEndTurn();
    }

    private CoopBattleSession.CoopPlayer GetLocalPlayer()
    {
        return _session != null ? _session.GetPlayer(_localPlayerIndex) : null;
    }

    /// <summary>总卡组：本机玩家的抽牌堆 + 手牌 + 弃牌堆。</summary>
    private void OpenDeckPile()
    {
        CoopBattleSession.CoopPlayer local = GetLocalPlayer();
        if (local == null) return;

        var all = new List<CardInstance>(local.DrawPile);
        all.AddRange(local.Hand);
        all.AddRange(local.DiscardPile);
        ShowPile("总卡组", all);
    }

    /// <summary>抽牌堆：本机玩家当前还能抽到的卡牌。</summary>
    private void OpenDrawPile()
    {
        CoopBattleSession.CoopPlayer local = GetLocalPlayer();
        if (local == null) return;
        ShowPile("剩余卡牌", local.DrawPile);
    }

    /// <summary>弃牌堆：本机玩家本回合已经打出的卡牌。</summary>
    private void OpenDiscardPile()
    {
        CoopBattleSession.CoopPlayer local = GetLocalPlayer();
        if (local == null) return;
        ShowPile("已打出卡牌", local.DiscardPile);
    }

    private void ShowPile(string title, List<CardInstance> cards)
    {
        if (_pilePanel == null) return;
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        if (_pileTitleText != null)
            _pileTitleText.text = title + "（" + (cards != null ? cards.Count : 0) + " 张）";
        RebuildPileCards(cards);
        _pilePanel.SetActive(true);
    }

    private void ClosePilePanel()
    {
        if (_pilePanel != null) _pilePanel.SetActive(false);
    }

    private void ToggleSettings()
    {
        if (_settingsPanel == null) return;
        if (_settingsPanel.activeSelf)
        {
            _settingsPanel.SetActive(false);
            return;
        }
        if (_pilePanel != null) _pilePanel.SetActive(false);
        _settingsPanel.SetActive(true);
    }

    /// <summary>牌堆面板：全屏遮罩 + 可滚动卡牌网格 + 关闭按钮。</summary>
    private void CreatePilePanel(RectTransform root)
    {
        var panelGo = new GameObject("联机牌堆面板", typeof(RectTransform));
        panelGo.transform.SetParent(root, false);
        var panelRt = (RectTransform)panelGo.transform;
        Stretch(panelRt);

        // 遮罩与选项框是兄弟节点：点到选项框不会冒泡成「点遮罩关闭」。
        var backdropGo = new GameObject("遮罩", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        backdropGo.transform.SetParent(panelGo.transform, false);
        Stretch((RectTransform)backdropGo.transform);

        var backdropImage = backdropGo.GetComponent<Image>();
        backdropImage.color = new Color(0f, 0f, 0f, 0.62f);
        backdropImage.raycastTarget = true;

        var backdropButton = backdropGo.GetComponent<Button>();
        backdropButton.transition = Selectable.Transition.None;
        backdropButton.targetGraphic = backdropImage;
        backdropButton.onClick.AddListener(ClosePilePanel);

        var frame = CreateImage("选项框", panelGo.transform, null, new Color(0.18f, 0.13f, 0.09f, 0.98f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1500f, 740f), false);
        frame.raycastTarget = true;

        _pileTitleText = CreateLabel(frame.rectTransform, "标题", "卡牌", new Vector2(0f, 250f),
            new Vector2(800f, 60f), 40f, new Color(1f, 0.90f, 0.62f));

        var closeButton = CreateButton(frame.transform, "关闭", "关闭", new Vector2(0.5f, 0.5f),
            new Vector2(556f, 250f), new Vector2(130f, 64f), new Color(0.52f, 0.20f, 0.16f, 1f));
        closeButton.onClick.AddListener(ClosePilePanel);

        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(frame.transform, false);
        var scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = new Vector2(0.5f, 0.5f);
        scrollRt.anchorMax = new Vector2(0.5f, 0.5f);
        scrollRt.pivot = new Vector2(0.5f, 0.5f);
        scrollRt.anchoredPosition = new Vector2(0f, -40f);
        scrollRt.sizeDelta = new Vector2(1280f, 520f);

        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewportGo.transform.SetParent(scrollGo.transform, false);
        var viewportRt = (RectTransform)viewportGo.transform;
        viewportRt.anchorMin = Vector2.zero;
        viewportRt.anchorMax = Vector2.one;
        viewportRt.offsetMin = Vector2.zero;
        viewportRt.offsetMax = Vector2.zero;
        viewportRt.pivot = new Vector2(0f, 1f);

        var viewportImage = viewportGo.GetComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.10f);
        scroll.viewport = viewportRt;

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(viewportGo.transform, false);
        var contentRt = (RectTransform)contentGo.transform;
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = Vector2.zero;

        var grid = contentGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(190f, 262f);
        grid.spacing = new Vector2(16f, 16f);
        grid.padding = new RectOffset(20, 20, 20, 20);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 6;
        grid.childAlignment = TextAnchor.UpperLeft;

        var fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRt;

        _pilePanel = panelGo;
        _pileCardRoot = contentRt;
        panelGo.SetActive(false);
    }

    /// <summary>暂停设置面板：与闯关/无限一致，提供音量设置、退出、继续战斗。</summary>
    private void CreateSettingsPanel(RectTransform root)
    {
        var panelGo = new GameObject("联机设置面板", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelGo.transform.SetParent(root, false);
        Stretch((RectTransform)panelGo.transform);

        var panelImage = panelGo.GetComponent<Image>();
        panelImage.color = new Color(0f, 0f, 0f, 0.72f);
        panelImage.raycastTarget = true;

        var frame = CreateImage("设置框", panelGo.transform, null, new Color(0.18f, 0.13f, 0.09f, 0.98f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(760f, 600f), false);

        CreateLabel(frame.rectTransform, "设置标题", "暂停", new Vector2(0f, 190f),
            new Vector2(600f, 80f), 44f, new Color(1f, 0.90f, 0.62f));

        var volumeButton = CreateButton(frame.transform, "音量设置按钮", "音量设置", new Vector2(0.5f, 0.5f),
            new Vector2(0f, 60f), new Vector2(380f, 84f), new Color(0.35f, 0.22f, 0.14f, 1f));
        volumeButton.onClick.AddListener(AudioSettingsPanel.Show);

        var exitButton = CreateButton(frame.transform, "退出按钮", "退出", new Vector2(0.5f, 0.5f),
            new Vector2(0f, -40f), new Vector2(380f, 84f), new Color(0.45f, 0.3f, 0.16f, 1f));
        exitButton.onClick.AddListener(ReturnToModeSelect);

        var resumeButton = CreateButton(frame.transform, "继续按钮", "继续战斗", new Vector2(0.5f, 0.5f),
            new Vector2(0f, -140f), new Vector2(380f, 84f), new Color(0.24f, 0.5f, 0.28f, 1f));
        resumeButton.onClick.AddListener(ToggleSettings);

        _settingsPanel = panelGo;
        panelGo.SetActive(false);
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

        if (_pileCardRoot == null || cards == null) return;

        for (int i = 0; i < cards.Count; i++)
        {
            var go = new GameObject("牌堆卡牌_" + (i + 1),
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = _pileCardRoot.gameObject.layer;
            go.transform.SetParent(_pileCardRoot, false);

            var image = go.GetComponent<Image>();
            image.sprite = cards[i].Def.Art;
            image.preserveAspect = true;
            image.raycastTarget = false;
            _pileViews.Add(go);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(_pileCardRoot);
        var scroll = _pileCardRoot.GetComponentInParent<ScrollRect>();
        if (scroll != null) scroll.verticalNormalizedPosition = 1f;
    }

    /// <summary>
    /// 每一轮随机抽一只怪物（普通/精英/BOSS），并随轮次增强血量与伤害。
    /// 联机时用「房间种子 + 轮次」派生确定性随机，保证两端抽到同一只；本地模式用系统随机。
    /// </summary>
    private EnemyConfig MakeRoundEnemy(int round)
    {
        int count = _monsterTemplates != null ? _monsterTemplates.Length : 0;
        if (count <= 0)
            return CardDatabase.CreateEnemy(BattleRunState.PendingNode, _content.monsterArts);

        int idx;
        if (_isSynced)
        {
            // 两端同一房间、同一轮次得到相同索引，且 7919 与怪物数量互质，相邻轮次不会抽到同一只
            var rng = new System.Random(unchecked(_syncSeed + round * 7919));
            idx = ((rng.Next(count) % count) + count) % count;
        }
        else
        {
            idx = UnityEngine.Random.Range(0, count);
        }
        if (idx == _lastMonsterIndex) idx = (idx + 1) % count; // 避免连续两轮重复同一只
        _lastMonsterIndex = idx;

        EnemyConfig baseCfg = _monsterTemplates[idx];
        if (round <= 1) return baseCfg;
        int step = round - 1;
        return new EnemyConfig
        {
            Name = baseCfg.Name + " · 第" + round + "轮",
            MaxHp = Mathf.RoundToInt(baseCfg.MaxHp * (1f + 0.35f * step)),
            MinDamage = baseCfg.MinDamage + 3 * step,
            MaxDamage = baseCfg.MaxDamage + 4 * step,
            BlockPerTurn = baseCfg.BlockPerTurn + step,
            StrengthGain = baseCfg.StrengthGain,
            Art = baseCfg.Art
        };
    }

    /// <summary>重新创建一场战斗会话（用于继续下一轮），继承两名玩家当前血量。</summary>
    private void CreateSession(EnemyConfig enemyConfig, int p1Hp = -1, int p2Hp = -1, int? seed = null)
    {
        // 联机模式每轮用「房间种子 + 轮次」派生确定性种子，两端一致
        int? useSeed = _isSynced ? (_syncSeed + _round * 7919) : seed;
        // 每次都是全新会话，旧会话不再触发，直接重建即可
        _session = new CoopBattleSession(_deck1, _deck2, enemyConfig,
            p1Hp < 0 ? CardDatabase.GetCharacterMaxHp(BattleCharacter.Tia) : p1Hp,
            p2Hp < 0 ? CardDatabase.GetCharacterMaxHp(BattleCharacter.YaYa) : p2Hp, useSeed);
        _session.OnChanged += RefreshAll;
        _session.OnEnded += HandleEnded;
        _session.OnPlayerAttack += (idx, hurt) => EnqueueAnim(new AnimEvent { playerIndex = idx, enemyAttack = false, targetHurt = hurt });
        _session.OnEnemyAttack += (idx, hurt) => EnqueueAnim(new AnimEvent { playerIndex = idx, enemyAttack = true, targetHurt = hurt });
    }

    // ===== 联机同步核心：确定性种子 + 服务端动作流回放 =====

    /// <summary>由房间号派生稳定种子：两端同一房间必然得到同一种子，洗牌与怪物随机目标一致。</summary>
    private static int StableSeed(string roomId)
    {
        if (string.IsNullOrEmpty(roomId)) return 12345;
        unchecked
        {
            uint hash = 2166136261u;
            for (int i = 0; i < roomId.Length; i++)
            {
                hash ^= roomId[i];
                hash *= 16777619u;
            }
            return (int)hash;
        }
    }

    /// <summary>提交一个动作到服务端；本机不直接改本地 session，等动作流回放统一结算。</summary>
    private void SubmitAction(string type, int playerIndex, int cardUid)
    {
        if (!_isSynced || ApiClient.Instance == null) return;
        if (type == "play" && !_pendingPlayUids.Add(cardUid)) return; // 同一张牌不重复提交
        string actionId = Guid.NewGuid().ToString("N");
        ApiClient.Instance.SubmitBattleAction(BattleRunState.CoopRoomId, actionId, type,
            playerIndex, cardUid, _round,
            resp => { },
            err =>
            {
                if (type == "play") _pendingPlayUids.Remove(cardUid);
                Debug.LogWarning("[CoopBattleScreen] 提交动作失败(" + type + ")：" + err);
            });
    }

    private void RequestPlayCard(CardInstance card)
    {
        if (card == null || _session == null) return;
        if (_isSynced)
        {
            if (!_session.CanPlay(_localPlayerIndex, card)) return;
            SubmitAction("play", _localPlayerIndex, card.Uid);
        }
        else
        {
            _session.PlayCard(_localPlayerIndex, card);
        }
    }

    private void RequestEndTurn()
    {
        if (_session == null || _session.BattleEnded) return;
        if (_isSynced) SubmitAction("endTurn", _localPlayerIndex, -1);
        else _session.EndTurn();
    }

    /// <summary>轮询房间动作流，按服务端全局 seq 顺序回放两端动作（含自己的），保证两端结算与动画一致。</summary>
    private IEnumerator PollRoomActionsRoutine()
    {
        while (true)
        {
            bool got = false;
            ApiClient.RoomState state = null;
            ApiClient.Instance.GetRoomState(BattleRunState.CoopRoomId,
                s => { got = true; state = s; },
                err => { got = true; });
            yield return new WaitUntil(() => got);

            // 用房间里的真实玩家昵称刷新两名玩家血条上方的名字（如 001 / 002）
            if (state != null) ApplyRoomPlayerNames(state);

            if (state != null && state.actions != null && state.actions.Count > 0)
            {
                // 按 seq 升序回放所有未应用的动作
                var pending = new List<ApiClient.RoomActionEntry>();
                for (int i = 0; i < state.actions.Count; i++)
                {
                    var a = state.actions[i];
                    if (a != null && a.seq > _lastAppliedSeq) pending.Add(a);
                }
                pending.Sort((x, y) => x.seq.CompareTo(y.seq));
                for (int i = 0; i < pending.Count; i++)
                {
                    ApplyRemoteAction(pending[i]);
                    if (pending[i].seq > _lastAppliedSeq) _lastAppliedSeq = pending[i].seq;
                }
            }
            yield return new WaitForSeconds(0.35f);
        }
    }

    private void ApplyRemoteAction(ApiClient.RoomActionEntry entry)
    {
        var payload = entry.action;
        if (payload == null || _session == null) return;
        // 只应用当前轮次的动作，避免跨轮残留串扰
        if (payload.round != _round) return;

        switch (payload.type)
        {
            case "play":
                {
                    CardInstance card = _session.FindHandCardByUid(payload.playerIndex, payload.cardUid);
                    if (card != null) _session.PlayCard(payload.playerIndex, card);
                    _pendingPlayUids.Remove(payload.cardUid);
                    break;
                }
            case "endTurn":
                _session.EndTurn();
                break;
            case "nextRound":
                if (!_session.BattleEnded) return; // 仅在战斗已结束时才推进下一轮
                ContinueNextRound();
                break;
            case "restart":
                RestartCurrentRound();
                break;
        }
    }

    /// <summary>胜利后点「继续」：联机模式提交 nextRound 动作让两端一起进入下一轮；本地模式直接执行。</summary>
    private void RequestContinueNextRound()
    {
        if (_isSynced)
        {
            SubmitAction("nextRound", _localPlayerIndex, 0);
        }
        else
        {
            ContinueNextRound();
        }
    }

    /// <summary>失败后点「重新开始」：联机模式提交 restart 动作让两端一起满血重打本轮；本地模式直接执行。</summary>
    private void RequestRestartCurrentRound()
    {
        if (_isSynced)
        {
            SubmitAction("restart", _localPlayerIndex, -1);
        }
        else
        {
            RestartCurrentRound();
        }
    }

    /// <summary>满血重打当前轮：双方生命/能量/格挡/牌库全部重置，轮次与怪物不变（联机由动作回放两端同步）。</summary>
    private void RestartCurrentRound()
    {
        _animQueue.Clear(); // 清掉上一轮残留的动画事件
        EnemyConfig enemy = _currentEnemy != null ? _currentEnemy : MakeRoundEnemy(_round);
        CreateSession(enemy); // 不传血量 → 双方恢复角色满血
        if (_resultPanel != null) _resultPanel.SetActive(false);
        RefreshAll();
    }

    /// <summary>真正进入下一轮：双方血条重置回满、随机刷新更强怪物（联机时由 nextRound 动作回放触发，两端同步）。</summary>
    private void ContinueNextRound()
    {
        _animQueue.Clear(); // 清掉上一轮残留的动画事件
        _round++;

        EnemyConfig nextEnemy = MakeRoundEnemy(_round);
        _currentEnemy = nextEnemy;
        CreateSession(nextEnemy); // 每轮重新开始，双方血量重置为满血

        if (_enemyNameText != null) _enemyNameText.text = nextEnemy.Name;
        if (_enemyArtImage != null && nextEnemy.Art != null)
        {
            _enemyArtImage.sprite = nextEnemy.Art;
            _enemyArtImage.rectTransform.sizeDelta = FitArtSize(nextEnemy.Art);
        }
        if (_resultPanel != null) _resultPanel.SetActive(false);
        RefreshAll();
    }

    private RuntimeAnimatorController FindController(string objectName)
    {
        var go = GameObject.Find(objectName);
        if (go == null) return null;
        var animator = go.GetComponent<Animator>();
        return animator != null ? animator.runtimeAnimatorController : null;
    }

    /// <summary>读取场景里已有按钮的图片（例如单机结束回合按钮的箭头图），找不到时返回 null。</summary>
    private Sprite FindSpriteInScene(string objectName)
    {
        var go = GameObject.Find(objectName);
        if (go == null) return null;
        var image = go.GetComponent<Image>();
        if (image == null) image = go.GetComponentInChildren<Image>(true);
        return image != null ? image.sprite : null;
    }

    private BattleCharacterAnimator AttachAnimator(GameObject go, RuntimeAnimatorController controller)
    {
        var animator = go.AddComponent<Animator>();
        if (controller != null) animator.runtimeAnimatorController = controller;
        var charAnim = go.AddComponent<BattleCharacterAnimator>();
        charAnim.animator = animator;
        charAnim.image = go.GetComponent<Image>();
        return charAnim;
    }

    private Vector2 FitArtSize(Sprite sprite, float height = ArtHeight)
    {
        if (sprite == null) return new Vector2(height * 0.7f, height);
        float aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
        return new Vector2(height * aspect, height);
    }

    private void EnqueueAnim(AnimEvent ev)
    {
        _animQueue.Enqueue(ev);
        if (!_isAnimating) StartCoroutine(ProcessAnimQueue());
    }

    private IEnumerator ProcessAnimQueue()
    {
        _isAnimating = true;
        while (_animQueue.Count > 0)
        {
            AnimEvent ev = _animQueue.Dequeue();
            if (!ev.enemyAttack)
                yield return StartCoroutine(PlayPlayerAttackSequence(ev.playerIndex, ev.targetHurt));
            else
                yield return StartCoroutine(PlayEnemyAttackSequence(ev.playerIndex, ev.targetHurt));
            if (_animQueue.Count > 0) yield return new WaitForSeconds(EventGap);
        }
        _isAnimating = false;
    }

    private IEnumerator PlayPlayerAttackSequence(int playerIndex, bool targetHurt)
    {
        var attacker = playerIndex >= 0 && playerIndex < 2 ? _playerAnimators[playerIndex] : null;
        if (attacker != null) attacker.PlayAttack();

        yield return new WaitForSeconds(HitFrameDelay);

        if (targetHurt)
        {
            if (_hitFeedback != null) _hitFeedback.PlayHitFeedback();
            if (_enemyAnimator != null)
            {
                yield return new WaitForSeconds(HurtDelay);
                _enemyAnimator.PlayHurt();
            }
        }

        if (attacker != null) yield return new WaitUntil(() => !attacker.isAttacking);
        else yield return new WaitForSeconds(0.1f);
    }

    private IEnumerator PlayEnemyAttackSequence(int targetIndex, bool targetHurt)
    {
        if (_enemyAnimator != null) _enemyAnimator.PlayAttack();

        yield return new WaitForSeconds(HitFrameDelay);

        if (_hitFeedback != null) _hitFeedback.PlayHitFeedback();

        if (targetHurt && targetIndex >= 0 && targetIndex < 2 && _playerAnimators[targetIndex] != null)
        {
            yield return new WaitForSeconds(HurtDelay);
            _playerAnimators[targetIndex].PlayHurt();
        }

        if (_enemyAnimator != null) yield return new WaitUntil(() => !_enemyAnimator.isAttacking);
        else yield return new WaitForSeconds(0.1f);
    }

    private GameObject CreateResultPanel(RectTransform root)
    {
        var panel = new GameObject("结果面板", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(root, false);
        Stretch(((RectTransform)panel.transform));
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);

        var title = CreateLabel(panel.transform, "结果标题", "", Vector2.zero, new Vector2(900f, 110f), 60f,
            new Color(0.95f, 0.82f, 0.35f));
        title.rectTransform.anchoredPosition = new Vector2(0f, 110f);
        _resultTitle = title;

        // 结束页两个按钮：胜利时左「继续」右「返回」；失败时左「重新开始」右「返回」
        // 锚点必须是屏幕中心 (0.5,0.5)，否则按钮会被摆到左下角、落在屏幕外看不见
        _continueBtn = CreateButton(panel.transform, "继续按钮", "继续", new Vector2(0.5f, 0.5f),
            new Vector2(-210f, -80f), new Vector2(360f, 96f), new Color(0.24f, 0.5f, 0.28f, 1f));
        _continueBtn.onClick.AddListener(RequestContinueNextRound);

        _restartBtn = CreateButton(panel.transform, "重新开始按钮", "重新开始", new Vector2(0.5f, 0.5f),
            new Vector2(-210f, -80f), new Vector2(360f, 96f), new Color(0.24f, 0.5f, 0.28f, 1f));
        _restartBtn.onClick.AddListener(RequestRestartCurrentRound);

        _endBtn = CreateButton(panel.transform, "返回按钮", "返回", new Vector2(0.5f, 0.5f),
            new Vector2(210f, -80f), new Vector2(360f, 96f), new Color(0.45f, 0.3f, 0.16f, 1f));
        _endBtn.onClick.AddListener(ReturnToModeSelect);

        panel.SetActive(false);
        return panel;
    }

    /// <summary>结束页点「返回」：清理联机状态并回到模式选择界面。</summary>
    private void ReturnToModeSelect()
    {
        BattleRunState.CoopMode = false;
        BattleRunState.CoopRoomId = string.Empty;
        SceneManager.LoadScene(ModeSelectScreenController.SceneName);
    }

    private static string FirstNonEmpty(params string[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (!string.IsNullOrEmpty(values[i])) return values[i];
        }
        return null;
    }

    private static void EnableNameAutoSize(TMP_Text text)
    {
        if (text == null) return;
        text.enableAutoSizing = true;
        text.fontSizeMin = 13f;
        text.fontSizeMax = 22f;
    }

    /// <summary>
    /// 用房间里的真实玩家昵称（如 001 / 002）刷新两名玩家血条上方的名字：
    /// 缇亚位 = 选了 Tia 的玩家，钥鸦位 = 选了 YaYa 的玩家；角色字段缺失时按座位顺序兜底。
    /// </summary>
    private void ApplyRoomPlayerNames(ApiClient.RoomState state)
    {
        if (state == null || state.players == null || state.players.Count == 0) return;

        string p1Name = null, p2Name = null;
        var ordered = new List<ApiClient.RoomPlayerDto>();
        for (int i = 0; i < state.players.Count; i++)
        {
            ApiClient.RoomPlayerDto p = state.players[i];
            if (p == null) continue;
            ordered.Add(p);

            string display = FirstNonEmpty(p.nickname, p.username, p.name);
            if (string.IsNullOrEmpty(display)) continue;
            string ch = (p.character ?? string.Empty).Trim().ToLowerInvariant();
            if (ch == "tia" && p1Name == null) p1Name = display;
            else if ((ch == "yaya" || ch == "yaoya") && p2Name == null) p2Name = display;
        }

        if (p1Name == null || p2Name == null)
        {
            ordered.Sort((a, b) => a.seat.CompareTo(b.seat));
            for (int i = 0; i < ordered.Count; i++)
            {
                string display = FirstNonEmpty(ordered[i].nickname, ordered[i].username, ordered[i].name);
                if (string.IsNullOrEmpty(display)) continue;
                if (i == 0 && p1Name == null) p1Name = display;
                else if (i == 1 && p2Name == null) p2Name = display;
            }
        }

        if (p1Name != null && _p1NameText != null) _p1NameText.text = p1Name;
        if (p2Name != null && _p2NameText != null) _p2NameText.text = p2Name;
    }

    private void RefreshAll()
    {
        if (_session == null) return;

        CoopBattleSession.CoopPlayer p1 = _session.Player1;
        CoopBattleSession.CoopPlayer p2 = _session.Player2;
        Combatant enemy = _session.Enemy;

        // 两名玩家的血量 / 能量 / 格挡都显示（上下排布，各自对应自己血条）
        if (p1 != null)
        {
            _p1HpText.text = p1.Combatant.Hp + "/" + p1.Combatant.MaxHp;
            _p1HpFill.fillAmount = p1.Combatant.MaxHp > 0 ? (float)p1.Combatant.Hp / p1.Combatant.MaxHp : 0f;
            _p1EnergyText.text = p1.IsDown ? "已倒下" : ("能量 " + p1.Energy + "/" + p1.MaxEnergy);
            _p1BlockText.text = p1.Combatant.Block > 0 ? ("格挡 " + p1.Combatant.Block) : string.Empty;
        }
        if (p2 != null)
        {
            _p2HpText.text = p2.Combatant.Hp + "/" + p2.Combatant.MaxHp;
            _p2HpFill.fillAmount = p2.Combatant.MaxHp > 0 ? (float)p2.Combatant.Hp / p2.Combatant.MaxHp : 0f;
            _p2EnergyText.text = p2.IsDown ? "已倒下" : ("能量 " + p2.Energy + "/" + p2.MaxEnergy);
            _p2BlockText.text = p2.Combatant.Block > 0 ? ("格挡 " + p2.Combatant.Block) : string.Empty;
        }
        _enemyHpText.text = enemy.Hp + "/" + enemy.MaxHp;
        _enemyHpFill.fillAmount = enemy.MaxHp > 0 ? (float)enemy.Hp / enemy.MaxHp : 0f;

        _turnText.text = "第 " + _session.Turn + " 回合";

        // 只显示本机玩家的手牌
        CoopBattleSession.CoopPlayer local = _session.GetPlayer(_localPlayerIndex);
        if (local != null)
        {
            if (_deckCountText != null)
                _deckCountText.text = (local.DrawPile.Count + local.Hand.Count + local.DiscardPile.Count).ToString();
            if (_drawCountText != null) _drawCountText.text = local.DrawPile.Count.ToString();
            if (_discardCountText != null) _discardCountText.text = local.DiscardPile.Count.ToString();
        }
        RebuildHand(local);
    }

    private void RebuildHand(CoopBattleSession.CoopPlayer player)
    {
        for (int i = _handViews.Count - 1; i >= 0; i--)
        {
            if (_handViews[i] != null) Destroy(_handViews[i]);
        }
        _handViews.Clear();
        if (_handRoot == null || player == null || player.IsDown) return;

        int count = player.Hand.Count;
        float spread = Mathf.Min(190f, 1450f / Mathf.Max(1, count));
        for (int i = 0; i < count; i++)
        {
            CardInstance card = player.Hand[i];
            float t = count <= 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
            float x = (i - (count - 1) * 0.5f) * spread;
            float y = -26f - Mathf.Abs(t) * 26f;
            float rotation = t * 8f;
            var go = CreateHandCardObject(card, x, y, rotation, _session.CanPlay(_localPlayerIndex, card));
            _handViews.Add(go);
        }
    }

    /// <summary>与单人 BattleScreen 相同的手牌GameObject结构，复用 BattleCardView 的卡面与悬停效果。</summary>
    private GameObject CreateHandCardObject(CardInstance card, float x, float y, float rotation, bool playable)
    {
        var go = new GameObject("Card_" + card.Def.DisplayName, typeof(RectTransform));
        go.layer = _handRoot.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(_handRoot, false);
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(CardWidth, CardHeight);

        var image = go.AddComponent<Image>();
        image.preserveAspect = true;

        var view = go.AddComponent<BattleCardView>();
        view.InitializeCoop(card, card.Def.Art, c => RequestPlayCard(c),
            new Vector2(x, y), rotation, playable);
        view.SetBaseRotation(rotation);
        return go;
    }

    private void HandleEnded(bool victory)
    {
        if (_resultPanel == null) return;
        if (_pilePanel != null) _pilePanel.SetActive(false);
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        _resultPanel.SetActive(true);
        _resultTitle.text = victory ? ("第 " + _round + " 轮 · 战斗胜利！") : "双人合作 · 战斗失败";
        _resultTitle.color = victory ? new Color(0.95f, 0.82f, 0.35f) : new Color(0.86f, 0.3f, 0.26f);

        // 胜利显示「继续 / 返回」；失败显示「重新开始 / 返回」
        if (_continueBtn != null) _continueBtn.gameObject.SetActive(victory);
        if (_restartBtn != null) _restartBtn.gameObject.SetActive(!victory);
        if (_endBtn != null)
        {
            _endBtn.gameObject.SetActive(true);
            _endBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(210f, -80f);
        }
        RefreshAll();
    }

    private TMP_FontAsset FindFont()
    {
        var existing = FindObjectOfType<TMP_Text>(true);
        if (existing != null && existing.font != null) return existing.font;
        return TMP_Settings.defaultFontAsset;
    }

    private void ApplyFont(TMP_Text text)
    {
        if (_font != null) text.font = _font;
    }

    private static Sprite _hpFillSprite;
    private static Sprite GetHpFillSprite()
    {
        if (_hpFillSprite == null)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _hpFillSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        }
        return _hpFillSprite;
    }

    private Image CreateHpBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 position, Vector2 size, out Image fill, out TMP_Text label)
    {
        var bg = CreateImage(name, parent, null, new Color(0.1f, 0.06f, 0.06f, 0.85f),
            anchorMin, anchorMax, new Vector2(0.5f, 0.5f), position, size, false);
        var fillGo = new GameObject("填充", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillGo.transform.SetParent(bg.rectTransform, false);
        var fillRt = (RectTransform)fillGo.transform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(2f, 2f);
        fillRt.offsetMax = new Vector2(-2f, -2f);
        fill = fillGo.GetComponent<Image>();
        fill.sprite = GetHpFillSprite();
        fill.color = new Color(0.72f, 0.13f, 0.13f, 1f);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 1f;
        fill.raycastTarget = false;
        label = CreateLabel(bg.rectTransform, "数值", "0/0", Vector2.zero, size, 22f, Color.white);
        return bg;
    }

    private TMP_Text CreateLabel(Transform parent, string name, string content, Vector2 pos, Vector2 size,
        float fontSize, Color color)
    {
        return CreateLabel(parent, name, content, new Vector2(0.5f, 0.5f), pos, size, fontSize, color);
    }

    private TMP_Text CreateLabel(Transform parent, string name, string content, Vector2 anchor, Vector2 pos, Vector2 size,
        float fontSize, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var text = go.GetComponent<TextMeshProUGUI>();
        ApplyFont(text);
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos,
        Vector2 size, Color color)
    {
        var img = CreateImage(name, parent, null, color, anchor, anchor,
            new Vector2(0.5f, 0.5f), pos, size, false);
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.ColorTint;
        var text = CreateLabel(img.transform, "标签", label, Vector2.zero, size, 30f, Color.white);
        text.raycastTarget = false;
        return btn;
    }

    /// <summary>图片按钮（卡组 / 设置 / 抽牌堆 / 弃牌堆 / 结束回合），可带右下角数量。</summary>
    private Button CreateIconButton(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos,
        Vector2 size, Vector2 pivot, bool withCount, out TMP_Text countText)
    {
        countText = null;
        if (sprite == null) return null;

        var img = CreateImage(name, parent, sprite, Color.white, anchor, anchor, pivot, pos, size, true);
        img.raycastTarget = true;

        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.ColorTint;
        if (withCount) countText = CreateCountLabel(img.transform);
        return btn;
    }

    /// <summary>图片按钮右下角的数量文字，布局与单机闯关的牌堆数量一致。</summary>
    private TMP_Text CreateCountLabel(Transform parent)
    {
        var go = new GameObject("数量", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = new Vector2(-10f, -6f);

        var text = go.GetComponent<TextMeshProUGUI>();
        ApplyFont(text);
        text.text = "0";
        text.fontSize = 32f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.BottomRight;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>
    /// 创建角色动画槽位：槽位本身是零尺寸的定位点，子立绘仍按动画片段中的 x=460 摆放。
    /// 槽位的 x = 角色实际中心 x - 460，因此动画播放时角色会围绕实际站位做前冲/击退。
    /// </summary>
    private RectTransform CreateCharacterSlot(Transform parent, string name, float centerX)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(centerX - CharacterAnimationBaseX, 0f);
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    private RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private Image CreateImage(string name, Transform parent, Sprite sprite, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool preserveAspect)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.preserveAspect = preserveAspect;
        return img;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
