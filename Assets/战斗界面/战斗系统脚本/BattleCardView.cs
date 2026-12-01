using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>手牌视图：显示卡面，处理悬停放大与点击出牌。</summary>
[RequireComponent(typeof(RectTransform))]
public class BattleCardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public CardInstance Card { get; private set; }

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
}
