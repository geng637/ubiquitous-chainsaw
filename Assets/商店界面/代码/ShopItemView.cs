using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ShopItemView : MonoBehaviour
{
    public Image IconImage;
    public TextMeshProUGUI NameText;
    public TextMeshProUGUI PriceText;
    public Image LockImage;
    public Button ItemButton;

    private ShopItemData _data;
    private Action<ShopItemData> _onClickItem;
    private CanvasGroup _canvasGroup;
    private Image _background;
    private Color _normalColor = Color.white;
    private bool _sold;

    private const float DimAlpha = 0.45f;
    private const float BrightAlpha = 1f;
    private const float SoldAlpha = 0.2f;

    void Awake()
    {
        _background = GetComponent<Image>();
        if (_background != null) _normalColor = _background.color;

        if (ItemButton == null) ItemButton = GetComponent<Button>();
        if (ItemButton == null) ItemButton = gameObject.AddComponent<Button>();
        ItemButton.transition = Selectable.Transition.None;
        ItemButton.targetGraphic = _background;

        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    public void Initialize(ShopItemData data, Action<ShopItemData> onClickItem)
    {
        _data = data;
        _onClickItem = onClickItem;
        _sold = data.isLocked;

        if (IconImage != null)
        {
            IconImage.sprite = data.icon;
            IconImage.enabled = data.icon != null;
            IconImage.preserveAspect = true;
        }
        if (NameText != null) NameText.gameObject.SetActive(false);
        if (PriceText != null)
            PriceText.text = string.IsNullOrEmpty(data.subtitle) ? data.price + " 金币" : data.subtitle;

        if (ItemButton != null)
        {
            ItemButton.onClick.RemoveListener(OnClickItem);
            ItemButton.onClick.AddListener(OnClickItem);
            ItemButton.interactable = !_sold;
        }

        if (_sold)
            ApplySoldVisual();
        else
            SetSelected(false);
    }

    /// <summary>未选中的卡牌半透明，选中后完全不透明。</summary>
    public void SetSelected(bool selected)
    {
        if (_sold) return;

        if (_canvasGroup != null)
            _canvasGroup.alpha = selected ? BrightAlpha : DimAlpha;

        if (_background != null)
            _background.color = selected ? new Color(1f, 0.85f, 0.5f, 1f) : _normalColor;
    }

    public void MarkSold()
    {
        if (_data != null) _data.isLocked = true;
        _sold = true;
        ApplySoldVisual();
        if (ItemButton != null) ItemButton.interactable = false;
    }

    private void ApplySoldVisual()
    {
        if (_canvasGroup != null) _canvasGroup.alpha = SoldAlpha;
        if (PriceText != null) PriceText.text = "已购买";
        if (NameText != null) NameText.color = new Color(0.6f, 0.6f, 0.6f);
        if (LockImage != null) LockImage.gameObject.SetActive(false);
    }

    // 卡牌 Button 点击事件
    public void OnClickItem()
    {
        if (_sold) return;
        _onClickItem?.Invoke(_data);
    }
}
