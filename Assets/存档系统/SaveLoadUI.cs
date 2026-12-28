using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 存读档界面的场景接入：主菜单加「读档」，地图与战斗设置面板加「存档」。
/// 所有按钮都在运行时注入，不需要改场景文件。
/// </summary>
public class SaveLoadBootstrap : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<SaveLoadBootstrap>() != null) return;

        var go = new GameObject("[SaveLoadBootstrap]");
        DontDestroyOnLoad(go);
        go.AddComponent<SaveLoadBootstrap>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void Start()
    {
        // 进入 Play 模式时当前场景不会触发 sceneLoaded，这里补一次
        StartCoroutine(InstallAfterFrame(SceneManager.GetActiveScene().name));
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SaveLoadUI.InstallEntry(scene.name);
    }

    private IEnumerator InstallAfterFrame(string sceneName)
    {
        yield return null;
        SaveLoadUI.InstallEntry(sceneName);
    }

    /// <summary>
    /// 在下一帧执行指定动作。用于等标题页等过渡 UI 销毁后再创建面板，
    /// 避免面板挂到即将销毁的 Canvas 下随之消失。
    /// </summary>
    public static void RunNextFrame(System.Action action)
    {
        SaveLoadBootstrap inst = FindObjectOfType<SaveLoadBootstrap>();
        if (inst == null) { action?.Invoke(); return; }
        inst.StartCoroutine(DoNextFrame(action));
    }

    private static IEnumerator DoNextFrame(System.Action action)
    {
        yield return null;
        action?.Invoke();
    }
}

/// <summary>存读档入口与运行时 UI 工具的集合。</summary>
public static class SaveLoadUI
{
    private static SaveLoadPanel _panel;
    private static bool _endlessResumePrompted;

    public static void InstallEntry(string sceneName)
    {
        switch (sceneName)
        {
            case "SampleScene":
                InstallMainMenuEntry();
                LoginScreen.BindLogoutButton();
                break;
            case "MapScreen":
                InstallMapEntry();
                break;
            case "NormalStage":
                InstallBattleEntry();
                break;
            case "Camp":
                InstallSceneSettingsEntry("营地设置按钮");
                break;
            case "ShopScreen":
                InstallSceneSettingsEntry("商店设置按钮");
                break;
        }
    }

    /// <summary>
    /// 登录完成、主菜单首次显示时调用：检测当前账号是否有可续玩的无限模式自动存档，
    /// 有则弹出「继续冒险 / 重新开始」提示。同一会话只提示一次。
    /// </summary>
    public static void NotifyMainMenuShown()
    {
        if (_endlessResumePrompted) return;
        _endlessResumePrompted = true;
        // 延迟一帧：等标题页销毁、主菜单 Canvas 露出后再创建续玩面板
        SaveLoadBootstrap.RunNextFrame(() => EndlessResumePrompt.TryShow(null, null));
    }

    /// <summary>每次登录完成后重新判断一次续玩提示，切换账号时不能被上一个账号的状态吞掉。</summary>
    public static void ResetResumePromptForSession()
    {
        _endlessResumePrompted = false;
    }

    public static void ShowSave()
    {
        SaveLoadPanel panel = GetPanel();
        if (panel != null) panel.Open(true);
    }

    public static void ShowLoad()
    {
        SaveLoadPanel panel = GetPanel();
        if (panel == null)
        {
            Debug.LogError("[SaveLoadUI] 打开读档面板失败：场景里找不到可用的 Canvas。");
            return;
        }
        panel.Open(false);
    }

    private static SaveLoadPanel GetPanel()
    {
        if (_panel != null) return _panel;

        _panel = Object.FindObjectOfType<SaveLoadPanel>();
        if (_panel != null) return _panel;

        Canvas canvas = FindCanvas();
        if (canvas == null)
        {
            Debug.LogError("[SaveLoadUI] 找不到可用的 Canvas，无法创建存读档界面。");
            return null;
        }

        var go = new GameObject("SaveLoadPanel", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        _panel = go.AddComponent<SaveLoadPanel>();
        return _panel;
    }

    internal static Canvas FindCanvas()
    {
        Canvas[] canvases = Object.FindObjectsOfType<Canvas>();
        Canvas best = null;
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || !canvas.isRootCanvas) continue;
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            // 登录/标题层会在登录完成后的短时间内继续淡出并销毁；
            // 续玩提示不能挂到它们下面，否则会随登录层一起被销毁。
            if (canvas.GetComponentInParent<LoginScreen>() != null) continue;
            if (canvas.GetComponentInParent<TitleGate>() != null) continue;
            if (best == null || canvas.sortingOrder >= best.sortingOrder) best = canvas;
        }
        if (best != null) return best;

        var go = new GameObject("SaveLoadCanvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas created = go.GetComponent<Canvas>();
        created.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }
        return created;
    }

    private static TMP_FontAsset _cachedFont;

    internal static TMP_FontAsset ResolveFont()
    {
        if (_cachedFont != null) return _cachedFont;

        // 地图场景里没有 TMP 文本，默认字体没有中文字形，这里直接用工程内的中文字体
        _cachedFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/SourceHanSansSC-Regular (1) SDF");
        if (_cachedFont != null) return _cachedFont;

        TextMeshProUGUI[] texts = Object.FindObjectsOfType<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].font != null)
            {
                _cachedFont = texts[i].font;
                return _cachedFont;
            }
        }

        _cachedFont = TMP_Settings.defaultFontAsset;
        return _cachedFont;
    }

    /// <summary>
    /// 查找场景中的对象（含非激活）。从选人界面返回时开始界面会先在 Awake 里被关掉，
    /// GameObject.Find 找不到失活对象，必须用这个方法才能把「读档」入口注入进去。
    /// </summary>
    internal static GameObject FindSceneObject(string name)
    {
        GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < all.Length; i++)
        {
            GameObject go = all[i];
            if (go == null || go.name != name || !go.scene.IsValid()) continue;
            return go;
        }
        return null;
    }

    // 主菜单：复制「开始」按钮的样式，插入一个「读档」
    private static void InstallMainMenuEntry()
    {
        BindMainMenuSettings();

        // 场景里可能残留一个没有绑定事件的读档按钮（例如在 Play 中保存过场景），
        // 这种情况下也要重新绑定，否则点击永远没有反应
        GameObject existing = FindSceneObject("存档读档_读档按钮");
        if (existing != null)
        {
            BindLoadButton(existing);
            return;
        }

        GameObject menuObject = FindSceneObject("文字菜单");
        if (menuObject == null)
        {
            Debug.LogWarning("[SaveLoadUI] 主菜单找不到「文字菜单」，无法加入读档入口。");
            return;
        }

        Transform menu = menuObject.transform;
        Transform template = menu.Find("开始");
        if (template == null && menu.childCount > 0) template = menu.GetChild(0);

        GameObject buttonGo;
        if (template != null)
        {
            buttonGo = Object.Instantiate(template.gameObject, menu);
            buttonGo.name = "存档读档_读档按钮";

            // 复制出来的按钮身上带着原来的跳转逻辑，移除后改绑读档
            SceneJumpController[] jumps = buttonGo.GetComponentsInChildren<SceneJumpController>(true);
            for (int i = 0; i < jumps.Length; i++)
            {
                if (jumps[i] != null) Object.Destroy(jumps[i]);
            }

            TextMeshProUGUI label = buttonGo.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = "读档";

            buttonGo.transform.SetSiblingIndex(template.GetSiblingIndex() + 1);
        }
        else
        {
            Button created = CreateStyledButton(menu, "存档读档_读档按钮", "读档");
            RectTransform rt = (RectTransform)created.transform;
            rt.sizeDelta = new Vector2(200f, 60f);
            buttonGo = created.gameObject;
        }

        BindLoadButton(buttonGo);
    }

    /// <summary>把「读档」按钮的点击事件与可交互状态重置干净，避免残留按钮点不动。</summary>
    private static void BindLoadButton(GameObject buttonGo)
    {
        if (buttonGo == null) return;

        Button button = buttonGo.GetComponent<Button>();
        if (button == null) button = buttonGo.AddComponent<Button>();

        Image image = buttonGo.GetComponent<Image>();
        if (image != null)
        {
            image.raycastTarget = true;
            if (button.targetGraphic == null) button.targetGraphic = image;
        }

        button.interactable = true;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(ShowLoad);
    }

    // 地图：右上角「设置」，里面再提供存档等选项
    private static void InstallMapEntry()
    {
        InstallSceneSettingsEntry("地图设置按钮");
    }

    /// <summary>地图、商店、营地共用的右上角「设置」入口，打开后可存档或返回主菜单。</summary>
    private static void InstallSceneSettingsEntry(string buttonName)
    {
        if (GameObject.Find(buttonName) != null) return;

        Canvas canvas = FindCanvas();
        if (canvas == null) return;

        Button button = CreateStyledButton(canvas.transform, buttonName, "设置");
        RectTransform rt = (RectTransform)button.transform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-36f, -28f);
        rt.sizeDelta = new Vector2(170f, 58f);

        button.onClick.AddListener(ShowMapSettings);
        button.transform.SetAsLastSibling();
    }

    public static void ShowMapSettings()
    {
        Canvas canvas = FindCanvas();
        if (canvas == null) return;
        if (GameObject.Find("场景设置面板") != null) return;

        var go = new GameObject("场景设置面板", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        go.AddComponent<MapSettingsPanel>().Open();
    }

    internal static TextMeshProUGUI CreateLabel(Transform parent, string name, string content,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size,
        float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = ResolveFont();
        if (font != null) text.font = font;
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
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
        return text;
    }

    // 战斗：设置面板里插入「存档」，并把原有按钮重新排布
    private static void InstallBattleEntry()
    {
        BattleScreen screen = Object.FindObjectOfType<BattleScreen>();
        if (screen == null || screen.settingsPanel == null) return;

        Transform panel = screen.settingsPanel.transform;
        if (panel.Find("存档读档_存档按钮") != null) return;

        MovePanelChild(panel, "设置标题", new Vector2(0f, 260f));
        MovePanelChild(panel, "设置返回地图按钮", new Vector2(0f, -40f));
        MovePanelChild(panel, "继续按钮", new Vector2(0f, -130f));

        Button button = CreateStyledButton(panel, "存档读档_存档按钮", "存档");
        RectTransform rt = (RectTransform)button.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 150f);
        rt.sizeDelta = new Vector2(300f, 72f);

        button.onClick.AddListener(ShowSave);
        button.transform.SetAsLastSibling();

        Button volumeButton = CreateStyledButton(panel, "声音设置按钮", "音量设置");
        RectTransform volumeRt = (RectTransform)volumeButton.transform;
        volumeRt.anchorMin = new Vector2(0.5f, 0.5f);
        volumeRt.anchorMax = new Vector2(0.5f, 0.5f);
        volumeRt.pivot = new Vector2(0.5f, 0.5f);
        volumeRt.anchoredPosition = new Vector2(0f, 55f);
        volumeRt.sizeDelta = new Vector2(300f, 72f);

        volumeButton.onClick.AddListener(AudioSettingsPanel.Show);
        volumeButton.transform.SetAsLastSibling();
    }

    /// <summary>主菜单的「设置」按钮打开音量设置面板。</summary>
    private static void BindMainMenuSettings()
    {
        GameObject menuObject = FindSceneObject("文字菜单");
        if (menuObject == null) return;

        Transform settings = menuObject.transform.Find("设置");
        if (settings == null) return;

        Button button = settings.GetComponent<Button>();
        if (button == null) return;

        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(AudioSettingsPanel.Show);
    }

    private static void MovePanelChild(Transform panel, string childName, Vector2 position)
    {
        Transform child = panel.Find(childName);
        if (child == null || !(child is RectTransform)) return;
        ((RectTransform)child).anchoredPosition = position;
    }

    /// <summary>统一的暖色木质按钮，供运行时入口使用。</summary>
    internal static Button CreateStyledButton(Transform parent, string name, string label)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        image.color = new Color(0.46f, 0.27f, 0.16f, 1f);
        image.raycastTarget = true;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.68f, 0.38f, 0.6f);
        outline.effectDistance = new Vector2(2f, -2f);

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.93f, 0.80f, 1f);
        colors.pressedColor = new Color(0.82f, 0.76f, 0.66f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
        button.colors = colors;

        var textGo = new GameObject(name + "Label", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        TextMeshProUGUI text = textGo.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = ResolveFont();
        if (font != null) text.font = font;
        text.text = label;
        text.fontSize = 28f;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color(1f, 0.94f, 0.82f, 1f);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        RectTransform textRt = text.rectTransform;
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        return button;
    }
}

/// <summary>木质风格的存读档面板：3 个槽位，支持保存 / 覆盖 / 读取 / 删除。</summary>
public class SaveLoadPanel : MonoBehaviour
{
    private static readonly Color OverlayColor = new Color(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelColor = new Color(0.16f, 0.11f, 0.07f, 0.98f);
    private static readonly Color SlotFilledColor = new Color(0.25f, 0.17f, 0.10f, 1f);
    private static readonly Color SlotEmptyColor = new Color(0.12f, 0.08f, 0.05f, 1f);
    private static readonly Color Gold = new Color(0.92f, 0.78f, 0.46f, 1f);
    private static readonly Color BodyText = new Color(0.95f, 0.90f, 0.80f, 1f);
    private static readonly Color PrimaryColor = new Color(0.48f, 0.29f, 0.16f, 1f);
    private static readonly Color PrimaryArmedColor = new Color(0.66f, 0.39f, 0.19f, 1f);
    private static readonly Color DeleteColor = new Color(0.45f, 0.18f, 0.16f, 1f);
    private static readonly Color DeleteArmedColor = new Color(0.65f, 0.22f, 0.19f, 1f);

    private TMP_FontAsset _font;
    private RectTransform _panelRect;
    private TextMeshProUGUI _tip;
    private bool _saveMode;
    private int _armedOverwrite = -1;
    private int _armedDelete = -1;
    private readonly SlotView[] _slots = new SlotView[SaveSystem.SlotCount];

    private sealed class SlotView
    {
        public Image background;
        public TextMeshProUGUI info;
        public Button primary;
        public Image primaryImage;
        public TextMeshProUGUI primaryLabel;
        public Button delete;
        public Image deleteImage;
        public TextMeshProUGUI deleteLabel;
    }

    public void Open(bool saveMode)
    {
        // 主菜单只有读档；没有进行中的冒险时也退化为读档
        if (saveMode && !BattleRunState.HasRun) saveMode = false;
        _saveMode = saveMode;
        _armedOverwrite = -1;
        _armedDelete = -1;

        _font = SaveLoadUI.ResolveFont();

        RectTransform rt = transform as RectTransform;
        if (rt != null)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Image overlay = GetComponent<Image>();
        if (overlay == null) overlay = gameObject.AddComponent<Image>();
        overlay.color = OverlayColor;
        overlay.raycastTarget = true;

        transform.SetAsLastSibling();
        Build();
        RefreshSlots();
        SetTip(_saveMode ? "选择一个存档位保存当前进度" : "选择一个存档位读取进度");
    }

    private void Close()
    {
        Destroy(gameObject);
    }

    private void Build()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }

        // 木质主面板
        var panelGo = new GameObject("Panel", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        panelGo.transform.SetParent(transform, false);
        _panelRect = (RectTransform)panelGo.transform;
        _panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        _panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        _panelRect.pivot = new Vector2(0.5f, 0.5f);
        _panelRect.anchoredPosition = Vector2.zero;
        _panelRect.sizeDelta = new Vector2(1040f, 780f);

        Image panelImage = panelGo.GetComponent<Image>();
        panelImage.color = PanelColor;
        panelImage.raycastTarget = true;
        Outline panelOutline = panelGo.AddComponent<Outline>();
        panelOutline.effectColor = new Color(0.80f, 0.64f, 0.34f, 0.9f);
        panelOutline.effectDistance = new Vector2(3f, -3f);

        CreateText(panelGo.transform, "Title", _saveMode ? "存档" : "读档",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -38f), new Vector2(600f, 68f), 50f,
            Gold, TextAlignmentOptions.Center, FontStyles.Bold);

        CreateText(panelGo.transform, "Subtitle",
            _saveMode ? "把当前冒险记录到下方槽位" : "选择一份记录继续冒险",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -122f), new Vector2(700f, 38f), 24f,
            BodyText, TextAlignmentOptions.Center, FontStyles.Normal);

        float[] xs = { -324f, 0f, 324f };
        for (int i = 0; i < SaveSystem.SlotCount; i++)
        {
            CreateSlot(i, xs[i]);
        }

        _tip = CreateText(panelGo.transform, "Tip", "",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 100f), new Vector2(900f, 34f), 24f,
            new Color(1f, 0.88f, 0.58f), TextAlignmentOptions.Center, FontStyles.Normal);

        Button back = CreateButton(panelGo.transform, "Back", "返回",
            new Vector2(0f, 26f), new Vector2(200f, 56f), new Color(0.36f, 0.21f, 0.15f, 1f), 26f);
        back.onClick.AddListener(Close);
    }

    private void CreateSlot(int index, float x)
    {
        int slot = index + 1;

        var slotGo = new GameObject("Slot" + slot, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        slotGo.transform.SetParent(_panelRect, false);
        RectTransform rt = (RectTransform)slotGo.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = new Vector2(300f, 440f);

        Image background = slotGo.GetComponent<Image>();
        background.color = SlotEmptyColor;
        background.raycastTarget = true;
        Outline outline = slotGo.AddComponent<Outline>();
        outline.effectColor = new Color(0.72f, 0.58f, 0.30f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        CreateText(slotGo.transform, "Title", "存档位 " + slot,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -24f), new Vector2(260f, 40f), 28f,
            Gold, TextAlignmentOptions.Center, FontStyles.Bold);

        var dividerGo = new GameObject("Divider", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        dividerGo.transform.SetParent(slotGo.transform, false);
        RectTransform dividerRt = (RectTransform)dividerGo.transform;
        dividerRt.anchorMin = new Vector2(0.5f, 1f);
        dividerRt.anchorMax = new Vector2(0.5f, 1f);
        dividerRt.pivot = new Vector2(0.5f, 1f);
        dividerRt.anchoredPosition = new Vector2(0f, -64f);
        dividerRt.sizeDelta = new Vector2(250f, 2f);
        Image divider = dividerGo.GetComponent<Image>();
        divider.color = new Color(0.80f, 0.66f, 0.38f, 0.35f);
        divider.raycastTarget = false;

        var view = new SlotView();
        view.background = background;
        view.info = CreateText(slotGo.transform, "Info", "",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -84f), new Vector2(-48f, 240f), 22f,
            BodyText, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        view.info.lineSpacing = 8f;

        view.primary = CreateButton(slotGo.transform, "Primary", "保存到此",
            new Vector2(0f, 82f), new Vector2(240f, 58f), PrimaryColor, 26f);
        view.primaryImage = view.primary.GetComponent<Image>();
        view.primaryLabel = view.primary.GetComponentInChildren<TextMeshProUGUI>(true);
        view.primary.onClick.AddListener(() => OnPrimaryClicked(slot));

        view.delete = CreateButton(slotGo.transform, "Delete", "删除",
            new Vector2(0f, 16f), new Vector2(240f, 50f), DeleteColor, 22f);
        view.deleteImage = view.delete.GetComponent<Image>();
        view.deleteLabel = view.delete.GetComponentInChildren<TextMeshProUGUI>(true);
        view.delete.onClick.AddListener(() => OnDeleteClicked(slot));

        _slots[index] = view;
    }

    private void RefreshSlots()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            SlotView view = _slots[i];
            if (view == null) continue;

            int slot = i + 1;
            SaveSlotData data = SaveSystem.Read(slot);
            bool empty = data == null;

            view.background.color = empty ? SlotEmptyColor : SlotFilledColor;
            view.info.text = empty ? "空存档位" : BuildInfo(data);
            view.info.alignment = empty ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft;

            bool overwriteArmed = _armedOverwrite == slot;
            bool deleteArmed = _armedDelete == slot;

            if (_saveMode)
            {
                view.primaryLabel.text = empty ? "保存到此" : (overwriteArmed ? "确认覆盖" : "覆盖存档");
                view.primaryImage.color = overwriteArmed ? PrimaryArmedColor : PrimaryColor;
                view.primary.interactable = true;
            }
            else
            {
                view.primaryLabel.text = "读取此存档";
                view.primaryImage.color = PrimaryColor;
                view.primary.interactable = !empty;
            }

            view.delete.gameObject.SetActive(!empty);
            view.deleteLabel.text = deleteArmed ? "确认删除" : "删除";
            view.deleteImage.color = deleteArmed ? DeleteArmedColor : DeleteColor;
        }
    }

    private static string BuildInfo(SaveSlotData data)
    {
        string character = CardDatabase.GetCharacterName((BattleCharacter)data.character);
        return "角色  " + character + "\n" +
               "生命  " + data.hp + "/" + data.maxHp + "\n" +
               "金币  " + data.coins + "\n" +
               "进度  " + SaveSystem.DescribeLayer(data) + "\n" +
               "牌组  " + data.deck.Count + " 张\n" +
               "时间  " + SaveSystem.FormatTime(data.timestamp);
    }

    private void OnPrimaryClicked(int slot)
    {
        if (_saveMode)
        {
            if (SaveSystem.HasSave(slot) && _armedOverwrite != slot)
            {
                _armedOverwrite = slot;
                _armedDelete = -1;
                SetTip("存档位 " + slot + " 已有记录，再次点击确认覆盖");
                RefreshSlots();
                return;
            }

            if (SaveSystem.Write(slot))
            {
                _armedOverwrite = -1;
                _armedDelete = -1;
                SetTip("已保存到存档位 " + slot);
            }
            else
            {
                SetTip("保存失败，请查看控制台日志");
            }
            RefreshSlots();
            return;
        }

        SaveSlotData data = SaveSystem.Load(slot);
        if (data == null)
        {
            SetTip("读取失败，存档可能已损坏");
            RefreshSlots();
            return;
        }

        SceneManager.LoadScene(ResolveLoadScene(data));
    }

    /// <summary>
    /// 读档落点：一律回到地图界面，角色停在存档时的当前节点。
    /// 该节点还没通过时要重新进入一次，才能解锁并前往下一个节点。
    /// </summary>
    private static string ResolveLoadScene(SaveSlotData data)
    {
        return "MapScreen";
    }

    private void OnDeleteClicked(int slot)
    {
        if (_armedDelete != slot)
        {
            _armedDelete = slot;
            _armedOverwrite = -1;
            SetTip("再次点击确认删除存档位 " + slot);
            RefreshSlots();
            return;
        }

        SaveSystem.Delete(slot);
        _armedDelete = -1;
        SetTip("已删除存档位 " + slot);
        RefreshSlots();
    }

    private void SetTip(string message)
    {
        if (_tip != null) _tip.text = message;
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, string content,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size,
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
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
        return text;
    }

    private Button CreateButton(Transform parent, string name, string label,
        Vector2 anchoredPos, Vector2 size, Color background, float fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        image.color = background;
        image.raycastTarget = true;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.86f, 0.70f, 0.42f, 0.45f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.93f, 0.80f, 1f);
        colors.pressedColor = new Color(0.82f, 0.76f, 0.66f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.45f);
        button.colors = colors;

        TextMeshProUGUI text = CreateText(go.transform, name + "Label", label,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            fontSize, new Color(1f, 0.94f, 0.82f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        return button;
    }
}

/// <summary>地图右上角「设置」按钮打开的简单设置弹窗。</summary>
public class MapSettingsPanel : MonoBehaviour
{
    public void Open()
    {
        RectTransform rt = transform as RectTransform;
        if (rt != null)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Image overlay = gameObject.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.72f);
        overlay.raycastTarget = true;
        transform.SetAsLastSibling();

        var panelGo = new GameObject("Panel", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        panelGo.transform.SetParent(transform, false);
        RectTransform panelRt = (RectTransform)panelGo.transform;
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(440f, 460f);

        Image panelImage = panelGo.GetComponent<Image>();
        panelImage.color = new Color(0.16f, 0.11f, 0.07f, 0.98f);
        panelImage.raycastTarget = true;
        Outline outline = panelGo.AddComponent<Outline>();
        outline.effectColor = new Color(0.80f, 0.64f, 0.34f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);

        SaveLoadUI.CreateLabel(panelGo.transform, "Title", "设置",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -40f), new Vector2(360f, 60f), 46f,
            new Color(0.92f, 0.78f, 0.46f), TextAlignmentOptions.Center, FontStyles.Bold);

        Button saveButton = SaveLoadUI.CreateStyledButton(panelGo.transform, "SaveButton", "存档");
        PlaceButton(saveButton, 70f, 280f, 66f);
        saveButton.onClick.AddListener(OpenSavePanel);

        Button mainMenuButton = SaveLoadUI.CreateStyledButton(panelGo.transform, "MainMenuButton", "返回");
        PlaceButton(mainMenuButton, -20f, 280f, 66f);
        mainMenuButton.onClick.AddListener(BackToMainMenu);

        Button closeButton = SaveLoadUI.CreateStyledButton(panelGo.transform, "CloseButton", "继续");
        PlaceButton(closeButton, -110f, 280f, 66f);
        closeButton.onClick.AddListener(() => Destroy(gameObject));
    }

    private void OpenSavePanel()
    {
        Destroy(gameObject);
        SaveLoadUI.ShowSave();
    }

    private void BackToMainMenu()
    {
        // 从地图/营地/商店返回模式选择时，如果闯关计时局还没结束，主动向服务端放弃它。
        if (!BattleRunState.IsEndless && !string.IsNullOrEmpty(BattleRunState.TimeRunId))
        {
            ApiClient.Instance.AbandonTimeRun(BattleRunState.TimeRunId);
            BattleRunState.TimeRunId = string.Empty;
            BattleRunState.TimeRunStartedAtMs = 0;
            BattleRunState.TimeRunSeasonId = string.Empty;
        }
        // 无限模式返回前自动存档，下次启动可接着玩
        if (BattleRunState.IsEndless && BattleRunState.HasRun)
        {
            SaveSystem.AutoSave();
        }
        // 返回主菜单的下一层：独立的「选择模式」场景
        SceneManager.LoadScene(ModeSelectScreenController.SceneName);
    }

    private static void PlaceButton(Button button, float y, float width, float height)
    {
        RectTransform rt = (RectTransform)button.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(width, height);
    }
}

/// <summary>主菜单续玩提示的入口：检测当前账号的无限模式自动存档。</summary>
public static class EndlessResumePrompt
{
    /// <summary>
    /// 检测当前账号是否有可续玩的无限模式自动存档，有则弹出「继续冒险 / 重新开始」面板。
    /// 两个回调分别在点击「继续冒险 / 重新开始」、且面板销毁之后触发；传 null 走默认行为
    /// （继续→读档进地图，重开→删档后留在当前场景）。
    /// 返回 true 表示已弹出面板，调用方应中止自己的后续流程（如进选人 / StartRun 删档）。
    /// </summary>
    public static bool TryShow(System.Action onContinue, System.Action onRestart)
    {
        // 直接以磁盘存档为准，不依赖 BattleRunState.HasRun：
        // 从游戏返回菜单后 HasRun 仍为 true，但仍应允许从磁盘续玩或重开新局。
        SaveSlotData data = SaveSystem.PeekAutoSave();
        Debug.Log("[EndlessResumePrompt] PeekAutoSave 返回: " + (data == null ? "null" : "非null, isEndless=" + data.isEndless + ", account=" + data.account));
        if (data == null || !data.isEndless) return false;

        Canvas canvas = SaveLoadUI.FindCanvas();
        if (canvas == null)
        {
            Debug.LogError("[EndlessResumePrompt] 找不到 Canvas，无法显示续玩提示。");
            return false;
        }

        var go = new GameObject("EndlessResumePanel", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        go.AddComponent<EndlessResumePanel>().Open(data, onContinue, onRestart);
        Debug.Log("[EndlessResumePrompt] 续玩面板已弹出");
        return true;
    }
}

/// <summary>主菜单上的「继续上次无限模式」提示面板：继续则读档进地图，重新开始则删除存档。</summary>
public class EndlessResumePanel : MonoBehaviour
{
    private System.Action _onContinue;
    private System.Action _onRestart;

    public void Open(SaveSlotData data, System.Action onContinue, System.Action onRestart)
    {
        _onContinue = onContinue;
        _onRestart = onRestart;

        RectTransform rt = transform as RectTransform;
        if (rt != null)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Image overlay = gameObject.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.78f);
        overlay.raycastTarget = true;
        transform.SetAsLastSibling();

        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelGo.transform.SetParent(transform, false);
        RectTransform panelRt = (RectTransform)panelGo.transform;
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.anchoredPosition = Vector2.zero;
        panelRt.sizeDelta = new Vector2(600f, 720f);

        Image panelImage = panelGo.GetComponent<Image>();
        panelImage.color = new Color(0.16f, 0.11f, 0.07f, 0.98f);
        panelImage.raycastTarget = true;
        Outline outline = panelGo.AddComponent<Outline>();
        outline.effectColor = new Color(0.80f, 0.64f, 0.34f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);

        Color gold = new Color(0.92f, 0.78f, 0.46f);
        Color body = new Color(0.95f, 0.90f, 0.80f);

        SaveLoadUI.CreateLabel(panelGo.transform, "Title", "继续上次冒险",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -44f), new Vector2(520f, 60f), 42f, gold,
            TextAlignmentOptions.Center, FontStyles.Bold);

        string character = CardDatabase.GetCharacterName((BattleCharacter)data.character);
        string info = "角色  " + character + "\n" +
                      "轮次  第 " + (data.loopCount > 0 ? data.loopCount : 1) + " 轮\n" +
                      "积分  " + data.score + " 分\n" +
                      "生命  " + Mathf.Clamp(data.hp, 0, data.maxHp) + " / " + data.maxHp + "\n" +
                      "进度  " + SaveSystem.DescribeLayer(data) + "\n" +
                      "存档  " + SaveSystem.FormatTime(data.timestamp);

        TextMeshProUGUI infoText = SaveLoadUI.CreateLabel(panelGo.transform, "Info", info,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -120f), new Vector2(520f, 240f), 28f, body,
            TextAlignmentOptions.Center, FontStyles.Normal);
        infoText.lineSpacing = 12f;

        Button continueBtn = SaveLoadUI.CreateStyledButton(panelGo.transform, "ContinueBtn", "继续冒险");
        PlaceButton(continueBtn, -135f, 260f, 66f);
        continueBtn.onClick.AddListener(OnContinue);

        Button cancelBtn = SaveLoadUI.CreateStyledButton(panelGo.transform, "CancelBtn", "取消");
        PlaceButton(cancelBtn, -225f, 260f, 66f);
        cancelBtn.onClick.AddListener(OnCancel);

        Button restartBtn = SaveLoadUI.CreateStyledButton(panelGo.transform, "RestartBtn", "重新开始");
        PlaceButton(restartBtn, -315f, 260f, 66f);
        restartBtn.onClick.AddListener(OnRestart);
    }

    private static void PlaceButton(Button button, float y, float width, float height)
    {
        RectTransform rt = (RectTransform)button.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(width, height);
    }

    private void OnContinue()
    {
        System.Action cb = _onContinue;
        Destroy(gameObject);
        if (cb != null) { cb(); return; }
        // 默认行为（主菜单 / 重启路径）：读档并进入地图
        SaveSystem.LoadAutoSave();
        UnityEngine.SceneManagement.SceneManager.LoadScene("MapScreen");
    }

    private void OnCancel()
    {
        // 取消：只关掉面板，不动存档也不跳转，留在模式选择界面
        Destroy(gameObject);
    }

    private void OnRestart()
    {
        SaveSystem.DeleteAutoSave();
        System.Action cb = _onRestart;
        Destroy(gameObject);
        // 默认行为（主菜单 / 重启路径）：删档后留在当前场景；
        // 调用方若需继续进选人，在回调里自行跳转
        cb?.Invoke();
    }
}
