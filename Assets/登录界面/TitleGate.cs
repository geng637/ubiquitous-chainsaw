using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 登录成功后的标题停留页：用主菜单标题图铺满屏幕并停在这里，
/// 玩家连续双击两次后才销毁本页，露出下面的主菜单（开始界面）。
/// </summary>
public class TitleGate : MonoBehaviour
{
    private const float DoubleClickWindow = 0.4f;
    private const int RequiredDoubleClicks = 2;

    private float _lastClick = -1f;
    private int _doubleClicks;

    /// <summary>创建标题停留页；已存在时忽略。</summary>
    public static void Show()
    {
        if (FindObjectOfType<TitleGate>() != null) return;
        var go = new GameObject("[TitleGate]");
        go.AddComponent<TitleGate>();
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 101;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        var bgGo = new GameObject("Title", typeof(RectTransform));
        bgGo.transform.SetParent(transform, false);
        var bgRect = (RectTransform)bgGo.transform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        var image = bgGo.AddComponent<Image>();
        Texture2D tex = Resources.Load<Texture2D>("TitleBackground");
        if (tex != null)
        {
            image.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        else
        {
            image.color = new Color(0.05f, 0.05f, 0.07f);
        }
        image.raycastTarget = true;

        var button = bgGo.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(HandleClick);
    }

    private void HandleClick()
    {
        float now = Time.unscaledTime;
        if (_lastClick >= 0f && now - _lastClick <= DoubleClickWindow)
        {
            _lastClick = -1f;
            _doubleClicks++;
            if (_doubleClicks >= RequiredDoubleClicks)
            {
                Destroy(gameObject);
            }
            return;
        }
        _lastClick = now;
    }
}
