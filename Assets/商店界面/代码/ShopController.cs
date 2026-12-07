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
    public TextMeshProUGUI tipText;

    private const string DeckCardId = "__deck__";
    private const int ShopCardCount = 4;

    private ShopItemData _selectedShopItem;
    private ShopItemView _selectedView;
    private string _selectedDeckCardId;

    private Button _destroyBtn;
    private GameObject _deckOverlay;

    private readonly Dictionary<ShopItemData, ShopItemView> _views = new Dictionary<ShopItemData, ShopItemView>();
    private TMP_FontAsset _font;

    void Start()
    {
        BattleRunState.EnsureRun();
        BattleRunState.EnsureDeck(BuildCardArts());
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

        CardDefinition purchased = FindCardDefinition(_selectedShopItem.itemId);
        if (purchased == null)
        {
            ShowTip("这张卡暂时无法加入牌组");
            return;
        }

        BattleRunState.Coins -= _selectedShopItem.price;
        BattleRunState.Deck.Add(purchased);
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
        if (string.IsNullOrEmpty(_selectedDeckCardId)) return;

        string cardName = GetCardName(_selectedDeckCardId);
        int deckIndex = BattleRunState.Deck.FindIndex(card => card != null && card.Id == _selectedDeckCardId);
        if (deckIndex >= 0)
        {
            BattleRunState.Deck.RemoveAt(deckIndex);
            ShowTip("已销毁：" + cardName);
        }
        else
        {
            ShowTip("牌组中没有这张牌");
        }

        _selectedDeckCardId = null;
        UpdateButtons();
    }

    void UpdateButtons()
    {
        if (confirmBtn != null)
            confirmBtn.interactable = _selectedShopItem != null && !_selectedShopItem.isLocked;

        if (_destroyBtn != null)
            _destroyBtn.interactable = !string.IsNullOrEmpty(_selectedDeckCardId);
    }

    void RefreshCoins()
    {
        if (coinText != null) coinText.text = "金币 " + BattleRunState.Coins;
    }

    void ShowTip(string message)
    {
        if (tipText != null) tipText.text = message;
    }

    // 牌组悬浮层最多展示 6 列，每行 6 张
    void OpenDeckOverlay()
    {
        CloseDeckOverlay();

        _deckOverlay = new GameObject("DeckOverlay", typeof(RectTransform), typeof(Image));
        RectTransform overlayRt = _deckOverlay.GetComponent<RectTransform>();
        overlayRt.SetParent(transform, false);
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero;
        overlayRt.offsetMax = Vector2.zero;

        Image block = _deckOverlay.GetComponent<Image>();
        block.color = new Color(0f, 0f, 0f, 0.86f);
        block.raycastTarget = true;

        CreateText(_deckOverlay.transform, "DeckTitle", "当前牌组（" + BattleRunState.Deck.Count + " 张）",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -30f), new Vector2(900f, 70f), 40f,
            new Color(1f, 0.93f, 0.78f), TextAlignmentOptions.Center, FontStyles.Bold);

        Button backBtn = CreateButton(_deckOverlay.transform, "DeckBackBtn", "返回",
            new Vector2(0f, 40f), new Vector2(200f, 64f), new Color(0.62f, 0.22f, 0.18f, 1f));
        backBtn.onClick.AddListener(CloseDeckOverlayAndReset);

        GameObject gridGo = new GameObject("DeckGrid", typeof(RectTransform));
        gridGo.transform.SetParent(_deckOverlay.transform, false);
        RectTransform gridRt = gridGo.GetComponent<RectTransform>();
        gridRt.anchorMin = new Vector2(0.5f, 0.5f);
        gridRt.anchorMax = new Vector2(0.5f, 0.5f);
        gridRt.pivot = new Vector2(0.5f, 0.5f);
        gridRt.anchoredPosition = new Vector2(0f, -10f);
        gridRt.sizeDelta = new Vector2(860f, 760f);

        GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(130f, 176f);
        grid.spacing = new Vector2(12f, 12f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 6;
        grid.childAlignment = TextAnchor.MiddleCenter;

        for (int i = 0; i < BattleRunState.Deck.Count; i++)
        {
            CreateDeckCard(gridGo.transform, BattleRunState.Deck[i]);
        }
    }

    void CreateDeckCard(Transform parent, CardDefinition card)
    {
        if (card == null) return;

        string cardId = card.Id;
        GameObject go = new GameObject("DeckCard_" + cardId, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        Sprite art = card.Art;
        if (art == null)
        {
            ShopItemData catalog = shopItemList.Find(item => item != null && item.itemId == cardId);
            if (catalog != null) art = catalog.icon;
        }
        if (art != null)
        {
            image.sprite = art;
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

        if (_selectedView != null) _selectedView.SetSelected(false);
        _selectedView = null;
        _selectedShopItem = null;
        _selectedDeckCardId = cardId;

        ShowTip("已选择 " + GetCardName(cardId) + "，点击销毁可从牌组移除");
        UpdateButtons();
    }

    void CloseDeckOverlay()
    {
        if (_deckOverlay != null)
        {
            Destroy(_deckOverlay);
            _deckOverlay = null;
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

    /// <summary>按 CardDatabase 的固定顺序，从商店目录拼出当前角色 9 张卡的卡面。</summary>
    Sprite[] BuildCardArts()
    {
        Sprite[] arts = new Sprite[9];
        string prefix = BattleRunState.Character == BattleCharacter.Tia ? "tia_" : "yaya_";
        for (int i = 0; i < shopItemList.Count; i++)
        {
            ShopItemData item = shopItemList[i];
            if (item == null || item.icon == null) continue;
            if (string.IsNullOrEmpty(item.itemId) || !item.itemId.StartsWith(prefix)) continue;

            int index = CardDatabase.GetCardIndex(item.itemId);
            if (index >= 0 && index < arts.Length && arts[index] == null) arts[index] = item.icon;
        }
        return arts;
    }

    /// <summary>从卡牌数据库里取一张完整的卡牌定义（含效果），用于购买后加入牌组。</summary>
    CardDefinition FindCardDefinition(string cardId)
    {
        List<CardDefinition> definitions = CardDatabase.BuildDeck(BattleRunState.Character, BuildCardArts());
        for (int i = 0; i < definitions.Count; i++)
        {
            if (definitions[i] != null && definitions[i].Id == cardId) return definitions[i];
        }
        return null;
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
                new Vector2(40f, -30f), new Vector2(320f, 52f), 30f,
                new Color(1f, 0.86f, 0.45f), TextAlignmentOptions.Left, FontStyles.Normal);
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
        SceneManager.LoadScene("MapScreen");
    }
}
