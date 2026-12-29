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
/// - 只渲染并允许操作本机玩家（由 BattleRunState.Character 决定）的手牌，对方只显示立绘/血条/手牌张数。
/// </summary>
public class CoopBattleScreen : MonoBehaviour
{
    private const float CardWidth = 240f;
    private const float CardHeight = 360f;
    private const float ArtHeight = 620f;
    private const float ArtBottomY = 120f;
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

    private Image _p1HpFill, _p2HpFill, _enemyHpFill;
    private TMP_Text _p1HpText, _p2HpText, _enemyHpText;
    private TMP_Text _p1EnergyText, _p2EnergyText, _p1BlockText, _p2BlockText;
    private TMP_Text _intentText, _turnText, _logText, _enemyNameText;
    private TMP_Text _opponentHandHint;
    private RectTransform _handRoot;
    private GameObject _resultPanel;
    private TMP_Text _resultTitle;
    private readonly List<string> _logLines = new List<string>();
    private readonly List<GameObject> _handViews = new List<GameObject>();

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

        EnemyConfig enemyConfig = CardDatabase.CreateEnemy(BattleRunState.PendingNode, _content.monsterArts);
        List<CardDefinition> deck1 = CardDatabase.BuildDeck(BattleCharacter.Tia, _content.GetCards(BattleCharacter.Tia));
        List<CardDefinition> deck2 = CardDatabase.BuildDeck(BattleCharacter.YaYa, _content.GetCards(BattleCharacter.YaYa));

        _session = new CoopBattleSession(deck1, deck2, enemyConfig,
            CardDatabase.GetCharacterMaxHp(BattleCharacter.Tia),
            CardDatabase.GetCharacterMaxHp(BattleCharacter.YaYa));
        _session.OnChanged += RefreshAll;
        _session.OnEnded += HandleEnded;
        _session.OnLog += AppendLog;
        _session.OnPlayerAttack += (idx, hurt) => EnqueueAnim(new AnimEvent { playerIndex = idx, enemyAttack = false, targetHurt = hurt });
        _session.OnEnemyAttack += (idx, hurt) => EnqueueAnim(new AnimEvent { playerIndex = idx, enemyAttack = true, targetHurt = hurt });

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

        // 两名玩家立绘（左侧并排，脚底贴地 y=120，与其他模式一致）
        var p1Art = CreateImage("玩家1立绘", root, _content.GetCharacterArt(BattleCharacter.Tia), Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(280f, ArtBottomY), FitArtSize(_content.GetCharacterArt(BattleCharacter.Tia)), true);
        _playerAnimators[0] = AttachAnimator(p1Art.gameObject, charCtrl);

        var p2Art = CreateImage("玩家2立绘", root, _content.GetCharacterArt(BattleCharacter.YaYa), Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(640f, ArtBottomY), FitArtSize(_content.GetCharacterArt(BattleCharacter.YaYa)), true);
        _playerAnimators[1] = AttachAnimator(p2Art.gameObject, charCtrl);

        // 怪物立绘（右侧，脚底贴地）
        var enemyArt = CreateImage("怪物立绘", root, enemyConfig.Art, Color.white,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-470f, ArtBottomY), FitArtSize(enemyConfig.Art), true);
        _enemyAnimator = AttachAnimator(enemyArt.gameObject, monsterCtrl);

        // 顶部：两名玩家血条 / 名字 / 能量 / 格挡（各自对应正下方的立绘）
        var p1Bar = CreateHpBar(root, "玩家1血条", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(280f, -60f), new Vector2(280f, 40f), out _p1HpFill, out _p1HpText);
        CreateLabel(p1Bar.rectTransform, "玩家1名", "玩家1 · 缇亚", new Vector2(0f, 30f), new Vector2(260f, 30f), 22f,
            new Color(1f, 0.88f, 0.55f));
        _p1EnergyText = CreateLabel(root, "玩家1能量", "", new Vector2(0f, 1f), new Vector2(280f, -115f), new Vector2(260f, 32f), 20f,
            new Color(0.95f, 0.9f, 0.75f));
        _p1BlockText = CreateLabel(root, "玩家1格挡", "", new Vector2(0f, 1f), new Vector2(280f, -145f), new Vector2(260f, 28f), 18f,
            new Color(0.75f, 0.88f, 1f));

        var p2Bar = CreateHpBar(root, "玩家2血条", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(640f, -60f), new Vector2(280f, 40f), out _p2HpFill, out _p2HpText);
        CreateLabel(p2Bar.rectTransform, "玩家2名", "玩家2 · 钥鸦", new Vector2(0f, 30f), new Vector2(260f, 30f), 22f,
            new Color(1f, 0.88f, 0.55f));
        _p2EnergyText = CreateLabel(root, "玩家2能量", "", new Vector2(0f, 1f), new Vector2(640f, -115f), new Vector2(260f, 32f), 20f,
            new Color(0.95f, 0.9f, 0.75f));
        _p2BlockText = CreateLabel(root, "玩家2格挡", "", new Vector2(0f, 1f), new Vector2(640f, -145f), new Vector2(260f, 28f), 18f,
            new Color(0.75f, 0.88f, 1f));

        // 顶部：怪物血条与名称、意图
        var enemyBar = CreateHpBar(root, "怪物血条", new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-470f, -60f), new Vector2(380f, 44f), out _enemyHpFill, out _enemyHpText);
        _enemyNameText = CreateLabel(enemyBar.rectTransform, "怪物名", enemyConfig.Name,
            new Vector2(0f, 32f), new Vector2(360f, 32f), 24f, new Color(1f, 0.55f, 0.45f));
        _intentText = CreateLabel(root, "怪物意图", "", new Vector2(1f, 1f), new Vector2(-470f, -150f), new Vector2(520f, 60f), 24f,
            new Color(1f, 0.78f, 0.4f));

        // 中间：回合文本 / 战斗日志
        _turnText = CreateLabel(root, "回合文本", "", new Vector2(0f, 1f), new Vector2(1050f, -60f), new Vector2(300f, 44f), 28f,
            new Color(0.95f, 0.9f, 0.75f));
        var logGo = new GameObject("战斗日志", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        logGo.transform.SetParent(root, false);
        var logRt = (RectTransform)logGo.transform;
        logRt.anchorMin = new Vector2(0f, 1f);
        logRt.anchorMax = new Vector2(0f, 1f);
        logRt.pivot = new Vector2(0f, 1f);
        logRt.anchoredPosition = new Vector2(830f, -190f);
        logRt.sizeDelta = new Vector2(440f, 320f);
        _logText = logGo.GetComponent<TextMeshProUGUI>();
        ApplyFont(_logText);
        _logText.fontSize = 18f;
        _logText.color = new Color(0.92f, 0.9f, 0.82f);
        _logText.alignment = TextAlignmentOptions.TopLeft;
        _logText.enableWordWrapping = true;
        _logText.raycastTarget = false;

        // 结束回合按钮
        var endTurn = CreateButton(root, "结束回合", "结束回合", new Vector2(1f, 0f),
            new Vector2(-140f, 210f), new Vector2(280f, 90f), new Color(0.55f, 0.34f, 0.14f, 1f));
        endTurn.onClick.AddListener(() => _session.EndTurn());

        // 只显示本机玩家的一行手牌（位置、扇形排布与其他模式一致）
        _handRoot = CreateRect("手牌区", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 30f), new Vector2(1500f, 320f));
        _handRoot.pivot = new Vector2(0.5f, 0f);

        // 对方手牌数量提示（不显示具体卡牌，只提示张数）
        _opponentHandHint = CreateLabel(root, "对手手牌提示", "", new Vector2(0f, 1f),
            new Vector2(460f, -175f), new Vector2(300f, 32f), 18f, new Color(0.85f, 0.82f, 0.72f));

        // 结果面板
        _resultPanel = CreateResultPanel(root);

        AppendLog("遭遇 " + enemyConfig.Name + "！缇亚与钥鸦联手出战。");
        RefreshAll();
    }

    private RuntimeAnimatorController FindController(string objectName)
    {
        var go = GameObject.Find(objectName);
        if (go == null) return null;
        var animator = go.GetComponent<Animator>();
        return animator != null ? animator.runtimeAnimatorController : null;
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

    private Vector2 FitArtSize(Sprite sprite)
    {
        if (sprite == null) return new Vector2(ArtHeight * 0.7f, ArtHeight);
        float aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
        return new Vector2(ArtHeight * aspect, ArtHeight);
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

        var back = CreateButton(panel.transform, "返回按钮", "返回模式选择", Vector2.zero, new Vector2(0f, -70f),
            new Vector2(340f, 90f), new Color(0.45f, 0.3f, 0.16f, 1f));
        back.onClick.AddListener(() =>
        {
            BattleRunState.CoopMode = false;
            SceneManager.LoadScene("ModeSelectScreen");
        });

        panel.SetActive(false);
        return panel;
    }

    private void RefreshAll()
    {
        if (_session == null) return;

        CoopBattleSession.CoopPlayer p1 = _session.Player1;
        CoopBattleSession.CoopPlayer p2 = _session.Player2;
        Combatant enemy = _session.Enemy;

        _p1HpText.text = p1.Combatant.Hp + "/" + p1.Combatant.MaxHp;
        _p2HpText.text = p2.Combatant.Hp + "/" + p2.Combatant.MaxHp;
        _enemyHpText.text = enemy.Hp + "/" + enemy.MaxHp;
        _p1HpFill.fillAmount = p1.Combatant.MaxHp > 0 ? (float)p1.Combatant.Hp / p1.Combatant.MaxHp : 0f;
        _p2HpFill.fillAmount = p2.Combatant.MaxHp > 0 ? (float)p2.Combatant.Hp / p2.Combatant.MaxHp : 0f;
        _enemyHpFill.fillAmount = enemy.MaxHp > 0 ? (float)enemy.Hp / enemy.MaxHp : 0f;

        _p1EnergyText.text = p1.IsDown ? "已倒下" : ("能量 " + p1.Energy + "/" + p1.MaxEnergy);
        _p2EnergyText.text = p2.IsDown ? "已倒下" : ("能量 " + p2.Energy + "/" + p2.MaxEnergy);
        _p1BlockText.text = p1.Combatant.Block > 0 ? ("格挡 " + p1.Combatant.Block) : string.Empty;
        _p2BlockText.text = p2.Combatant.Block > 0 ? ("格挡 " + p2.Combatant.Block) : string.Empty;

        _turnText.text = "第 " + _session.Turn + " 回合";
        string targetName = _session.IntentTargetIndex == 0 ? "玩家1·缇亚" : "玩家2·钥鸦";
        _intentText.text = "怪物意图：随机攻击 " + targetName + "  " + _session.IntentDamage + " 伤害";
        _logText.text = string.Join("\n", _logLines);

        // 只显示本机玩家的手牌，对方仅提示手牌张数
        CoopBattleSession.CoopPlayer local = _session.GetPlayer(_localPlayerIndex);
        CoopBattleSession.CoopPlayer opponent = _session.GetPlayer(1 - _localPlayerIndex);
        if (_opponentHandHint != null)
            _opponentHandHint.text = "队友手牌：" + (opponent == null ? 0 : opponent.Hand.Count) + " 张";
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
        view.InitializeCoop(card, card.Def.Art, c => _session.PlayCard(_localPlayerIndex, c),
            new Vector2(x, y), rotation, playable);
        view.SetBaseRotation(rotation);
        return go;
    }

    private void AppendLog(string message)
    {
        _logLines.Add(message);
        while (_logLines.Count > 7) _logLines.RemoveAt(0);
        if (_logText != null) _logText.text = string.Join("\n", _logLines);
    }

    private void HandleEnded(bool victory)
    {
        if (_resultPanel == null) return;
        _resultPanel.SetActive(true);
        _resultTitle.text = victory ? "双人合作 · 战斗胜利！" : "双人合作 · 战斗失败";
        _resultTitle.color = victory ? new Color(0.95f, 0.82f, 0.35f) : new Color(0.86f, 0.3f, 0.26f);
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
