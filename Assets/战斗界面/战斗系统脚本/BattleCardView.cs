using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>手牌视图：显示卡面，处理悬停放大与点击出牌。</summary>
[RequireComponent(typeof(RectTransform))]
public class BattleCardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public CardInstance Card { get; private set; }

    /// <summary>鼠标是否正在悬停这张卡。</summary>
    public bool IsHovered { get { return _hovered; } }

    private RectTransform _rect;
    private Vector2 _basePosition;
    private Vector3 _baseScale = Vector3.one;
    private bool _hovered;
    private BattleScreen _screen;

    public void Initialize(CardInstance card, Sprite art, BattleScreen screen, Vector2 position, float rotation, bool playable)
    {
        Card = card;
        _screen = screen;
        _rect = (RectTransform)transform;

        var image = GetComponent<Image>();
        image.sprite = art;
        image.preserveAspect = true;
        image.raycastTarget = true;
        image.color = playable ? Color.white : new Color(0.75f, 0.75f, 0.75f, 1f);

        var button = GetComponent<Button>();
        if (button != null) button.interactable = true;

        _rect.anchoredPosition = position;
        _baseRotation = rotation;
        _rect.localEulerAngles = new Vector3(0f, 0f, rotation);
        _basePosition = position;
        _baseScale = Vector3.one;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_hovered) return;
        _hovered = true;
        transform.SetAsLastSibling();
        _rect.anchoredPosition = _basePosition + new Vector2(0f, 46f);
        _rect.localEulerAngles = Vector3.zero;
        transform.localScale = _baseScale * 1.12f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!_hovered) return;
        _hovered = false;
        _rect.anchoredPosition = _basePosition;
        _rect.localEulerAngles = new Vector3(0f, 0f, _baseRotation);
        transform.localScale = _baseScale;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_screen != null) _screen.OnCardClicked(this);
    }

    private float _baseRotation;

    public void SetBaseRotation(float rotation)
    {
        _baseRotation = rotation;
        if (!_hovered && _rect != null)
        {
            _rect.localEulerAngles = new Vector3(0f, 0f, rotation);
        }
    }

    /// <summary>只刷 playable 灰显，跳过图片/位置/旋转——手牌数量没变时走这个快路径。</summary>
    public void RefreshPlayable(bool playable)
    {
        var image = GetComponent<Image>();
        if (image != null)
        {
            image.color = playable ? Color.white : new Color(0.75f, 0.75f, 0.75f, 1f);
        }
    }

    /// <summary>外部（手牌重排）更新基准位置；若当前正在悬停，保持悬停偏移不闪跳。</summary>
    public void SetBasePosition(Vector2 position)
    {
        _basePosition = position;
        if (!_hovered && _rect != null)
        {
            _rect.anchoredPosition = position;
        }
    }
}
