using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 登录成功后的标题停留页：用主菜单标题图铺满屏幕并停在这里，
/// 玩家双击屏幕任意空白处后销毁本页，露出下面的主界面（开始界面）。
/// </summary>
public class TitleGate : MonoBehaviour
{
    /// <summary>两次点击的间隔上限；窗口稍宽，避免“双击没反应”。</summary>
    private const float DoubleClickWindow = 0.6f;

    private float _lastClick = -1f;
    private CanvasGroup _hintGroup;
    private RectTransform _hintRect;
    private Vector2 _hintBasePos;
    private float _hintTime;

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
        // 拦住下方开始界面的点击，双击只在本页生效
        image.raycastTarget = true;

        CreateHint();
    }

    /// <summary>屏幕下方居中的半透明提示，带明暗呼吸效果。</summary>
    private void CreateHint()
    {
        var hintGo = new GameObject("Hint", typeof(RectTransform));
        hintGo.transform.SetParent(transform, false);
        var rect = (RectTransform)hintGo.transform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 64f);
        rect.sizeDelta = new Vector2(1000f, 70f);
        _hintRect = rect;
        _hintBasePos = rect.anchoredPosition;

        var text = hintGo.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/SourceHanSansSC-Regular (1) SDF");
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font != null) text.font = font;
        text.text = "双击空白处进入";
        text.fontSize = 34f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        _hintGroup = hintGo.AddComponent<CanvasGroup>();
        _hintGroup.alpha = 0.55f;
        _hintGroup.blocksRaycasts = false;
        _hintGroup.interactable = false;
    }

    private void Update()
    {
        // 直接轮询输入，不依赖 UI 事件系统，避免偶尔丢失点击
        bool pressed = false;
        if (Input.touchCount > 0)
        {
            if (Input.GetTouch(0).phase == TouchPhase.Began) pressed = true;
        }
        else if (Input.GetMouseButtonDown(0))
        {
            pressed = true;
        }

        if (pressed) RegisterClick();

        if (_hintGroup != null)
        {
            _hintTime += Time.unscaledDeltaTime;
            _hintGroup.alpha = 0.40f + Mathf.Abs(Mathf.Sin(_hintTime * 2f)) * 0.38f;
            // 提示文字轻微上下摆动
            if (_hintRect != null)
            {
                float offsetY = Mathf.Sin(_hintTime * 2.2f) * 10f;
                _hintRect.anchoredPosition = _hintBasePos + new Vector2(0f, offsetY);
            }
        }
    }

    private void RegisterClick()
    {
        float now = Time.unscaledTime;
        if (_lastClick >= 0f && now - _lastClick <= DoubleClickWindow)
        {
            _lastClick = -1f;
            // 进入主菜单：若当前账号有未完成的无限模式自动存档，提示是否继续
            SaveLoadUI.NotifyMainMenuShown();
            Destroy(gameObject);
            return;
        }
        _lastClick = now;
    }
}
