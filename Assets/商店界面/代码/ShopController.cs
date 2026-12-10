using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class ShopController : MonoBehaviour
{
    public ShopItemView ShopItemPrefab;
    public Transform ItemContainer;

    [Header("卡牌目录：包含 tia_ / yaya_ 全部卡牌，isBasic 的牌只进牌组展示、不进商店")]
    public List<ShopItemData> shopItemList;

    [Header("按钮与显示")]
    public Button confirmBtn;
    public Sprite deckCardIcon;
    public TextMeshProUGUI coinText;
    public Sprite coinIconSprite;
    public TextMeshProUGUI tipText;

    private const string DeckCardId = "__deck__";
    private const int ShopCardCount = 4;

    private ShopItemData _selectedShopItem;
    private ShopItemView _selectedView;
    private string _selectedDeckCardId;

    private Button _destroyBtn;
    private GameObject _deckOverlay;
    private TextMeshProUGUI _destroyLeftText;

    private readonly Dictionary<ShopItemData, ShopItemView> _views = new Dictionary<ShopItemData, ShopItemView>();
    private TMP_FontAsset _font;

    void Start()
    {
        BattleRunState.EnsureRun();
        EnsureDeck();
        BuildHud();
        LayoutButtons();

        if (ShopItemPrefab != null && ItemContainer != null)
        {
            RefreshShopItems();

            if (confirmBtn != null)
            {
                confirmBtn.onClick.RemoveListener(OnBuy);
                confirmBtn.onClick.AddListener(OnBuy);
            }
            if (_destroyBtn != null)
            {
                _destroyBtn.onClick.RemoveListener(OnDestroySelected);
                _destroyBtn.onClick.AddListener(OnDestroySelected);
            }

            ShowTip("点击卡牌查看，再点击购买");
        }

        UpdateButtons();
        RefreshCoins();
        RefreshDestroyLeft();
    }

    /// <summary>从地图直接进商店时牌组还没建立，用商店卡牌的图标先补出整副起始卡组。</summary>
    void EnsureDeck()
    {
        if (BattleRunState.Deck.Count > 0) return;
        if (shopItemList == null) return;

        List<CardDefinition> all = CardDatabase.BuildAllCards(BattleRunState.Character, null);
        Sprite[] arts = new Sprite[all.Count];
        for (int i = 0; i < all.Count; i++)
        {
            ShopItemData item = shopItemList.Find(s => s != null && s.itemId == all[i].Id);
            arts[i] = item != null ? item.icon : null;
        }

        BattleRunState.EnsureDeck(arts);
    }

    void RefreshShopItems()
    {
        for (int i = ItemContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(ItemContainer.GetChild(i).gameObject);
        }

        _views.Clear();

        // 排除每个角色的 4 张基本牌，只从剩余 5 张里随机取 4 张
        string prefix = BattleRunState.Character == BattleCharacter.Tia ? "tia_" : "yaya_";
        List<ShopItemData> pool = shopItemList.FindAll(item =>
            item != null && !item.isBasic && !string.IsNullOrEmpty(item.itemId) && item.itemId.StartsWith(prefix));

        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            ShopItemData temp = pool[i];
            pool[i] = pool[j];
            pool[j] = temp;
        }

        int count = Mathf.Min(ShopCardCount, pool.Count);
        for (int i = 0; i < count; i++)
        {
            ShopItemView item = Instantiate(ShopItemPrefab, ItemContainer);
            item.Initialize(pool[i], OnSelectItem);
            _views[pool[i]] = item;
        }

        // 第五张：查看牌组
        ShopItemData deckEntry = new ShopItemData
        {
            itemId = DeckCardId,
            itemName = "查看牌组",
            subtitle = "查看牌组",
            price = 0,
            icon = deckCardIcon
        };
        ShopItemView deckView = Instantiate(ShopItemPrefab, ItemContainer);
        deckView.Initialize(deckEntry, OnSelectItem);
        _views[deckEntry] = deckView;
    }

    void OnSelectItem(ShopItemData data)
    {
        if (data == null) return;

        // 第五张：打开牌组，不参与购买
        if (data.itemId == DeckCardId)
        {
            if (_selectedView != null) _selectedView.SetSelected(false);
            _selectedView = null;
            _views.TryGetValue(data, out _selectedView);
            if (_selectedView != null) _selectedView.SetSelected(true);

            _selectedShopItem = null;
            _selectedDeckCardId = null;
            UpdateButtons();
            OpenDeckOverlay();
            return;
        }

        _selectedDeckCardId = null;

        if (_selectedView != null) _selectedView.SetSelected(false);
        _selectedShopItem = data;
        _selectedView = null;
        _views.TryGetValue(data, out _selectedView);
        if (_selectedView != null) _selectedView.SetSelected(true);

        UpdateButtons();

        if (data.isLocked)
            ShowTip("这张卡已经买过了");
        else if (BattleRunState.Coins < data.price)
            ShowTip("金币不足，还差 " + (data.price - BattleRunState.Coins));
        else
            ShowTip(data.itemName + " · " + data.price + " 金币");
    }

    void OnBuy()
    {
        // 选择了牌组里的卡（含第五张“查看牌组”）时，购买按钮无反应
        if (!string.IsNullOrEmpty(_selectedDeckCardId)) return;

        if (_selectedShopItem == null)
        {
            ShowTip("请先点击选择一张卡牌");
            return;
        }
        if (_selectedShopItem.isLocked)
        {
            ShowTip("这张卡已经买过了");
            return;
        }
        if (BattleRunState.Coins < _selectedShopItem.price)
        {
            ShowTip("金币不足，还差 " + (_selectedShopItem.price - BattleRunState.Coins));
            return;
        }

        BattleRunState.Coins -= _selectedShopItem.price;

        // 用完整卡牌定义入组，只填名字会导致费用为 0、并且打出没有效果
        CardDefinition bought = CardDatabase.BuildAllCards(BattleRunState.Character, null)
            .Find(c => c != null && c.Id == _selectedShopItem.itemId);
        if (bought != null)
        {
            bought.Art = _selectedShopItem.icon;
            BattleRunState.Deck.Add(bought);
        }
        else
        {
            BattleRunState.Deck.Add(new CardDefinition
            {
                Id = _selectedShopItem.itemId,
                DisplayName = _selectedShopItem.itemName,
                Art = _selectedShopItem.icon
            });
        }
        string boughtName = _selectedShopItem.itemName;

        if (_selectedView != null) _selectedView.MarkSold();
        _selectedShopItem = null;
        _selectedView = null;

        UpdateButtons();
        RefreshCoins();
        ShowTip("购买成功：" + boughtName + "，已加入牌组");
    }

    void OnDestroySelected()
    {
        // 还没选卡时先弹出角色当前牌组，保证点击销毁一定能看到卡组
        if (string.IsNullOrEmpty(_selectedDeckCardId))
        {
            OpenDeckOverlay();

            if (BattleRunState.DestroyUsedCount >= DestroyPrice.Length)
            {
                ShowTip("本局销毁次数已用完，只能查看牌组");
            }
            else
            {
                int nextCost = DestroyPrice[BattleRunState.DestroyUsedCount];
                ShowTip(BattleRunState.Coins >= nextCost
                    ? "点击一张卡牌作为销毁目标（消耗 " + nextCost + " 金币）"
                    : "金币不足，销毁需要 " + nextCost + " 金币");
            }
            return;
        }

        if (BattleRunState.DestroyUsedCount >= DestroyPrice.Length)
        {
            ShowTip("本局销毁次数已用完（最多 " + DestroyPrice.Length + " 次）");
            _selectedDeckCardId = null;
            UpdateButtons();
            return;
        }

        int cost = DestroyPrice[BattleRunState.DestroyUsedCount];
        if (BattleRunState.Coins < cost)
        {
            ShowTip("金币不足，销毁需要 " + cost + " 金币");
            return;
        }

        string cardName = GetCardName(_selectedDeckCardId);
        int deckIndex = BattleRunState.Deck.FindIndex(c => c != null && c.Id == _selectedDeckCardId);
        if (deckIndex >= 0)
        {
            BattleRunState.Deck.RemoveAt(deckIndex);
            BattleRunState.Coins -= cost;
            BattleRunState.DestroyUsedCount++;
            RefreshCoins();
            RefreshDestroyLeft();

            int left = DestroyPrice.Length - BattleRunState.DestroyUsedCount;
            ShowTip("已销毁：" + cardName + "（-" + cost + " 金币，剩余 " + left + " 次）");
        }
        else
            ShowTip("牌组中没有这张牌");

        _selectedDeckCardId = null;
        UpdateButtons();
    }

    /// <summary>第 1/2/3 次销毁的价格，超过次数后不再允许销毁。</summary>
    private static readonly int[] DestroyPrice = { 50, 75, 100 };

    void UpdateButtons()
    {
        if (confirmBtn != null)
            confirmBtn.interactable = _selectedShopItem != null && !_selectedShopItem.isLocked;

        // 销毁按钮只要还有销毁次数就可以点，点击后弹出当前牌组挑一张
        if (_destroyBtn != null)
            _destroyBtn.interactable = BattleRunState.DestroyUsedCount < DestroyPrice.Length;
    }

    void RefreshCoins()
    {
        if (coinText != null) coinText.text = "金币 " + BattleRunState.Coins;
    }

    /// <summary>HUD 上明确提示本局还剩几次销毁机会（读档后按恢复值显示）。</summary>
    void RefreshDestroyLeft()
    {
        int left = DestroyPrice.Length - BattleRunState.DestroyUsedCount;
        if (left < 0) left = 0;
        if (_destroyLeftText == null) return;
        _destroyLeftText.text = "剩余销毁次数：" + left + " 次";
        _destroyLeftText.color = left > 0
            ? new Color(1f, 0.72f, 0.55f)
            : new Color(0.65f, 0.65f, 0.65f);
    }

    void ShowTip(string message)
    {
        if (tipText != null) tipText.text = message;
    }

    // 牌组悬浮层：与商店同款木质选项框，卡牌放大，数量多时可上下滑动
    void OpenDeckOverlay()
    {
        CloseDeckOverlay();

        _deckOverlay = new GameObject("DeckOverlay", typeof(RectTransform), typeof(Image));
        RectTransform overlayRt = _deckOverlay.GetComponent<RectTransform>();
        // 挂在 Canvas 上并放到最前，盖住商店的关闭按钮
        overlayRt.SetParent(transform.parent, false);
        overlayRt.SetAsLastSibling();
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero;
        overlayRt.offsetMax = Vector2.zero;

        Image block = _deckOverlay.GetComponent<Image>();
        block.color = new Color(0f, 0f, 0f, 0.86f);
        block.raycastTarget = true;

        SetShopCloseButtonVisible(false);

        // 选项框：复用商店面板的木质底板
        GameObject panel = new GameObject("DeckPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(_deckOverlay.transform, false);
        panel.layer = _deckOverlay.layer;
        RectTransform panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.anchoredPosition = Vector2.zero;
        panelRt.sizeDelta = new Vector2(1560f, 880f);

        Image panelImage = panel.GetComponent<Image>();
        Image boardImage = GetComponent<Image>();
        if (boardImage != null)
        {
            panelImage.sprite = boardImage.sprite;
            panelImage.type = boardImage.type;
        }
        panelImage.color = Color.white;

        int destroyLeft = Mathf.Max(0, DestroyPrice.Length - BattleRunState.DestroyUsedCount);
        CreateText(panel.transform, "DeckTitle", "当前牌组（" + BattleRunState.Deck.Count + " 张）　剩余销毁 " + destroyLeft + " 次",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -100f), new Vector2(900f, 70f), 40f,
            new Color(1f, 0.93f, 0.78f), TextAlignmentOptions.Center, FontStyles.Bold);

        // 关闭按钮放在选项框右上角，样式和商店一致
        Button closeBtn = CreateButton(panel.transform, "DeckCloseBtn", "关闭",
            Vector2.zero, new Vector2(130f, 60f), new Color(0.72f, 0.25f, 0.2f, 1f));
        RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
        closeRt.anchorMin = new Vector2(1f, 1f);
        closeRt.anchorMax = new Vector2(1f, 1f);
        closeRt.pivot = new Vector2(1f, 1f);
        closeRt.anchoredPosition = new Vector2(-120f, -100f);
        closeRt.sizeDelta = new Vector2(130f, 60f);
        closeBtn.onClick.AddListener(CloseDeckOverlayAndReset);

        // 可上下滑动的卡牌区
        GameObject scrollGo = new GameObject("DeckScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        scrollGo.transform.SetParent(panel.transform, false);
        scrollGo.layer = panel.layer;
        RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.pivot = new Vector2(0.5f, 0.5f);
        scrollRt.offsetMin = new Vector2(80f, 60f);
        scrollRt.offsetMax = new Vector2(-80f, -190f);

        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(scrollGo.transform, false);
        viewport.layer = panel.layer;
        RectTransform viewportRt = viewport.GetComponent<RectTransform>();
        viewportRt.anchorMin = Vector2.zero;
        viewportRt.anchorMax = Vector2.one;
        viewportRt.pivot = new Vector2(0.5f, 0.5f);
        viewportRt.offsetMin = Vector2.zero;
        viewportRt.offsetMax = Vector2.zero;

        GameObject gridGo = new GameObject("DeckGrid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        gridGo.transform.SetParent(viewport.transform, false);
        gridGo.layer = panel.layer;
        RectTransform gridRt = gridGo.GetComponent<RectTransform>();
        gridRt.anchorMin = new Vector2(0f, 1f);
        gridRt.anchorMax = new Vector2(1f, 1f);
        gridRt.pivot = new Vector2(0.5f, 1f);
        gridRt.anchoredPosition = Vector2.zero;
        gridRt.sizeDelta = Vector2.zero;

        GridLayoutGroup grid = gridGo.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(200f, 274f);
        grid.spacing = new Vector2(18f, 18f);
        grid.padding = new RectOffset(10, 10, 10, 10);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 6;
        grid.childAlignment = TextAnchor.UpperCenter;

        ContentSizeFitter fitter = gridGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // scrollGo 自身的半透明底图只用于接收空白处的滚轮/拖拽
        Image scrollHit = scrollGo.GetComponent<Image>();
        scrollHit.color = new Color(1f, 1f, 1f, 0f);
        scrollHit.raycastTarget = true;

        ScrollRect scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.content = gridRt;
        scroll.viewport = viewportRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;

        for (int i = 0; i < BattleRunState.Deck.Count; i++)
        {
            CardDefinition card = BattleRunState.Deck[i];
            if (card == null) continue;
            string cardId = card.Id;
            ShopItemData data = shopItemList.Find(item => item != null && item.itemId == cardId);
            CreateDeckCard(gridGo.transform, cardId, data);
        }
    }

    void CreateDeckCard(Transform parent, string cardId, ShopItemData data)
    {
        GameObject go = new GameObject("DeckCard_" + cardId, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        if (data != null && data.icon != null)
        {
            image.sprite = data.icon;
            image.preserveAspect = true;
            image.color = Color.white;
        }
        else
        {
            image.color = new Color(0.3f, 0.3f, 0.3f, 0.9f);
        }

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        string id = cardId;
        button.onClick.AddListener(() => OnDeckCardClicked(id));
    }

    void OnDeckCardClicked(string cardId)
    {
        CloseDeckOverlay();

        // 第五张「查看牌组」保持选中状态，销毁按钮才能继续响应
        _selectedShopItem = null;
        _selectedDeckCardId = cardId;

        ShowTip("已选择 " + GetCardName(cardId) + "，点击销毁可从牌组移除");
        UpdateButtons();
    }

    void CloseDeckOverlay()
    {
        SetShopCloseButtonVisible(true);

        if (_deckOverlay != null)
        {
            Destroy(_deckOverlay);
            _deckOverlay = null;
        }
    }

    /// <summary>牌组弹层打开时隐藏商店自己的关闭按钮，避免两个关闭按钮同时出现。</summary>
    void SetShopCloseButtonVisible(bool visible)
    {
        if (_deckOverlay == null) return;

        Transform root = transform.parent;
        if (root == null) return;

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null) continue;

            int count = button.onClick.GetPersistentEventCount();
            for (int j = 0; j < count; j++)
            {
                if (button.onClick.GetPersistentMethodName(j) == "CloseShop")
                {
                    button.gameObject.SetActive(visible);
                    return;
                }
            }
        }
    }

    void CloseDeckOverlayAndReset()
    {
        CloseDeckOverlay();
        if (_selectedView != null)
        {
            _selectedView.SetSelected(false);
            _selectedView = null;
        }
        UpdateButtons();
    }

    string GetCardName(string cardId)
    {
        ShopItemData data = shopItemList.Find(item => item != null && item.itemId == cardId);
        return data != null ? data.itemName : cardId;
    }

    private Image _coinIcon;

    Image CreateCoinIcon(Transform parent)
    {
        var go = new GameObject("CoinIcon", typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;

        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(160f, -115f);
        rt.sizeDelta = new Vector2(48f, 48f);

        var image = go.GetComponent<Image>();
        image.sprite = coinIconSprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    void BuildHud()
    {
        if (confirmBtn != null)
        {
            TextMeshProUGUI buttonText = confirmBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (buttonText != null) _font = buttonText.font;
        }
        if (_font == null)
        {
            TextMeshProUGUI anyText = GetComponentInChildren<TextMeshProUGUI>();
            if (anyText != null) _font = anyText.font;
        }

        CreateText(transform, "TitleText", "神秘商店",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -20f), new Vector2(900f, 84f), 50f,
            new Color(1f, 0.93f, 0.78f), TextAlignmentOptions.Center, FontStyles.Bold);

        if (coinText == null)
        {
            coinText = CreateText(transform, "CoinText", "",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(192f, -89f), new Vector2(260f, 50f), 32f,
                new Color(1f, 0.86f, 0.45f), TextAlignmentOptions.Left, FontStyles.Bold);
        }

        if (_coinIcon == null) _coinIcon = CreateCoinIcon(transform);

        // 剩余销毁次数提示：放在金币下方，随销毁实时刷新
        if (_destroyLeftText == null)
        {
            _destroyLeftText = CreateText(transform, "DestroyLeftText", "",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(160f, -150f), new Vector2(340f, 44f), 28f,
                new Color(1f, 0.72f, 0.55f), TextAlignmentOptions.Left, FontStyles.Bold);
        }

        if (tipText == null)
        {
            tipText = CreateText(transform, "TipText", "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 210f), new Vector2(900f, 50f), 27f,
                new Color(1f, 0.9f, 0.62f), TextAlignmentOptions.Center, FontStyles.Normal);
        }

        if (_destroyBtn == null)
        {
            _destroyBtn = CreateButton(transform, "DestroyBtn", "销毁",
                new Vector2(-150f, 120f), new Vector2(240f, 72f), new Color(0.62f, 0.22f, 0.18f, 1f));
        }
    }

    void LayoutButtons()
    {
        if (confirmBtn != null)
        {
            RectTransform rt = confirmBtn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(150f, 120f);
            rt.sizeDelta = new Vector2(240f, 72f);
        }

        // 关闭按钮从右上角移到底部和「销毁」「购买」排成一排
        Button closeBtn = FindCloseShopButton();
        if (closeBtn != null)
        {
            // 和另外两个按钮挂在同一个父物体上，保证同一行的位置完全对齐
            closeBtn.transform.SetParent(transform, false);

            RectTransform rt = closeBtn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(450f, 120f);
            rt.sizeDelta = new Vector2(240f, 72f);

            TextMeshProUGUI label = closeBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.fontSize = 32f;
        }
    }

    /// <summary>找到场景里绑定 CloseShop 的按钮（离开商店）。</summary>
    Button FindCloseShopButton()
    {
        Transform root = transform.parent;
        if (root == null) return null;

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null) continue;

            int count = button.onClick.GetPersistentEventCount();
            for (int j = 0; j < count; j++)
            {
                if (button.onClick.GetPersistentMethodName(j) == "CloseShop") return button;
            }
        }
        return null;
    }

    TextMeshProUGUI CreateText(Transform parent, string name, string content,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size,
        float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (_font != null) text.font = _font;
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
        return text;
    }

    Button CreateButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, Color background)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        if (confirmBtn != null)
        {
            Image source = confirmBtn.GetComponent<Image>();
            if (source != null)
            {
                image.sprite = source.sprite;
                image.type = source.type;
            }
        }
        image.color = background;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        TextMeshProUGUI text = CreateText(go.transform, name + "Label", label,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            32f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        text.raycastTarget = false;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        return button;
    }

    // 给关闭按钮 OnClick 拖拽调用，public 无参
    public void CloseShop()
    {
        // 离开商店回到地图：本节点视为已经通过，地图解锁下一个节点
        if (BattleRunState.CurrentNodeId >= 0) BattleRunState.NodeCleared = true;
        SceneManager.LoadScene("MapScreen");
    }
}
