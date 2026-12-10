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
    private bool _sold;

    /// <summary>未选中时也保持正常不透明度，选中后只做轻微放大。</summary>
    private const float UnselectedAlpha = 1f;
    private const float SelectedScale = 1.08f;
    private const float SoldAlpha = 0.25f;

    /// <summary>这张卡对应的数据 Id（第五张「查看牌组」为 __deck__）。</summary>
    public string ItemId { get { return _data != null ? _data.itemId : null; } }

    void Awake()
    {
        _background = GetComponent<Image>();
        // 去掉卡牌底部的白色底板，只显示卡面本身
        if (_background != null) _background.color = new Color(1f, 1f, 1f, 0f);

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
            // 卡面固定完全不透明，避免使用预制体里残留的半透明颜色
            IconImage.color = Color.white;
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

    /// <summary>选中时去掉半透明并放大，未选中时半透明显示。</summary>
    public void SetSelected(bool selected)
    {
        if (_sold) return;
        if (_canvasGroup != null) _canvasGroup.alpha = selected ? 1f : UnselectedAlpha;
        transform.localScale = selected ? new Vector3(SelectedScale, SelectedScale, 1f) : Vector3.one;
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
        transform.localScale = Vector3.one;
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
