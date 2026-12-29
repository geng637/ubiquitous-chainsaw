using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 双人合作 PVE 战斗界面（2 玩家 vs 1 怪物）。
/// 运行时动态构建完整 UI，不依赖场景里预设的单人战斗控件。
/// 左侧并排显示两名玩家（缇亚、钥鸦）各自的立绘、血条、能量与手牌；
/// 右侧显示一只怪物及其血条与意图（明确标出本次随机攻击的目标玩家）。
/// 两名玩家都能点击自己的手牌同时打击怪物，点「结束回合」后怪物随机攻击一名玩家。
/// </summary>
public class CoopBattleScreen : MonoBehaviour
{
    private const float CardWidth = 150f;
    private const float CardHeight = 215f;

    private BattleContent _content;
    private CoopBattleSession _session;
    private TMP_FontAsset _font;

    private Image _p1HpFill, _p2HpFill, _enemyHpFill;
    private TMP_Text _p1HpText, _p2HpText, _enemyHpText;
    private TMP_Text _p1EnergyText, _p2EnergyText, _p1BlockText, _p2BlockText;
    private TMP_Text _intentText, _turnText, _logText, _enemyNameText;
    private RectTransform _p1HandRoot, _p2HandRoot;
    private GameObject _resultPanel;
    private TMP_Text _resultTitle;
    private readonly List<string> _logLines = new List<string>();
    private readonly List<GameObject> _p1HandViews = new List<GameObject>();
    private readonly List<GameObject> _p2HandViews = new List<GameObject>();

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

        EnemyConfig enemyConfig = CardDatabase.CreateEnemy(BattleRunState.PendingNode, _content.monsterArts);
        List<CardDefinition> deck1 = CardDatabase.BuildDeck(BattleCharacter.Tia, _content.GetCards(BattleCharacter.Tia));
        List<CardDefinition> deck2 = CardDatabase.BuildDeck(BattleCharacter.YaYa, _content.GetCards(BattleCharacter.YaYa));

        _session = new CoopBattleSession(deck1, deck2, enemyConfig,
            CardDatabase.GetCharacterMaxHp(BattleCharacter.Tia),
            CardDatabase.GetCharacterMaxHp(BattleCharacter.YaYa));
        _session.OnChanged += RefreshAll;
        _session.OnEnded += HandleEnded;
        _session.OnLog += AppendLog;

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

        // 背景（保持 16:9，不拉伸）
        var bg = CreateImage("背景", root, _content.GetBackground(BattleRunState.PendingNode), Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
        Stretch(bg.rectTransform);
        var arf = bg.gameObject.AddComponent<AspectRatioFitter>();
        arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        arf.aspectRatio = 1536f / 864f;

        // 两名玩家各自的区域底板（让两名玩家在画面上一目了然，彼此清晰分开）
        CreateImage("玩家1区域", root, null, new Color(0.14f, 0.1f, 0.16f, 0.6f),
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(240f, 460f), new Vector2(320f, 440f), false);
        CreateImage("玩家2区域", root, null, new Color(0.1f, 0.14f, 0.18f, 0.6f),
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(560f, 460f), new Vector2(320f, 440f), false);

        // 两名玩家立绘（左侧并排，底部抬到手牌区上方，完整可见、不被遮挡）
        CreateImage("玩家1立绘", root, _content.GetCharacterArt(BattleCharacter.Tia), Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(240f, 470f), new Vector2(300f, 420f), true);
        CreateImage("玩家2立绘", root, _content.GetCharacterArt(BattleCharacter.YaYa), Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            new Vector2(560f, 470f), new Vector2(300f, 420f), true);

        // 怪物立绘（右侧）
        CreateImage("怪物立绘", root, enemyConfig.Art, Color.white,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-360f, 470f), new Vector2(460f, 540f), true);

        // 顶部：两名玩家血条 / 名字 / 能量 / 格挡（各自对应正下方的立绘）
        var p1Bar = CreateHpBar(root, "玩家1血条", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(240f, -60f), new Vector2(280f, 40f), out _p1HpFill, out _p1HpText);
        CreateLabel(p1Bar.rectTransform, "玩家1名", "玩家1 · 缇亚", new Vector2(0f, 30f), new Vector2(260f, 30f), 22f,
            new Color(1f, 0.88f, 0.55f));
        _p1EnergyText = CreateLabel(root, "玩家1能量", "", new Vector2(0f, 1f), new Vector2(240f, -115f), new Vector2(260f, 32f), 20f,
            new Color(0.95f, 0.9f, 0.75f));
        _p1BlockText = CreateLabel(root, "玩家1格挡", "", new Vector2(0f, 1f), new Vector2(240f, -145f), new Vector2(260f, 28f), 18f,
            new Color(0.75f, 0.88f, 1f));

        var p2Bar = CreateHpBar(root, "玩家2血条", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(560f, -60f), new Vector2(280f, 40f), out _p2HpFill, out _p2HpText);
        CreateLabel(p2Bar.rectTransform, "玩家2名", "玩家2 · 钥鸦", new Vector2(0f, 30f), new Vector2(260f, 30f), 22f,
            new Color(1f, 0.88f, 0.55f));
        _p2EnergyText = CreateLabel(root, "玩家2能量", "", new Vector2(0f, 1f), new Vector2(560f, -115f), new Vector2(260f, 32f), 20f,
            new Color(0.95f, 0.9f, 0.75f));
        _p2BlockText = CreateLabel(root, "玩家2格挡", "", new Vector2(0f, 1f), new Vector2(560f, -145f), new Vector2(260f, 28f), 18f,
            new Color(0.75f, 0.88f, 1f));

        // 顶部：怪物血条与名称、意图
        var enemyBar = CreateHpBar(root, "怪物血条", new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-360f, -60f), new Vector2(380f, 44f), out _enemyHpFill, out _enemyHpText);
        _enemyNameText = CreateLabel(enemyBar.rectTransform, "怪物名", enemyConfig.Name,
            new Vector2(0f, 32f), new Vector2(360f, 32f), 24f, new Color(1f, 0.55f, 0.45f));
        _intentText = CreateLabel(root, "怪物意图", "", new Vector2(1f, 1f), new Vector2(-360f, -150f), new Vector2(520f, 60f), 24f,
            new Color(1f, 0.78f, 0.4f));

        // 中间：回合文本 / 战斗日志（位于两名玩家与怪物之间的空隙，不遮挡任何立绘）
        _turnText = CreateLabel(root, "回合文本", "", new Vector2(0f, 1f), new Vector2(1020f, -60f), new Vector2(360f, 44f), 28f,
            new Color(0.95f, 0.9f, 0.75f));
        var logGo = new GameObject("战斗日志", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        logGo.transform.SetParent(root, false);
        var logRt = (RectTransform)logGo.transform;
        logRt.anchorMin = new Vector2(0f, 1f);
        logRt.anchorMax = new Vector2(0f, 1f);
        logRt.pivot = new Vector2(0f, 1f);
        logRt.anchoredPosition = new Vector2(760f, -190f);
        logRt.sizeDelta = new Vector2(540f, 340f);
        _logText = logGo.GetComponent<TextMeshProUGUI>();
        ApplyFont(_logText);
        _logText.fontSize = 20f;
        _logText.color = new Color(0.92f, 0.9f, 0.82f);
        _logText.alignment = TextAlignmentOptions.TopLeft;
        _logText.enableWordWrapping = true;
        _logText.raycastTarget = false;

        // 结束回合按钮
        var endTurn = CreateButton(root, "结束回合", "结束回合", new Vector2(1f, 0f),
            new Vector2(-140f, 300f), new Vector2(280f, 90f), new Color(0.55f, 0.34f, 0.14f, 1f));
        endTurn.onClick.AddListener(() => _session.EndTurn());

        // 两行手牌区：上行玩家2，下行玩家1（都在立绘下方，不遮挡两名玩家）
        _p2HandRoot = CreateHandContainer(root, "玩家2手牌", "玩家2 · 钥鸦 手牌", new Vector2(0f, 0f), 225f);
        _p1HandRoot = CreateHandContainer(root, "玩家1手牌", "玩家1 · 缇亚 手牌", new Vector2(0f, 0f), 5f);

        // 结果面板
        _resultPanel = CreateResultPanel(root);

        AppendLog("遭遇 " + enemyConfig.Name + "！缇亚与钥鸦联手出战。");
        RefreshAll();
    }

    private RectTransform CreateHandContainer(RectTransform root, string name, string label, Vector2 anchor, float bottomY)
    {
        var hand = CreateRect(name, root, anchor, anchor, new Vector2(960f, bottomY + 105f), new Vector2(1700f, 220f));
        var title = CreateLabel(hand, name + "标签", label, new Vector2(-700f, 95f), new Vector2(320f, 36f), 22f,
            new Color(1f, 0.88f, 0.55f));
        title.alignment = TextAlignmentOptions.MidlineLeft;
        return hand;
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

        RebuildHand(_p1HandRoot, _p1HandViews, 0, p1);
        RebuildHand(_p2HandRoot, _p2HandViews, 1, p2);
    }

    private void RebuildHand(RectTransform root, List<GameObject> cache, int playerIndex, CoopBattleSession.CoopPlayer player)
    {
        for (int i = cache.Count - 1; i >= 0; i--)
        {
            if (cache[i] != null) Destroy(cache[i]);
        }
        cache.Clear();
        if (root == null || player == null || player.IsDown) return;

        int count = player.Hand.Count;
        float spread = Mathf.Min(160f, 1500f / Mathf.Max(1, count));
        for (int i = 0; i < count; i++)
        {
            CardInstance card = player.Hand[i];
            float x = (i - (count - 1) * 0.5f) * spread;
            var go = CreateCard(root, card, x, playerIndex, _session.CanPlay(playerIndex, card));
            cache.Add(go);
        }
    }

    private GameObject CreateCard(RectTransform root, CardInstance card, float x, int playerIndex, bool playable)
    {
        var go = new GameObject("卡_" + card.Def.DisplayName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(root, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = new Vector2(CardWidth, CardHeight);

        var img = go.GetComponent<Image>();
        img.sprite = card.Def.Art;
        img.preserveAspect = true;
        img.color = playable ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.7f);

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => _session.PlayCard(playerIndex, card));

        var cost = CreateLabel(go.transform, "费用", card.Def.Cost.ToString(), new Vector2(-58f, 82f),
            new Vector2(34f, 34f), 22f, Color.white);
        cost.alignment = TextAlignmentOptions.Center;

        var name = CreateLabel(go.transform, "卡名", card.Def.DisplayName, new Vector2(0f, -84f),
            new Vector2(140f, 32f), 18f, new Color(1f, 0.94f, 0.8f));
        name.alignment = TextAlignmentOptions.Center;
        return go;
    }

    private void AppendLog(string message)
    {
        _logLines.Add(message);
        while (_logLines.Count > 10) _logLines.RemoveAt(0);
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
