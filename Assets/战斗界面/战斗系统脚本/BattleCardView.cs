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
    /// <summary>通用出牌回调：双人合作等模式不依赖 BattleScreen 时使用。</summary>
    public System.Action<CardInstance> onCardClick;

    public void Initialize(CardInstance card, Sprite art, BattleScreen screen, Vector2 position, float rotation, bool playable)
    {
        Card = card;
        _screen = screen;
        onCardClick = null;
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

    /// <summary>不依赖 BattleScreen 的初始化（供双人合作战斗复用同一套卡面与悬停交互）。</summary>
    public void InitializeCoop(CardInstance card, Sprite art, System.Action<CardInstance> onClick,
        Vector2 position, float rotation, bool playable)
    {
        Card = card;
        _screen = null;
        onCardClick = onClick;
        _rect = (RectTransform)transform;

        var image = GetComponent<Image>();
        image.sprite = art;
        image.preserveAspect = true;
        image.raycastTarget = true;
        image.color = playable ? Color.white : new Color(0.75f, 0.75f, 0.75f, 1f);

        var button = GetComponent<Button>();
        if (button != null) button.interactable = true;

        _rect.anchoredPosition = position;
        _rect.localEulerAngles = new Vector3(0f, 0f, rotation);
        _baseRotation = rotation;
        _basePosition = position;
        _baseScale = Vector3.one;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_screen != null) _screen.OnCardClicked(this);
        else if (onCardClick != null) onCardClick(Card);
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
