using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 文字菜单的鼠标悬停效果：
/// 移入时字号放大到 hoverFontSize 并变为悬停颜色，点击变为点击颜色，移出后还原。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class TMPTextHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("悬停状态")]
    [Tooltip("鼠标移入后的字号")]
    public float hoverFontSize = 60f;
    [Tooltip("鼠标移入后的文字颜色")]
    public Color hoverColor = Color.yellow;

    [Header("点击状态")]
    [Tooltip("点击文字后的颜色")]
    public Color clickColor = Color.red;

    [Header("过渡")]
    [Tooltip("字号与颜色过渡的速度，数值越大切换越快")]
    [Min(0.01f)]
    public float transitionSpeed = 10f;

    TMP_Text _text;
    float _baseFontSize;
    Color _baseColor;
    bool _baseAutoSizing;

    float _targetFontSize;
    Color _targetColor;

    void Awake()
    {
        _text = GetComponent<TMP_Text>();
        _baseFontSize = _text.fontSize;
        _baseColor = _text.color;
        _baseAutoSizing = _text.enableAutoSizing;

        // 自动字号会覆盖手动设置的字号，这里临时关闭以保证效果生效
        _text.enableAutoSizing = false;

        _targetFontSize = _baseFontSize;
        _targetColor = _baseColor;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _targetFontSize = hoverFontSize;
        _targetColor = hoverColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _targetFontSize = _baseFontSize;
        _targetColor = _baseColor;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        _targetColor = clickColor;
    }

    void Update()
    {
        float t = 1f - Mathf.Exp(-transitionSpeed * Time.unscaledDeltaTime);

        _text.fontSize = Mathf.Lerp(_text.fontSize, _targetFontSize, t);
        _text.color = Color.Lerp(_text.color, _targetColor, t);

        // 足够接近时直接吸附，避免无限逼近
        if (Mathf.Abs(_text.fontSize - _targetFontSize) < 0.01f)
            _text.fontSize = _targetFontSize;
        if (Mathf.Abs(_text.color.r - _targetColor.r) < 0.001f &&
            Mathf.Abs(_text.color.g - _targetColor.g) < 0.001f &&
            Mathf.Abs(_text.color.b - _targetColor.b) < 0.001f &&
            Mathf.Abs(_text.color.a - _targetColor.a) < 0.001f)
            _text.color = _targetColor;
    }

    void OnDisable()
    {
        if (_text == null) return;

        _text.fontSize = _baseFontSize;
        _text.color = _baseColor;
        _targetFontSize = _baseFontSize;
        _targetColor = _baseColor;
    }

    void OnDestroy()
    {
        if (_text != null)
            _text.enableAutoSizing = _baseAutoSizing;
    }
}
