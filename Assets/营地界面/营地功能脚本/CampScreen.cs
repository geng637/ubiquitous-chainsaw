using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 营地界面的交互：休息回血，以及从当前卡组选择卡牌进行强化。
/// 由 CampSceneBuilder 自动挂到 CampController 上并完成引用接线。
/// </summary>
public class CampScreen : MonoBehaviour
{
    [Header("休息")]
    public Button restButton;
    public GameObject restPanel;
    public Button restCloseButton;

    [Header("休息选项")]
    [Tooltip("选项框里的「回复30%血量」按钮")]
    public Button restHealButton;

    [Tooltip("休息回复的生命值百分比（按最大生命计算）")]
    public int healPercent = 30;

    [Header("锻造")]
    public Button forgeButton;
    public GameObject forgePanel;
    public Button forgeCloseButton;

    [Header("锻造选卡")]
    public BattleContent content;
    public Button forgeSourceButton;
    public Image forgeSourceImage;
    public Image forgeUpgradedImage;
    public Button forgeUpgradeButton;
    public GameObject deckPanel;
    public Button deckCloseButton;
    public RectTransform deckCardRoot;

    private int _selectedCardIndex = -1;
    private readonly List<GameObject> _deckCardViews = new List<GameObject>();
    private static readonly Color EmptySlotColor = new Color(0.13f, 0.08f, 0.05f, 0.80f);

    private void Awake()
    {
        // 休息/锻造的使用记录由 BattleRunState 保留：重进同一个营地不能再用，
        // 进入新的营地时由 MapBattleBridge 统一重置。

        if (restPanel != null) restPanel.SetActive(false);
        if (forgePanel != null) forgePanel.SetActive(false);
        if (deckPanel != null) deckPanel.SetActive(false);
        if (restButton != null) restButton.onClick.AddListener(OpenRestPanel);
        if (restCloseButton != null) restCloseButton.onClick.AddListener(CloseRestPanel);
        if (restHealButton != null) restHealButton.onClick.AddListener(RestHeal);
        if (forgeButton != null) forgeButton.onClick.AddListener(OpenForgePanel);
        if (forgeCloseButton != null) forgeCloseButton.onClick.AddListener(CloseForgePanel);
        if (forgeSourceButton != null) forgeSourceButton.onClick.AddListener(OpenDeckPanel);
        if (forgeUpgradeButton != null) forgeUpgradeButton.onClick.AddListener(UpgradeSelectedCard);
        if (deckCloseButton != null) deckCloseButton.onClick.AddListener(CloseDeckPanel);
        ClearForgeSelection();
        RefreshActionButtons();
    }

    /// <summary>休息与锻造二选一：任一使用后，两个入口都变暗且不可点击。</summary>
    private void RefreshActionButtons()
    {
        bool used = BattleRunState.RestUsedThisVisit || BattleRunState.ForgeUsedThisVisit;
        if (restButton != null) restButton.interactable = !used;
        if (forgeButton != null) forgeButton.interactable = !used;
    }

    /// <summary>打开休息选项框。</summary>
    public void OpenRestPanel()
    {
        if (BattleRunState.RestUsedThisVisit || BattleRunState.ForgeUsedThisVisit) return;
        if (restPanel != null) restPanel.SetActive(true);
    }

    /// <summary>关闭休息选项框。</summary>
    public void CloseRestPanel()
    {
        if (restPanel != null) restPanel.SetActive(false);
    }

    /// <summary>打开锻造选项框。</summary>
    public void OpenForgePanel()
    {
        if (BattleRunState.RestUsedThisVisit) return; // 已休息，不能再锻造
        EnsureDeck();
        if (deckPanel != null) deckPanel.SetActive(false);
        if (forgePanel != null) forgePanel.SetActive(true);

        if (BattleRunState.ForgeUsedThisVisit)
        {
            // 本次营地已强化：停留在当前卡牌界面，禁止再选卡或强化
            if (forgeSourceButton != null) forgeSourceButton.interactable = false;
            if (forgeUpgradeButton != null) forgeUpgradeButton.interactable = false;
        }
        else
        {
            if (forgeSourceButton != null) forgeSourceButton.interactable = true;
            ClearForgeSelection();
        }
    }

    /// <summary>关闭锻造选项框。</summary>
    public void CloseForgePanel()
    {
        if (deckPanel != null) deckPanel.SetActive(false);
        if (forgePanel != null) forgePanel.SetActive(false);
    }

    /// <summary>点击左侧卡位，展示当前实际拥有的卡组。</summary>
    public void OpenDeckPanel()
    {
        // 本次已强化：点击卡牌无反应
        if (BattleRunState.ForgeUsedThisVisit) return;

        EnsureDeck();
        RebuildDeckCards();
        if (deckPanel != null)
        {
            deckPanel.SetActive(true);
            deckPanel.transform.SetAsLastSibling();
        }
    }

    public void CloseDeckPanel()
    {
        if (deckPanel != null) deckPanel.SetActive(false);
    }

    /// <summary>选择一张牌：左侧显示原卡，右侧显示半透明的强化预览。</summary>
    public void SelectDeckCard(int index)
    {
        if (BattleRunState.ForgeUsedThisVisit) return;
        if (index < 0 || index >= BattleRunState.Deck.Count) return;

        CardDefinition card = BattleRunState.Deck[index];
        // 已强化的卡牌不可再次选择
        if (card.IsUpgraded) return;

        _selectedCardIndex = index;
        Sprite sourceArt = card.BaseArt != null ? card.BaseArt : card.Art;
        Sprite upgradedArt = GetUpgradedArt(card.Id);

        SetCardImage(forgeSourceImage, sourceArt, 1f);
        SetCardImage(forgeUpgradedImage, upgradedArt, 0.45f);
        if (forgeUpgradeButton != null)
        {
            forgeUpgradeButton.interactable = upgradedArt != null;
        }

        CloseDeckPanel();
    }

    /// <summary>确认强化：右侧恢复不透明，并替换整局卡组中选中的那一张牌。</summary>
    public void UpgradeSelectedCard()
    {
        if (_selectedCardIndex < 0 || _selectedCardIndex >= BattleRunState.Deck.Count) return;

        CardDefinition card = BattleRunState.Deck[_selectedCardIndex];
        if (card.IsUpgraded) return;

        Sprite upgradedArt = GetUpgradedArt(card.Id);
        if (upgradedArt == null) return;

        BattleRunState.Deck[_selectedCardIndex] = CardDatabase.CreateUpgraded(card, upgradedArt);
        BattleRunState.ForgeUsedThisVisit = true;
        SetCardImage(forgeUpgradedImage, upgradedArt, 1f);
        // 本次强化完成：停留在当前卡牌界面，禁用选卡与再次强化，只能关闭
        if (forgeSourceButton != null) forgeSourceButton.interactable = false;
        if (forgeUpgradeButton != null) forgeUpgradeButton.interactable = false;
        // 锻造已使用：休息按钮变暗且不可点击
        RefreshActionButtons();
        SaveSystem.AutoSave();
    }

    /// <summary>休息：按最大生命的 30% 回复血量，然后关闭选项框。</summary>
    public void RestHeal()
    {
        BattleRunState.EnsureRun();

        int percent = Mathf.Clamp(healPercent, 0, 100);
        int amount = Mathf.CeilToInt(BattleRunState.MaxHp * percent / 100f);
        BattleRunState.Hp = Mathf.Clamp(BattleRunState.Hp + amount, 0, BattleRunState.MaxHp);

        // 休息已使用：锻造按钮变暗且不可点击
        BattleRunState.RestUsedThisVisit = true;
        RefreshActionButtons();

        CloseRestPanel();
        SaveSystem.AutoSave();
    }

    private void EnsureDeck()
    {
        if (content == null)
        {
            Debug.LogError("[CampScreen] 未配置卡牌素材，无法打开卡组。");
            return;
        }
        BattleRunState.EnsureDeck(
            content.GetCards(BattleRunState.Character),
            content.GetUpgradedCards(BattleRunState.Character));
    }

    private void RebuildDeckCards()
    {
        ClearDeckCards();
        if (deckCardRoot == null) return;

        for (int i = 0; i < BattleRunState.Deck.Count; i++)
        {
            int index = i;
            CardDefinition card = BattleRunState.Deck[i];
            var cardGo = new GameObject("卡组卡牌_" + (i + 1),
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(deckCardRoot, false);

            var image = cardGo.GetComponent<Image>();
            image.sprite = card.Art;
            image.color = card.Art != null ? Color.white : new Color(0.3f, 0.3f, 0.3f, 0.9f);
            image.preserveAspect = true;
            image.raycastTarget = true;

            var button = cardGo.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            if (card.IsUpgraded)
            {
                // 已强化的卡牌：半透明显示，点击不返回强化界面
                image.color = new Color(1f, 1f, 1f, 0.45f);
                button.interactable = false;
            }
            else
            {
                image.color = Color.white;
                button.onClick.AddListener(() => SelectDeckCard(index));
            }
            _deckCardViews.Add(cardGo);
        }
    }

    private void ClearDeckCards()
    {
        for (int i = 0; i < _deckCardViews.Count; i++)
        {
            if (_deckCardViews[i] == null) continue;
            _deckCardViews[i].SetActive(false);
            Destroy(_deckCardViews[i]);
        }
        _deckCardViews.Clear();
    }

    private Sprite GetUpgradedArt(string cardId)
    {
        if (content == null) return null;
        int index = CardDatabase.GetCardIndex(cardId);
        Sprite[] upgradedCards = content.GetUpgradedCards(BattleRunState.Character);
        if (upgradedCards == null || index < 0 || index >= upgradedCards.Length) return null;
        return upgradedCards[index];
    }

    private void ClearForgeSelection()
    {
        _selectedCardIndex = -1;
        SetCardImage(forgeSourceImage, null, 1f);
        SetCardImage(forgeUpgradedImage, null, 1f);
        if (forgeUpgradeButton != null) forgeUpgradeButton.interactable = false;
    }

    private static void SetCardImage(Image image, Sprite sprite, float alpha)
    {
        if (image == null) return;
        image.sprite = sprite;
        image.preserveAspect = true;
        image.color = sprite == null ? EmptySlotColor : new Color(1f, 1f, 1f, alpha);
    }
}
