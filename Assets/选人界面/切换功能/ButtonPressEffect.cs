using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 按钮按压变色效果：按下时颜色变深，松开或移出后恢复。
/// 挂在带 Image + Button 的按钮上即可（返回、下一步常驻按钮使用）。
/// 注意：按钮的 Transition 需要设为 None，避免和 Button 自带的 ColorTint 互相覆盖。
/// </summary>
[RequireComponent(typeof(Image))]
public class ButtonPressEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [Tooltip("按下时颜色变深的程度，0.7 表示亮度变为原来的 70%")]
    [Range(0.1f, 1f)]
    public float pressedBrightness = 0.7f;

    private Image _image;
    private Color _normalColor;
    private bool _pressing;

    void Awake()
    {
        _image = GetComponent<Image>();
        _normalColor = _image.color;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _pressing = true;
        ApplyColor(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _pressing = false;
        ApplyColor(false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!_pressing) return;
        _pressing = false;
        ApplyColor(false);
    }

    private void ApplyColor(bool pressed)
    {
        if (_image == null) return;

        _image.color = pressed
            ? new Color(_normalColor.r * pressedBrightness,
                        _normalColor.g * pressedBrightness,
                        _normalColor.b * pressedBrightness,
                        _normalColor.a)
            : _normalColor;
    }
}
