using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 文字菜单的鼠标悬停效果：
/// 移入时字号放大到 hoverFontSize 并变为悬停颜色，移出后还原。
/// 注意：这里不实现 IPointerClickHandler，否则点击文字会被本组件拦截，
/// 父级按钮收不到点击事件。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class TMPTextHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("悬停状态")]
    [Tooltip("鼠标移入后的字号")]
    public float hoverFontSize = 60f;
    [Tooltip("鼠标移入后的文字颜色")]
    public Color hoverColor = Color.yellow;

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

    void Update()
    {
        if (_text == null) return;

        float currentSize = _text.fontSize;
        Color currentColor = _text.color;

        // 已经停在目标状态时直接退出：不再每帧写 fontSize/color，避免 TMP 反复重建文字网格
        bool sizeSettled = Mathf.Abs(currentSize - _targetFontSize) <= SizeEpsilon;
        bool colorSettled = IsColorNear(currentColor, _targetColor, ColorEpsilon);
        if (sizeSettled && colorSettled)
        {
            if (currentSize != _targetFontSize) _text.fontSize = _targetFontSize;
            if (!IsColorNear(currentColor, _targetColor, 0f)) _text.color = _targetColor;
            return;
        }

        float t = 1f - Mathf.Exp(-transitionSpeed * Time.unscaledDeltaTime);

        float nextSize = sizeSettled ? _targetFontSize : Mathf.Lerp(currentSize, _targetFontSize, t);
        if (Mathf.Abs(nextSize - _targetFontSize) <= SizeEpsilon) nextSize = _targetFontSize;
        if (nextSize != currentSize) _text.fontSize = nextSize;

        Color nextColor = colorSettled ? _targetColor : Color.Lerp(currentColor, _targetColor, t);
        if (IsColorNear(nextColor, _targetColor, ColorEpsilon)) nextColor = _targetColor;
        if (!IsColorNear(nextColor, currentColor, 0f)) _text.color = nextColor;
    }

    private const float SizeEpsilon = 0.01f;
    private const float ColorEpsilon = 0.001f;

    private static bool IsColorNear(Color a, Color b, float epsilon)
    {
        return Mathf.Abs(a.r - b.r) <= epsilon &&
               Mathf.Abs(a.g - b.g) <= epsilon &&
               Mathf.Abs(a.b - b.b) <= epsilon &&
               Mathf.Abs(a.a - b.a) <= epsilon;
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
