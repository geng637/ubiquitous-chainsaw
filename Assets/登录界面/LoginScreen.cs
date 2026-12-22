using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 主菜单前的登录界面。以 Resources/LoginBackground 为背景，
/// 提供账号、密码输入以及注册、登录功能。登录成功后销毁自身，露出主菜单。
/// </summary>
public class LoginScreen : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOnMainMenu()
    {
        if (_created) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        _created = true;
        BindLogoutButton();
        Show();
    }

    private static bool _created;

    /// <summary>重新显示登录界面（主菜单的「退出登录」调用）。</summary>
    public static void Show()
    {
        if (FindObjectOfType<LoginScreen>() != null) return;
        var go = new GameObject("[LoginScreen]");
        go.AddComponent<LoginScreen>();
    }

    /// <summary>把主菜单原来会退出程序的「退出」按钮改为返回登录界面。</summary>
    public static void BindLogoutButton()
    {
        // 从选人界面返回时开始界面是失活的，GameObject.Find 找不到，用能包含失活对象的查找
        GameObject menu = SaveLoadUI.FindSceneObject("文字菜单");
        if (menu == null) return;

        Button[] buttons = menu.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            bool isQuitButton = false;

            for (int j = 0; j < button.onClick.GetPersistentEventCount(); j++)
            {
                if (button.onClick.GetPersistentMethodName(j) != "QuitGame") continue;
                isQuitButton = true;
                button.onClick.SetPersistentListenerState(j, UnityEventCallState.Off);
            }

            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (!isQuitButton && label != null && label.text == "退出") isQuitButton = true;
            if (!isQuitButton) continue;

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(LogoutAndShow);
            return;
        }
    }

    /// <summary>主菜单「退出」现在表示退出登录：清除服务器 JWT 后重新显示账号登录。</summary>
    public static void LogoutAndShow()
    {
        ApiClient.EnsureInstance();
        ApiClient.Instance.ClearAuth();
        Show();
    }

    private TMP_FontAsset _font;
    private TMP_InputField _accountInput;
    private TMP_InputField _passwordInput;
    private TMP_InputField _confirmInput;
    private TMP_InputField _nicknameInput;
    private GameObject _confirmRoot;
    private GameObject _nicknameRoot;
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _message;
    private TextMeshProUGUI _primaryLabel;
    private TextMeshProUGUI _secondaryLabel;
    private Button _primaryButton;
    private Button _secondaryButton;
    private CanvasGroup _canvasGroup;
    private bool _registerMode;
    private bool _busy;

    private RectTransform _panelRt;
    private Vector2 _panelBasePos;
    private RectTransform _bgRt;
    private Vector2 _bgBasePos;
    private Coroutine _shake;

    private readonly Color _gold = new Color(0.92f, 0.74f, 0.42f);
    private readonly Color _ink = new Color(0.16f, 0.13f, 0.10f);
    private readonly Color _parchment = new Color(0.91f, 0.85f, 0.74f);

    private void Awake()
    {
        _font = Resources.Load<TMP_FontAsset>("Fonts & Materials/SourceHanSansSC-Regular (1) SDF");
        if (_font == null) _font = TMP_Settings.defaultFontAsset;

        ApiClient.EnsureInstance();
        EnsureEventSystem();
        BuildUI();

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    private void Start()
    {
        if (ApiClient.Instance.HasToken)
        {
            StartCoroutine(ValidateStoredSession());
        }
        else if (_accountInput != null)
        {
            _accountInput.ActivateInputField();
        }
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("[LoginCanvas]", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        _canvasGroup = canvasGo.AddComponent<CanvasGroup>();

        // 全屏背景图
        var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(canvasGo.transform, false);
        var bgRt = (RectTransform)bgGo.transform;
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;

        var bg = bgGo.GetComponent<Image>();
        bg.raycastTarget = true;
        _bgRt = bgRt;
        _bgBasePos = bgRt.anchoredPosition;

        Texture2D tex = Resources.Load<Texture2D>("LoginBackground");
        if (tex != null)
        {
            bg.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            bg.color = Color.white;

            var fitter = bgGo.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = (float)tex.width / tex.height;
        }
        else
        {
            bg.color = new Color(0.05f, 0.06f, 0.09f);
        }

        // 位于画面中央画框内的半透明面板
        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(canvasGo.transform, false);
        var panelRt = (RectTransform)panelGo.transform;
        // 整个表单收进 Background 中央画框的内侧范围。
        Place(panelRt, new Vector2(0f, -140f), new Vector2(720f, 450f));
        _panelRt = panelRt;
        _panelBasePos = panelRt.anchoredPosition;

        var panel = panelGo.GetComponent<Image>();
        panel.color = new Color(0.04f, 0.05f, 0.08f, 0.62f);

        _title = CreateText(panelGo.transform, "Title", "账号登录", 36f, _gold, TextAlignmentOptions.Center);
        Place(_title.rectTransform, new Vector2(0f, 180f), new Vector2(620f, 50f));

        _accountInput = CreateInput(panelGo.transform, "AccountInput", "请输入账号", false);
        _accountInput.characterLimit = 24;
        Place((RectTransform)_accountInput.transform, new Vector2(0f, 113f), new Vector2(440f, 54f));

        _nicknameInput = CreateInput(panelGo.transform, "NicknameInput", "请输入昵称", false);
        _nicknameInput.characterLimit = 24;
        _nicknameRoot = _nicknameInput.gameObject;
        Place((RectTransform)_nicknameInput.transform, new Vector2(0f, 47f), new Vector2(440f, 54f));
        _nicknameRoot.SetActive(false);

        _passwordInput = CreateInput(panelGo.transform, "PasswordInput", "请输入密码", true);
        _passwordInput.characterLimit = 72;
        Place((RectTransform)_passwordInput.transform, new Vector2(0f, -19f), new Vector2(440f, 54f));

        _confirmInput = CreateInput(panelGo.transform, "ConfirmInput", "请再次输入密码", true);
        _confirmInput.characterLimit = 72;
        _confirmRoot = _confirmInput.gameObject;
        Place((RectTransform)_confirmInput.transform, new Vector2(0f, -85f), new Vector2(440f, 54f));
        _confirmRoot.SetActive(false);

        _message = CreateText(panelGo.transform, "Message", "首次使用请先注册；之后登录会自动验证", 22f,
            new Color(0.78f, 0.75f, 0.68f), TextAlignmentOptions.Center);
        _message.enableWordWrapping = true;
        Place(_message.rectTransform, new Vector2(0f, -134f), new Vector2(660f, 34f));

        _primaryButton = CreateButton(panelGo.transform, "PrimaryButton", "登录",
            new Vector2(-110f, -183f), new Vector2(200f, 50f),
            new Color(0.78f, 0.56f, 0.25f), _ink);
        _primaryButton.onClick.AddListener(OnPrimary);
        _primaryLabel = _primaryButton.GetComponentInChildren<TextMeshProUGUI>(true);

        _secondaryButton = CreateButton(panelGo.transform, "SecondaryButton", "注册",
            new Vector2(110f, -183f), new Vector2(200f, 50f),
            new Color(0.28f, 0.21f, 0.15f), new Color(0.93f, 0.86f, 0.74f));
        _secondaryButton.onClick.AddListener(OnSecondary);
        _secondaryLabel = _secondaryButton.GetComponentInChildren<TextMeshProUGUI>(true);

        _accountInput.onSubmit.AddListener(_ => OnPrimary());
        _passwordInput.onSubmit.AddListener(_ => OnPrimary());
        _confirmInput.onSubmit.AddListener(_ => OnPrimary());
        _nicknameInput.onSubmit.AddListener(_ => OnPrimary());

        ApplyMode();
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        DontDestroyOnLoad(es);
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, string text, float size,
        Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        var t = go.GetComponent<TextMeshProUGUI>();
        t.font = _font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        return t;
    }

    private TMP_InputField CreateInput(Transform parent, string name, string placeholderText, bool password)
    {
        // 先保持未激活，等 Text / Placeholder 都绑定好再启用，避免 InputField 初始化过早
        var go = new GameObject(name, typeof(RectTransform));
        go.SetActive(false);
        go.transform.SetParent(parent, false);

        var bg = go.AddComponent<Image>();
        bg.color = _parchment;
        bg.raycastTarget = true;

        var input = go.AddComponent<TMP_InputField>();
        input.targetGraphic = bg;

        var areaGo = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        areaGo.transform.SetParent(go.transform, false);
        var areaRt = (RectTransform)areaGo.transform;
        areaRt.anchorMin = Vector2.zero;
        areaRt.anchorMax = Vector2.one;
        areaRt.offsetMin = new Vector2(18f, 6f);
        areaRt.offsetMax = new Vector2(-18f, -6f);

        TextMeshProUGUI placeholder = CreateText(areaGo.transform, "Placeholder", placeholderText, 26f,
            new Color(0.42f, 0.37f, 0.31f), TextAlignmentOptions.Left);
        Stretch(placeholder.rectTransform);

        TextMeshProUGUI text = CreateText(areaGo.transform, "Text", string.Empty, 26f,
            _ink, TextAlignmentOptions.Left);
        Stretch(text.rectTransform);

        input.textViewport = areaRt;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.fontAsset = _font;
        input.pointSize = 26f;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.contentType = password ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        input.characterLimit = 20;
        input.caretWidth = 2;
        input.caretColor = _ink;
        input.selectionColor = new Color(0.78f, 0.56f, 0.25f, 0.35f);
        if (password) input.asteriskChar = '●';

        var focus = go.AddComponent<LoginInputFocus>();
        focus.input = input;

        go.SetActive(true);
        return input;
    }

    private Button CreateButton(Transform parent, string name, string text, Vector2 position,
        Vector2 size, Color backgroundColor, Color textColor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, position, size);

        var image = go.GetComponent<Image>();
        image.color = backgroundColor;

        var button = go.GetComponent<Button>();
        button.targetGraphic = image;

        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(
            Mathf.Min(1f, backgroundColor.r + 0.09f),
            Mathf.Min(1f, backgroundColor.g + 0.07f),
            Mathf.Min(1f, backgroundColor.b + 0.05f), 1f);
        colors.pressedColor = new Color(
            backgroundColor.r * 0.78f, backgroundColor.g * 0.78f, backgroundColor.b * 0.78f, 1f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        TextMeshProUGUI label = CreateText(go.transform, "Label", text, 26f, textColor,
            TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        return button;
    }

    private static void Place(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void OnPrimary()
    {
        if (_busy) return;

        string user = _accountInput.text.Trim();
        string password = _passwordInput.text;

        if (_registerMode)
        {
            string nickname = _nicknameInput.text.Trim();
            string confirm = _confirmInput.text;
            if (!IsValidUsername(user))
            {
                ShowError("账号需为 3~24 位字母、数字或下划线");
                return;
            }
            if (password.Length < 8 || password.Length > 72)
            {
                ShowError("密码需为 8~72 位");
                return;
            }
            if (nickname.Length == 0 || nickname.Length > 24)
            {
                ShowError("昵称需为 1~24 个字符");
                return;
            }
            if (password != confirm)
            {
                ShowError("两次输入的密码不一致");
                return;
            }
            BeginBusy("正在注册...");
            StartCoroutine(RegisterRoutine(user, password, nickname));
            return;
        }

        if (user.Length == 0 || password.Length == 0)
        {
            ShowError("请输入账号和密码");
            return;
        }

        BeginBusy("正在登录...");
        StartCoroutine(LoginRoutine(user, password));
    }

    private static bool IsValidUsername(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length < 3 || value.Length > 24) return false;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool valid = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')
                         || (c >= '0' && c <= '9') || c == '_';
            if (!valid) return false;
        }
        return true;
    }

    private IEnumerator ValidateStoredSession()
    {
        _busy = true;
        SetInputsInteractable(false);
        ShowHint("正在验证登录状态...");
        bool ok = false;
        string error = null;
        yield return ApiClient.Instance.FetchMe(
            u => ok = true,
            message => error = message);

        if (ok)
        {
            OnAuthenticated();
            yield break;
        }

        _busy = false;
        SetInputsInteractable(true);
        if (string.IsNullOrEmpty(error)) ShowHint("请登录或注册账号");
        else ShowError(error);
        if (!string.IsNullOrEmpty(error)) Debug.LogWarning("[LoginScreen] 登录状态验证失败：" + error);
        if (_accountInput != null) _accountInput.ActivateInputField();
    }

    private IEnumerator LoginRoutine(string user, string password)
    {
        yield return ApiClient.Instance.Login(user, password,
            response => OnAuthenticated(),
            message => OnAuthFailure(message));
    }

    private IEnumerator RegisterRoutine(string user, string password, string nickname)
    {
        yield return ApiClient.Instance.Register(user, password, nickname,
            response => OnAuthenticated(),
            message => OnAuthFailure(message));
    }

    private void OnAuthenticated()
    {
        _busy = false;
        _passwordInput.text = string.Empty;
        _confirmInput.text = string.Empty;
        SaveLoadUI.ResetResumePromptForSession();
        ApiClient.Instance.TryFlushPendingSubmissions();
        ShowSuccess("登录成功");
        TitleGate.Show();
        StartCoroutine(FadeOut());
    }

    private void OnAuthFailure(string message)
    {
        _busy = false;
        SetInputsInteractable(true);
        ShowError(string.IsNullOrEmpty(message) ? "登录失败，请稍后重试" : message);
    }

    private void BeginBusy(string hint)
    {
        _busy = true;
        SetInputsInteractable(false);
        ShowHint(hint);
    }

    private void SetInputsInteractable(bool interactable)
    {
        if (_accountInput != null) _accountInput.interactable = interactable;
        if (_passwordInput != null) _passwordInput.interactable = interactable;
        if (_confirmInput != null) _confirmInput.interactable = interactable;
        if (_nicknameInput != null) _nicknameInput.interactable = interactable;
        if (_primaryButton != null) _primaryButton.interactable = interactable;
        if (_secondaryButton != null) _secondaryButton.interactable = interactable;
    }

    private void OnSecondary()
    {
        if (_busy) return;
        _registerMode = !_registerMode;
        ApplyMode();
        _passwordInput.text = string.Empty;
        _confirmInput.text = string.Empty;

        if (_registerMode)
        {
            ShowHint("请输入账号、昵称和密码完成注册");
            _nicknameInput.ActivateInputField();
        }
        else
        {
            ShowHint("首次使用请先注册");
            _accountInput.ActivateInputField();
        }
    }

    private void ApplyMode()
    {
        bool register = _registerMode;
        _confirmRoot.SetActive(register);
        _nicknameRoot.SetActive(register);
        _title.text = register ? "注册账号" : "账号登录";
        _primaryLabel.text = register ? "注册" : "登录";
        _secondaryLabel.text = register ? "返回登录" : "注册";

        // 两种模式共用同一画框：注册有 4 个输入框，登录只有 2 个，分别调整纵向排布。
        SetAnchoredY((RectTransform)_accountInput.transform, register ? 113f : 90f);
        SetAnchoredY((RectTransform)_nicknameInput.transform, 47f);
        SetAnchoredY((RectTransform)_passwordInput.transform, register ? -19f : 5f);
        SetAnchoredY((RectTransform)_confirmInput.transform, -85f);
        SetAnchoredY(_message.rectTransform, register ? -134f : -65f);
        SetAnchoredY((RectTransform)_primaryButton.transform, register ? -183f : -150f);
        SetAnchoredY((RectTransform)_secondaryButton.transform, register ? -183f : -150f);
    }

    private static void SetAnchoredY(RectTransform rt, float y)
    {
        if (rt == null) return;
        Vector2 position = rt.anchoredPosition;
        position.y = y;
        rt.anchoredPosition = position;
    }

    private void ShowError(string text)
    {
        _message.text = text;
        _message.color = new Color(0.95f, 0.50f, 0.42f);
        ShakePanel();
    }

    /// <summary>登录/注册校验失败时让面板左右震动一下，给玩家明确反馈。</summary>
    private void ShakePanel()
    {
        if (_panelRt == null) return;
        if (_shake != null) StopCoroutine(_shake);
        _shake = StartCoroutine(ShakeRoutine());
    }

    private IEnumerator ShakeRoutine()
    {
        const float duration = 0.36f;
        const float amplitude = 12f;
        // 背景框幅度更小，只做轻微跟动
        const float bgAmplitude = 4f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float damp = 1f - progress;
            float wave = Mathf.Sin(progress * Mathf.PI * 8f) * damp;
            _panelRt.anchoredPosition = _panelBasePos + new Vector2(wave * amplitude, 0f);
            if (_bgRt != null) _bgRt.anchoredPosition = _bgBasePos + new Vector2(wave * bgAmplitude, 0f);
            yield return null;
        }
        _panelRt.anchoredPosition = _panelBasePos;
        if (_bgRt != null) _bgRt.anchoredPosition = _bgBasePos;
        _shake = null;
    }

    private void ShowSuccess(string text)
    {
        _message.text = text;
        _message.color = new Color(0.55f, 0.85f, 0.55f);
    }

    private void ShowHint(string text)
    {
        _message.text = text;
        _message.color = new Color(0.78f, 0.75f, 0.68f);
    }

    private IEnumerator FadeOut()
    {
        SetInputsInteractable(false);

        float t = 0f;
        while (t < 0.25f)
        {
            t += Time.unscaledDeltaTime;
            _canvasGroup.alpha = Mathf.Clamp01(1f - t / 0.25f);
            yield return null;
        }

        Destroy(gameObject);
    }
}

/// <summary>点击输入框时显式聚焦，保证运行时创建的输入框也能正常输入。</summary>
public class LoginInputFocus : MonoBehaviour, IPointerClickHandler
{
    public TMP_InputField input;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (input != null) input.ActivateInputField();
    }
}
