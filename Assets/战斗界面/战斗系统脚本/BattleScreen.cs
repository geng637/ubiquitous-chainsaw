using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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

    private BattleSession _session;
    private bool _isFinalVictory;
    private TextMeshProUGUI _clearSummary;
    private readonly List<string> _logLines = new List<string>();
    private readonly List<GameObject> _handViews = new List<GameObject>();
    private readonly List<GameObject> _playerStatusIcons = new List<GameObject>();
    private readonly List<GameObject> _enemyStatusIcons = new List<GameObject>();

    private const float CardWidth = 180f;
    private const float CardHeight = 270f;

    private static Sprite _hpFillSprite;

    private void Start()
    {
        if (content == null)
        {
            Debug.LogError("[BattleScreen] 未配置 BattleContent，无法开始战斗。");
            return;
        }

        BattleRunState.EnsureRun();
        BattleRunState.EnsureDeck(
            content.GetCards(BattleRunState.Character),
            content.GetUpgradedCards(BattleRunState.Character));

        EnemyConfig enemyConfig = CardDatabase.CreateEnemy(BattleRunState.PendingNode, content.monsterArts);
        _session = new BattleSession(
            BattleRunState.Character,
            BattleRunState.PendingNode,
            BattleRunState.Deck,
            enemyConfig,
            BattleRunState.Hp);

        _session.OnChanged += RefreshAll;
        _session.OnEnded += HandleBattleEnded;
        _session.OnLog += AppendLog;

        ApplyStaticArt(enemyConfig);
        WireButtons();

        if (resultPanel != null) resultPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        AppendLog("遭遇 " + enemyConfig.Name + "！");
        RefreshAll();
    }

    private void ApplyStaticArt(EnemyConfig enemyConfig)
    {
        if (backgroundImage != null) backgroundImage.sprite = content.GetBackground(BattleRunState.PendingNode);
        if (playerImage != null) playerImage.sprite = content.GetCharacterArt(BattleRunState.Character);
        if (enemyImage != null) enemyImage.sprite = enemyConfig.Art;

        // Image 的 Filled 模式必须依赖 Sprite 才会按 fillAmount 裁切，这里补一个纯白 Sprite 给血条填充
        if (enemyHpFill != null && enemyHpFill.sprite == null) enemyHpFill.sprite = GetHpFillSprite();

        if (energyIconImage != null) energyIconImage.sprite = content.energyIcon;
        if (coinIconImage != null) coinIconImage.sprite = content.coinIcon;
        if (drawIconImage != null) drawIconImage.sprite = content.drawPileIcon;
        if (discardIconImage != null) discardIconImage.sprite = content.discardPileIcon;
        if (deckIconImage != null) deckIconImage.sprite = content.deckIcon;
        if (settingsIconImage != null) settingsIconImage.sprite = content.settingsIcon;
    }

    private void WireButtons()
    {
        if (endTurnButton != null) endTurnButton.onClick.AddListener(OnEndTurnClicked);
        if (settingsButton != null) settingsButton.onClick.AddListener(ToggleSettings);
        if (resultReturnButton != null) resultReturnButton.onClick.AddListener(ReturnToMap);
        if (settingsReturnButton != null) settingsReturnButton.onClick.AddListener(ReturnToMap);
        if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(ToggleSettings);
    }

    /// <summary>当前战斗中的玩家生命值，供存读档在战斗内保存时取实时血量。</summary>
    public int CurrentPlayerHp
    {
        get { return _session != null ? _session.Player.Hp : BattleRunState.Hp; }
    }

    private void Update()
    {
        if (_session == null) return;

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
        if (drawCountText != null) drawCountText.text = _session.DrawPile.Count.ToString();
        if (discardCountText != null) discardCountText.text = _session.DiscardPile.Count.ToString();
        if (deckCountText != null) deckCountText.text = (_session.DrawPile.Count + _session.Hand.Count + _session.DiscardPile.Count).ToString();
        if (turnText != null) turnText.text = "第 " + _session.Turn + " 回合";

        if (keyText != null)
        {
            bool showKeys = _session.Character == BattleCharacter.YaYa;
            keyText.gameObject.SetActive(showKeys);
            if (showKeys) keyText.text = "钥匙 " + _session.Keys + "/" + BattleSession.KeyLimit;
        }

        UpdateIntent();
        RebuildHand();
        RebuildStatusIcons(playerStatusRoot, player, _playerStatusIcons, new Vector2(-1f, 0f));
        RebuildStatusIcons(enemyStatusRoot, enemy, _enemyStatusIcons, new Vector2(-1f, 0f));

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

        if (logText != null) logText.text = string.Join("\n", _logLines.ToArray());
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
            if (intentText != null) intentText.text = _session.IntentDamage.ToString();
        }
        else if (_session.IntentIsBuff)
        {
            if (intentIcon != null)
            {
                intentIcon.gameObject.SetActive(true);
                intentIcon.sprite = content.defendIcon;
            }
            if (intentText != null) intentText.text = "强化";
        }
        else
        {
            if (intentIcon != null)
            {
                intentIcon.gameObject.SetActive(true);
                intentIcon.sprite = content.defendIcon;
            }
            if (intentText != null) intentText.text = "防御";
        }
    }

    private void RebuildHand()
    {
        for (int i = 0; i < _handViews.Count; i++)
        {
            if (_handViews[i] != null)
            {
                _handViews[i].transform.SetParent(null, false);
                Destroy(_handViews[i]);
            }
        }
        _handViews.Clear();

        if (handRoot == null) return;

        int count = _session.Hand.Count;
        for (int i = 0; i < count; i++)
        {
            CardInstance card = _session.Hand[i];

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

            float t = count <= 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
            float spread = Mathf.Min(190f, 1450f / Mathf.Max(1, count));
            float x = (i - (count - 1) * 0.5f) * spread;
            float y = -26f - Mathf.Abs(t) * 26f;
            float rotation = t * 8f;

            view.Initialize(card, card.Def.Art, this, new Vector2(x, y), rotation, _session.CanPlay(card));
            view.SetBaseRotation(rotation);

            _handViews.Add(go);
        }
    }

    private void RebuildStatusIcons(RectTransform root, Combatant combatant, List<GameObject> cache, Vector2 start)
    {
        for (int i = 0; i < cache.Count; i++)
        {
            if (cache[i] != null)
            {
                cache[i].transform.SetParent(null, false);
                Destroy(cache[i]);
            }
        }
        cache.Clear();

        if (root == null) return;

        float x = start.x;
        foreach (var pair in combatant.Statuses)
        {
            if (pair.Value <= 0) continue;
            Sprite icon = content.GetStatusIcon(pair.Key);
            if (icon == null) continue;

            var go = new GameObject("Status_" + pair.Key, typeof(RectTransform));
            go.layer = root.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(root, false);
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(42f, 42f);
            rect.anchoredPosition = new Vector2(x, 0f);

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
            x += 50f;
        }
    }

    private void AppendLog(string message)
    {
        _logLines.Add(message);
        while (_logLines.Count > 7) _logLines.RemoveAt(0);
        if (logText != null) logText.text = string.Join("\n", _logLines.ToArray());
    }

    private void HandleBattleEnded(bool victory)
    {
        // 胜利保留剩余生命；失败视为重整旗鼓，回满生命再回地图
        BattleRunState.ApplyBattleResult(victory ? _session.Player.Hp : _session.Player.MaxHp);

        // 最终 BOSS 胜利：在现有结果面板上换成通关结算
        if (victory && BattleRunState.PendingNode == BattleNodeType.Boss)
        {
            ShowFinalVictoryPanel();
            RefreshAll();
            return;
        }

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
            if (resultTitle != null)
            {
                resultTitle.text = victory ? "战斗胜利" : "战斗失败";
                resultTitle.color = victory ? new Color(0.95f, 0.82f, 0.35f) : new Color(0.85f, 0.3f, 0.3f);
            }
        }

        RefreshAll();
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

            Button quitButton = CreateClearButton("退出游戏按钮", "退出游戏", font,
                new Vector2(150f, -110f), new Vector2(260f, 76f),
                new Color(0.52f, 0.22f, 0.18f, 1f));
            quitButton.onClick.AddListener(QuitGame);
        }

        string character = CardDatabase.GetCharacterName(BattleRunState.Character);
        if (_clearSummary != null)
        {
            _clearSummary.text = "角色　" + character + "\n" +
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

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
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

    private void ReturnToMap()
    {
        if (_isFinalVictory)
        {
            SceneManager.LoadScene("CharacterSelect");
            return;
        }

        BattleRunState.ApplyBattleResult(_session != null ? _session.Player.Hp : BattleRunState.Hp);
        SceneManager.LoadScene("MapScreen");
    }
}
