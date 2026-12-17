using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 开始界面（轮回牌局）的菜单项：悬停高亮 + 轻微放大，点击沿用 Button 上已绑定的事件。
/// 同时做一层兜底——当 UI 事件系统没有正常处理输入时，改用几何检测直接响应点击，
/// 避免出现「按钮点了没反应」的情况。
/// </summary>
[DisallowMultipleComponent]
public class StartMenuItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("需要高亮的文字")]
    public TMP_Text label;

    [Tooltip("常态颜色")]
    public Color normalColor = new Color(0.93f, 0.91f, 0.86f, 1f);

    [Tooltip("悬停颜色")]
    public Color hoverColor = new Color(1f, 0.84f, 0.42f, 1f);

    [Tooltip("悬停时的放大倍数")]
    [Min(1f)] public float hoverScale = 1.06f;

    private RectTransform _rect;
    private Button _button;
    private Canvas _canvas;
    private bool _hovered;
    private float _blend;

    void Awake()
    {
        _rect = (RectTransform)transform;
        _button = GetComponent<Button>();
        _canvas = GetComponentInParent<Canvas>();
        _blend = 0f;
        ApplyVisual();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
    }

    void Update()
    {
        // 事件系统正常工作时不介入，避免重复触发
        if (!IsEventSystemWorking())
        {
            bool over = ContainsScreenPoint(Input.mousePosition);
            _hovered = over;
            if (over && Input.GetMouseButtonDown(0)) Click();
        }

        float target = _hovered ? 1f : 0f;
        // 已经停在目标状态时不再重复写颜色与缩放，避免 TMP/Transform 每帧变脏
        if (Mathf.Approximately(_blend, target)) return;

        _blend = Mathf.MoveTowards(_blend, target, Time.unscaledDeltaTime * 8f);
        ApplyVisual();
    }

    private bool IsEventSystemWorking()
    {
        EventSystem system = EventSystem.current;
        if (system == null) return false;
        BaseInputModule module = system.currentInputModule;
        return module != null && module.isActiveAndEnabled;
    }

    private bool ContainsScreenPoint(Vector2 screenPoint)
    {
        if (_rect == null) return false;
        Camera cam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? _canvas.worldCamera
            : null;
        return RectTransformUtility.RectangleContainsScreenPoint(_rect, screenPoint, cam);
    }

    private void Click()
    {
        if (_button == null || !_button.interactable) return;
        _button.onClick.Invoke();
    }

    private void ApplyVisual()
    {
        if (label != null) label.color = Color.Lerp(normalColor, hoverColor, _blend);
        if (_rect != null) _rect.localScale = Vector3.one * Mathf.Lerp(1f, hoverScale, _blend);
    }
}
