using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 音量设置弹窗：选项框做背景，六项音量各自一个滑块，从上到下排成一列并可上下滑动。
/// 主菜单与战斗设置面板的入口都调用 Show()。
/// </summary>
public class AudioSettingsPanel : MonoBehaviour
{
    private const string FramePath = "UI/选项框";

    private static AudioSettingsPanel _instance;

    /// <summary>设置面板当前是否处于打开状态。</summary>
    public static bool IsOpen
    {
        get { return _instance != null; }
    }

    private TMP_FontAsset _font;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    public static void Show()
    {
        if (_instance != null)
        {
            _instance.transform.SetAsLastSibling();
            return;
        }

        Canvas canvas = SaveLoadUI.FindCanvas();
        if (canvas == null)
        {
            Debug.LogError("[AudioSettingsPanel] 找不到可用的 Canvas。");
            return;
        }

        var go = new GameObject("AudioSettingsPanel", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        _instance = go.AddComponent<AudioSettingsPanel>();
        _instance.Build();
    }

    private void Build()
    {
        _font = SaveLoadUI.ResolveFont();

        RectTransform root = (RectTransform)transform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        transform.SetAsLastSibling();

        // 遮罩：点击空白处关闭
        var backdropGo = new GameObject("遮罩", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        backdropGo.transform.SetParent(transform, false);
        RectTransform backdropRt = (RectTransform)backdropGo.transform;
        backdropRt.anchorMin = Vector2.zero;
        backdropRt.anchorMax = Vector2.one;
        backdropRt.offsetMin = Vector2.zero;
        backdropRt.offsetMax = Vector2.zero;

        Image backdrop = backdropGo.GetComponent<Image>();
        backdrop.color = new Color(0f, 0f, 0f, 0.78f);
        backdrop.raycastTarget = true;

        Button backdropButton = backdropGo.GetComponent<Button>();
        backdropButton.transition = Selectable.Transition.None;
        backdropButton.onClick.AddListener(Close);

        // 选项框背景
        var frameGo = new GameObject("选项框", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        frameGo.transform.SetParent(transform, false);
        RectTransform frameRt = (RectTransform)frameGo.transform;
        frameRt.anchorMin = new Vector2(0.5f, 0.5f);
        frameRt.anchorMax = new Vector2(0.5f, 0.5f);
        frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.sizeDelta = new Vector2(1400f, 780f);

        Image frameImage = frameGo.GetComponent<Image>();
        frameImage.sprite = Resources.Load<Sprite>(FramePath);
        frameImage.color = frameImage.sprite != null ? Color.white : new Color(0.18f, 0.13f, 0.09f, 0.98f);
        frameImage.raycastTarget = true;

        CreateText(frameGo.transform, "标题", "设置",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-60f, -104f), new Vector2(600f, 70f), 46f,
            new Color(1f, 0.90f, 0.62f), TextAlignmentOptions.Center, FontStyles.Bold);

        // 关闭按钮
        var closeGo = new GameObject("关闭", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        closeGo.transform.SetParent(frameGo.transform, false);
        RectTransform closeRt = (RectTransform)closeGo.transform;
        closeRt.anchorMin = new Vector2(0.5f, 0.5f);
        closeRt.anchorMax = new Vector2(0.5f, 0.5f);
        closeRt.pivot = new Vector2(0.5f, 0.5f);
        closeRt.anchoredPosition = new Vector2(512f, 250f);
        closeRt.sizeDelta = new Vector2(140f, 62f);

        Image closeImage = closeGo.GetComponent<Image>();
        closeImage.color = new Color(0.52f, 0.20f, 0.16f, 1f);

        Button closeButton = closeGo.GetComponent<Button>();
        closeButton.targetGraphic = closeImage;
        closeButton.onClick.AddListener(Close);

        CreateText(closeGo.transform, "Label", "关闭",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, 30f,
            Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

        // 可滚动的音量行
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(frameGo.transform, false);
        RectTransform scrollRt = (RectTransform)scrollGo.transform;
        scrollRt.anchorMin = new Vector2(0.5f, 0.5f);
        scrollRt.anchorMax = new Vector2(0.5f, 0.5f);
        scrollRt.pivot = new Vector2(0.5f, 0.5f);
        scrollRt.anchoredPosition = new Vector2(0f, -60f);
        scrollRt.sizeDelta = new Vector2(1160f, 490f);

        ScrollRect scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewportGo.transform.SetParent(scrollGo.transform, false);
        RectTransform viewportRt = (RectTransform)viewportGo.transform;
        viewportRt.anchorMin = Vector2.zero;
        viewportRt.anchorMax = Vector2.one;
        viewportRt.offsetMin = Vector2.zero;
        viewportRt.offsetMax = Vector2.zero;
        viewportRt.pivot = new Vector2(0f, 1f);

        Image viewportImage = viewportGo.GetComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.10f);
        scroll.viewport = viewportRt;

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(viewportGo.transform, false);
        RectTransform contentRt = (RectTransform)contentGo.transform;
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout = contentGo.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 12f;
        layout.padding = new RectOffset(20, 20, 16, 16);
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.content = contentRt;

        CreateRow(contentRt, "背景音乐", AudioManager.BgmNormalVolume, v => AudioManager.BgmNormalVolume = v);
        CreateRow(contentRt, "战斗音乐", AudioManager.BgmBattleVolume, v => AudioManager.BgmBattleVolume = v);
        CreateRow(contentRt, "角色攻击音乐", AudioManager.AttackVolume, v => AudioManager.AttackVolume = v);
        CreateRow(contentRt, "怪物攻击音乐", AudioManager.EnemyAttackVolume, v => AudioManager.EnemyAttackVolume = v);
        CreateRow(contentRt, "受击音乐", AudioManager.HitVolume, v => AudioManager.HitVolume = v);
        CreateRow(contentRt, "按钮音乐", AudioManager.ClickVolume, v => AudioManager.ClickVolume = v);

        // 内容比可视区高，默认要停在最上面，保证第一行“背景音乐”可见
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1f;
    }

    private void CreateRow(Transform parent, string label, float value, System.Action<float> onChanged)
    {
        var rowGo = new GameObject(label + "行", typeof(RectTransform), typeof(LayoutElement));
        rowGo.transform.SetParent(parent, false);

        LayoutElement element = rowGo.GetComponent<LayoutElement>();
        element.preferredHeight = 96f;
        element.minHeight = 96f;

        CreateText(rowGo.transform, "名称", label,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0f), new Vector2(280f, 52f), 32f,
            new Color(0.95f, 0.90f, 0.80f), TextAlignmentOptions.Left, FontStyles.Normal);

        Slider slider = CreateSlider(rowGo.transform, new Vector2(300f, 0f), new Vector2(560f, 44f), value);

        TextMeshProUGUI valueText = CreateText(rowGo.transform, "数值", ToPercent(value),
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(890f, 0f), new Vector2(170f, 52f), 30f,
            new Color(1f, 0.88f, 0.58f), TextAlignmentOptions.Left, FontStyles.Bold);

        slider.onValueChanged.AddListener(v =>
        {
            onChanged(v);
            valueText.text = ToPercent(v);
        });
    }

    private Slider CreateSlider(Transform parent, Vector2 position, Vector2 size, float value)
    {
        var go = new GameObject("Slider", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;

        var bgGo = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bgGo.transform.SetParent(go.transform, false);
        RectTransform bgRt = (RectTransform)bgGo.transform;
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.offsetMin = new Vector2(0f, -10f);
        bgRt.offsetMax = new Vector2(0f, 10f);
        Image background = bgGo.GetComponent<Image>();
        background.color = new Color(0.10f, 0.07f, 0.04f, 0.95f);

        var fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
        fillAreaGo.transform.SetParent(go.transform, false);
        RectTransform fillAreaRt = (RectTransform)fillAreaGo.transform;
        fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRt.offsetMin = new Vector2(0f, -8f);
        fillAreaRt.offsetMax = new Vector2(0f, 8f);

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillGo.transform.SetParent(fillAreaGo.transform, false);
        RectTransform fillRt = (RectTransform)fillGo.transform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        Image fill = fillGo.GetComponent<Image>();
        fill.color = new Color(0.85f, 0.68f, 0.38f, 1f);

        var handleAreaGo = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleAreaGo.transform.SetParent(go.transform, false);
        RectTransform handleAreaRt = (RectTransform)handleAreaGo.transform;
        handleAreaRt.anchorMin = Vector2.zero;
        handleAreaRt.anchorMax = Vector2.one;
        handleAreaRt.offsetMin = Vector2.zero;
        handleAreaRt.offsetMax = Vector2.zero;

        var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        handleGo.transform.SetParent(handleAreaGo.transform, false);
        RectTransform handleRt = (RectTransform)handleGo.transform;
        handleRt.sizeDelta = new Vector2(30f, 44f);
        Image handle = handleGo.GetComponent<Image>();
        handle.color = new Color(0.98f, 0.92f, 0.80f, 1f);

        Slider slider = go.AddComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;
        return slider;
    }

    private static string ToPercent(float value)
    {
        return Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, string content,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 size,
        float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (_font != null) text.font = _font;
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        return text;
    }

    private void Close()
    {
        if (_instance == this) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        // Destroy 在帧末才真正销毁对象；这里等对象真正销毁后再清引用，
        // 避免同一帧其它 Update 把 IsOpen 误判为已关闭而继续处理 Esc。
        if (_instance == this) _instance = null;
    }
}
